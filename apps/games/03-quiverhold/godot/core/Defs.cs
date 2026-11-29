using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>What a building is: size, cost, crew, what it makes or fires. Values are the
/// starting balance; the code is the source of truth for numbers.</summary>
public sealed class BuildingDef
{
    public Kind Kind;
    public string Name = "";
    public string Description = "";
    public Category Category;
    public int Size = 2;
    public int Wood, Stone;            // construction cost in logs and stone
    public float BuildTime = 10;       // seconds of one builder's work
    public float Hp = 250;
    public int Workers;                // crew it takes when built (towers: 1)

    // Production.
    public Good? Input;
    public Good? Input2;
    public Good? Output;
    public int OutputAmount = 1;
    public float CycleTime;            // seconds per batch with a full crew
    public Terrain? Resource;          // a harvester needs this terrain in reach
    public int ResourceRadius;
    public int InputCap = 6;
    public int OutputCap = 8;

    // Storage: capacity per good (0 = does not store it).
    public int[]? StoreCap;

    // Defence.
    public Good? Ammo;                 // null with a tower def = infinite (the Town Hall bow)
    public int Magazine;
    public float Range, MinRange;
    public float Damage;
    public float Interval;
    public float Splash;
    public bool Pierce;                // ignores armour and hits a line of enemies
    public bool HitsAir;
    public bool IsTower;

    public float Territory;            // build radius it gives
    public bool IsWall;                // palisade, stone wall, gate: blocks the horde, not a target
    public bool Shelter;               // carriers can hide inside

    public bool IsProducer => Output != null;
    public bool IsStorage => StoreCap != null;
    public int Cost(Good g) => g == Good.Log ? Wood : g == Good.Stone ? Stone : 0;
}

public sealed class EnemyDef
{
    public EnemyKind Kind;
    public string Name = "";
    public float Hp, Speed, Damage, Interval, Armor;
    public bool Flying;
    public bool HuntsCarriers;
    public float WallMultiplier = 1;
    public int Cost = 1;               // wave budget points
    public float Radius = 0.3f;
}

public static class Defs
{
    private static readonly Dictionary<Kind, BuildingDef> B = new();
    private static readonly Dictionary<EnemyKind, EnemyDef> E = new();

    public static BuildingDef Of(Kind k) => B[k];
    public static EnemyDef Of(EnemyKind k) => E[k];
    public static IEnumerable<BuildingDef> All => B.Values;

    private static int[] Store(int log, int stone, int ore, int food, int arrows, int shot, int bolts) =>
        new[] { log, stone, ore, food, arrows, shot, bolts };

    static Defs()
    {
        Add(new BuildingDef
        {
            Kind = Kind.TownHall, Name = "Town Hall", Category = Category.Homes, Size = 3, Hp = 1400,
            Description = "The heart of the settlement. Stores everything, houses 10 settlers and has a small bow. If it falls, the map is lost.",
            StoreCap = Store(120, 120, 60, 150, 400, 60, 60), Territory = 13, Shelter = true,
            IsTower = true, Range = 7, Damage = 6, Interval = 1.4f, HitsAir = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.House, Name = "House", Category = Category.Homes, Wood = 10, BuildTime = 8, Hp = 200,
            Description = "Room for 5 more settlers. Settlers grow while there is food.", Shelter = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.LumberCamp, Name = "Lumber Camp", Category = Category.Gather, Wood = 8, BuildTime = 8,
            Description = "Fells trees within 6 tiles: 1 log every 3 s with a full crew of 2.",
            Workers = 2, Output = Good.Log, CycleTime = 3, Resource = Terrain.Forest, ResourceRadius = 6, OutputCap = 8,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Quarry, Name = "Quarry", Category = Category.Gather, Wood = 10, BuildTime = 10,
            Description = "Cuts stone from outcrops within 5 tiles: 1 stone every 7 s.",
            Workers = 2, Output = Good.Stone, CycleTime = 7, Resource = Terrain.Rock, ResourceRadius = 5, OutputCap = 8,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Mine, Name = "Mine", Category = Category.Gather, Wood = 15, Stone = 5, BuildTime = 12,
            Description = "Digs iron ore from veins within 4 tiles: 1 ore every 9 s.",
            Workers = 2, Output = Good.Ore, CycleTime = 9, Resource = Terrain.Iron, ResourceRadius = 4, OutputCap = 8,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Farm, Name = "Farm", Category = Category.Gather, Size = 3, Wood = 10, BuildTime = 10, Hp = 200,
            Description = "Grows food: 2 every 4 s, faster on fertile soil, slower on blighted ground.",
            Workers = 2, Output = Good.Food, OutputAmount = 2, CycleTime = 4, OutputCap = 15,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Fletcher, Name = "Fletcher", Category = Category.Make, Wood = 12, BuildTime = 10,
            Description = "Turns 1 log into 10 arrows every 6 s.",
            Workers = 2, Input = Good.Log, Output = Good.Arrows, OutputAmount = 10, CycleTime = 6, InputCap = 6, OutputCap = 100,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Stonecutter, Name = "Stonecutter", Category = Category.Make, Wood = 10, Stone = 6, BuildTime = 10,
            Description = "Turns 1 stone into 4 catapult shot every 8 s.",
            Workers = 1, Input = Good.Stone, Output = Good.Shot, OutputAmount = 4, CycleTime = 8, InputCap = 6, OutputCap = 24,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Forge, Name = "Forge", Category = Category.Make, Wood = 15, Stone = 15, BuildTime = 14,
            Description = "Smelts 1 ore with 1 log into 6 ballista bolts every 10 s.",
            Workers = 2, Input = Good.Ore, Input2 = Good.Log, Output = Good.Bolts, OutputAmount = 6, CycleTime = 10, InputCap = 4, OutputCap = 36,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Stockpile, Name = "Stockpile", Category = Category.Store, Wood = 6, BuildTime = 6, Hp = 300,
            Description = "Holds any goods near where they are made or needed.", Shelter = true,
            StoreCap = Store(40, 40, 20, 60, 200, 32, 36),
        });
        Add(new BuildingDef
        {
            Kind = Kind.Depot, Name = "Depot", Category = Category.Store, Wood = 12, Stone = 6, BuildTime = 10, Hp = 400,
            Description = "An armory for ammunition only. Put it near the walls so towers refill fast during a wave.", Shelter = true,
            StoreCap = Store(0, 0, 0, 0, 300, 48, 60),
        });
        Add(new BuildingDef
        {
            Kind = Kind.ArcherTower, Name = "Archer Tower", Category = Category.Defend, Wood = 14, BuildTime = 12, Hp = 300,
            Description = "1 arrow per shot, 1 shot a second. Hits the ground and the air; weak against armour. Needs a crew of 1.",
            Workers = 1, IsTower = true, Ammo = Good.Arrows, Magazine = 60, Range = 8.5f, Damage = 9, Interval = 1f, HitsAir = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Catapult, Name = "Catapult", Category = Category.Defend, Wood = 20, Stone = 16, BuildTime = 16, Hp = 350,
            Description = "Stone shot in an arc: splash damage at long range. Cannot hit close or flying enemies.",
            Workers = 1, IsTower = true, Ammo = Good.Shot, Magazine = 12, Range = 14, MinRange = 3.5f, Damage = 34, Interval = 4.5f, Splash = 1.7f,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Ballista, Name = "Ballista", Category = Category.Defend, Wood = 24, Stone = 12, BuildTime = 16, Hp = 350,
            Description = "Bolts that pierce armour and every enemy in a line. The answer to Brutes.",
            Workers = 1, IsTower = true, Ammo = Good.Bolts, Magazine = 20, Range = 11, Damage = 45, Interval = 2.5f, Pierce = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Outpost, Name = "Outpost", Category = Category.Homes, Wood = 20, Stone = 10, BuildTime = 14, Hp = 300,
            Description = "Extends the build radius by 10 tiles around it. Greed against safety.", Territory = 10, Shelter = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Palisade, Name = "Palisade", Category = Category.Walls, Size = 1, Wood = 2, BuildTime = 2, Hp = 160,
            Description = "A wooden wall. Drag to draw a line. The horde must break it or go around.", IsWall = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.StoneWall, Name = "Stone Wall", Category = Category.Walls, Size = 1, Stone = 3, BuildTime = 3, Hp = 450,
            Description = "A stone wall, three times as tough as a palisade. Drag to draw a line.", IsWall = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Gate, Name = "Gate", Category = Category.Walls, Size = 1, Wood = 6, BuildTime = 4, Hp = 240,
            Description = "Your carriers pass, the horde does not.", IsWall = true,
        });
        Add(new BuildingDef
        {
            Kind = Kind.Road, Name = "Road", Category = Category.Walls, Size = 1, BuildTime = 0, Hp = 1,
            Description = "Free. Carriers walk 1.5x faster on roads. Drag to draw a line.",
        });

        AddE(new EnemyDef { Kind = EnemyKind.Husk, Name = "Husk", Hp = 34, Speed = 0.95f, Damage = 8, Interval = 1f, Cost = 1 });
        AddE(new EnemyDef { Kind = EnemyKind.Runner, Name = "Runner", Hp = 20, Speed = 2.4f, Damage = 6, Interval = 0.8f, Cost = 1, HuntsCarriers = true, Radius = 0.25f });
        AddE(new EnemyDef { Kind = EnemyKind.Brute, Name = "Brute", Hp = 190, Speed = 0.7f, Damage = 22, Interval = 1.2f, Armor = 6, Cost = 5, Radius = 0.45f });
        AddE(new EnemyDef { Kind = EnemyKind.Crow, Name = "Crow swarm", Hp = 14, Speed = 2.6f, Damage = 4, Interval = 0.8f, Cost = 1, Flying = true, HuntsCarriers = true, Radius = 0.2f });
        AddE(new EnemyDef { Kind = EnemyKind.Wallbreaker, Name = "Wallbreaker", Hp = 240, Speed = 0.6f, Damage = 18, Interval = 1.5f, Armor = 3, Cost = 6, WallMultiplier = 4, Radius = 0.5f });
        AddE(new EnemyDef { Kind = EnemyKind.Heart, Name = "Blight Heart", Hp = 2400, Speed = 0.32f, Damage = 40, Interval = 2f, Armor = 4, Cost = 40, Radius = 1.1f });
    }

    private static void Add(BuildingDef d) => B[d.Kind] = d;
    private static void AddE(EnemyDef d) => E[d.Kind] = d;
}
