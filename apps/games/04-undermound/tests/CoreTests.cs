using System;
using System.Collections.Generic;
using System.Linq;
using Undermound.Core;

namespace Undermound.Tests;

/// <summary>Tests for the simulation core. Run with tools/test.sh; exit code 0 when all pass.</summary>
public static class CoreTests
{
    private static readonly List<(string Name, Action Body)> Tests = new()
    {
        ("flow field: distances and steps lead to the source", FlowFieldLeadsToSource),
        ("flow field: walled-off cells are unreachable", FlowFieldUnreachable),
        ("dig: ordered cells next to the nest get dug and soil piles on the surface", DigOrdersGetDug),
        ("dig: orders on rock and in the air are ignored", DigOrdersIgnoredOnRock),
        ("dig: an order cut off by rock is left alone and ants do not get stuck", UnreachableOrderLeftAlone),
        ("forage: ants bring food home and lay a scent trail", ForagersBringFood),
        ("scent: trails fade when nobody walks them", ScentFades),
        ("brood: the queen lays eggs and they become workers", BroodBecomesWorkers),
        ("brood: no nursery means no eggs", NoNurseryNoEggs),
        ("starvation: with no food the colony shrinks", StarvationShrinksColony),
        ("water: falls, pools at the bottom and never enters rock", WaterPoolsAtBottom),
        ("water: soil soaks it up over time", WaterSoaksAway),
        ("rain: a low nursery floods and its brood drowns", RainDrownsLowBrood),
        ("rain: a mound around the entrance lets less water in", MoundShelters),
        ("rain: the starter sump catches the first rain", RainReachesDefaultNest),
        ("determinism: the same seed gives the same colony", SameSeedSameColony),
        ("default colony: runs ten minutes without breaking", DefaultColonyRuns),
        ("seasons: spring, summer, autumn, winter, then a new year", SeasonsCycle),
        ("temperature: deep soil is warmer than the air in winter and cooler in summer", DepthTemperature),
        ("winter: no eggs, no new food, no foraging", WinterIsQuiet),
        ("winter: an ant left on the frozen surface dies", AntsFreezeOnSurface),
        ("spring: snow melts into the nest", SnowMeltFloods),
        ("priorities: dig-only sends nobody out; forage-only digs nothing", PrioritiesSteerJobs),
        ("nurses: tended brood grows faster", NursesSpeedBrood),
        ("soldiers: the soldier share decides the caste of new brood", SoldierShare),
        ("spider: with no soldiers it catches foragers", SpiderCatchesForagers),
        ("spider: soldiers drive it off or kill it", SoldiersFightSpider),
        ("alarm: foragers turn back from alarm scent", AlarmTurnsForagersBack),
        ("trail: a painted trail leads foragers to food", PaintedTrailLeads),
        ("avoid: foragers do not walk past an avoid mark", AvoidMarkBlocks),
        ("flood: ants climb out of deep water and brood is carried to dry cells", AntsEscapeWater),
        ("alates: a big summer colony raises winged queens and they fly", NuptialFlight),
        ("game over: the queen drowns in a flooded nursery", QueenDrowns),
        ("year: a report is made when the second spring begins", YearReportMade),
        ("balance: a good nest gets through its first year without starving", GoodNestFirstYear),
        ("balance: the queen holds back eggs when the store runs low", LayingReserve),
        ("balance: the colony eats less as the air cools and stops laying in autumn", AutumnSlowdown),
        ("flood: ants held up by deep water give up and take another job", AntsGiveUpAtWater),
        ("save: a loaded game plays on exactly like the saved one", SaveLoadDeterministic),
        ("save: a spider, rain, brood and orders survive a save", SaveKeepsEverything),
        ("save: anything that is not a save is refused", SaveRejectsJunk),
        ("traits: Diggers dig faster and Fierce soldiers are tougher", TraitsWork),
        ("lineage: a year earns traits from how the colony lived", LineageEarnsTraits),
        ("lineage: daughters inherit at most three traits and found a new colony", LineageDaughters),
        ("lineage: the family tree survives a save to JSON", LineageJson),
        ("tutorial: every step can be finished and the garden returns to normal", TutorialPlaysThrough),
        ("founding: the queen lands, digs, seals herself in and raises the first workers", FoundingWorks),
        ("founding: with no chamber marked she makes one where she is", FoundingFallbackChamber),
        ("founding: a founding colony saves and loads mid-founding", FoundingSaves),
        ("journal: a year reaches most milestones and the next goal is shown", JournalProgress),
        ("events: one storm (announced) and one windfall a year", YearEvents),
        ("zz report: a year of the default colony", YearReportDiag),
    };

    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--balance") return Balance.Run(args);
        string filter = args.Length > 0 ? args[0] : "";
        int passed = 0, failed = 0;
        foreach (var (name, body) in Tests.Where(t => t.Name.Contains(filter)))
        {
            try
            {
                body();
                passed++;
                Console.WriteLine($"  ok    {name}");
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine($"  FAIL  {name}\n        {e.Message}");
            }
        }
        Console.WriteLine($"\n{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    // ---------- helpers ----------

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    /// <summary>A plain world: surface lane on top, everything below one material.</summary>
    private static World Plain(int w = 40, int h = 30, CellType fill = CellType.Clay)
    {
        var world = new World(w, h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            world.Cells[world.Index(x, y)] = y == 0 ? CellType.Air : fill;
        return world;
    }

    /// <summary>A small colony: shaft at x=20, nursery and store at the bottom of it.</summary>
    private static Sim SmallColony(int workers = 6, float food = 20, bool nursery = true, bool store = true)
    {
        var w = Plain();
        w.Carve(20, 1, 20, 6);
        if (nursery) w.Carve(16, 7, 24, 8, Room.Nursery);
        else w.Carve(16, 7, 24, 8);
        if (store) w.Carve(25, 5, 28, 6, Room.Store);
        if (store) w.Carve(21, 5, 24, 5);
        var sim = new Sim(w, 1) { Food = food, AutoWeather = false };
        for (int i = 0; i < workers; i++) sim.SpawnAnt(w.Index(17 + i % 6, 8));
        sim.RefreshFields();
        return sim;
    }

    private static void Run(Sim sim, float seconds)
    {
        int ticks = (int)(seconds / SimConfig.TickSeconds);
        for (int t = 0; t < ticks; t++) sim.Step();
    }

    private static float TotalWater(World w) => w.Water.Sum();

    // ---------- tests ----------

    private static void FlowFieldLeadsToSource()
    {
        var w = Plain();
        w.Carve(5, 1, 5, 10);
        w.Carve(5, 10, 15, 10);
        var f = new FlowField(w);
        f.Build(i => w.Y(i) == 0);
        int far = w.Index(15, 10);
        Check(f.Dist[far] == 10 + 10, $"distance to the surface should be 20, was {f.Dist[far]}");
        int steps = 0, at = far;
        while (f.Dist[at] > 0 && steps < 100) { at = f.Next(at, 0); steps++; }
        Check(w.Y(at) == 0 && steps == 20, $"following the field should reach the surface in 20 steps, took {steps}");
    }

    private static void FlowFieldUnreachable()
    {
        var w = Plain();
        w.Carve(10, 10, 12, 12);   // a sealed pocket
        var f = new FlowField(w);
        f.Build(i => w.Y(i) == 0);
        Check(!f.Reachable(w.Index(11, 11)), "a sealed pocket should be unreachable");
        Check(f.Next(w.Index(11, 11), 0) == -1, "no step out of a sealed pocket");
    }

    private static void DigOrdersGetDug()
    {
        var sim = SmallColony();
        var w = sim.World;
        sim.PaintDig(12, 7, 0, true);
        for (int x = 12; x <= 15; x++) sim.PaintDig(x, 7, 0, true);
        Run(sim, 90);
        for (int x = 12; x <= 15; x++)
            Check(w.Cells[w.Index(x, 7)] == CellType.Tunnel, $"cell ({x},7) should be dug");
        Check(sim.CellsDug >= 4, $"at least 4 cells dug, was {sim.CellsDug}");
        Check(w.Mound.Sum() >= 3, $"soil should pile on the surface, mound was {w.Mound.Sum()}");
        Check(sim.Ants.All(a => a.Carrying != Carry.Soil || a.Job is AntJob.CarrySoil or AntJob.DropSoil),
            "ants carrying soil should be taking it up");
    }

    private static void DigOrdersIgnoredOnRock()
    {
        var w = Plain();
        w.Cells[w.Index(10, 10)] = CellType.Rock;
        w.SetDigOrder(w.Index(10, 10), true);
        w.SetDigOrder(w.Index(10, 0), true);
        Check(!w.DigOrder[w.Index(10, 10)], "rock cannot be ordered dug");
        Check(!w.DigOrder[w.Index(10, 0)], "the surface cannot be ordered dug");
        w.SetRoom(w.Index(10, 10), Room.Nursery);
        Check(w.Rooms[w.Index(10, 10)] == Room.None, "rock cannot be a room");
    }

    private static void UnreachableOrderLeftAlone()
    {
        var sim = SmallColony();
        var w = sim.World;
        // A cell deep in solid clay, nowhere near a tunnel.
        sim.PaintDig(5, 25, 0, true);
        Run(sim, 30);
        Check(w.Cells[w.Index(5, 25)] == CellType.Clay, "an unreachable order should not be dug");
        Check(sim.Ants.All(a => a.Job != AntJob.Digging), "no ant should be digging");
        Check(sim.Frontier == 0, "an order with no tunnel beside it is not a dig front");
    }

    private static void ForagersBringFood()
    {
        var sim = SmallColony(food: 5);
        sim.World.Food.Add(new FoodSource { X = 30, Amount = 30, Max = 30, Kind = FoodKind.Berry });
        Run(sim, 120);
        Check(sim.FoodGathered >= 5, $"foragers should bring in food, brought {sim.FoodGathered}");
        float trail = 0;
        for (int x = 21; x < 29; x++) trail += sim.World.Scent[x];
        Check(trail > 0.5f, $"a scent trail should lie between the nest and the berry, was {trail:F2}");
    }

    private static void ScentFades()
    {
        var w = Plain();
        var sim = new Sim(w, 1) { AutoWeather = false };
        w.Scent[10] = 5f;
        Run(sim, 200);
        Check(w.Scent[10] < 0.01f, $"scent should fade, was {w.Scent[10]}");
    }

    private static void BroodBecomesWorkers()
    {
        var sim = SmallColony(workers: 4, food: 60);
        int before = sim.Ants.Count;
        Run(sim, 200);
        Check(sim.Hatched >= 1, $"at least one worker should hatch, hatched {sim.Hatched}");
        Check(sim.Ants.Count > before, "the colony should grow");
    }

    private static void NoNurseryNoEggs()
    {
        var sim = SmallColony(food: 60, nursery: false);
        Run(sim, 60);
        Check(sim.Brood.Count == 0, "without a nursery the queen cannot lay");
    }

    private static void StarvationShrinksColony()
    {
        var sim = SmallColony(workers: 6, food: 0);
        Run(sim, 60);
        Check(sim.Ants.Count < 6, $"workers should starve, still {sim.Ants.Count}");
        Check(sim.WorkersDied > 0, "deaths should be counted");
    }

    private static void WaterPoolsAtBottom()
    {
        var w = Plain(fill: CellType.Rock);
        w.Carve(10, 1, 10, 10);
        w.Carve(8, 11, 12, 12);
        var sim = new Sim(w, 1) { AutoWeather = false };
        for (int y = 2; y <= 4; y++) w.Water[w.Index(10, y)] = 1f;
        float start = TotalWater(w);
        Run(sim, 5);
        float bottom = 0;
        for (int x = 8; x <= 12; x++) bottom += w.Water[w.Index(x, 12)];
        Check(bottom > 2.5f, $"water should pool in the bottom row, found {bottom:F2}");
        Check(MathF.Abs(TotalWater(w) - start) < 0.01f, "rock soaks nothing up, so water is conserved");
        for (int i = 0; i < w.Water.Length; i++)
            if (!w.IsWalkable(i)) Check(w.Water[i] == 0, "no water inside solid cells");
    }

    private static void WaterSoaksAway()
    {
        var w = Plain(fill: CellType.Sand);
        w.Carve(10, 1, 10, 5);
        var sim = new Sim(w, 1) { AutoWeather = false };
        w.Water[w.Index(10, 5)] = 1f;
        Run(sim, 200);
        Check(TotalWater(w) < 0.2f, $"sand should soak the water up, {TotalWater(w):F2} left");
    }

    private static void RainDrownsLowBrood()
    {
        var w = Plain(fill: CellType.Rock);
        w.Carve(20, 1, 20, 6);
        w.Carve(16, 7, 24, 8, Room.Nursery);
        var sim = new Sim(w, 1) { Food = 100, AutoWeather = false };
        sim.RefreshFields();
        sim.Brood.Add(new Brood { Cell = w.Index(18, 8), Stage = BroodStage.Egg });
        sim.StartRain(60);
        Run(sim, 40);
        Check(sim.BroodDrowned >= 1, "brood at the bottom of a flooded nursery should drown");
    }

    private static void MoundShelters()
    {
        float Inflow(int mound)
        {
            var w = Plain(fill: CellType.Rock);
            w.Carve(20, 1, 20, 20);
            for (int x = 17; x <= 23; x++) w.Mound[x] = mound;
            var sim = new Sim(w, 1) { AutoWeather = false };
            sim.StartRain(10);
            Run(sim, 5);
            return TotalWater(w);
        }
        float open = Inflow(0), sheltered = Inflow(60);
        Check(sheltered < open * 0.7f, $"a mound should cut inflow: open {open:F2}, sheltered {sheltered:F2}");
    }

    private static void RainReachesDefaultNest()
    {
        var sim = Sim.CreateDefault(3);
        sim.AutoWeather = false;
        Run(sim, 5);
        sim.StartRain(25);
        Run(sim, 25);
        var w = sim.World;
        float nursery = 0, sump = 0;
        for (int i = 0; i < w.Water.Length; i++)
        {
            if (w.Rooms[i] == Room.Nursery) nursery += w.Water[i];
            else if (w.Y(i) >= 14) sump += w.Water[i];
        }
        Check(sump > 1f, $"rain should run past the nursery into the sump below it, found {sump:F2}");
        Check(nursery < sump, $"the sump should hold more than the nursery: nursery {nursery:F2}, sump {sump:F2}");
    }

    private static void SameSeedSameColony()
    {
        var a = Sim.CreateDefault(42);
        var b = Sim.CreateDefault(42);
        a.PaintDig(70, 14, 2, true);
        b.PaintDig(70, 14, 2, true);
        Run(a, 120);
        Run(b, 120);
        Check(a.Ants.Count == b.Ants.Count && a.CellsDug == b.CellsDug && a.FoodGathered == b.FoodGathered
              && MathF.Abs(a.Food - b.Food) < 1e-4f, "two runs from the same seed should match");
    }

    private static void SeasonsCycle()
    {
        var sim = SmallColony();
        sim.SeasonLength = 10;
        var seen = new List<Season>();
        for (int t = 0; t < 410; t++)
        {
            sim.Step();
            if (seen.Count == 0 || seen[^1] != sim.Season) seen.Add(sim.Season);
        }
        Check(string.Join(",", seen) == "Spring,Summer,Autumn,Winter,Spring", $"seasons were {string.Join(",", seen)}");
        Check(sim.Year == 2, $"year should be 2, was {sim.Year}");
    }

    private static void DepthTemperature()
    {
        var sim = SmallColony();
        sim.SeasonLength = 100;
        Run(sim, 335);   // deep in winter
        float air = sim.SurfaceTemp, deep = sim.TempAt(sim.World.Index(5, 28));
        Check(air < 0 && deep > air + 5, $"winter: air {air:F1}, deep {deep:F1}");
        var summer = SmallColony();
        summer.SeasonLength = 100;
        Run(summer, 130);
        Check(summer.TempAt(summer.World.Index(5, 28)) < summer.SurfaceTemp, "summer: deep soil should be cooler");
    }

    private static void WinterIsQuiet()
    {
        var sim = SmallColony(workers: 8, food: 60);
        sim.SeasonLength = 60;
        Run(sim, 185);   // into winter
        sim.Brood.Clear();
        int sources = sim.World.Food.Count;
        Run(sim, 40);
        Check(sim.Season == Season.Winter, "should be winter");
        Check(sim.Brood.Count == 0, "no eggs are laid in winter");
        Check(sim.World.Food.Count <= sources, "no new food appears in winter");
        Check(sim.Ants.All(a => sim.World.Y(a.Cell) > 0 || a.Job == AntJob.ReturnHome), "nobody stays out foraging in winter");
    }

    private static void AntsFreezeOnSurface()
    {
        var sim = SmallColony(workers: 1, food: 60);
        sim.SeasonLength = 1000;
        Run(sim, 3300);  // deep winter
        var a = sim.Ants[0];
        a.Cell = sim.World.Index(5, 0);
        a.Job = AntJob.Resting;
        a.Timer = 999;
        Run(sim, SimConfig.ChillDeathSeconds + 5);
        Check(sim.Ants.Count == 0 || sim.WorkersDied > 0, "an ant stuck out in the frost should die");
    }

    private static void SnowMeltFloods()
    {
        var sim = SmallColony(workers: 0, food: 100);
        sim.SeasonLength = 60;
        Run(sim, 190);
        sim.StartRain(30);   // snow in winter
        Run(sim, 30);
        Check(sim.Snow > 0.05f && TotalWater(sim.World) < 0.5f, $"winter rain is snow, not water (snow {sim.Snow:F2})");
        Run(sim, 245 - 220);  // into spring
        Run(sim, 5);
        Check(sim.Season == Season.Spring && TotalWater(sim.World) > 1f, $"spring melt should bring water in, found {TotalWater(sim.World):F2}");
    }

    private static void PrioritiesSteerJobs()
    {
        var dig = SmallColony(workers: 10, food: 5);
        dig.World.Food.Add(new FoodSource { X = 30, Amount = 50, Max = 50 });
        for (int x = 8; x <= 15; x++) dig.PaintDig(x, 7, 0, true);
        dig.Priorities.Forage = 0; dig.Priorities.Nurse = 0; dig.Priorities.Dig = 1;
        Run(dig, 30);
        Check(dig.FoodGathered == 0 && dig.CellsDug > 0, $"dig-only: food {dig.FoodGathered}, dug {dig.CellsDug}");

        var forage = SmallColony(workers: 10, food: 5);
        forage.World.Food.Add(new FoodSource { X = 30, Amount = 50, Max = 50 });
        for (int x = 8; x <= 15; x++) forage.PaintDig(x, 7, 0, true);
        forage.Priorities.Forage = 1; forage.Priorities.Nurse = 0; forage.Priorities.Dig = 0;
        Run(forage, 60);
        Check(forage.CellsDug == 0 && forage.FoodGathered > 0, $"forage-only: food {forage.FoodGathered}, dug {forage.CellsDug}");
    }

    private static void NursesSpeedBrood()
    {
        float Grown(float nurse)
        {
            var sim = SmallColony(workers: 10, food: 200);
            sim.Priorities.Nurse = nurse; sim.Priorities.Forage = 0.01f; sim.Priorities.Dig = 0.01f;
            sim.Brood.Add(new Brood { Cell = sim.World.Index(18, 8) });
            Run(sim, 30);
            return sim.Brood[0].Age;
        }
        float tended = Grown(1f), untended = Grown(0f);
        Check(tended > untended * 1.5f, $"tended brood age {tended:F1} should beat untended {untended:F1}");
    }

    private static void SoldierShare()
    {
        // A colony of 10 or more: a very young colony raises only workers.
        var sim = SmallColony(workers: 12, food: 300);
        sim.Priorities.Soldiers = 1f;
        Run(sim, 200);
        Check(sim.Soldiers > 0 && sim.Workers == 12 - sim.WorkersDied, $"all hatchlings should be soldiers: {sim.Soldiers} soldiers, {sim.Workers} workers");
        var young = SmallColony(workers: 6, food: 300);
        young.Priorities.Soldiers = 1f;
        Run(young, 200);
        Check(young.Soldiers == 0 && young.Workers > 6, $"a colony under 10 raises workers first: {young.Soldiers} soldiers, {young.Workers} workers");
    }

    private static Sim ForagingColony(int soldiers)
    {
        var sim = SmallColony(workers: 10, food: 5);
        sim.World.Food.Add(new FoodSource { X = 34, Amount = 200, Max = 200 });
        for (int k = 0; k < soldiers; k++) sim.SpawnAnt(sim.World.Index(18 + k % 5, 8), Caste.Soldier);
        Run(sim, 20);
        sim.SpawnSpider(38);
        return sim;
    }

    private static void SpiderCatchesForagers()
    {
        var sim = ForagingColony(0);
        Run(sim, 60);
        Check(sim.WorkersDied > 0, "a spider with nobody to stop it should catch someone");
    }

    private static void SoldiersFightSpider()
    {
        var sim = ForagingColony(8);
        int before = sim.SpidersDrivenOff;
        Run(sim, 90);
        Check(sim.SpidersDrivenOff > before, "eight soldiers should drive the spider off or kill it");
    }

    private static void AlarmTurnsForagersBack()
    {
        var sim = SmallColony(workers: 1, food: 5);
        var a = sim.Ants[0];
        a.Cell = sim.World.Index(24, 0);
        a.Job = AntJob.ForageOut;
        a.Dir = 1;
        sim.World.Alarm[27] = 3f;
        sim.Step();
        Check(a.Job is AntJob.ReturnHome or AntJob.Resting, $"forager should turn back from alarm, job was {a.Job}");
    }

    private static void PaintedTrailLeads()
    {
        int Gathered(bool trail)
        {
            var sim = SmallColony(workers: 8, food: 5);
            sim.World.Food.Add(new FoodSource { X = 4, Amount = 200, Max = 200 });
            if (trail) for (int x = 4; x <= 20; x++) sim.PaintTrail(x, 0);
            Run(sim, 40);
            return sim.FoodGathered;
        }
        int with = Gathered(true), without = Gathered(false);
        Check(with > without, $"a painted trail should bring in more food: {with} with, {without} without");
    }

    private static void AvoidMarkBlocks()
    {
        var sim = SmallColony(workers: 8, food: 5);
        var beyond = new FoodSource { X = 34, Amount = 200, Max = 200 };
        sim.World.Food.Add(beyond);
        sim.PaintAvoid(26, 0, true);
        Run(sim, 60);
        // Food that appears on the near side may be gathered; the source past the mark must not be.
        Check(beyond.Amount == 200, $"no forager should reach the food past the avoid mark, took {200 - beyond.Amount}");
        for (int x = 27; x < 40; x++)
            Check(sim.Ants.All(a => sim.World.Index(x, 0) != a.Cell), "no ant beyond the mark");
    }

    private static void AntsEscapeWater()
    {
        var w = Plain(fill: CellType.Rock);
        w.Carve(20, 1, 20, 6);
        w.Carve(16, 7, 24, 8, Room.Nursery);
        w.Carve(10, 3, 19, 3, Room.Nursery);   // a higher, dry nursery off the shaft
        var sim = new Sim(w, 1) { Food = 100, AutoWeather = false };
        for (int i = 0; i < 4; i++) sim.SpawnAnt(w.Index(17 + i, 8));
        sim.RefreshFields();
        sim.Brood.Add(new Brood { Cell = w.Index(18, 8) });
        for (int x = 16; x <= 24; x++) { w.Water[w.Index(x, 8)] = 1; w.Water[w.Index(x, 7)] = 0.7f; }
        Run(sim, 12);
        Check(sim.BroodDrowned == 0 && sim.World.Y(sim.Brood[0].Cell) == 3, "brood should be carried to the dry nursery");
        Check(sim.Ants.All(a => sim.World.Water[a.Cell] < 0.6f), "ants should climb out of the water");
    }

    private static void NuptialFlight()
    {
        var sim = SmallColony(workers: 50, food: 400);
        sim.SeasonLength = 400;
        Run(sim, 420);   // into summer
        for (int k = 0; k < 4; k++) sim.SpawnAnt(sim.World.Index(18, 8), Caste.Alate).Job = AntJob.AlateWaiting;
        sim.StartRain(5);
        Run(sim, 40);
        Check(sim.QueensFlown >= 4, $"winged queens should fly after a summer rain, flown {sim.QueensFlown}");
        Check(sim.Alates == 0, "no winged queens left behind");
    }

    private static void QueenDrowns()
    {
        var w = Plain(fill: CellType.Rock);
        w.Carve(20, 1, 20, 6);
        w.Carve(16, 7, 24, 8, Room.Nursery);
        var sim = new Sim(w, 1) { Food = 100, AutoWeather = false };
        sim.SpawnAnt(w.Index(20, 3));
        sim.RefreshFields();
        sim.StartRain(400);
        Run(sim, 200);
        Check(!sim.QueenAlive && sim.GameOver != null, "a queen in a sealed, flooding nursery should drown");
    }

    private static void YearReportMade()
    {
        var sim = SmallColony(workers: 6, food: 100);
        sim.SeasonLength = 30;
        Run(sim, 125);
        Check(sim.Report != null && sim.Report.Year == 1, "a report for year 1 should be ready in the second spring");
    }

    private static void YearReportDiag()
    {
        var sim = Sim.CreateDefault(7);
        sim.PaintDig(70, 13, 1, true);
        for (int x = 62; x < 75; x++) sim.PaintDig(x, 13, 0, true);
        for (int m = 1; m <= 75; m++)
        {
            Run(sim, 60);
            if (m % 3 == 0 || sim.GameOver != null)
                Console.WriteLine($"        min {m,2} {sim.Season,-6} {sim.SurfaceTemp,5:F1}C ants {sim.Ants.Count,3} (sol {sim.Soldiers}, alates {sim.Alates}) brood {sim.Brood.Count,2} food {sim.Food,5:F0}/{sim.FoodCapacity:F0} flown {sim.QueensFlown} died {sim.WorkersDied} spiders {sim.Spiders.Count} {sim.GameOver}");
            if (sim.GameOver != null) break;
        }
        foreach (var (t, text) in sim.Log.Skip(Math.Max(0, sim.Log.Count - 12))) Console.WriteLine($"        {t / 60,5:F1}m {text}");
    }

    private static void GoodNestFirstYear()
    {
        var sim = Sim.CreateDefault(1);
        Plans.GoodNest(sim);
        Run(sim, sim.YearLength);
        Check(sim.GameOver == null, $"the colony should live: {sim.GameOver}");
        Check(sim.Starved == 0, $"nothing should starve in year 1 with a granary, {sim.Starved} did");
        Check(sim.QueensFlown >= 5, $"winged queens should fly, {sim.QueensFlown} did");
    }

    private static void LayingReserve()
    {
        var sim = SmallColony(workers: 6, food: 0);
        sim.Food = sim.LayingReserve * 0.5f;
        sim.AutoWeather = false;
        Run(sim, 30);
        Check(sim.Eggs == 0, $"no eggs below the reserve, got {sim.Eggs}");
        sim.Food = sim.FoodCapacity;
        Run(sim, 30);
        Check(sim.Eggs > 0, "eggs once the store is full");
    }

    private static void AutumnSlowdown()
    {
        var sim = SmallColony(workers: 6, food: 100);
        sim.AutoWeather = false;
        Check(sim.Appetite > 0.9f, $"full appetite in spring, got {sim.Appetite:F2}");
        sim.SeasonLength = 60;
        Run(sim, 60 * 2.7f);   // late autumn
        Check(sim.Appetite < 0.7f, $"less appetite in late autumn, got {sim.Appetite:F2}");
        int brood = sim.Brood.Count;
        Run(sim, 10);
        Check(sim.Brood.Count <= brood, "no new eggs in late autumn");
        Run(sim, 60);           // winter
        Check(Math.Abs(sim.Appetite - SimConfig.WinterAppetite) < 0.001f, "winter appetite all winter");
    }

    private static void AntsGiveUpAtWater()
    {
        var w = Plain(40, 30);
        w.Carve(20, 1, 20, 12);
        w.Carve(12, 12, 28, 14, Room.Nursery);
        var sim = new Sim(w, 3) { Food = 50, AutoWeather = false };
        sim.SpawnAnt(w.Index(20, 5));
        sim.RefreshFields();
        // Flood the nursery so the ant cannot reach it, then ask it to rest there.
        for (int y = 12; y <= 14; y++)
        for (int x = 12; x <= 28; x++) w.Water[w.Index(x, y)] = 1f;
        var a = sim.Ants[0];
        a.Job = AntJob.ToDig;
        sim.PaintDig(20, 16, 0, true);
        sim.Brood.Clear();
        Run(sim, SimConfig.GiveUpSeconds + 2);
        Check(a.Job != AntJob.ToDig || sim.World.Water[a.Cell] > 0.6f, $"the ant should give up on the flooded dig, still {a.Job}");
    }

    private static void SaveLoadDeterministic()
    {
        var sim = Sim.CreateDefault(5);
        Plans.GoodNest(sim);
        Run(sim, 900);
        var copy = Sim.LoadFromBytes(sim.SaveToBytes());
        Run(sim, 600);
        Run(copy, 600);
        Check(sim.Ants.Count == copy.Ants.Count, $"ants {sim.Ants.Count} vs {copy.Ants.Count}");
        Check(sim.Food == copy.Food, $"food {sim.Food} vs {copy.Food}");
        Check(sim.SaveToBytes().AsSpan().SequenceEqual(copy.SaveToBytes()), "the two games should be identical after ten more minutes");
    }

    private static void SaveKeepsEverything()
    {
        var sim = Sim.CreateDefault(9);
        Plans.GoodNest(sim);
        Run(sim, 200);
        sim.SpawnSpider(40);
        sim.StartRain(30);
        sim.PaintTrail(50, 2);
        sim.PaintAvoid(120, 1, true);
        sim.Priorities.Soldiers = 0.3f;
        sim.Traits = Trait.Hardy | Trait.Swift;
        sim.Generation = 3;
        sim.ColonyName = "Bramble";
        Run(sim, 5);
        var c = Sim.LoadFromBytes(sim.SaveToBytes());
        Check(c.Spiders.Count == sim.Spiders.Count && c.Spiders.Count > 0, "the spider should be saved");
        Check(c.Raining && c.RainLeft == sim.RainLeft, "the rain should be saved");
        Check(c.Brood.Count == sim.Brood.Count && c.Brood.Count > 0, "the brood should be saved");
        Check(c.World.Guide[50] == sim.World.Guide[50] && c.World.Avoid[120], "trails and marks should be saved");
        Check(c.World.DigOrder.Count(b => b) == sim.World.DigOrder.Count(b => b), "dig orders should be saved");
        Check(c.Priorities.Soldiers == 0.3f, "priorities should be saved");
        Check(c.Traits == (Trait.Hardy | Trait.Swift) && c.Generation == 3 && c.ColonyName == "Bramble", "the lineage should be saved");
        Check(c.Log.Count == sim.Log.Count && c.QueenCell == sim.QueenCell && c.Seed == 9, "log, queen and seed should be saved");
    }

    private static void SaveRejectsJunk()
    {
        foreach (var junk in new[] { Array.Empty<byte>(), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 } })
        {
            bool refused = false;
            try { Sim.LoadFromBytes(junk); }
            catch (Exception e) when (e is System.IO.InvalidDataException or System.IO.EndOfStreamException) { refused = true; }
            Check(refused, "junk should be refused with a clear error");
        }
        var bytes = Sim.CreateDefault(1).SaveToBytes();
        Array.Resize(ref bytes, bytes.Length / 2);
        bool cut = false;
        try { Sim.LoadFromBytes(bytes); }
        catch (System.IO.EndOfStreamException) { cut = true; }
        Check(cut, "a cut-off save should be refused");
    }

    private static void TraitsWork()
    {
        // One worker digging one cell of clay next to the nest: the trait's own effect.
        float SecondsToDig(Trait t)
        {
            var sim = SmallColony(workers: 1, food: 50);
            sim.Traits = t;
            sim.AutoWeather = false;
            sim.PaintDig(25, 8, 0, true);
            while (sim.CellsDug < 1 && sim.Time < 120) sim.Step();
            return sim.Time;
        }
        float plain = SecondsToDig(Trait.None), diggers = SecondsToDig(Trait.Diggers);
        Check(diggers < plain * 0.9f, $"Diggers should dig a cell sooner: {diggers:F1}s vs {plain:F1}s");
        var s = SmallColony();
        s.Traits = Trait.Fierce;
        var soldier = s.SpawnAnt(s.World.Index(20, 5), Caste.Soldier);
        Check(soldier.Hp > SimConfig.SoldierHp * 1.2f, "Fierce soldiers should be tougher");
        s.Traits = Trait.Hardy;
        Check(s.WinterRate < SimConfig.WinterAppetite, "Hardy colonies eat less in winter");
    }

    private static void LineageEarnsTraits()
    {
        var rich = new YearReport { FoodGathered = 3000, CellsDug = 400, SpidersDrivenOff = 4, PeakColony = 300, AntsLost = 10, BroodLost = 0 };
        var e = Lineage.Earned(rich);
        foreach (var t in new[] { Trait.Swift, Trait.WellFed, Trait.Diggers, Trait.Fierce, Trait.Hardy, Trait.Swimmers })
            Check(e.Contains(t), $"a rich year should earn {t}");
        var poor = new YearReport { FoodGathered = 300, CellsDug = 40, SpidersDrivenOff = 0, PeakColony = 50, AntsLost = 30, BroodLost = 9 };
        Check(Lineage.Earned(poor).Count == 0, "a poor year earns nothing");
    }

    private static void LineageDaughters()
    {
        var lin = new Lineage();
        var first = Sim.CreateDefault(1);
        var rec = lin.Found(first);
        var year = new YearReport { FoodGathered = 3000, CellsDug = 400, SpidersDrivenOff = 4, PeakColony = 300, AntsLost = 10 };
        var ds = lin.Daughters(rec.Id, year, 5);
        Check(ds.Count == 3, $"three daughters to choose from, got {ds.Count}");
        Check(ds.Select(d => d.NewTrait).Distinct().Count() == 3, "each with a different trait");
        Check(ds.Select(d => d.Name).Distinct().Count() == 3, "and a different name");

        // Four generations: the oldest trait falls away after three.
        int id = rec.Id;
        Sim sim = first;
        var order = new[] { Trait.Swift, Trait.Diggers, Trait.Fierce, Trait.Hardy };
        foreach (var t in order)
        {
            var d = new Daughter("x" + t, t, Trait.None);
            (sim, id) = lin.Follow(id, d, 10 + (int)t);
        }
        Check(sim.Generation == 5, $"generation 5, got {sim.Generation}");
        Check(lin.TraitOrder[id].Count == 3 && lin.TraitOrder[id][0] == Trait.Hardy && !lin.TraitOrder[id].Contains(Trait.Swift),
            "the newest three traits are kept");
        Check(lin.Find(rec.Id)!.Fate.Contains("daughter"), "the mother's fate records the daughter");
        Check(sim.LineageId == id && sim.Founding == FoundingStage.Landing && sim.Ants.Count == 1, "a founding queen in a new garden, linked to her record");
    }

    private static void LineageJson()
    {
        var lin = new Lineage();
        var sim = Sim.CreateDefault(2);
        var rec = lin.Found(sim);
        lin.Follow(rec.Id, new Daughter("Clover", Trait.Hardy, Trait.Hardy), 3);
        lin.Update(rec.Id, sim, "Gone");
        var back = Lineage.FromJson(lin.ToJson());
        Check(back.Colonies.Count == 2 && back.Colonies[1].Name == "Clover" && back.Colonies[1].Traits == Trait.Hardy, "colonies kept");
        Check(back.TraitOrder[2].SequenceEqual(new[] { Trait.Hardy }), "trait order kept");
        Check(back.Tree().Select(x => x.Depth).SequenceEqual(new[] { 0, 1 }), "the tree has the daughter under her mother");
        Check(Lineage.FromJson("not json").Colonies.Count == 0, "a broken file gives an empty lineage");
    }

    private static void TutorialPlaysThrough()
    {
        var sim = Tutorial.NewColony(11);
        var tut = new Tutorial(sim);
        Check(tut.Active && tut.Index == 0 && sim.Founding == FoundingStage.Landing, "the tutorial starts with the queen landing");
        Check(sim.NextRainIn > 10_000, "rain is held back");
        bool planned = false;
        void Steps(float seconds)
        {
            for (int t = 0; t < (int)(seconds / SimConfig.TickSeconds); t++)
            {
                sim.Step();
                tut.Update();
                if (!planned && sim.Founding == FoundingStage.None) { planned = true; Plans.AfterFounding(sim); }
            }
        }
        tut.Advance();                       // welcome
        for (int guard = 0; guard < 30 && tut.Index < 3; guard++) Steps(20);
        Check(tut.Index == 3 && sim.Founding == FoundingStage.None, $"the founding steps finish when the colony is born, at {tut.Index}");
        for (int guard = 0; guard < 80 && tut.Index < 6; guard++) Steps(30);
        Check(tut.Index == 6, $"dig, store and nursery steps should be done, at {tut.Index}: {tut.Current?.Title}");
        for (int x = 60; x < 72; x++) sim.PaintTrail(x, 0);
        Steps(1);
        Check(tut.Index == 7, "the trail step should be done");
        tut.Advance();                       // priorities
        Check(sim.NextRainIn <= 20, "the rain lesson brings the rain");
        for (int guard = 0; guard < 20 && tut.Index == 8; guard++) Steps(15);
        Check(tut.Index == 9, "the rain step finishes when the rain has passed");
        tut.Advance();
        Check(!tut.Active && sim.TutorialStep == -1, "the tutorial ends");
        Check(sim.NextRainIn <= SimConfig.RainMaxGapSeconds * 1.5f, "the weather comes back");
        Check(sim.GameOver == null, $"the colony is fine: {sim.GameOver}");
    }

    private static void FoundingWorks()
    {
        var sim = Sim.CreateFounding(3);
        Check(sim.Ants.Count == 1 && sim.Founding == FoundingStage.Landing, "one winged queen, landing");
        float landed = -1, sealed_ = -1, born = -1;
        while (sim.Time < 600 && born < 0)
        {
            sim.Step();
            if (landed < 0 && sim.Founding == FoundingStage.Digging) landed = sim.Time;
            if (sealed_ < 0 && sim.Founding == FoundingStage.Sealed) sealed_ = sim.Time;
            if (born < 0 && sim.Founding == FoundingStage.None) born = sim.Time;
        }
        Check(landed > 0 && landed <= SimConfig.LandingSeconds + 1, $"she lands in a few seconds ({landed:F0}s)");
        Check(sealed_ > 0 && sealed_ < 200, $"she seals herself in within about three minutes ({sealed_:F0}s)");
        Check(born > 0 && born < 360, $"the first workers hatch within six minutes ({born:F0}s)");
        Run(sim, 5);
        Check(sim.QueenAlive && sim.GameOver == null, "the queen lives");
        Check(sim.FounderId == -1 && sim.Ants.All(a => a.Caste == Caste.Worker), "she is the colony's queen now; all the first brood are workers");
        Check(sim.World.Rooms[sim.QueenCell] == Room.Nursery, "she rests in her nursery");
        Run(sim, 120);
        Check(sim.Workers >= 6, $"the whole first clutch hatches ({sim.Workers} workers)");
    }

    private static void FoundingFallbackChamber()
    {
        var sim = Sim.CreateFounding(4);
        int ex = SimConfig.Width / 2;
        for (int y = 10; y <= 14; y++)
        for (int x = ex - 3; x <= ex + 2; x++) sim.Cancel(x, y, 0);   // no chamber, only the shaft
        Run(sim, 240);
        Check(sim.Founding is FoundingStage.Sealed or FoundingStage.None, $"she seals herself in anyway ({sim.Founding})");
        Check(sim.World.CountRoomCells(Room.Nursery) > 0, "she made a nursery where she was");
    }

    private static void FoundingSaves()
    {
        var sim = Sim.CreateFounding(6);
        Run(sim, 60);
        Check(sim.Founding == FoundingStage.Digging, "still digging after a minute");
        var copy = Sim.LoadFromBytes(sim.SaveToBytes());
        Check(copy.Founding == FoundingStage.Digging && copy.FounderId == sim.FounderId, "the founding is saved");
        Run(sim, 300);
        Run(copy, 300);
        Check(sim.SaveToBytes().AsSpan().SequenceEqual(copy.SaveToBytes()), "the loaded founding plays on exactly the same");
    }

    private static void JournalProgress()
    {
        var sim = Sim.CreateFounding(2);
        bool planned = false;
        var announced = new List<string>();
        for (int t = 0; t < (int)(sim.YearLength / SimConfig.TickSeconds) + 600; t++)
        {
            sim.Step();
            if (!planned && sim.Founding == FoundingStage.None) { planned = true; Plans.AfterFounding(sim); }
            foreach (var m in sim.NewMilestones) announced.Add(m.Title);
            sim.NewMilestones.Clear();
        }
        int n = Journal.Count(sim);
        Check(n >= 9, $"a decent first year reaches most milestones ({n}: {string.Join(", ", announced)})");
        Check(announced.Count == n && announced[0] == "The colony is born", $"each milestone is announced once, the founding first ({n}: {string.Join(", ", announced)})");
        var next = Journal.Next(sim);
        Check(next == null || !Journal.Has(sim, next), "the next goal is one not yet reached");
        Check(Sim.LoadFromBytes(sim.SaveToBytes()).Milestones == sim.Milestones, "milestones are saved");
        var progress = Lineage.Progress(sim.YearSoFar());
        Check(progress.Count == 6 && progress.All(p => p.Progress >= 0 && p.Progress <= 1), "trait progress for all six traits");
    }

    private static void YearEvents()
    {
        var sim = Sim.CreateDefault(5);
        Plans.GoodNest(sim);
        float warned = -1, broke = -1, windfall = -1;
        int storms = 0;
        bool inStorm = false;
        while (sim.Time < sim.YearLength)
        {
            sim.Step();
            if (sim.StormComing && warned < 0) warned = sim.Time;
            if (sim.InStorm && !inStorm) { storms++; if (broke < 0) broke = sim.Time; }
            inStorm = sim.InStorm;
            if (sim.WindfallX >= 0 && windfall < 0) windfall = sim.Time;
        }
        Check(storms == 1, $"one storm a year, got {storms}");
        Check(warned > 0 && broke - warned >= SimConfig.StormWarningSeconds - 1, $"the storm is announced a minute ahead ({warned:F0}s, {broke:F0}s)");
        Check(broke < sim.SeasonLength * 1.5f, "the storm comes by mid-summer");
        Check(windfall >= sim.SeasonLength && windfall < sim.SeasonLength * 2, $"the windfall lands in summer ({windfall:F0}s)");
        Check(sim.Log.Count(l => l.Text.StartsWith("A picnic crumb")) <= 1, "one windfall a year");
    }

    private static void DefaultColonyRuns()
    {
        var sim = Sim.CreateDefault(7);
        sim.PaintDig(70, 13, 1, true);
        for (int x = 62; x < 75; x++) sim.PaintDig(x, 13, 0, true);
        Run(sim, 600);
        Check(sim.Ants.Count > 0, "the colony should survive ten minutes");
        Check(sim.FoodGathered > 0, "food should be gathered");
        Check(sim.CellsDug > 5, $"digging should happen, dug {sim.CellsDug}");
        Check(!float.IsNaN(sim.Food) && sim.World.Water.All(v => !float.IsNaN(v) && v >= 0), "no NaN or negative values");
    }
}
