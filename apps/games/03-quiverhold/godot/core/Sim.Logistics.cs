using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>
/// Goods do not teleport. Buildings post requests, others offer goods, and free carriers (or
/// carts, on roads) are matched to them by priority, then distance:
/// 1 towers in combat or nearly dry, 2 towers below their refill line, 3 construction and
/// upgrades, 4 workshop inputs, 5 surplus to storage, the armoury and the market.
/// </summary>
public sealed partial class Sim
{
    private struct Request
    {
        public Building Dest;
        public int Good, Need, Priority;
        public SourceRule Rule;
        public bool ToOrder;
    }

    private enum SourceRule { Any, NoFront, StorageOnly }

    private readonly List<Request> _requests = new();
    private readonly List<Carrier> _idle = new();
    public readonly int[] JobsByPriority = new int[6];
    public int[] Delivered = Array.Empty<int>();

    private void MatchJobs()
    {
        if (Delivered.Length != GoodCount) Delivered = new int[GoodCount];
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
        if (_idle.Count > 0) ParkCarts();
    }

    // ---------- requests ----------

    private void CollectRequests()
    {
        _requests.Clear();
        foreach (var b in Buildings)
        {
            if (b.Dead) continue;
            if (b.HasOrder)
                for (int g = 0; g < GoodCount; g++)
                {
                    if (g == C.CurrencyIndex) continue;
                    int need = b.OrderCost[g] - b.OrderDelivered[g] - b.OrderIncoming[g];
                    if (need > 0) Add(b, g, need, 3, SourceRule.NoFront, toOrder: true);
                }
            if (!b.Built) continue;
            var d = b.Def;
            if (d.Tower != null && d.Tower.Ammo.Length > 0) AmmoRequest(b);
            if (b.Paused) continue;
            if (d.Producer != null && d.Producer.Recipes.Length > 0)
                foreach (var (g, n) in d.Producer.Recipes[Math.Clamp(b.Recipe, 0, d.Producer.Recipes.Length - 1)].Ins)
                    InputRequest(b, g, n);
            if (d.Storage is { Front: true })
                for (int g = 0; g < GoodCount; g++)
                {
                    if (!C.Goods[g].IsAmmo) continue;
                    int need = Space(b, g);
                    if (need > 0) Add(b, g, need, 5, SourceRule.StorageOnly);
                }
            if (d.Market != null) MarketRequests(b);
        }
    }

    /// <summary>A tower asks for the first ammo in its list the settlement has, up to a full magazine.</summary>
    private void AmmoRequest(Building b)
    {
        int mag = Magazine(b);
        int have = 0;
        foreach (var a in b.Def.Tower!.Ammo) have += b.Stock[a.GoodIndex] + b.Incoming[a.GoodIndex];
        if (have >= mag * Config.RefillThreshold) return;
        int loaded = 0;
        foreach (var a in b.Def.Tower.Ammo) loaded += b.Stock[a.GoodIndex];
        bool urgent = b.InCombat || loaded <= mag * Config.CriticalAmmo;
        foreach (var a in b.Def.Tower.Ammo)
        {
            if (Total(a.GoodIndex) <= 0) continue;
            Add(b, a.GoodIndex, mag - have, urgent ? 1 : 2, SourceRule.Any);
            return;
        }
    }

    private void InputRequest(Building b, int g, int perBatch)
    {
        int cap = InputCap(b, perBatch);
        int have = b.Stock[g] + b.Incoming[g];
        if (have <= cap / 2) Add(b, g, cap - have, 4, SourceRule.Any);
    }

    private static int InputCap(Building b, int perBatch) => Math.Max(b.Def.Producer!.InputCap, perBatch * 2);

    private void MarketRequests(Building m)
    {
        int lot = m.Def.Market!.Lot;
        for (int g = 0; g < GoodCount; g++)
        {
            if (m.SellAbove[g] < 0) continue;
            int surplus = Total(g) - m.Stock[g] - m.SellAbove[g];
            int need = Math.Min(lot * 2 - m.Stock[g] - m.Incoming[g], surplus);
            if (need > 0) Add(m, g, need, 5, SourceRule.NoFront);
        }
    }

    private void Add(Building dest, int g, int need, int priority, SourceRule rule, bool toOrder = false) =>
        _requests.Add(new Request { Dest = dest, Good = g, Need = need, Priority = priority, Rule = rule, ToOrder = toOrder });

    private bool Allowed(Building src, Request r)
    {
        if (src == r.Dest || !Offers(src, r.Good)) return false;
        if (src.Def.Market != null && r.Dest.Def.Market != null) return false;
        bool front = src.Def.Storage?.Front == true;
        return r.Rule switch
        {
            SourceRule.NoFront => !front,
            SourceRule.StorageOnly => src.Def.IsStorage && !front && src.Def.Market == null,
            _ => true,
        };
    }

    // ---------- capacity ----------

    public int Magazine(Building b) => b.Def.Tower == null ? 0 : (int)(b.Def.Tower.Magazine + b.UpgradeSum(u => u.Magazine));

    /// <summary>How much more of a good a building will take, counting what is on its way.</summary>
    public int Space(Building b, int g) => Math.Max(0, Capacity(b, g) - b.Stock[g] - b.Incoming[g]);

    public int Capacity(Building b, int g)
    {
        if (!b.Built || g == C.CurrencyIndex) return 0;
        var d = b.Def;
        if (d.Market != null) return b.SellAbove[g] >= 0 || b.BuyBelow[g] >= 0 ? d.Market.Lot * 4 : 0;
        if (d.StoreCap != null) return d.StoreCap[g];
        if (IsAmmoOf(d, g))
        {
            int other = 0;
            foreach (var a in d.Tower!.Ammo) if (a.GoodIndex != g) other += b.Stock[a.GoodIndex];
            return Math.Max(0, Magazine(b) - other);
        }
        if (d.Producer != null && d.Producer.Recipes.Length > 0)
        {
            var r = d.Producer.Recipes[Math.Clamp(b.Recipe, 0, d.Producer.Recipes.Length - 1)];
            foreach (var (ig, n) in r.Ins) if (ig == g) return InputCap(b, n);
            if (IsOutput(d, g)) return d.Producer.OutputCap;
        }
        if (d.Harvester != null && IsOutput(d, g)) return d.Harvester.OutputCap;
        return 0;
    }

    // ---------- dispatch ----------

    private int CarryCap(Carrier c, int g) =>
        Math.Max(1, (int)(C.Goods[g].Carry * (c.IsCart ? Config.CartCapacity : 1) * Mods.Get("carrier.capacity")));

    private void Fulfil(Request r)
    {
        int need = r.Need;
        int guard = 0;
        while (need > 0 && _idle.Count > 0 && guard++ < 12)
        {
            Building? src = null;
            float best = float.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Dead || b.Available(r.Good) <= 0 || !Allowed(b, r)) continue;
                float d = Map.Dist(b.CX, b.CY, r.Dest.CX, r.Dest.CY);
                if (d < best) { best = d; src = b; }
            }
            if (src == null) return;
            if (r.Rule == SourceRule.StorageOnly && best < 6) return;   // front supply only
            int sent = Dispatch(JobKind.Haul, src, r.Dest, r.Good, Math.Min(need, src.Available(r.Good)), r.Priority, r.ToOrder);
            if (sent <= 0) return;
            need -= sent;
        }
    }

    /// <summary>Send a cart (when one can reach both ends by road and the load is big) or the
    /// nearest idle carrier. Returns the amount it will carry, or 0.</summary>
    private int Dispatch(JobKind kind, Building? src, Building dest, int g, int amount, int priority, bool toOrder = false)
    {
        var first = src ?? dest;
        if (kind == JobKind.Haul && src != null && amount > C.Goods[g].Carry && Paths.RoadBeside(src) && Paths.RoadBeside(dest))
            foreach (var cart in _idle.Where(c => c.IsCart).OrderBy(c => Map.Dist(c.X, c.Y, first.CX, first.CY)).Take(2))
                if (Paths.FindPath(TileOf(cart), first, cart.Path, cart: true))
                    return Assign(cart, kind, src, dest, g, Math.Min(amount, CarryCap(cart, g)), priority, toOrder);
        _idle.Sort((a, b) => Map.Dist(a.X, a.Y, first.CX, first.CY).CompareTo(Map.Dist(b.X, b.Y, first.CX, first.CY)));
        for (int k = 0, tried = 0; k < _idle.Count && tried < 3; k++)
        {
            var c = _idle[k];
            if (c.IsCart) continue;
            tried++;
            if (!Paths.FindPath(TileOf(c), first, c.Path)) continue;
            return Assign(c, kind, src, dest, g, Math.Min(amount, CarryCap(c, g)), priority, toOrder);
        }
        return 0;
    }

    private int Assign(Carrier c, JobKind kind, Building? src, Building dest, int g, int amount, int priority, bool toOrder)
    {
        c.PathIndex = 0;
        c.Job = new Job { Kind = kind, Source = src, Dest = dest, Good = g, Amount = amount, Priority = priority, ToOrder = toOrder };
        c.Goal = src ?? dest;
        c.IdleTime = 0;
        if (kind == JobKind.Haul)
        {
            src!.Outgoing[g] += amount;
            if (toOrder) dest.OrderIncoming[g] += amount; else dest.Incoming[g] += amount;
            c.State = CarrierState.ToSource;
        }
        else
        {
            dest.Builders++;
            c.State = CarrierState.ToDest;
        }
        _idle.Remove(c);
        JobsByPriority[Math.Clamp(priority, 0, 5)]++;
        return Math.Max(1, amount);
    }

    private bool OrderReady(Building b)
    {
        for (int g = 0; g < GoodCount; g++)
            if (g != C.CurrencyIndex && b.OrderDelivered[g] < b.OrderCost[g]) return false;
        return true;
    }

    /// <summary>Builders for sites and upgrades with all their goods, then repairs away from the fighting.</summary>
    private void AssignSiteWork()
    {
        foreach (var b in Buildings)
        {
            if (_idle.All(c => c.IsCart)) return;
            if (b.Dead || !b.HasOrder || b.Builders >= Config.MaxBuilders || !OrderReady(b)) continue;
            Dispatch(JobKind.Build, null, b, 0, 0, 3);
        }
        foreach (var b in Buildings)
        {
            if (_idle.All(c => c.IsCart)) return;
            if (b.Dead || !b.Damaged || b.HasOrder || b.Builders > 0 || Time - b.DamagedAt < 4) continue;
            if (Grid.Any(b.CX, b.CY, 8, e => Map.Dist(e.X, e.Y, b.CX, b.CY) < 8)) continue;
            Dispatch(JobKind.Repair, null, b, 0, 0, 3);
        }
    }

    /// <summary>Outputs go to the nearest store with room; ammunition to an armoury first.
    /// What a market bought goes to storage too.</summary>
    private void PushSurplus()
    {
        foreach (var b in Buildings)
        {
            if (_idle.Count == 0) return;
            if (b.Dead || !b.Built) continue;
            bool market = b.Def.Market != null;
            for (int g = 0; g < GoodCount; g++)
            {
                if (!(market ? Offers(b, g) : IsOutput(b.Def, g) && !b.Def.IsStorage)) continue;
                int avail = b.Available(g);
                int cap = C.Goods[g].Carry;
                int outCap = Capacity(b, g);
                if (avail <= 0 || (avail < Math.Min(cap, Math.Max(1, outCap / 2)) && b.Stock[g] < outCap - 1 && !market)) continue;
                Building? dest = null;
                float best = float.MaxValue;
                foreach (var s in Buildings)
                {
                    if (s == b || !s.Built || s.Dead || !s.Def.IsStorage || s.Def.Market != null || Space(s, g) <= 0) continue;
                    float d = Map.Dist(b.CX, b.CY, s.CX, s.CY);
                    if (s.Def.Storage?.Front == true && C.Goods[g].IsAmmo) d -= 1000;
                    if (d < best) { best = d; dest = s; }
                }
                if (dest == null) continue;
                Dispatch(JobKind.Haul, b, dest, g, Math.Min(avail, Space(dest, g)), 5);
                if (_idle.Count == 0) return;
            }
        }
    }

    /// <summary>Idle carts wait at their stable.</summary>
    private void ParkCarts()
    {
        foreach (var c in _idle)
        {
            if (!c.IsCart || c.Stable < 0 || c.Moving) continue;
            var s = ById(c.Stable);
            if (s == null || s.DistanceTo(c.X, c.Y) < 1.6f) continue;
            if (Paths.FindPath(TileOf(c), s, c.Path, cart: true)) { c.PathIndex = 0; c.Goal = s; c.State = CarrierState.Returning; }
        }
    }

    public int TileOf(Carrier c) => Map.Index(Math.Clamp((int)c.X, 0, Map.W - 1), Math.Clamp((int)c.Y, 0, Map.H - 1));

    // ---------- carriers ----------

    private void StepCarrier(Carrier c, float dt)
    {
        if (c.Dead) return;
        c.PrevX = c.X;
        c.PrevY = c.Y;
        if (c.State == CarrierState.Sheltered) { StepSheltered(c, dt); return; }
        if (c.State != CarrierState.Fleeing && Threatened(c)) { Flee(c); return; }
        if (c.Moving) { Walk(c, dt); return; }
        switch (c.State)
        {
            case CarrierState.Idle:
                c.IdleTime += dt;
                if (!c.IsCart && c.IdleTime > 4 && HallOrNull != null && Map.Dist(c.X, c.Y, Hall.CX, Hall.CY) > 6) GoHome(c);
                break;
            case CarrierState.ToSource: PickUp(c); break;
            case CarrierState.ToDest: Arrive(c, dt); break;
            case CarrierState.Building: BuilderWork(c, dt); break;
            case CarrierState.Fleeing: c.State = CarrierState.Sheltered; c.Timer = 0; break;
            case CarrierState.Returning: DropOff(c); break;
        }
    }

    private void Walk(Carrier c, float dt)
    {
        int next = c.Path[c.PathIndex];
        if (!Paths.Walkable(next)) { Repath(c); return; }
        int here = TileOf(c);
        float speed = c.IsCart ? (Map.Road[here] ? Config.CartSpeed : Config.CartSpeed * 0.3f) : Config.CarrierSpeed * Map.WalkSpeed(here);
        speed *= Mods.Get("carrier.speed");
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
        if (c.Goal == null || c.Goal.Dead || !Paths.FindPath(TileOf(c), c.Goal, c.Path, c.IsCart)) { CancelJob(c); return; }
        c.PathIndex = 0;
    }

    private void RepathCarriersThrough(Building b)
    {
        foreach (var c in Carriers)
        {
            if (c.Dead || !c.Moving) continue;
            for (int k = c.PathIndex; k < c.Path.Count; k++)
            {
                int i = c.Path[k];
                if (!b.Covers(Map.X(i), Map.Y(i))) continue;
                if (!b.Def.Gate) Repath(c);
                break;
            }
        }
    }

    private void PickUp(Carrier c)
    {
        var j = c.Job!;
        var src = j.Source!;
        int g = j.Good;
        int amount = Math.Min(j.Amount, src.Stock[g]);
        src.Stock[g] -= amount;
        src.Outgoing[g] = Math.Max(0, src.Outgoing[g] - j.Amount);
        if (amount <= 0)
        {
            Release(j.Dest, g, j.Amount, j.ToOrder);
            Done(c);
            return;
        }
        Release(j.Dest, g, j.Amount - amount, j.ToOrder);
        j.Amount = amount;
        c.Carrying = g;
        c.Amount = amount;
        c.State = CarrierState.ToDest;
        c.Goal = j.Dest;
        if (!Paths.FindPath(TileOf(c), j.Dest, c.Path, c.IsCart)) { CancelJob(c); return; }
        c.PathIndex = 0;
    }

    private static void Release(Building b, int g, int n, bool toOrder)
    {
        if (toOrder) b.OrderIncoming[g] = Math.Max(0, b.OrderIncoming[g] - n);
        else b.Incoming[g] = Math.Max(0, b.Incoming[g] - n);
    }

    private void Arrive(Carrier c, float dt)
    {
        var j = c.Job!;
        if (j.Kind != JobKind.Haul) { c.State = CarrierState.Building; BuilderWork(c, dt); return; }
        var dest = j.Dest;
        int g = j.Good;
        Release(dest, g, j.Amount, j.ToOrder);
        if (j.ToOrder) dest.OrderDelivered[g] += c.Amount;
        else dest.Stock[g] += c.Amount;
        if (Delivered.Length == GoodCount) Delivered[g] += c.Amount;
        Stat("delivered");
        c.Amount = 0;
        Done(c);
    }

    private void BuilderWork(Carrier c, float dt)
    {
        var b = c.Job!.Dest;
        if (b.Dead) { Done(c); return; }
        if (c.Job.Kind == JobKind.Build)
        {
            if (!b.HasOrder) { Done(c); return; }
            b.Progress += dt * (Hungry ? 0.5f : 1f);
            if (!b.Built) b.Hp = MathF.Min(b.MaxHp, b.Hp + b.MaxHp * 0.5f * dt / MathF.Max(1, b.OrderTime));
            if (b.Progress >= b.OrderTime) { FinishOrder(b); Done(c); }
            return;
        }
        if (!b.Damaged || Grid.Any(b.CX, b.CY, 6, e => Map.Dist(e.X, e.Y, b.CX, b.CY) < 6)) { Done(c); return; }
        b.Hp = MathF.Min(b.MaxHp, b.Hp + Config.RepairRate * dt);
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

    /// <summary>Drop a job and give back reservations. Goods in hand go to the nearest store.</summary>
    public void CancelJob(Carrier c)
    {
        var j = c.Job;
        if (j != null && j.Kind == JobKind.Haul)
        {
            if (c.State == CarrierState.ToSource && j.Source != null)
                j.Source.Outgoing[j.Good] = Math.Max(0, j.Source.Outgoing[j.Good] - j.Amount);
            Release(j.Dest, j.Good, j.Amount, j.ToOrder);
        }
        Done(c);
    }

    private void SendToStore(Carrier c)
    {
        Building? best = null;
        float bd = float.MaxValue;
        foreach (var s in Buildings)
        {
            if (!s.Built || s.Dead || !s.Def.IsStorage || s.Def.Market != null || Space(s, c.Carrying) < c.Amount) continue;
            float d = Map.Dist(c.X, c.Y, s.CX, s.CY);
            if (d < bd) { bd = d; best = s; }
        }
        if (best == null || !Paths.FindPath(TileOf(c), best, c.Path, c.IsCart))
        {
            c.Amount = 0;
            c.State = CarrierState.Idle;
            return;
        }
        c.Goal = best;
        c.PathIndex = 0;
        best.Incoming[c.Carrying] += c.Amount;
        c.State = CarrierState.Returning;
    }

    private void DropOff(Carrier c)
    {
        var s = c.Goal;
        if (c.Amount > 0 && s != null && !s.Dead)
        {
            s.Incoming[c.Carrying] = Math.Max(0, s.Incoming[c.Carrying] - c.Amount);
            s.Stock[c.Carrying] = Math.Min(Capacity(s, c.Carrying), s.Stock[c.Carrying] + c.Amount);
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

    private bool Threatened(Carrier c) =>
        Grid.Any(c.X, c.Y, Config.DangerRadius, e =>
            Map.Dist(e.X, e.Y, c.X, c.Y) <= Config.DangerRadius && (e.Def.Flying || !Paths.WallBetween(e.X, e.Y, c.X, c.Y)));

    public int Fled;

    private void Flee(Carrier c)
    {
        bool hadJob = c.Job != null;
        if (c.State == CarrierState.Returning && c.Amount > 0 && c.Goal != null)
            c.Goal.Incoming[c.Carrying] = Math.Max(0, c.Goal.Incoming[c.Carrying] - c.Amount);
        c.Amount = 0;                              // dropped while running
        if (hadJob) CancelJob(c);
        Building? best = null;
        float bd = float.MaxValue;
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead || !b.Def.Shelter) continue;
            float d = Map.Dist(c.X, c.Y, b.CX, b.CY);
            if (Grid.Any(b.CX, b.CY, 2.5f, e => Map.Dist(e.X, e.Y, b.CX, b.CY) < 2.5f)) d += 30;
            if (d < bd) { bd = d; best = b; }
        }
        c.Shelter = best;
        c.Goal = best;
        c.State = CarrierState.Fleeing;
        if (best == null || !Paths.FindPath(TileOf(c), best, c.Path)) c.Path.Clear();
        c.PathIndex = 0;
        if (hadJob) Fled++;
    }

    private void StepSheltered(Carrier c, float dt)
    {
        var s = c.Shelter;
        if (s == null || s.Dead) { c.State = CarrierState.Idle; return; }
        if (Grid.Any(s.CX, s.CY, Config.ShelterClearRadius, e => Map.Dist(e.X, e.Y, s.CX, s.CY) < Config.ShelterClearRadius)) { c.Timer = 0; return; }
        c.Timer += dt;
        if (c.Timer < 3) return;
        c.State = CarrierState.Idle;
        c.Shelter = null;
        c.IdleTime = 0;
    }
}
