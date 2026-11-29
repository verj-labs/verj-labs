using System;
using System.Collections.Generic;
using System.Linq;
using Quiverhold.Core;

namespace Quiverhold.Tests;

/// <summary>Tests for the simulation core. Run with tools/test.sh; exit code 0 when all pass.</summary>
public static partial class CoreTests
{
    private static readonly List<(string Name, Action Body)> Tests = new()
    {
        ("map: the hall stands in a clearing with forest, stone, iron and three nests", MapHasResources),
        ("map: every nest can reach the town hall", NestsReachHall),
        ("place: inside territory only, never on rock or water, never on top of another", PlacementRules),
        ("place: cost is checked against goods not yet promised to sites", PlacementCost),
        ("place: a wall line is 4-connected with no diagonal gaps", WallLineConnected),
        ("construction: carriers bring materials, then a builder puts it up", ConstructionCompletes),
        ("workers: towers are crewed first, the rest free as carriers", WorkersCrewTowersFirst),
        ("chain: lumber camp fells trees and the forest shrinks", LumberCampFellsTrees),
        ("chain: wood becomes arrows and arrows reach the tower", WoodBecomesArrowsInTower),
        ("chain: stone becomes shot; ore and logs become bolts", StoneAndIronChains),
        ("logistics: a dry tower is served before a producer's input", DryTowerFirst),
        ("logistics: surplus goes to storage, ammunition to the depot", SurplusToStorage),
        ("tower: fires while it has ammo, then falls silent", TowerRunsDry),
        ("tower: no crew, no fire", NoCrewNoFire),
        ("tower: arrows barely scratch a brute; a ballista bolt pierces a line", ArmorAndPierce),
        ("catapult: splash hurts a crowd but it cannot hit close or flying", CatapultRules),
        ("horde: husks walk the flow field to the nearest building and break it", HuskBreaksBuilding),
        ("horde: goes around a short wall, breaks a long one", WallsDivertOrGetBroken),
        ("horde: a gate lets carriers through and stops the horde", GateRules),
        ("horde: runners hunt carriers; carriers run for shelter", RunnersHuntCarriers),
        ("horde: crows fly over walls", CrowsFlyOverWalls),
        ("food: settlers eat; with food and housing they grow; without, they go hungry", FoodAndGrowth),
        ("waves: the budget grows by day and new types join on their day", WaveComposition),
        ("waves: horn at dusk, the Hollowed burn away at dawn", DuskAndDawn),
        ("blight: creeps from the nests and halves a harvest", BlightHalvesHarvest),
        ("outcome: losing the town hall loses the map", LoseHall),
        ("outcome: surviving the final night wins", WinAtFinalDawn),
        ("demolish: a site refunds what was delivered", DemolishRefunds),
        ("determinism: the same seed gives the same game", SameSeedSameGame),
        ("bot: a plain build order survives Ashen Vale on normal", BotSurvivesNormal),
    };

    public static int Main(string[] args)
    {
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
                if (e is not AssertFailed) Console.WriteLine(e.StackTrace);
            }
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private sealed class AssertFailed : Exception
    {
        public AssertFailed(string m) : base(m) { }
    }

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new AssertFailed(what);
    }

    /// <summary>A sim with plenty of goods so tests are not about the economy unless they say so.</summary>
    private static Sim Rich(int seed = 7)
    {
        var s = new Sim(seed);
        s.Hall.Stock[(int)Good.Log] = 120;
        s.Hall.Stock[(int)Good.Stone] = 120;
        s.Hall.Stock[(int)Good.Food] = 150;
        return s;
    }

    /// <summary>Freeze the clock in the morning so no wave arrives during a test.</summary>
    private static void RunDay(Sim s, float seconds)
    {
        for (int t = 0; t < seconds / Config.Tick; t++)
        {
            if (s.DayTime > Config.NightStart - 2) s.Time -= 60;
            s.Step();
        }
    }

    private static Building Build(Sim s, Kind k, int x, int y)
    {
        var b = s.AddBuilding(k, x, y, built: true);
        return b;
    }

    private static (int X, int Y) Spot(Sim s, Kind k, int x, int y)
    {
        var p = Bot.FindSpot(s, k, x, y);
        Check(p != null, $"no spot for {k} near {x},{y}");
        return p!.Value;
    }
}
