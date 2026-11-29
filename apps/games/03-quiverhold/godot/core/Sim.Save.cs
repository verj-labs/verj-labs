using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Quiverhold.Core;

/// <summary>
/// Saving and loading the whole game as versioned JSON: the map's changing layers, every
/// building, carrier (with its job and path), enemy, projectile and queued spawn, the clock,
/// the random generator and the counters. A loaded game continues exactly as the original
/// would have (tested). Content stays in the pack; a save stores ids, not definitions.
/// </summary>
public sealed partial class Sim
{
    public const int SaveVersion = 1;

    public sealed class SaveData
    {
        public int Version = SaveVersion;
        public string Pack = "";
        public string Map = "";
        public int? Seed;
        public string Difficulty = "normal";
        public int Days;
        public string[] Doctrines = Array.Empty<string>();
        public string[]? Unlocked;
        public bool Fog;
        public float Time, CarrierShare, Treasury, FoodDebt, Growth;
        public long Ticks;
        public int Settlers, Objective, NextId, HallX, HallY, PlannedDay, WaveSize, WavesStarted, DawnsSeen, DryShots, Fled;
        public bool Hungry, NightStarted, Warned;
        public string Phase = "", Outcome = "", OutcomeReason = "";
        public ulong Rng;
        public sbyte[] Res = Array.Empty<sbyte>();
        public int[] Amount = Array.Empty<int>();
        public float[] Growths = Array.Empty<float>();
        public bool[] Road = Array.Empty<bool>();
        public float[] Blight = Array.Empty<float>();
        public bool[] Seen = Array.Empty<bool>();
        public int[] TonightFrom = Array.Empty<int>();
        public List<BuildingSave> Buildings = new();
        public List<CarrierSave> Carriers = new();
        public List<EnemySave> Enemies = new();
        public List<Projectile> Projectiles = new();
        public List<int[]> ProjectileHits = new();
        public List<QueueSave> Queue = new();
        public List<Alert> Alerts = new();
        public Dictionary<string, float> Stats = new();
        public Dictionary<string, int> ShotsFired = new();
        public string[] UiEvents = Array.Empty<string>();
    }

    public sealed class BuildingSave
    {
        public int Id, X, Y, Level, Workers, Builders, Recipe, LastAmmo;
        public string Def = "";
        public bool Built, Paused, HasOrder, Upgrading, HasBatch;
        public float Hp, OrderTime, Progress, Cycle, IdleFor, Cooldown, CombatTimer, Aim, LastShot, DamagedAt, TradeTimer;
        public string Priority = "Normal", Status = "";
        public int[] Stock = null!, Incoming = null!, Outgoing = null!, OrderCost = null!, OrderDelivered = null!, OrderIncoming = null!, SellAbove = null!, BuyBelow = null!;
        public float[] Frac = null!;
    }

    public sealed class CarrierSave
    {
        public int Id, Carrying, Amount, PathIndex, Stable = -1;
        public float X, Y, PrevX, PrevY, Facing, Hp, IdleTime, Timer, Walk;
        public string State = "";
        public int Shelter = -1, Goal = -1;
        public bool IsCart;
        public List<int> Path = new();
        public bool HasJob;
        public string JobKind = "";
        public int JobSource = -1, JobDest = -1, JobGood, JobAmount, JobPriority;
        public bool JobToOrder;
    }

    public sealed class EnemySave
    {
        public int Id;
        public string Def = "";
        public float X, Y, PrevX, PrevY, Facing, Hp, MaxHp, AttackCd, HitFlash, SpawnCd, Anim, Age, OffX, OffY, Burn, BurnTime;
        public bool Attacking;
    }

    public sealed class QueueSave
    {
        public float At;
        public string Enemy = "";
        public int Nest;
    }

    private static readonly JsonSerializerOptions SaveJson = new() { IncludeFields = true, WriteIndented = false };

    public string Save()
    {
        var s = new SaveData
        {
            Pack = C.Pack.Id, Map = Def.Id, Seed = Options.Seed, Difficulty = Options.Difficulty, Days = Days,
            Doctrines = Options.Doctrines, Unlocked = Options.Unlocked?.OrderBy(x => x).ToArray(), Fog = Fog,
            Time = Time, Ticks = Ticks, Settlers = Settlers, CarrierShare = CarrierShare, Treasury = Treasury, Hungry = Hungry,
            FoodDebt = _foodDebt, Growth = _growth, Objective = Objective, NextId = _nextId, HallX = Map.HallX, HallY = Map.HallY,
            PlannedDay = _plannedDay, NightStarted = _nightStarted, Warned = _warned, WaveSize = WaveSize, WavesStarted = WavesStarted,
            DawnsSeen = DawnsSeen, DryShots = DryShots, Fled = Fled, Phase = Phase.ToString(), Outcome = Outcome.ToString(),
            OutcomeReason = OutcomeReason, Rng = Rng.State,
            Res = Map.Res, Amount = Map.Amount, Growths = Map.Growth, Road = Map.Road, Blight = Map.Blight, Seen = Map.Seen,
            TonightFrom = TonightFrom.Select(n => Map.Nests.IndexOf(n)).ToArray(),
            Stats = Stats, ShotsFired = ShotsFired, UiEvents = UiEvents.OrderBy(x => x).ToArray(), Alerts = Alerts,
        };
        foreach (var b in Buildings.Where(b => !b.Dead)) s.Buildings.Add(SaveBuilding(b));
        foreach (var c in Carriers.Where(c => !c.Dead)) s.Carriers.Add(SaveCarrier(c));
        foreach (var e in Enemies.Where(e => !e.Dead))
            s.Enemies.Add(new EnemySave
            {
                Id = e.Id, Def = e.Def.Id, X = e.X, Y = e.Y, PrevX = e.PrevX, PrevY = e.PrevY, Facing = e.Facing, Hp = e.Hp, MaxHp = e.MaxHp,
                AttackCd = e.AttackCd, HitFlash = e.HitFlash, SpawnCd = e.SpawnCd, Anim = e.Anim, Age = e.Age, OffX = e.OffX, OffY = e.OffY,
                Burn = e.Burn, BurnTime = e.BurnTime, Attacking = e.Attacking,
            });
        foreach (var p in Projectiles.Where(p => !p.Done))
        {
            s.Projectiles.Add(p);
            s.ProjectileHits.Add(p.Hit?.OrderBy(x => x).ToArray() ?? Array.Empty<int>());
        }
        foreach (var (at, def, nest) in _queue) s.Queue.Add(new QueueSave { At = at, Enemy = def.Id, Nest = Map.Nests.IndexOf(nest) });
        return JsonSerializer.Serialize(s, SaveJson);
    }

    private static BuildingSave SaveBuilding(Building b) => new()
    {
        Id = b.Id, Def = b.Def.Id, X = b.X, Y = b.Y, Level = b.Level, Workers = b.Workers, Builders = b.Builders, Recipe = b.Recipe,
        LastAmmo = b.LastAmmo, Built = b.Built, Paused = b.Paused, HasOrder = b.HasOrder, Upgrading = b.Upgrading, HasBatch = b.HasBatch,
        Hp = b.Hp, OrderTime = b.OrderTime, Progress = b.Progress, Cycle = b.Cycle, IdleFor = b.IdleFor, Cooldown = b.Cooldown,
        CombatTimer = b.CombatTimer, Aim = b.Aim, LastShot = b.LastShot, DamagedAt = b.DamagedAt, TradeTimer = b.TradeTimer,
        Priority = b.Priority.ToString(), Status = b.Status, Stock = b.Stock, Incoming = b.Incoming, Outgoing = b.Outgoing,
        OrderCost = b.OrderCost, OrderDelivered = b.OrderDelivered, OrderIncoming = b.OrderIncoming, SellAbove = b.SellAbove,
        BuyBelow = b.BuyBelow, Frac = b.Frac,
    };

    private static CarrierSave SaveCarrier(Carrier c)
    {
        var s = new CarrierSave
        {
            Id = c.Id, Carrying = c.Carrying, Amount = c.Amount, PathIndex = c.PathIndex, Stable = c.Stable, X = c.X, Y = c.Y,
            PrevX = c.PrevX, PrevY = c.PrevY, Facing = c.Facing, Hp = c.Hp, IdleTime = c.IdleTime, Timer = c.Timer, Walk = c.Walk,
            State = c.State.ToString(), Shelter = c.Shelter?.Id ?? -1, Goal = c.Goal?.Id ?? -1, IsCart = c.IsCart, Path = new List<int>(c.Path),
        };
        if (c.Job is { } j)
        {
            s.HasJob = true;
            s.JobKind = j.Kind.ToString();
            s.JobSource = j.Source?.Id ?? -1;
            s.JobDest = j.Dest.Id;
            s.JobGood = j.Good;
            s.JobAmount = j.Amount;
            s.JobPriority = j.Priority;
            s.JobToOrder = j.ToOrder;
        }
        return s;
    }

    /// <summary>Restore a saved game. The pack must be the one it was saved with.</summary>
    public static Sim Load(Content c, string json)
    {
        var s = JsonSerializer.Deserialize<SaveData>(json, SaveJson) ?? throw new ContentException("Empty save");
        if (s.Version > SaveVersion) throw new ContentException($"Save version {s.Version} is newer than this game ({SaveVersion})");
        if (s.Pack != c.Pack.Id) throw new ContentException($"Save is for content pack '{s.Pack}', not '{c.Pack.Id}'");
        var options = new SimOptions
        {
            Map = s.Map, Seed = s.Seed, Difficulty = s.Difficulty, Days = s.Days, Doctrines = s.Doctrines, Fog = s.Fog,
            Unlocked = s.Unlocked == null ? null : new HashSet<string>(s.Unlocked), ChooseLanding = true,
        };
        var sim = new Sim(c, options);
        sim.Restore(s);
        return sim;
    }

    private void Restore(SaveData s)
    {
        Buildings.Clear(); Carriers.Clear(); Enemies.Clear(); Projectiles.Clear(); _queue.Clear(); _byId.Clear(); Alerts.Clear();
        Array.Copy(s.Res, Map.Res, Map.Res.Length);
        Array.Copy(s.Amount, Map.Amount, Map.Amount.Length);
        Array.Copy(s.Growths, Map.Growth, Map.Growth.Length);
        Array.Copy(s.Road, Map.Road, Map.Road.Length);
        Array.Copy(s.Blight, Map.Blight, Map.Blight.Length);
        Array.Copy(s.Seen, Map.Seen, Map.Seen.Length);
        Array.Fill(Map.BuildingAt, -1);
        Map.HallX = s.HallX; Map.HallY = s.HallY;
        Time = s.Time; Ticks = s.Ticks; Settlers = s.Settlers; CarrierShare = s.CarrierShare; Treasury = s.Treasury; Hungry = s.Hungry;
        _foodDebt = s.FoodDebt; _growth = s.Growth; Objective = s.Objective; _nextId = s.NextId; _plannedDay = s.PlannedDay;
        _nightStarted = s.NightStarted; _warned = s.Warned; WaveSize = s.WaveSize; WavesStarted = s.WavesStarted; DawnsSeen = s.DawnsSeen;
        DryShots = s.DryShots; Fled = s.Fled; Phase = Enum.Parse<Phase>(s.Phase); Outcome = Enum.Parse<Outcome>(s.Outcome);
        OutcomeReason = s.OutcomeReason; Rng.State = s.Rng;
        TonightFrom.Clear();
        foreach (int n in s.TonightFrom) if (n >= 0 && n < Map.Nests.Count) TonightFrom.Add(Map.Nests[n]);
        Stats.Clear(); foreach (var (k, v) in s.Stats) Stats[k] = v;
        ShotsFired.Clear(); foreach (var (k, v) in s.ShotsFired) ShotsFired[k] = v;
        UiEvents.Clear(); foreach (var u in s.UiEvents) UiEvents.Add(u);
        Alerts.AddRange(s.Alerts);

        foreach (var bs in s.Buildings) RestoreBuilding(bs);
        HallOrNull = Buildings.FirstOrDefault(b => b.Def.Hall);
        foreach (var cs in s.Carriers) Carriers.Add(RestoreCarrier(cs));
        foreach (var es in s.Enemies)
            Enemies.Add(new Enemy
            {
                Id = es.Id, Def = C.Enemy(es.Def), X = es.X, Y = es.Y, PrevX = es.PrevX, PrevY = es.PrevY, Facing = es.Facing, Hp = es.Hp,
                MaxHp = es.MaxHp, AttackCd = es.AttackCd, HitFlash = es.HitFlash, SpawnCd = es.SpawnCd, Anim = es.Anim, Age = es.Age,
                OffX = es.OffX, OffY = es.OffY, Burn = es.Burn, BurnTime = es.BurnTime, Attacking = es.Attacking,
            });
        for (int k = 0; k < s.Projectiles.Count; k++)
        {
            var p = s.Projectiles[k];
            if (p.Pierce) p.Hit = new HashSet<int>(s.ProjectileHits[k]);
            Projectiles.Add(p);
        }
        foreach (var q in s.Queue) _queue.Add((q.At, C.Enemy(q.Enemy), Map.Nests[q.Nest]));
        _flowDirty = true;
        RebuildFlows();
        Grid.Rebuild(Enemies);
        Array.Fill(Map.Visible, false);
        if (Phase == Phase.Playing) UpdateFog(force: true);
        AssignWorkers();
    }

    private void RestoreBuilding(BuildingSave s)
    {
        var b = new Building
        {
            Id = s.Id, Def = C.Building(s.Def), X = s.X, Y = s.Y, Level = s.Level, Workers = s.Workers, Builders = s.Builders,
            Recipe = s.Recipe, LastAmmo = s.LastAmmo, Built = s.Built, Paused = s.Paused, HasOrder = s.HasOrder, Upgrading = s.Upgrading,
            HasBatch = s.HasBatch, Hp = s.Hp, OrderTime = s.OrderTime, Progress = s.Progress, Cycle = s.Cycle, IdleFor = s.IdleFor,
            Cooldown = s.Cooldown, CombatTimer = s.CombatTimer, Aim = s.Aim, LastShot = s.LastShot, DamagedAt = s.DamagedAt,
            TradeTimer = s.TradeTimer, Priority = Enum.Parse<Priority>(s.Priority), Status = s.Status,
            Stock = s.Stock, Incoming = s.Incoming, Outgoing = s.Outgoing, OrderCost = s.OrderCost, OrderDelivered = s.OrderDelivered,
            OrderIncoming = s.OrderIncoming, SellAbove = s.SellAbove, BuyBelow = s.BuyBelow, Frac = s.Frac,
        };
        Buildings.Add(b);
        _byId[b.Id] = b;
        for (int yy = b.Y; yy < b.Y + b.Size; yy++)
        for (int xx = b.X; xx < b.X + b.Size; xx++)
            Map.BuildingAt[Map.Index(xx, yy)] = b.Id;
    }

    private Carrier RestoreCarrier(CarrierSave s)
    {
        var c = new Carrier
        {
            Id = s.Id, Carrying = s.Carrying, Amount = s.Amount, PathIndex = s.PathIndex, Stable = s.Stable, X = s.X, Y = s.Y,
            PrevX = s.PrevX, PrevY = s.PrevY, Facing = s.Facing, Hp = s.Hp, IdleTime = s.IdleTime, Timer = s.Timer, Walk = s.Walk,
            State = Enum.Parse<CarrierState>(s.State), Shelter = ById(s.Shelter), Goal = ById(s.Goal), IsCart = s.IsCart,
        };
        c.Path.AddRange(s.Path);
        if (s.HasJob && ById(s.JobDest) is { } dest)
            c.Job = new Job
            {
                Kind = Enum.Parse<JobKind>(s.JobKind), Source = ById(s.JobSource), Dest = dest, Good = s.JobGood,
                Amount = s.JobAmount, Priority = s.JobPriority, ToOrder = s.JobToOrder,
            };
        return c;
    }
}
