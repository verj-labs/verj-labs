using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

public enum PlaceError
{
    None, OutOfMap, OutsideTerritory, Unexplored, Blocked, Occupied, CannotAfford, NeedsResource,
    Locked, Disabled, LimitReached, TooCloseToNest, NotNow,
}

/// <summary>How a game starts: which map, difficulty, doctrines and what the campaign has unlocked.</summary>
public sealed class SimOptions
{
    public string? Map;                    // null: the pack's default map
    public int? Seed;                      // null: the map's own seed
    public string Difficulty = "normal";
    public int? Days;                      // null: the map's
    public string[] Doctrines = Array.Empty<string>();
    public bool ChooseLanding;             // let the player place the hall (if the map allows)
    public HashSet<string>? Unlocked;      // null: everything unlocked
    public bool? Fog;                      // null: the map's
}

/// <summary>
/// The whole game state and its rules, with no engine types. The view reads it; commands
/// change it; Step() advances it by one fixed tick. Every number and name comes from the
/// content pack; this file and the other Sim.*.cs files only hold generic systems.
/// </summary>
public sealed partial class Sim
{
    public readonly Content C;
    public readonly MapDef Def;
    public readonly SimOptions Options;
    public readonly Map Map;
    public readonly Paths Paths;
    public readonly SpatialGrid Grid;
    public readonly Mods Mods = new();
    public readonly WavesDef Waves;
    public Rng Rng;
    public readonly int Days;
    public readonly bool Endless;
    public readonly bool Fog;

    public readonly List<Building> Buildings = new();
    public readonly List<Carrier> Carriers = new();
    public readonly List<Enemy> Enemies = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<Alert> Alerts = new();
    public readonly List<Effect> Effects = new();
    public readonly Dictionary<string, float> Stats = new();

    public float Time;
    public long Ticks;
    public int Settlers;
    public float CarrierShare = 0.35f;
    public bool Hungry;
    public float Treasury;                 // the currency good, held centrally
    public Phase Phase = Phase.Playing;
    public Outcome Outcome = Outcome.Playing;
    public string OutcomeReason = "";
    public Building? HallOrNull;
    public int Objective;                  // index of the current map objective

    private int _nextId = 1;
    private readonly Dictionary<int, Building> _byId = new();
    private bool _flowDirty = true;

    public Building Hall => HallOrNull ?? throw new InvalidOperationException("No town hall yet (landing).");
    public int GoodCount => C.Goods.Count;

    public Sim(Content content, SimOptions? options = null)
    {
        C = content;
        Options = options ?? new SimOptions();
        Def = C.Map(Options.Map ?? C.Pack.DefaultMap);
        Waves = Def.Waves ?? C.Waves;
        int seed = Options.Seed ?? Def.Seed;
        Rng = new Rng((ulong)seed * 2654435761UL + 1);
        Days = Options.Days ?? Def.Days;
        Endless = Def.Endless;
        Fog = Options.Fog ?? Def.Fog;
        Map = Map.Generate(C, Def, seed);
        Paths = new Paths(Map, BuildingOn);
        Grid = new SpatialGrid(Map.W, Map.H);

        var diff = C.Pack.Difficulties.FirstOrDefault(d => d.Id == Options.Difficulty);
        if (diff != null) Mods.Add(diff.Mods);
        foreach (var id in Options.Doctrines)
        {
            var d = C.Doctrines.FirstOrDefault(x => x.Id == id) ?? throw new ContentException($"Unknown doctrine '{id}'");
            Mods.Add(d.Mods);
        }
        Mods.Add(Def.Rules.Mods);

        Settlers = Def.StartSettlers;
        if (Options.ChooseLanding && Def.ChooseLanding)
        {
            Phase = Phase.Landing;
            if (!Fog) Array.Fill(Map.Seen, true);
        }
        else Land(Def.HallX, Def.HallY);
    }

    /// <summary>Put the town hall down and start the clock.</summary>
    private void Land(int x, int y)
    {
        var hall = AddBuilding(C.Hall, x, y, built: true);
        HallOrNull = hall;
        Map.HallX = x;
        Map.HallY = y;
        var start = C.Amounts(Def.StartGoods);
        for (int g = 0; g < GoodCount; g++)
        {
            if (g == C.CurrencyIndex) Treasury = start[g];
            else hall.Stock[g] = start[g];
        }
        Phase = Phase.Playing;
        RebuildFlows();
        UpdateFog(force: true);
        PlanDay();
        AssignWorkers();
        SyncCarriers();
    }

    public int Day => (int)(Time / Config.DayLength) + 1;
    public float DayTime => Time % Config.DayLength;
    public bool IsNight => DayTime >= Config.NightStart;
    public bool FinalNight => !Endless && Day >= Days;
    public float UntilDusk => IsNight ? 0 : Config.NightStart - DayTime;
    public float UntilDawn => Config.DayLength - DayTime;
    public int Housing => Buildings.Where(b => b.Built && !b.Dead).Sum(b => b.Def.Housing);
    public int TerrainVersion => ResourcesChanged;

    public Building? BuildingOn(int i) => Map.BuildingAt[i] < 0 ? null : _byId[Map.BuildingAt[i]];
    public Building? BuildingAt(int x, int y) => Map.In(x, y) ? BuildingOn(Map.Index(x, y)) : null;
    public Building? ById(int id) => _byId.TryGetValue(id, out var b) ? b : null;
    public int Count(BuildingDef d, bool builtOnly = false) => Buildings.Count(b => !b.Dead && b.Def == d && (!builtOnly || b.Built));

    // ---------- the tick ----------

    public void Step()
    {
        if (Phase != Phase.Playing) return;
        float dt = Config.Tick;
        Time += dt;
        Ticks++;
        UpdateDay();
        if (Phase != Phase.Playing) return;
        if (_flowDirty && (Ticks % 3 == 0 || !Paths.HasFlow)) RebuildFlows();
        Grid.Rebuild(Enemies);
        if (Ticks % (int)(Config.LogisticsInterval / Config.Tick) == 0)
        {
            AssignWorkers();
            SyncCarriers();
            MatchJobs();
        }
        UpdatePopulation(dt);
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead) continue;
            Produce(b, dt);
            Plant(b, dt);
            Trade(b, dt);
        }
        if (Ticks % 10 == 0) GrowResources(1f);
        for (int k = 0; k < Carriers.Count; k++) StepCarrier(Carriers[k], dt);
        StepTowers(dt);
        StepProjectiles(dt);
        StepEnemies(dt);
        SpawnQueued();
        if (Ticks % 10 == 0) UpdateFog();
        if (Ticks % 5 == 0) CheckObjectives();
        Cleanup();
        CheckOutcome();
        if (Effects.Count > 400) Effects.RemoveRange(0, Effects.Count - 400);
    }

    public void Run(float seconds)
    {
        int ticks = (int)MathF.Round(seconds / Config.Tick);
        for (int t = 0; t < ticks && Outcome == Outcome.Playing; t++) Step();
    }

    private void RebuildFlows()
    {
        Paths.BuildFlow("any", b => true);
        Paths.BuildFlow("storage", b => b.Def.IsStorage);
        _flowDirty = false;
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
        Stat("peakSettlers", Math.Max(StatOf("peakSettlers"), Settlers), set: true);
        if (HallOrNull == null || HallOrNull.Dead) End(Outcome.Defeat, C.Text("lose.hall", "The Town Hall has fallen."));
        else if (Settlers <= 0) End(Outcome.Defeat, C.Text("lose.settlers", "Every settler is dead."));
    }

    public void End(Outcome o, string reason)
    {
        if (Outcome != Outcome.Playing) return;
        Outcome = o;
        OutcomeReason = reason;
        Phase = Phase.Ended;
        Stat("daysSurvived", o == Outcome.Victory ? Days : Day - 1, set: true);
        Stat("ammoLeft", C.Goods.Where(g => g.IsAmmo).Sum(g => Total(g.Index, true) * MathF.Max(0.25f, g.Value)), set: true);
        Stat("victory", o == Outcome.Victory ? 1 : 0, set: true);
    }

    public int Score => (int)(StatOf("daysSurvived") * 1000 + StatOf("kills") * 5 + StatOf("ammoLeft") / 4
                              + StatOf("peakSettlers") * 20 + StatOf("goldEarned") / 5
                              - StatOf("settlersLost") * 50 - StatOf("buildingsLost") * 40);

    // ---------- stats ----------

    public float StatOf(string key) => Stats.TryGetValue(key, out var v) ? v : 0;

    public void Stat(string key, float amount = 1, bool set = false) =>
        Stats[key] = set ? amount : StatOf(key) + amount;

    // ---------- placing ----------

    public bool IsUnlocked(BuildingDef d) => d.Unlock == null || Options.Unlocked == null || Options.Unlocked.Contains(d.Id);
    public bool IsDisabled(BuildingDef d) => Def.Rules.Disabled.Contains(d.Id);

    public int Limit(BuildingDef d)
    {
        int l = d.Limit;
        if (Def.Rules.Limits.TryGetValue(d.Id, out int r)) l = l == 0 ? r : Math.Min(l, r);
        return l;
    }

    /// <summary>Building costs after modifiers ("cost.stone": 0.9).</summary>
    public int[] CostOf(BuildingDef d) => Scaled(d.CostArr);

    public int[] Scaled(int[] cost)
    {
        var a = new int[cost.Length];
        for (int g = 0; g < a.Length; g++)
            a[g] = cost[g] == 0 ? 0 : Math.Max(1, (int)MathF.Round(cost[g] * Mods.Get("cost." + C.Goods[g].Id)));
        return a;
    }

    public bool InTerritory(int x, int y)
    {
        foreach (var b in Buildings)
        {
            if (b.Dead || b.Def.Territory <= 0 || (!b.Built && !b.Def.Hall)) continue;
            float dx = x + 0.5f - b.CX, dy = y + 0.5f - b.CY;
            if (dx * dx + dy * dy <= b.Def.Territory * b.Def.Territory) return true;
        }
        return false;
    }

    /// <summary>Goods on hand that are not already promised to sites and upgrades.</summary>
    public int Uncommitted(int g)
    {
        if (g == C.CurrencyIndex) return (int)Treasury;
        int have = 0;
        foreach (var b in Buildings)
            if (b.Built && !b.Dead && Offers(b, g)) have += b.Stock[g];
        foreach (var b in Buildings)
            if (b.HasOrder && !b.Dead) have -= Math.Max(0, b.OrderCost[g] - b.OrderDelivered[g]);
        return have;
    }

    public bool CanAfford(int[] cost)
    {
        for (int g = 0; g < cost.Length; g++)
            if (cost[g] > 0 && Uncommitted(g) < cost[g]) return false;
        return true;
    }

    public bool CanAfford(BuildingDef d) => CanAfford(CostOf(d));

    public PlaceError CanPlace(BuildingDef d, int x, int y, bool checkCost = true)
    {
        if (Phase == Phase.Landing) return d.Hall ? CanLand(x, y) : PlaceError.NotNow;
        if (d.Hall || Phase != Phase.Playing) return PlaceError.NotNow;
        if (!IsUnlocked(d)) return PlaceError.Locked;
        if (IsDisabled(d)) return PlaceError.Disabled;
        int limit = Limit(d);
        if (limit > 0 && Count(d) >= limit) return PlaceError.LimitReached;
        var err = FootprintOk(d, x, y, needTerritory: true);
        if (err != PlaceError.None) return err;
        if (d.Harvester != null && ResourceTiles(x, y, d.Size, d.Harvester.Resource, d.Harvester.Radius, 1).Count == 0)
            return PlaceError.NeedsResource;
        if (checkCost && !CanAfford(d)) return PlaceError.CannotAfford;
        return PlaceError.None;
    }

    private PlaceError FootprintOk(BuildingDef d, int x, int y, bool needTerritory)
    {
        for (int yy = y; yy < y + d.Size; yy++)
        for (int xx = x; xx < x + d.Size; xx++)
        {
            if (!Map.In(xx, yy)) return PlaceError.OutOfMap;
            int i = Map.Index(xx, yy);
            if (Fog && !Map.Seen[i] && Phase == Phase.Playing) return PlaceError.Unexplored;
            if (needTerritory && !InTerritory(xx, yy)) return PlaceError.OutsideTerritory;
            if (Map.Solid(i) || !Map.Buildable(i)) return PlaceError.Blocked;
            if (Map.BuildingAt[i] >= 0) return PlaceError.Occupied;
            if (d.Road && Map.Road[i]) return PlaceError.Occupied;
            if (!d.Road && Grid.Any(xx + 0.5f, yy + 0.5f, 1, e => !e.Def.Flying && (int)e.X == xx && (int)e.Y == yy)) return PlaceError.Blocked;
        }
        return PlaceError.None;
    }

    private PlaceError CanLand(int x, int y)
    {
        var err = FootprintOk(C.Hall, x, y, needTerritory: false);
        if (err != PlaceError.None) return err;
        float cx = x + C.Hall.Size / 2f, cy = y + C.Hall.Size / 2f;
        foreach (var n in Map.Nests)
            if (Map.Dist(cx, cy, n.X + 0.5f, n.Y + 0.5f) < Def.LandingNestDistance) return PlaceError.TooCloseToNest;
        return PlaceError.None;
    }

    public string Explain(PlaceError e) => e switch
    {
        PlaceError.OutOfMap => "Off the map",
        PlaceError.OutsideTerritory => C.Text("err.territory", "Outside your territory: build an outpost to reach here"),
        PlaceError.Unexplored => "Unexplored: you cannot build where you have not seen",
        PlaceError.Blocked => "Cannot build here",
        PlaceError.Occupied => "Something is already there",
        PlaceError.CannotAfford => "Not enough materials",
        PlaceError.NeedsResource => "Nothing to harvest in reach",
        PlaceError.Locked => "Not unlocked yet: win campaign maps to unlock it",
        PlaceError.Disabled => "Not allowed on this map",
        PlaceError.LimitReached => "You have as many as this map allows",
        PlaceError.TooCloseToNest => "Too close to a nest",
        PlaceError.NotNow => Phase == Phase.Landing ? "First place your " + C.Hall.Name : "Not now",
        _ => "",
    };

    /// <summary>Choose where to land (only during the landing phase).</summary>
    public bool PlaceHall(int x, int y)
    {
        if (Phase != Phase.Landing || CanLand(x, y) != PlaceError.None) return false;
        Land(x, y);
        return true;
    }

    /// <summary>Place a building as a construction site; roads are laid at once.
    /// Currency costs are paid immediately; goods are carried to the site.</summary>
    public Building? Place(BuildingDef d, int x, int y)
    {
        if (CanPlace(d, x, y) != PlaceError.None) return null;
        if (d.Road)
        {
            Map.Road[Map.Index(x, y)] = true;
            return null;
        }
        var b = AddBuilding(d, x, y, built: false);
        b.HasOrder = true;
        var cost = CostOf(d);
        PayCurrency(cost);
        Array.Copy(cost, b.OrderCost, cost.Length);
        b.OrderTime = d.BuildTime * Mods.Get("build.time");
        return b;
    }

    public Building? Place(string id, int x, int y) => Place(C.Building(id), x, y);

    private void PayCurrency(int[] cost)
    {
        int cur = C.CurrencyIndex;
        if (cur < 0 || cost[cur] == 0) return;
        Treasury -= cost[cur];
        cost[cur] = 0;
    }

    public int PlaceLine(BuildingDef d, int x0, int y0, int x1, int y1)
    {
        int n = 0;
        foreach (var (x, y) in Line(x0, y0, x1, y1))
        {
            if (d.Road)
            {
                if (CanPlace(d, x, y) != PlaceError.None) continue;
                Map.Road[Map.Index(x, y)] = true;
                n++;
            }
            else if (Place(d, x, y) != null) n++;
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

    /// <summary>Tear down: a site gives back what was delivered, a building half its cost.</summary>
    public void Demolish(Building b)
    {
        if (b.Def.Hall || b.Dead) return;
        var cost = CostOf(b.Def);
        for (int g = 0; g < GoodCount; g++)
        {
            int back = b.Built ? cost[g] / 2 : b.OrderDelivered[g];
            if (!b.Built && g == C.CurrencyIndex) back = cost[g];
            if (b.Upgrading) back += b.OrderDelivered[g];
            Refund(g, back);
        }
        Remove(b);
    }

    private void Refund(int g, int n)
    {
        if (n <= 0 || HallOrNull == null) return;
        if (g == C.CurrencyIndex) { Treasury += n; return; }
        var cap = HallOrNull.Def.StoreCap![g];
        HallOrNull.Stock[g] = Math.Min(cap, HallOrNull.Stock[g] + n);
    }

    public void SetPriority(Building b, Priority p) => b.Priority = p;
    public void TogglePause(Building b) => b.Paused = !b.Paused;

    public void SetRecipe(Building b, int recipe)
    {
        if (b.Def.Producer == null || recipe < 0 || recipe >= b.Def.Producer.Recipes.Length || recipe == b.Recipe) return;
        b.Recipe = recipe;
        b.Cycle = 0;
        b.HasBatch = false;
    }

    /// <summary>Order the next upgrade: its goods are carried there and a builder fits it.</summary>
    public bool Upgrade(Building b)
    {
        var u = b.NextUpgrade;
        if (u == null || !b.Built || b.HasOrder) return false;
        var cost = Scaled(u.CostArr);
        if (!CanAfford(cost)) return false;
        PayCurrency(cost);
        b.HasOrder = true;
        b.Upgrading = true;
        Array.Copy(cost, b.OrderCost, cost.Length);
        Array.Clear(b.OrderDelivered);
        b.OrderTime = u.Time;
        b.Progress = 0;
        return true;
    }

    public void SetTrade(Building b, int good, int sellAbove, int buyBelow)
    {
        if (b.Def.Market == null || good == C.CurrencyIndex) return;
        b.SellAbove[good] = sellAbove;
        b.BuyBelow[good] = buyBelow;
    }

    public Building AddBuilding(BuildingDef d, int x, int y, bool built)
    {
        var b = new Building { Id = _nextId++, Def = d, X = x, Y = y, Built = built };
        b.Init(GoodCount);
        b.Hp = built ? d.Hp : d.Hp * 0.5f;
        Buildings.Add(b);
        _byId[b.Id] = b;
        for (int yy = y; yy < y + d.Size; yy++)
        for (int xx = x; xx < x + d.Size; xx++)
        {
            int i = Map.Index(xx, yy);
            Map.BuildingAt[i] = b.Id;
            if (!d.Gate) Map.Road[i] = false;
            var r = Map.ResAt(i);
            if (r != null && r.ClearOnBuild) { Map.SetRes(i, null); ResourcesChanged++; }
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
            if (c.IsCart && c.Stable == b.Id) c.Stable = -1;
        }
        _byId.Remove(b.Id);
        _flowDirty = true;
    }

    private void Destroyed(Building b)
    {
        if (b.Dead) return;
        Stat("buildingsLost");
        AddEffect(EffectKind.BuildingLost, b.CX, b.CY, b.Size);
        if (!b.Def.Wall) AddAlert("lost" + b.Id, $"{b.Def.Name} destroyed", b.CX, b.CY, Severity.Danger);
        Remove(b);
    }

    private void FinishOrder(Building b)
    {
        if (b.Upgrading)
        {
            float before = b.MaxHp;
            b.Level++;
            b.Hp += b.MaxHp - before;
            b.Upgrading = false;
            Stat("upgrades");
            AddEffect(EffectKind.Upgraded, b.CX, b.CY, b.Size);
            AddAlert("up" + b.Id, $"{b.Def.Name} upgraded to level {b.Level + 1}", b.CX, b.CY, Severity.Info);
        }
        else
        {
            b.Built = true;
            b.Hp = b.MaxHp;
            Stat("built." + b.Def.Id);
            Stat("built");
            AddEffect(EffectKind.Built, b.CX, b.CY, b.Size);
            if (b.Def.Territory > 0 || b.Def.Sight > 0) UpdateFog(force: true);
        }
        b.HasOrder = false;
        Array.Clear(b.OrderCost);
        Array.Clear(b.OrderDelivered);
        b.Progress = 0;
    }

    // ---------- totals, alerts, effects ----------

    /// <summary>Does this building offer this good to carriers?</summary>
    public bool Offers(Building b, int g)
    {
        if (!b.Built || b.Dead) return false;
        var d = b.Def;
        if (d.Market != null) return b.BuyBelow[g] >= 0 && b.SellAbove[g] < 0;
        if (d.IsStorage) return true;
        return IsOutput(d, g);
    }

    public static bool IsOutput(BuildingDef d, int g)
    {
        if (d.Harvester != null) foreach (var (og, _) in d.Harvester.Outs) if (og == g) return true;
        if (d.Producer != null)
            foreach (var r in d.Producer.Recipes)
            foreach (var (og, _) in r.Outs) if (og == g) return true;
        return false;
    }

    /// <summary>All of a good in stores and outputs; with towers, what is loaded too. The currency is the treasury.</summary>
    public int Total(int g, bool withTowers = false)
    {
        if (g == C.CurrencyIndex) return (int)Treasury;
        int n = 0;
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead) continue;
            if (Offers(b, g) || (b.Def.Market != null && b.Stock[g] > 0) || (withTowers && IsAmmoOf(b.Def, g))) n += b.Stock[g];
        }
        return n;
    }

    public int Total(string good, bool withTowers = false) => Total(C.Good(good).Index, withTowers);

    public static bool IsAmmoOf(BuildingDef d, int g)
    {
        if (d.Tower == null) return false;
        foreach (var a in d.Tower.Ammo) if (a.GoodIndex == g) return true;
        return false;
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
