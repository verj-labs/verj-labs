using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Quiverhold.Core;

/// <summary>
/// A content pack: every game-specific thing as data. The core knows only generic systems
/// (producers, harvesters, towers that fire an ammo good, storage, a treasury, waves...).
/// Goods, recipes, buildings, enemies, waves, maps, doctrines, achievements and the game's
/// own words come from JSON files, so a new theme is a new folder, not new code.
/// See docs/ARCHITECTURE.md for the schema.
/// </summary>
public sealed class Content
{
    public PackDef Pack = new();
    public List<GoodDef> Goods = new();
    public List<ResourceDef> Resources = new();
    public List<BuildingDef> Buildings = new();
    public List<EnemyDef> Enemies = new();
    public WavesDef Waves = new();
    public List<MapDef> Maps = new();
    public List<DoctrineDef> Doctrines = new();
    public List<AchievementDef> Achievements = new();

    private readonly Dictionary<string, GoodDef> _goods = new();
    private readonly Dictionary<string, ResourceDef> _resources = new();
    private readonly Dictionary<string, BuildingDef> _buildings = new();
    private readonly Dictionary<string, EnemyDef> _enemies = new();
    private readonly Dictionary<string, MapDef> _maps = new();

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        IncludeFields = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = false,
    };

    /// <summary>Load a pack. <paramref name="read"/> returns a file's text by its path inside
    /// the pack (for example "goods.json"), or null if it is missing.</summary>
    public static Content Load(Func<string, string?> read)
    {
        var c = new Content();
        c.Pack = Parse<PackDef>(read, "pack.json");
        c.Goods = Parse<List<GoodDef>>(read, "goods.json");
        c.Resources = Parse<List<ResourceDef>>(read, "resources.json");
        c.Buildings = Parse<List<BuildingDef>>(read, "buildings.json");
        c.Enemies = Parse<List<EnemyDef>>(read, "enemies.json");
        c.Waves = Parse<WavesDef>(read, "waves.json");
        c.Doctrines = read("doctrines.json") != null ? Parse<List<DoctrineDef>>(read, "doctrines.json") : new();
        c.Achievements = read("achievements.json") != null ? Parse<List<AchievementDef>>(read, "achievements.json") : new();
        foreach (var path in c.Pack.Maps) c.Maps.Add(Parse<MapDef>(read, path));
        c.Index();
        var errors = c.Validate();
        if (errors.Count > 0) throw new ContentException("Content pack '" + c.Pack.Id + "' has errors:\n  " + string.Join("\n  ", errors));
        return c;
    }

    private static T Parse<T>(Func<string, string?> read, string path)
    {
        string text = read(path) ?? throw new ContentException($"Missing content file: {path}");
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json) ?? throw new ContentException($"Empty content file: {path}");
        }
        catch (JsonException e)
        {
            throw new ContentException($"{path}: {e.Message}");
        }
    }

    private void Index()
    {
        for (int i = 0; i < Goods.Count; i++) { Goods[i].Index = i; _goods[Goods[i].Id] = Goods[i]; }
        for (int i = 0; i < Resources.Count; i++) { Resources[i].Index = i; _resources[Resources[i].Id] = Resources[i]; }
        for (int i = 0; i < Buildings.Count; i++) { Buildings[i].Index = i; _buildings[Buildings[i].Id] = Buildings[i]; }
        for (int i = 0; i < Enemies.Count; i++) { Enemies[i].Index = i; _enemies[Enemies[i].Id] = Enemies[i]; }
        foreach (var m in Maps) _maps[m.Id] = m;
        foreach (var m in Maps)
        {
            if (m.TerrainFrom == null || !_maps.TryGetValue(m.TerrainFrom, out var src)) continue;
            m.Terrain = src.Terrain; m.Nests = src.Nests; m.HallX = src.HallX; m.HallY = src.HallY; m.Size = src.Size;
        }
        Currency = Goods.FirstOrDefault(g => g.Has("currency"));
        foreach (var b in Buildings) Resolve(b);
    }

    /// <summary>Turn id-keyed dictionaries into arrays indexed by good, once, after loading.</summary>
    private void Resolve(BuildingDef b)
    {
        b.CostArr = Amounts(b.Cost);
        if (b.Producer != null)
            foreach (var r in b.Producer.Recipes) { r.Ins = Pairs(r.In); r.Outs = Pairs(r.Out); }
        if (b.Harvester != null) b.Harvester.Outs = Pairs(b.Harvester.Out);
        if (b.Tower != null)
            foreach (var a in b.Tower.Ammo) a.GoodIndex = _goods.TryGetValue(a.Good, out var g) ? g.Index : -1;
        foreach (var u in b.Upgrades) u.CostArr = Amounts(u.Cost);
        if (b.Storage != null)
        {
            b.StoreCap = new int[Goods.Count];
            foreach (var g in Goods)
            {
                int cap = b.Storage.All;
                foreach (var (tag, n) in b.Storage.Tags) if (g.Has(tag)) cap = Math.Max(cap, n);
                if (b.Storage.Goods.TryGetValue(g.Id, out int own)) cap = own;
                if (g.Has("currency")) cap = 0;   // the treasury is not a place
                b.StoreCap[g.Index] = cap;
            }
        }
    }

    public int[] Amounts(Dictionary<string, int>? d)
    {
        var a = new int[Goods.Count];
        if (d == null) return a;
        foreach (var (id, n) in d) if (_goods.TryGetValue(id, out var g)) a[g.Index] = n;
        return a;
    }

    private (int Good, int N)[] Pairs(Dictionary<string, int>? d) =>
        d == null ? Array.Empty<(int, int)>() : d.Where(kv => _goods.ContainsKey(kv.Key)).Select(kv => (_goods[kv.Key].Index, kv.Value)).ToArray();

    /// <summary>Every broken reference, with the place it is in.</summary>
    public List<string> Validate()
    {
        var e = new List<string>();
        void VGood(string? id, string where) { if (id != null && !_goods.ContainsKey(id)) e.Add($"{where}: unknown good '{id}'"); }
        void VGoods(Dictionary<string, int>? d, string where) { if (d != null) foreach (var k in d.Keys) VGood(k, where); }
        void VRes(string? id, string where) { if (id != null && !_resources.ContainsKey(id)) e.Add($"{where}: unknown resource '{id}'"); }
        void VEnemy(string? id, string where) { if (id != null && !_enemies.ContainsKey(id)) e.Add($"{where}: unknown enemy '{id}'"); }
        void VBuilding(string? id, string where) { if (id != null && !_buildings.ContainsKey(id)) e.Add($"{where}: unknown building '{id}'"); }
        void Dupes<T>(IEnumerable<T> items, Func<T, string> id, string what)
        {
            foreach (var g in items.GroupBy(id).Where(g => g.Count() > 1)) e.Add($"duplicate {what} id '{g.Key}'");
        }
        Dupes(Goods, g => g.Id, "good"); Dupes(Resources, r => r.Id, "resource"); Dupes(Buildings, b => b.Id, "building");
        Dupes(Enemies, x => x.Id, "enemy"); Dupes(Maps, m => m.Id, "map");
        if (Currency == null) e.Add("goods: no good is tagged 'currency'");
        if (!Goods.Any(g => g.Has("food"))) e.Add("goods: no good is tagged 'food'");
        if (Buildings.Count(b => b.Hall) != 1) e.Add("buildings: exactly one building must have \"hall\": true");
        foreach (var b in Buildings)
        {
            string w = "building " + b.Id;
            VGoods(b.Cost, w + " cost");
            if (!Pack.Categories.Any(c => c.Id == b.Category) && !b.Hall) e.Add($"{w}: unknown category '{b.Category}'");
            if (b.Producer != null)
                foreach (var r in b.Producer.Recipes) { VGoods(r.In, w + " recipe " + r.Id); VGoods(r.Out, w + " recipe " + r.Id); if (r.Time <= 0) e.Add($"{w} recipe {r.Id}: time must be > 0"); }
            if (b.Harvester != null) { VRes(b.Harvester.Resource, w + " harvester"); VGoods(b.Harvester.Out, w + " harvester"); }
            if (b.Planter != null) VRes(b.Planter.Resource, w + " planter");
            if (b.Tower != null)
            {
                foreach (var a in b.Tower.Ammo) VGood(a.Good, w + " ammo");
                if (b.Tower.Ammo.Length == 0 && !b.Tower.Infinite) e.Add($"{w}: a tower needs ammo or \"infinite\": true");
            }
            if (b.Storage != null) VGoods(b.Storage.Goods, w + " storage");
            foreach (var u in b.Upgrades) VGoods(u.Cost, w + " upgrade");
            if (b.Size < 1 || b.Size > 6) e.Add($"{w}: size must be 1..6");
        }
        foreach (var x in Enemies) if (x.Spawns != null) VEnemy(x.Spawns.Enemy, "enemy " + x.Id + " spawns");
        foreach (var mix in Waves.Mix) VEnemy(mix.Enemy, "waves mix");
        VEnemy(Waves.Filler, "waves filler");
        VEnemy(Waves.Boss, "waves boss");
        foreach (var m in Maps)
        {
            string w = "map " + m.Id;
            VGoods(m.StartGoods, w + " start");
            foreach (var op in m.Terrain) if (op.Resource != null && op.Resource != "none") VRes(op.Resource, w + " terrain " + op.Op);
            if (m.TerrainFrom != null && !_maps.ContainsKey(m.TerrainFrom)) e.Add($"{w}: terrainFrom unknown map '{m.TerrainFrom}'");
            if (m.Nests.Length == 0) e.Add($"{w}: needs at least one nest");
            foreach (var u in m.Unlocks) if (!_maps.ContainsKey(u)) e.Add($"{w}: unlocks unknown map '{u}'");
            foreach (var id in m.Rewards) if (!_buildings.ContainsKey(id) && Doctrines.All(d => d.Id != id)) e.Add($"{w}: reward '{id}' is no building or doctrine");
            foreach (var id in m.Rules.Disabled) VBuilding(id, w + " rules");
            foreach (var id in m.Rules.Limits.Keys) VBuilding(id, w + " rules");
            if (m.Waves != null) foreach (var mix in m.Waves.Mix) VEnemy(mix.Enemy, w + " waves");
            foreach (var o in m.Objectives)
            {
                if (o.Type == "build" || o.Type == "upgrade") VBuilding(o.Target, w + " objective");
                if (o.Type == "have") VGood(o.Target, w + " objective");
            }
        }
        return e;
    }

    public GoodDef? Currency { get; private set; }
    public int CurrencyIndex => Currency?.Index ?? -1;

    public GoodDef Good(string id) => _goods.TryGetValue(id, out var g) ? g : throw new ContentException($"Unknown good '{id}'");
    public ResourceDef Resource(string id) => _resources.TryGetValue(id, out var r) ? r : throw new ContentException($"Unknown resource '{id}'");
    public BuildingDef Building(string id) => _buildings.TryGetValue(id, out var b) ? b : throw new ContentException($"Unknown building '{id}'");
    public EnemyDef Enemy(string id) => _enemies.TryGetValue(id, out var x) ? x : throw new ContentException($"Unknown enemy '{id}'");
    public MapDef Map(string id) => _maps.TryGetValue(id, out var m) ? m : throw new ContentException($"Unknown map '{id}'");
    public bool HasGood(string id) => _goods.ContainsKey(id);
    public bool HasBuilding(string id) => _buildings.ContainsKey(id);
    public bool HasMap(string id) => _maps.ContainsKey(id);
    public BuildingDef Hall => Buildings.First(b => b.Hall);
    public BuildingDef? RoadDef => Buildings.FirstOrDefault(b => b.Road);
    public string Text(string key, string fallback) => Pack.Text.TryGetValue(key, out var t) ? t : fallback;
}

public sealed class ContentException : Exception
{
    public ContentException(string m) : base(m) { }
}

// ---------- the schema ----------

public sealed class PackDef
{
    public string Id = "pack";
    public string Title = "Untitled";
    public string Tagline = "";
    public string Intro = "";
    public string EnemyName = "the enemy";          // "the Hollowed"
    public string EnemyOne = "enemy";               // "Hollowed"
    public string BlightName = "the Blight";
    public string[] Maps = Array.Empty<string>();
    public string DefaultMap = "";
    public CategoryDef[] Categories = Array.Empty<CategoryDef>();
    public DifficultyDef[] Difficulties = Array.Empty<DifficultyDef>();
    public string[] Help = Array.Empty<string>();
    public Dictionary<string, string> Text = new();
    public int MaxDoctrines = 2;
}

public sealed class CategoryDef
{
    public string Id = "";
    public string Name = "";
}

public sealed class DifficultyDef
{
    public string Id = "";
    public string Name = "";
    public Dictionary<string, float> Mods = new();
}

public sealed class GoodDef
{
    public string Id = "";
    public string Name = "";
    public int Carry = 1;                 // per carrier trip
    public string[] Tags = Array.Empty<string>();   // material, food, ammo, currency, ...
    public float Value = 1;               // market price in currency
    public string Color = "#cccccc";
    public string Model = "crate";        // placeholder archetype when carried
    public bool Hud = true;               // shown in the top bar
    [JsonIgnore]
    public int Index;

    public bool Has(string tag) => Array.IndexOf(Tags, tag) >= 0;
    public bool IsAmmo => Has("ammo");
    public bool IsFood => Has("food");
    public bool IsCurrency => Has("currency");
}

/// <summary>Something on a tile: a forest, rock, a vein, water, fertile soil.</summary>
public sealed class ResourceDef
{
    public string Id = "";
    public string Name = "";
    public int Amount;                    // starting amount per tile (0 = not consumed)
    public bool Walkable = true;
    public float Speed = 1;               // walking speed multiplier on it
    public float HordeCost = 1;           // path cost for the horde
    public bool Buildable = true;         // can a building stand on it
    public bool ClearOnBuild;             // a building placed here removes it (forest)
    public bool Fertile;                  // farms grow better on it
    public float GrowEvery;               // seconds per +1 amount for young tiles (0 = never)
    public int HarvestMin = 1;            // harvesters leave tiles below this to grow
    public string Model = "none";         // placeholder archetype: tree, rock, ore, none
    public string Ground = "#556b2f";     // ground colour under it
    [JsonIgnore]
    public int Index;
}

public sealed class RecipeDef
{
    public string Id = "";
    public string Name = "";
    public Dictionary<string, int> In = new();
    public Dictionary<string, int> Out = new();
    public float Time = 5;
    [JsonIgnore]
    public (int Good, int N)[] Ins = Array.Empty<(int, int)>();
    [JsonIgnore]
    public (int Good, int N)[] Outs = Array.Empty<(int, int)>();
}

public sealed class ProducerDef
{
    public RecipeDef[] Recipes = Array.Empty<RecipeDef>();
    public int InputCap = 6;
    public int OutputCap = 20;
}

public sealed class HarvesterDef
{
    public string Resource = "";
    public int Radius = 5;
    public Dictionary<string, int> Out = new();
    public float Time = 5;
    public bool Depletes = true;          // false: fishing, foraging
    public int OutputCap = 8;
    [JsonIgnore]
    public (int Good, int N)[] Outs = Array.Empty<(int, int)>();
}

public sealed class PlanterDef
{
    public string Resource = "";
    public int Radius = 5;
    public float Time = 8;
}

public sealed class AmmoDef
{
    public string Good = "";
    public float Damage = 10;
    public float Burn;                    // damage per second, for a few seconds
    [JsonIgnore]
    public int GoodIndex = -1;
}

public sealed class TowerDef
{
    public float Range = 8, MinRange, Interval = 1, Splash;
    public bool Pierce, Air, Infinite;
    public float Damage = 6;              // with "infinite" (no ammo)
    public int Magazine = 60;
    public AmmoDef[] Ammo = Array.Empty<AmmoDef>();   // in order of preference
    public string Shot = "arrow";         // projectile archetype: arrow, arc, bolt, pour
    public float Height = 1.5f;
    public bool NeedsCrew = true;
}

public sealed class StorageDef
{
    public int All;                       // capacity for every good
    public Dictionary<string, int> Tags = new();   // or by tag (ammo: 300)
    public Dictionary<string, int> Goods = new();  // or by good
    public bool Front;                    // an armoury: producers send ammo here first
}

public sealed class MarketDef
{
    public float Interval = 8;            // seconds per trade
    public int Lot = 5;
    public float SellRate = 0.6f;         // of the good's value
    public float BuyRate = 1.2f;
}

public sealed class UpgradeDef
{
    public string Name = "";
    public Dictionary<string, int> Cost = new();
    public float Time = 10;
    public float Hp, Range, Damage, Magazine;
    public float Speed;                   // +production rate (0.25 = 25% faster)
    [JsonIgnore]
    public int[] CostArr = Array.Empty<int>();
}

public sealed class BuildingDef
{
    public string Id = "";
    public string Name = "";
    public string Description = "";
    public string Category = "";
    public int Size = 2;
    public float Hp = 250;
    public float BuildTime = 10;
    public Dictionary<string, int> Cost = new();
    public int Workers;
    public string Model = "box";          // placeholder archetype
    public string Color = "#b08050";
    public bool Hall;
    public int Housing;
    public float Territory;
    public float Sight;                   // fog of war reveal radius (0 = size + 2)
    public bool Shelter;
    public bool Wall, Gate, Road;
    public bool Warns;                    // early warning when the horde enters its sight
    public int Carts;                     // a stable: carts that run on roads
    public float Income;                  // currency per dawn
    public float FertileBonus;            // +output share on fertile ground (0.5 = +50% all fertile)
    public float BlightPenalty = -1;      // output lost on blighted ground (-1: 0.5 for harvesters and fields)
    public int Limit;                     // 0 = any number
    public string? Unlock;                // needs unlocking in the campaign (null = always)
    public ProducerDef? Producer;
    public HarvesterDef? Harvester;
    public PlanterDef? Planter;
    public TowerDef? Tower;
    public StorageDef? Storage;
    public MarketDef? Market;
    public UpgradeDef[] Upgrades = Array.Empty<UpgradeDef>();

    [JsonIgnore]
    public int Index;
    [JsonIgnore]
    public int[] CostArr = Array.Empty<int>();
    [JsonIgnore]
    public int[]? StoreCap;
    public bool IsStorage => Storage != null || Hall;
    public bool IsProducer => Producer != null || Harvester != null;
    public bool Blocks => !Road;
}

public sealed class SpawnDef
{
    public string Enemy = "";
    public int Count = 2;
    public float Every = 6;
}

public sealed class EnemyDef
{
    public string Id = "";
    public string Name = "";
    public float Hp = 30, Speed = 1, Damage = 8, Interval = 1, Armor;
    public int Cost = 1;                  // wave budget points
    public float Radius = 0.3f;
    public bool Flying, HuntsCarriers, Boss;
    public string Targets = "any";        // any, storage
    public float WallMultiplier = 1;
    public int Eats;                      // goods taken from a store per hit
    public float Bounty;                  // currency per kill
    public SpawnDef? Spawns;
    public string Model = "walker";
    public string Color = "#665577";
    [JsonIgnore]
    public int Index;
}

public sealed class WaveMix
{
    public string Enemy = "";
    public float Share;
    public int FirstDay = 1;
}

public sealed class WavesDef
{
    public float Base = 5, PerDay = 4, PerDaySq = 1.1f;
    public float FinalMultiplier = 2.5f;
    public float Spread = 14, FinalSpread = 30;
    public string Filler = "";            // what the rest of the budget buys
    public string? Boss;
    public WaveMix[] Mix = Array.Empty<WaveMix>();
}

public sealed class TerrainOp
{
    public string Op = "";                // noise, blob, clear, rect, line, scatter
    public string? Resource;              // "none" clears
    public float X, Y, R, X2, Y2, Width = 1;
    public float Scale = 6, Threshold = 0.6f, MinDist, MaxDist = 1e9f;
    public float Mix = 0.65f;             // noise: weight of the coarse octave (1 = one octave)
    public float Scale2;                  // noise: scale of the fine octave (0 = Scale * 0.385)
    public float[]? Rect;                 // x0, y0, x1, y1
    public float[][]? Points;             // for lines (rivers)
    public int[]? Gaps;                   // indices along a line left open (fords)
    public int Count;
    public int Seed;
    public string? Only;                  // only on tiles that are this resource ("grass" = none)
}

public sealed class NestDef
{
    public string Name = "";
    public int X, Y;
    public int FirstDay = 1;
}

public sealed class RulesDef
{
    public string[] Disabled = Array.Empty<string>();
    public Dictionary<string, int> Limits = new();
    public Dictionary<string, float> Mods = new();
}

public sealed class ObjectiveDef
{
    public string Text = "";
    public string Type = "";              // place_hall, build, have, survive, upgrade, trade, kill, select, supply_view
    public string? Target;
    public int Count = 1;
}

public sealed class MapDef
{
    public string Id = "";
    public string Name = "";
    public string Description = "";
    public string Kind = "campaign";      // campaign, tutorial, challenge, endless
    public int Order;
    public int Size = 72;
    public int Seed = 1;
    public int Days = 8;
    public bool Endless;
    public bool Fog = true;
    public int HallX = 34, HallY = 34;    // the suggested landing (top-left tile)
    public bool ChooseLanding = true;
    public float LandingNestDistance = 22;
    public int StartSettlers = 8;
    public Dictionary<string, int> StartGoods = new();
    public TerrainOp[] Terrain = Array.Empty<TerrainOp>();
    public NestDef[] Nests = Array.Empty<NestDef>();
    public WavesDef? Waves;               // null: the pack's waves
    public RulesDef Rules = new();
    public ObjectiveDef[] Objectives = Array.Empty<ObjectiveDef>();
    public string[] Unlocks = Array.Empty<string>();  // maps opened by winning
    public string[] Rewards = Array.Empty<string>();  // buildings or doctrines unlocked by winning
    public bool Locked;                   // needs unlocking by another map
    public string? TerrainFrom;           // reuse another map's terrain, nests and landing spot
}

public sealed class DoctrineDef
{
    public string Id = "";
    public string Name = "";
    public string Description = "";
    public Dictionary<string, float> Mods = new();
    public bool Locked;                   // unlocked by a map reward
}

public sealed class ConditionDef
{
    public string Stat = "";
    public string Op = ">=";
    public float Value;

    public bool Test(float v) => Op switch
    {
        ">=" => v >= Value, ">" => v > Value, "<=" => v <= Value, "<" => v < Value, "==" => Math.Abs(v - Value) < 1e-4f,
        "!=" => Math.Abs(v - Value) >= 1e-4f, _ => false,
    };
}

public sealed class AchievementDef
{
    public string Id = "";
    public string Name = "";
    public string Description = "";
    public string When = "victory";       // victory, end, any
    public string? Map;
    public string? Difficulty;
    public ConditionDef[] All = Array.Empty<ConditionDef>();
}
