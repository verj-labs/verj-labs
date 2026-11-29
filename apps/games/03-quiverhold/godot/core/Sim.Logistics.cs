using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>
/// Goods do not teleport. Buildings post requests (a tower wants arrows), others offer goods
/// (a fletcher has arrows), and free carriers are matched to them by priority, then distance:
/// 1 towers in combat or nearly dry, 2 towers below their refill line, 3 construction,
/// 4 production inputs, 5 moving surplus to storage.
/// </summary>
public sealed partial class Sim
{
    private struct Request
    {
        public Building Dest;
        public Good Good;
        public int Need;
        public int Priority;
        public SourceRule Rule;
    }

    private enum SourceRule { Any, ProducersOnly, NoDepots, StorageOnly }

    private readonly List<Request> _requests = new();
    private readonly List<Carrier> _idle = new();

    /// <summary>Jobs handed out so far, by priority (for tests and the HUD).</summary>
    public readonly int[] JobsByPriority = new int[6];

    private void MatchJobs()
    {
        _idle.Clear();
        foreach (var c in Carriers)
            if (!c.Dead && c.State == CarrierState.Idle) _idle.Add(c);
        if (_idle.Count == 0) return;

        CollectRequests();
        _requests.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Dest.Id.CompareTo(b.Dest.Id));
        bool sitesDone = false;
        foreach (var r in _requests)
        {
            if (_idle.Count == 0) return;
            if (r.Priority >= 4 && !sitesDone) { AssignSiteWork(); sitesDone = true; }
            if (_idle.Count == 0) return;
            Fulfil(r);
        }
        if (!sitesDone) AssignSiteWork();
        if (_idle.Count > 0) PushSurplus();
    }

    private void CollectRequests()
    {
        _requests.Clear();
        foreach (var b in Buildings)
        {
            if (b.Dead) continue;
            if (!b.Built)
            {
                for (int g = 0; g < 2; g++)
                {
                    int need = b.Def.Cost((Good)g) - b.Delivered[g] - b.Incoming[g];
                    if (need > 0) Add(b, (Good)g, need, 3, SourceRule.NoDepots);
                }
                continue;
            }
            var d = b.Def;
            if (d.Ammo is { } ammo)
            {
                int have = b.Stock[(int)ammo] + b.Incoming[(int)ammo];
                if (have < d.Magazine * Config.RefillThreshold)
                {
                    bool urgent = b.InCombat || b.Stock[(int)ammo] <= d.Magazine * Config.CriticalAmmo;
                    Add(b, ammo, d.Magazine - have, urgent ? 1 : 2, SourceRule.Any);
                }
            }
            if (b.Paused) continue;
            if (d.Input is { } input) InputRequest(b, input);
            if (d.Input2 is { } input2) InputRequest(b, input2);
            if (b.Kind == Kind.Depot)
                for (int g = (int)Good.Arrows; g < Goods.Count; g++)
                {
                    int need = b.Space((Good)g);
                    if (need > 0) Add(b, (Good)g, need, 5, SourceRule.StorageOnly);
                }
        }
    }

    private void InputRequest(Building b, Good g)
    {
        int have = b.Stock[(int)g] + b.Incoming[(int)g];
        if (have <= b.Def.InputCap / 2) Add(b, g, b.Def.InputCap - have, 4, SourceRule.Any);
    }

    private void Add(Building dest, Good g, int need, int priority, SourceRule rule) =>
        _requests.Add(new Request { Dest = dest, Good = g, Need = need, Priority = priority, Rule = rule });

    private bool Allowed(Building src, Request r)
    {
        if (src == r.Dest || src.Dead || !src.Built) return false;
        bool producer = src.Def.Output == r.Good;
        bool storage = src.Def.IsStorage;
        if (!producer && !storage) return false;
        return r.Rule switch
        {
            SourceRule.ProducersOnly => producer,
            SourceRule.NoDepots => src.Kind != Kind.Depot,
            SourceRule.StorageOnly => storage && src.Kind != Kind.Depot,
            _ => true,
        };
    }

    private void Fulfil(Request r)
    {
        int need = r.Need;
        int cap = Goods.CarryCapacity[(int)r.Good];
        int guard = 0;
        while (need > 0 && _idle.Count > 0 && guard++ < 12)
        {
            Building? src = null;
            float best = float.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Available(r.Good) <= 0 || !Allowed(b, r)) continue;
                float d = Paths.Dist(b.CX, b.CY, r.Dest.CX, r.Dest.CY);
                if (d < best) { best = d; src = b; }
            }
            if (src == null) return;
            // Front supply only: a depot does not pull from a store that is closer to the wall.
            if (r.Rule == SourceRule.StorageOnly && best < 6) return;
            int amount = Math.Min(Math.Min(cap, need), src.Available(r.Good));
            if (!Dispatch(JobKind.Haul, src, r.Dest, r.Good, amount, r.Priority)) return;
            need -= amount;
        }
    }

    /// <summary>Send the nearest idle carrier; false if no carrier can reach the source.</summary>
    private bool Dispatch(JobKind kind, Building? src, Building dest, Good g, int amount, int priority)
    {
        var first = src ?? dest;
        _idle.Sort((a, b) => Paths.Dist(a.X, a.Y, first.CX, first.CY).CompareTo(Paths.Dist(b.X, b.Y, first.CX, first.CY)));
        for (int k = 0; k < Math.Min(3, _idle.Count); k++)
        {
            var c = _idle[k];
            if (!Paths.FindPath(TileOf(c), first, c.Path)) continue;
            c.PathIndex = 0;
            c.Job = new Job { Kind = kind, Source = src, Dest = dest, Good = g, Amount = amount, Priority = priority };
            c.Goal = first;
            c.IdleTime = 0;
            if (kind == JobKind.Haul)
            {
                src!.Outgoing[(int)g] += amount;
                dest.Incoming[(int)g] += amount;
                c.State = CarrierState.ToSource;
            }
            else
            {
                dest.Builders++;
                c.State = CarrierState.ToDest;
            }
            _idle.RemoveAt(k);
            JobsByPriority[Math.Clamp(priority, 0, 5)]++;
            return true;
        }
        return false;
    }

    /// <summary>Builders for sites with all materials, then repairs away from the fighting.</summary>
    private void AssignSiteWork()
    {
        foreach (var b in Buildings)
        {
            if (_idle.Count == 0) return;
            if (b.Dead || b.Built || b.Builders >= Config.MaxBuilders) continue;
            bool ready = b.Delivered[0] >= b.Def.Wood && b.Delivered[1] >= b.Def.Stone;
            if (ready) Dispatch(JobKind.Build, null, b, Good.Log, 0, 3);
        }
        foreach (var b in Buildings)
        {
            if (_idle.Count == 0) return;
            if (b.Dead || !b.Damaged || b.Builders > 0 || Time - b.DamagedAt < 4) continue;
            if (EnemyNear(b.CX, b.CY, 8)) continue;
            Dispatch(JobKind.Repair, null, b, Good.Log, 0, 3);
        }
    }

    /// <summary>Producers' output goes to the nearest store with room.</summary>
    private void PushSurplus()
    {
        foreach (var b in Buildings)
        {
            if (_idle.Count == 0) return;
            if (b.Dead || !b.Built || b.Def.Output is not { } g) continue;
            int avail = b.Available(g);
            int cap = Goods.CarryCapacity[(int)g];
            if (avail <= 0 || (avail < Math.Min(cap, b.Def.OutputCap / 2) && b.Stock[(int)g] + b.Def.OutputAmount <= b.Def.OutputCap)) continue;
            Building? dest = null;
            float best = float.MaxValue;
            foreach (var s in Buildings)
            {
                if (!s.Built || s.Dead || !s.Def.IsStorage || s.Space(g) <= 0) continue;
                float d = Paths.Dist(b.CX, b.CY, s.CX, s.CY);
                // Ammunition goes to a depot when there is one with room: it is the armory.
                if (s.Kind == Kind.Depot) d -= 1000;
                if (d < best) { best = d; dest = s; }
            }
            if (dest == null) continue;
            int amount = Math.Min(Math.Min(cap, avail), dest.Space(g));
            Dispatch(JobKind.Haul, b, dest, g, amount, 5);
        }
    }

    public int TileOf(Carrier c) => Map.Index(Math.Clamp((int)c.X, 0, Map.W - 1), Math.Clamp((int)c.Y, 0, Map.H - 1));

    private bool EnemyNear(float x, float y, float r)
    {
        foreach (var e in Enemies)
            if (!e.Dead && Paths.Dist(e.X, e.Y, x, y) < r) return true;
        return false;
    }

    // ---------- carriers ----------

    private void StepCarrier(Carrier c, float dt)
    {
        if (c.Dead) return;
        c.PrevX = c.X;
        c.PrevY = c.Y;
        if (c.State == CarrierState.Sheltered)
        {
            StepSheltered(c, dt);
            return;
        }
        if (c.State != CarrierState.Fleeing && Threatened(c)) { Flee(c); return; }

        if (c.Moving) { Walk(c, dt); return; }

        switch (c.State)
        {
            case CarrierState.Idle:
                c.IdleTime += dt;
                if (c.IdleTime > 4 && Paths.Dist(c.X, c.Y, Hall.CX, Hall.CY) > 6) GoHome(c);
                break;
            case CarrierState.ToSource: PickUp(c); break;
            case CarrierState.ToDest: ArriveAtDest(c, dt); break;
            case CarrierState.Building: Work(c, dt); break;
            case CarrierState.Fleeing:
                c.State = CarrierState.Sheltered;
                c.Timer = 0;
                break;
            case CarrierState.Returning: DropOff(c); break;
        }
    }

    private void Walk(Carrier c, float dt)
    {
        int next = c.Path[c.PathIndex];
        if (!Paths.Walkable(next))
        {
            Repath(c);
            return;
        }
        int here = TileOf(c);
        float speed = Config.CarrierSpeed * (Map.Road[here] ? Config.RoadSpeed : Map.Terrain[here] == Terrain.Forest ? Config.ForestSpeed : 1f);
        if (c.State == CarrierState.Fleeing) speed *= 1.25f;
        float tx = Map.X(next) + 0.5f, ty = Map.Y(next) + 0.5f;
        float dx = tx - c.X, dy = ty - c.Y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        float step = speed * dt;
        c.Walk += step;
        if (d > 1e-4f) c.Facing = MathF.Atan2(dy, dx);
        if (d <= step) { c.X = tx; c.Y = ty; c.PathIndex++; }
        else { c.X += dx / d * step; c.Y += dy / d * step; }
    }

    private void Repath(Carrier c)
    {
        if (c.Goal == null || c.Goal.Dead || !Paths.FindPath(TileOf(c), c.Goal, c.Path))
        {
            CancelJob(c);
            return;
        }
        c.PathIndex = 0;
    }

    /// <summary>A new building may stand on someone's path: send them round it.</summary>
    private void RepathCarriersThrough(Building b)
    {
        foreach (var c in Carriers)
        {
            if (c.Dead || !c.Moving) continue;
            for (int k = c.PathIndex; k < c.Path.Count; k++)
            {
                int i = c.Path[k];
                if (!b.Covers(Map.X(i), Map.Y(i))) continue;
                if (b.Kind != Kind.Gate) Repath(c);
                break;
            }
        }
    }

    private void PickUp(Carrier c)
    {
        var j = c.Job!;
        var src = j.Source!;
        int amount = Math.Min(j.Amount, src.Stock[(int)j.Good]);
        src.Stock[(int)j.Good] -= amount;
        src.Outgoing[(int)j.Good] = Math.Max(0, src.Outgoing[(int)j.Good] - j.Amount);
        if (amount <= 0)
        {
            j.Dest.Incoming[(int)j.Good] = Math.Max(0, j.Dest.Incoming[(int)j.Good] - j.Amount);
            Done(c);
            return;
        }
        // The destination keeps the full reservation until delivery; trim it to what we carry.
        j.Dest.Incoming[(int)j.Good] -= j.Amount - amount;
        j.Amount = amount;
        c.Carrying = j.Good;
        c.Amount = amount;
        c.State = CarrierState.ToDest;
        c.Goal = j.Dest;
        if (!Paths.FindPath(TileOf(c), j.Dest, c.Path)) { CancelJob(c); return; }
        c.PathIndex = 0;
    }

    private void ArriveAtDest(Carrier c, float dt)
    {
        var j = c.Job!;
        var dest = j.Dest;
        if (j.Kind != JobKind.Haul)
        {
            c.State = CarrierState.Building;
            Work(c, dt);
            return;
        }
        int g = (int)j.Good;
        dest.Incoming[g] = Math.Max(0, dest.Incoming[g] - j.Amount);
        if (!dest.Built) dest.Delivered[g] += c.Amount;
        else dest.Stock[g] = Math.Min(dest.Capacity(j.Good) + c.Amount, dest.Stock[g] + c.Amount);
        Delivered[g] += c.Amount;
        c.Amount = 0;
        Done(c);
    }

    /// <summary>Goods delivered so far, by good (for tests and the HUD).</summary>
    public readonly int[] Delivered = new int[Goods.Count];

    private void Work(Carrier c, float dt)
    {
        var b = c.Job!.Dest;
        if (b.Dead) { Done(c); return; }
        if (c.Job.Kind == JobKind.Build)
        {
            if (b.Built) { Done(c); return; }
            b.Progress += dt * Config.BuilderRate * (Hungry ? 0.5f : 1f);
            b.Hp = MathF.Min(b.Def.Hp, b.Hp + b.Def.Hp * 0.5f * dt / MathF.Max(1, b.Def.BuildTime));
            if (b.Progress >= b.Def.BuildTime) { Complete(b); Done(c); }
            return;
        }
        if (!b.Damaged || EnemyNear(b.CX, b.CY, 6)) { Done(c); return; }
        b.Hp = MathF.Min(b.Def.Hp, b.Hp + Config.RepairRate * dt);
    }

    private void Done(Carrier c)
    {
        if (c.Job != null && c.Job.Kind != JobKind.Haul) c.Job.Dest.Builders = Math.Max(0, c.Job.Dest.Builders - 1);
        c.Job = null;
        c.Goal = null;
        c.Path.Clear();
        c.PathIndex = 0;
        c.IdleTime = 0;
        c.State = c.Amount > 0 ? CarrierState.Returning : CarrierState.Idle;
        if (c.Amount > 0) SendToStore(c);
    }

    /// <summary>Drop a job, give back reservations. Goods in hand go to the nearest store.</summary>
    public void CancelJob(Carrier c)
    {
        var j = c.Job;
        if (j != null && j.Kind == JobKind.Haul)
        {
            int g = (int)j.Good;
            if (c.State == CarrierState.ToSource && j.Source != null)
                j.Source.Outgoing[g] = Math.Max(0, j.Source.Outgoing[g] - j.Amount);
            j.Dest.Incoming[g] = Math.Max(0, j.Dest.Incoming[g] - j.Amount);
        }
        Done(c);
    }

    private void SendToStore(Carrier c)
    {
        Building? best = null;
        float bd = float.MaxValue;
        foreach (var s in Buildings)
        {
            if (!s.Built || s.Dead || !s.Def.IsStorage || s.Space(c.Carrying) < c.Amount) continue;
            float d = Paths.Dist(c.X, c.Y, s.CX, s.CY);
            if (d < bd) { bd = d; best = s; }
        }
        if (best == null || !Paths.FindPath(TileOf(c), best, c.Path))
        {
            c.Amount = 0;                         // nowhere to put it: dropped
            c.State = CarrierState.Idle;
            return;
        }
        c.Goal = best;
        c.PathIndex = 0;
        best.Incoming[(int)c.Carrying] += c.Amount;
        c.State = CarrierState.Returning;
    }

    private void DropOff(Carrier c)
    {
        var s = c.Goal;
        if (c.Amount > 0 && s != null && !s.Dead)
        {
            int g = (int)c.Carrying;
            s.Incoming[g] = Math.Max(0, s.Incoming[g] - c.Amount);
            s.Stock[g] = Math.Min(s.Capacity(c.Carrying), s.Stock[g] + c.Amount);
        }
        c.Amount = 0;
        c.Goal = null;
        c.State = CarrierState.Idle;
        c.IdleTime = 0;
    }

    private void GoHome(Carrier c)
    {
        c.IdleTime = 0;
        if (!Paths.FindPath(TileOf(c), Hall, c.Path)) return;
        c.PathIndex = 0;
        c.Goal = Hall;
        c.State = CarrierState.Returning;
    }

    // ---------- danger ----------

    /// <summary>An enemy close by with no wall between us (crows fly over walls).</summary>
    private bool Threatened(Carrier c)
    {
        foreach (var e in Enemies)
        {
            if (e.Dead) continue;
            float d = Paths.Dist(e.X, e.Y, c.X, c.Y);
            if (d > Config.DangerRadius) continue;
            if (e.Def.Flying || !Paths.WallBetween(e.X, e.Y, c.X, c.Y)) return true;
        }
        return false;
    }

    private void Flee(Carrier c)
    {
        bool hadJob = c.Job != null;
        if (hadJob) CancelJob(c);
        if (c.State == CarrierState.Returning && c.Amount > 0 && c.Goal != null)
            c.Goal.Incoming[(int)c.Carrying] = Math.Max(0, c.Goal.Incoming[(int)c.Carrying] - c.Amount);
        Building? best = null;
        float bd = float.MaxValue;
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead || !b.Def.Shelter) continue;
            float d = Paths.Dist(c.X, c.Y, b.CX, b.CY);
            if (EnemyNear(b.CX, b.CY, 2.5f)) d += 30;
            if (d < bd) { bd = d; best = b; }
        }
        c.Amount = 0;                              // dropped while running
        c.Shelter = best;
        c.Goal = best;
        c.State = CarrierState.Fleeing;
        if (best == null || !Paths.FindPath(TileOf(c), best, c.Path)) { c.Path.Clear(); }
        c.PathIndex = 0;
        if (hadJob) Fled++;
    }

    /// <summary>Jobs dropped because a carrier ran from the horde.</summary>
    public int Fled;

    private void StepSheltered(Carrier c, float dt)
    {
        var s = c.Shelter;
        if (s == null || s.Dead) { c.State = CarrierState.Idle; return; }
        if (EnemyNear(s.CX, s.CY, Config.ShelterClearRadius)) { c.Timer = 0; return; }
        c.Timer += dt;
        if (c.Timer < 3) return;
        c.State = CarrierState.Idle;
        c.Shelter = null;
        c.IdleTime = 0;
    }
}
