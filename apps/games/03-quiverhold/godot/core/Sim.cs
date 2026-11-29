using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

public enum PlaceError { None, OutOfMap, OutsideTerritory, Blocked, Occupied, CannotAfford, NeedsResource }

/// <summary>
/// The whole game state and its rules, with no engine types: the map, buildings, carriers,
/// the horde, the day and the waves. The view reads it; commands change it; Step() advances
/// it by one fixed tick. Split over Sim.*.cs files by system.
/// </summary>
public sealed partial class Sim
{
    public readonly Map Map;
    public readonly Paths Paths;
    public readonly Rng Rng;
    public readonly Difficulty Difficulty;
    public readonly int Days;                  // the final siege is on the last night

    public readonly List<Building> Buildings = new();
    public readonly List<Carrier> Carriers = new();
    public readonly List<Enemy> Enemies = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<Alert> Alerts = new();
    public readonly List<Effect> Effects = new();
    public readonly Score Score = new();

    public float Time;
    public long Ticks;
    public int Settlers;
    public float CarrierShare = 0.35f;         // share of settlers kept free as carriers and builders
    public bool Hungry;
    public Outcome Outcome = Outcome.Playing;
    public string OutcomeReason = "";
    public Building Hall = null!;

    private int _nextId = 1;
    private readonly Dictionary<int, Building> _byId = new();
    private bool _flowDirty = true;

    public Sim(int seed = 2026, Difficulty difficulty = Difficulty.Normal, int days = 8)
    {
        Rng = new Rng((ulong)seed * 2654435761UL + 1);
        Difficulty = difficulty;
        Days = days;
        Map = Map.AshenVale(seed);
        Paths = new Paths(Map, BuildingOn);
        Hall = AddBuilding(Kind.TownHall, Map.HallX, Map.HallY, built: true);
        Settlers = Config.StartSettlers;
        int[] start = { 60, 24, 0, 60, 80, 0, 0 };
        for (int g = 0; g < Goods.Count; g++) Hall.Stock[g] = start[g];
        PlanDay();
        AssignWorkers();
        SyncCarriers();
    }

    public int Day => (int)(Time / Config.DayLength) + 1;
    public float DayTime => Time % Config.DayLength;
    public bool IsNight => DayTime >= Config.NightStart;
    public bool FinalNight => Day >= Days;
    public float UntilDusk => IsNight ? 0 : Config.NightStart - DayTime;
    public float UntilDawn => Config.DayLength - DayTime;
    public int Housing => Config.HallHousing + Buildings.Count(b => b.Built && b.Kind == Kind.House) * Config.HouseHousing;

    /// <summary>Changes whenever trees, rocks or ore change on the map.</summary>
    public int TerrainVersion => ResourcesChanged;

    public Building? BuildingOn(int i) => Map.BuildingAt[i] < 0 ? null : _byId[Map.BuildingAt[i]];
    public Building? BuildingAt(int x, int y) => Map.In(x, y) ? BuildingOn(Map.Index(x, y)) : null;
    public Building? ById(int id) => _byId.TryGetValue(id, out var b) ? b : null;

    // ---------- the tick ----------

    public void Step()
    {
        if (Outcome != Outcome.Playing) return;
        float dt = Config.Tick;
        Time += dt;
        Ticks++;
        UpdateDay();
        if (_flowDirty && Ticks % 3 == 0)
        {
            Paths.BuildFlow();
            _flowDirty = false;
        }
        if (Ticks % (int)(Config.LogisticsInterval / Config.Tick) == 0)
        {
            AssignWorkers();
            SyncCarriers();
            MatchJobs();
        }
        UpdatePopulation(dt);
        foreach (var b in Buildings) if (b.Built && !b.Dead) Produce(b, dt);
        for (int k = 0; k < Carriers.Count; k++) StepCarrier(Carriers[k], dt);
        StepTowers(dt);
        StepProjectiles(dt);
        StepEnemies(dt);
        SpawnQueued();
        Cleanup();
        CheckOutcome();
        if (Effects.Count > 400) Effects.RemoveRange(0, Effects.Count - 400);
    }

    public void Run(float seconds)
    {
        int ticks = (int)MathF.Round(seconds / Config.Tick);
        for (int t = 0; t < ticks && Outcome == Outcome.Playing; t++) Step();
    }

    private void Cleanup()
    {
        Carriers.RemoveAll(c => c.Dead);
        Enemies.RemoveAll(e => e.Dead);
        Projectiles.RemoveAll(p => p.Done);
        if (Buildings.RemoveAll(b => b.Dead) > 0) _flowDirty = true;
    }

    private void CheckOutcome()
    {
        if (Outcome != Outcome.Playing) return;
        Score.PeakSettlers = Math.Max(Score.PeakSettlers, Settlers);
        if (Hall.Dead) End(Outcome.Defeat, "The Town Hall has fallen.");
        else if (Settlers <= 0) End(Outcome.Defeat, "Every settler is dead.");
    }

    private void End(Outcome o, string reason)
    {
        Outcome = o;
        OutcomeReason = reason;
        Score.DaysSurvived = o == Outcome.Victory ? Days : Day - 1;
        Score.AmmoLeft = Total(Good.Arrows, true) + Total(Good.Shot, true) * 3 + Total(Good.Bolts, true) * 3;
    }

    // ---------- commands ----------

    public bool InTerritory(int x, int y)
    {
        foreach (var b in Buildings)
        {
            if (b.Dead || b.Def.Territory <= 0 || (!b.Built && b.Kind != Kind.TownHall)) continue;
            float dx = x + 0.5f - b.CX, dy = y + 0.5f - b.CY;
            if (dx * dx + dy * dy <= b.Def.Territory * b.Def.Territory) return true;
        }
        return false;
    }

    /// <summary>Logs and stone on hand that are not already promised to construction sites.</summary>
    public int Uncommitted(Good g)
    {
        int have = 0;
        foreach (var b in Buildings)
            if (b.Built && (b.Def.IsStorage || b.Def.Output == g)) have += b.Stock[(int)g];
        foreach (var b in Buildings)
            if (!b.Built) have -= Math.Max(0, b.Def.Cost(g) - b.Delivered[(int)g]);
        return have;
    }

    public bool CanAfford(Kind k)
    {
        var d = Defs.Of(k);
        return Uncommitted(Good.Log) >= d.Wood && Uncommitted(Good.Stone) >= d.Stone;
    }

    public PlaceError CanPlace(Kind k, int x, int y, bool checkCost = true)
    {
        var d = Defs.Of(k);
        for (int yy = y; yy < y + d.Size; yy++)
        for (int xx = x; xx < x + d.Size; xx++)
        {
            if (!Map.In(xx, yy)) return PlaceError.OutOfMap;
            int i = Map.Index(xx, yy);
            if (!InTerritory(xx, yy)) return PlaceError.OutsideTerritory;
            if (Map.Solid(i)) return PlaceError.Blocked;
            if (Map.BuildingAt[i] >= 0) return PlaceError.Occupied;
            if (k == Kind.Road && Map.Road[i]) return PlaceError.Occupied;
            if (k != Kind.Road && AnyEnemyOn(xx, yy)) return PlaceError.Blocked;
        }
        if (d.Resource is { } res && ResourceTiles(x, y, d).Count == 0) return PlaceError.NeedsResource;
        if (checkCost && !CanAfford(k)) return PlaceError.CannotAfford;
        return PlaceError.None;
    }

    private bool AnyEnemyOn(int x, int y)
    {
        foreach (var e in Enemies)
            if (!e.Def.Flying && (int)e.X == x && (int)e.Y == y) return true;
        return false;
    }

    public static string Explain(PlaceError e) => e switch
    {
        PlaceError.OutOfMap => "Off the map",
        PlaceError.OutsideTerritory => "Outside your territory: build an Outpost to reach here",
        PlaceError.Blocked => "Cannot build on rock, ore or water",
        PlaceError.Occupied => "Something is already there",
        PlaceError.CannotAfford => "Not enough logs or stone",
        PlaceError.NeedsResource => "Nothing to harvest in reach",
        _ => "",
    };

    /// <summary>Place a building as a construction site; roads are laid at once.</summary>
    public Building? Place(Kind k, int x, int y)
    {
        if (CanPlace(k, x, y) != PlaceError.None) return null;
        if (k == Kind.Road)
        {
            Map.Road[Map.Index(x, y)] = true;
            return null;
        }
        return AddBuilding(k, x, y, built: false);
    }

    /// <summary>Place walls or roads along a line; returns how many were placed.</summary>
    public int PlaceLine(Kind k, int x0, int y0, int x1, int y1)
    {
        int n = 0;
        foreach (var (x, y) in Line(x0, y0, x1, y1))
        {
            if (k == Kind.Road)
            {
                if (CanPlace(k, x, y) != PlaceError.None) continue;
                Map.Road[Map.Index(x, y)] = true;
                n++;
            }
            else if (Place(k, x, y) != null) n++;
        }
        return n;
    }

    /// <summary>A 4-connected line of tiles, so a wall has no diagonal gaps.</summary>
    public static List<(int X, int Y)> Line(int x0, int y0, int x1, int y1)
    {
        var tiles = new List<(int, int)> { (x0, y0) };
        int sx = Math.Sign(x1 - x0), sy = Math.Sign(y1 - y0);
        int x = x0, y = y0;
        while ((x != x1 || y != y1) && tiles.Count < 400)
        {
            // Step along whichever axis keeps the tile closer to the true line.
            long ex = Math.Abs((long)(x + sx - x0) * (y1 - y0) - (long)(y - y0) * (x1 - x0));
            long ey = Math.Abs((long)(x - x0) * (y1 - y0) - (long)(y + sy - y0) * (x1 - x0));
            if (x != x1 && (y == y1 || ex <= ey)) x += sx;
            else y += sy;
            tiles.Add((x, y));
        }
        return tiles;
    }

    public void RemoveRoad(int x, int y)
    {
        if (Map.In(x, y)) Map.Road[Map.Index(x, y)] = false;
    }

    /// <summary>Tear a building down: a site gives back what was delivered, a building half its cost.</summary>
    public void Demolish(Building b)
    {
        if (b.Kind == Kind.TownHall || b.Dead) return;
        for (int g = 0; g < 2; g++)
        {
            int back = b.Built ? b.Def.Cost((Good)g) / 2 : b.Delivered[g];
            Hall.Stock[g] = Math.Min(Hall.Capacity((Good)g), Hall.Stock[g] + back);
        }
        Remove(b);
    }

    public void SetPriority(Building b, Priority p) => b.Priority = p;
    public void TogglePause(Building b) => b.Paused = !b.Paused;

    public Building AddBuilding(Kind k, int x, int y, bool built)
    {
        var d = Defs.Of(k);
        var b = new Building { Id = _nextId++, Kind = k, Def = d, X = x, Y = y, Built = built, Hp = built ? d.Hp : d.Hp * 0.5f };
        Buildings.Add(b);
        _byId[b.Id] = b;
        for (int yy = y; yy < y + d.Size; yy++)
        for (int xx = x; xx < x + d.Size; xx++)
        {
            int i = Map.Index(xx, yy);
            Map.BuildingAt[i] = b.Id;
            if (k != Kind.Gate) Map.Road[i] = false;
            if (Map.Terrain[i] == Terrain.Forest) { Map.Terrain[i] = Terrain.Grass; Map.Amount[i] = 0; ResourcesChanged++; }
        }
        _flowDirty = true;
        RepathCarriersThrough(b);
        return b;
    }

    private void Remove(Building b)
    {
        if (b.Dead) return;
        b.Dead = true;
        for (int yy = b.Y; yy < b.Y + b.Size; yy++)
        for (int xx = b.X; xx < b.X + b.Size; xx++)
            Map.BuildingAt[Map.Index(xx, yy)] = -1;
        foreach (var c in Carriers)
        {
            if (c.Job != null && (c.Job.Source == b || c.Job.Dest == b)) CancelJob(c);
            if (c.Shelter == b && c.State == CarrierState.Sheltered) { c.State = CarrierState.Idle; c.Shelter = null; }
            if (c.Goal == b) c.Goal = null;
        }
        _byId.Remove(b.Id);
        _flowDirty = true;
    }

    private void Destroyed(Building b)
    {
        if (b.Dead) return;
        Score.BuildingsLost++;
        AddEffect(EffectKind.BuildingLost, b.CX, b.CY, b.Size);
        if (b.Kind != Kind.Palisade && b.Kind != Kind.StoneWall)
            AddAlert("lost" + b.Id, $"{b.Def.Name} destroyed", b.CX, b.CY, Severity.Danger);
        Remove(b);
        if (b.Kind == Kind.TownHall) CheckOutcome();
    }

    private void Complete(Building b)
    {
        b.Built = true;
        b.Hp = b.Def.Hp;
        for (int g = 0; g < Goods.Count; g++) b.Delivered[g] = 0;
        AddEffect(EffectKind.Built, b.CX, b.CY, b.Size);
    }

    // ---------- totals, alerts, effects ----------

    /// <summary>All of a good in storage and producers' outputs; with towers, what is loaded too.</summary>
    public int Total(Good g, bool withTowers = false)
    {
        int n = 0;
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead) continue;
            if (b.Def.IsStorage || b.Def.Output == g || (withTowers && b.Def.Ammo == g)) n += b.Stock[(int)g];
        }
        return n;
    }

    public void AddAlert(string key, string text, float x, float y, Severity s)
    {
        foreach (var a in Alerts)
        {
            if (a.Key != key) continue;
            if (Time - a.Time < 20) return;
            Alerts.Remove(a);
            break;
        }
        Alerts.Add(new Alert { Key = key, Text = text, X = x, Y = y, Time = Time, Severity = s });
        if (Alerts.Count > 8) Alerts.RemoveAt(0);
    }

    public void AddEffect(EffectKind k, float x, float y, int size = 1) =>
        Effects.Add(new Effect { Kind = k, X = x, Y = y, Size = size });
}
