using System;
using System.Linq;
using Quiverhold.Core;

namespace Quiverhold.Tests;

public static partial class CoreTests
{
    // ---------- map and placement ----------

    private static void MapHasResources()
    {
        var s = new Sim(2026);
        var m = s.Map;
        int forest = 0, rock = 0, iron = 0;
        for (int i = 0; i < m.Terrain.Length; i++)
        {
            float d = Paths.Dist(m.X(i), m.Y(i), s.Hall.CX, s.Hall.CY);
            if (m.Terrain[i] == Terrain.Forest && d < 16) forest++;
            if (m.Terrain[i] == Terrain.Rock && d < 14) rock++;
            if (m.Terrain[i] == Terrain.Iron) iron++;
        }
        Check(forest > 30, $"forest near the hall: {forest}");
        Check(rock > 6, $"rock near the hall: {rock}");
        Check(iron > 6, $"iron on the map: {iron}");
        Check(m.Nests.Count == 3, "three nests");
        Check(s.BuildingAt(m.HallX + 1, m.HallY + 1) == s.Hall, "the hall is on the grid");
    }

    private static void NestsReachHall()
    {
        var s = new Sim(2026);
        s.Paths.BuildFlow();
        foreach (var n in s.Map.Nests)
            Check(s.Paths.Flow[s.Map.Index(n.X, n.Y)] < Paths.Unreachable, $"nest {n.Name} cannot reach");
    }

    private static void PlacementRules()
    {
        var s = Rich();
        Check(s.CanPlace(Kind.House, 64, 64) == PlaceError.OutsideTerritory, "far away is outside territory");
        Check(s.CanPlace(Kind.House, s.Map.HallX, s.Map.HallY) == PlaceError.Occupied, "on the hall");
        int rock = Enumerable.Range(0, s.Map.Terrain.Length).First(i =>
            s.Map.Terrain[i] == Terrain.Rock && s.InTerritory(s.Map.X(i), s.Map.Y(i)));
        Check(s.CanPlace(Kind.Palisade, s.Map.X(rock), s.Map.Y(rock)) == PlaceError.Blocked, "on rock");
        var (hx, hy) = Spot(s, Kind.House, 40, 40);
        Check(s.Place(Kind.House, hx, hy) != null, "a house in the open");
        Check(s.CanPlace(Kind.Palisade, hx + 1, hy + 1) == PlaceError.Occupied, "on a site");
        Check(s.CanPlace(Kind.Quarry, 30, 30) == PlaceError.NeedsResource || Bot.FindSpot(s, Kind.Quarry, 30, 30, 2) == null,
            "a quarry with no stone in reach");
    }

    private static void PlacementCost()
    {
        var s = new Sim(2026);                   // 60 logs
        int placed = 0;
        for (int k = 0; k < 6; k++)
        {
            var spot = Bot.FindSpot(s, Kind.ArcherTower, 36 + k * 3, 29);
            if (spot != null && s.Place(Kind.ArcherTower, spot.Value.X, spot.Value.Y) != null) placed++;
        }
        Check(placed == 4, $"60 logs pay for four 14-log towers, placed {placed}");
        Check(s.Uncommitted(Good.Log) == 4, $"4 logs left uncommitted, got {s.Uncommitted(Good.Log)}");
    }

    private static void WallLineConnected()
    {
        foreach (var (x1, y1) in new[] { (7, 3), (-5, 6), (0, -9), (4, 4) })
        {
            var line = Sim.Line(0, 0, x1, y1);
            Check(line[^1] == (x1, y1), "line ends at the end point");
            for (int k = 1; k < line.Count; k++)
                Check(Math.Abs(line[k].X - line[k - 1].X) + Math.Abs(line[k].Y - line[k - 1].Y) == 1, "4-connected step");
        }
    }

    // ---------- economy ----------

    private static void ConstructionCompletes()
    {
        var s = Rich();
        var (x, y) = Spot(s, Kind.House, 40, 40);
        var site = s.Place(Kind.House, x, y)!;
        Check(!site.Built, "starts as a site");
        RunDay(s, 60);
        Check(site.Built, $"built after a minute (delivered {site.Delivered[0]}, progress {site.Progress:0.0})");
        Check(s.Housing == Config.HallHousing + Config.HouseHousing, "a house adds housing");
    }

    private static void WorkersCrewTowersFirst()
    {
        var s = new Sim(2026);                   // 8 settlers, 35% kept free: 3 carriers, 5 workers
        for (int k = 0; k < 3; k++) { var p = Spot(s, Kind.LumberCamp, 25, 30 + k * 4); Build(s, Kind.LumberCamp, p.X, p.Y); }
        var t1 = Build(s, Kind.ArcherTower, Spot(s, Kind.ArcherTower, 35, 27).X, 27);
        var t2 = Build(s, Kind.ArcherTower, Spot(s, Kind.ArcherTower, 40, 28).X, 28);
        s.AssignWorkers();
        Check(t1.Workers == 1 && t2.Workers == 1, "towers crewed");
        Check(s.WorkersAssigned == 5, $"5 workers, got {s.WorkersAssigned}");
        Check(s.CarriersWanted == 3, $"3 carriers, got {s.CarriersWanted}");
    }

    private static void LumberCampFellsTrees()
    {
        var s = Rich();
        var (x, y) = Spot(s, Kind.LumberCamp, 25, 34);
        var camp = Build(s, Kind.LumberCamp, x, y);
        int before = s.ResourceTiles(x, y, camp.Def).Sum(i => s.Map.Amount[i]);
        int logs0 = s.Total(Good.Log);
        RunDay(s, 60);
        int after = s.ResourceTiles(x, y, camp.Def).Sum(i => s.Map.Amount[i]);
        Check(after < before - 6, $"trees felled: {before} -> {after}");
        Check(s.Total(Good.Log) > logs0, "more logs");
    }

    private static void WoodBecomesArrowsInTower()
    {
        var s = new Sim(2026);
        s.Hall.Stock[(int)Good.Arrows] = 0;
        var f = Build(s, Kind.Fletcher, Spot(s, Kind.Fletcher, 30, 38).X, Spot(s, Kind.Fletcher, 30, 38).Y);
        var tp = Spot(s, Kind.ArcherTower, 35, 28);
        var t = Build(s, Kind.ArcherTower, tp.X, tp.Y);
        RunDay(s, 90);
        Check(s.Delivered[(int)Good.Log] > 0, "logs carried to the fletcher");
        Check(t.Stock[(int)Good.Arrows] >= 20, $"arrows in the tower: {t.Stock[(int)Good.Arrows]} (fletcher: {f.Status})");
    }

    private static void StoneAndIronChains()
    {
        var s = Rich();
        s.Hall.Stock[(int)Good.Ore] = 10;
        var a = Spot(s, Kind.Stonecutter, 30, 38);
        Build(s, Kind.Stonecutter, a.X, a.Y);
        var b = Spot(s, Kind.Forge, 40, 40);
        Build(s, Kind.Forge, b.X, b.Y);
        RunDay(s, 120);
        Check(s.Total(Good.Shot) > 0, "shot made");
        Check(s.Total(Good.Bolts) > 0, "bolts made");
    }

    private static void DryTowerFirst()
    {
        var s = Rich();
        var f = Spot(s, Kind.Fletcher, 30, 38);
        Build(s, Kind.Fletcher, f.X, f.Y);
        var tp = Spot(s, Kind.ArcherTower, 35, 28);
        var t = Build(s, Kind.ArcherTower, tp.X, tp.Y);
        s.Settlers = 1;
        for (int k = 0; k < 5; k++) s.Step();
        var c = s.Carriers.Single(cc => !cc.Dead);
        Check(c.Job != null && c.Job.Dest == t && c.Job.Good == Good.Arrows, $"the one carrier serves the dry tower (job to {c.Job?.Dest.Def.Name})");
    }

    private static void SurplusToStorage()
    {
        var s = Rich();
        var f = Spot(s, Kind.Fletcher, 30, 38);
        var fl = Build(s, Kind.Fletcher, f.X, f.Y);
        fl.Stock[(int)Good.Arrows] = 60;
        var dp = Spot(s, Kind.Depot, 36, 30);
        var depot = Build(s, Kind.Depot, dp.X, dp.Y);
        RunDay(s, 40);
        Check(depot.Stock[(int)Good.Arrows] > 0, "arrows went to the depot");
        Check(fl.Stock[(int)Good.Arrows] < 60, "the fletcher was emptied");
    }

    // ---------- towers ----------

    private static Building CrewedTower(Sim s, Kind k, int x, int y, int ammo)
    {
        var p = Spot(s, k, x, y);
        var t = Build(s, k, p.X, p.Y);
        s.Hall.Stock[(int)Good.Arrows] = 0;
        t.Stock[(int)t.Def.Ammo!] = ammo;
        s.AssignWorkers();
        return t;
    }

    private static void TowerRunsDry()
    {
        var s = Rich();
        var t = CrewedTower(s, Kind.ArcherTower, 35, 27, 5);
        s.SpawnEnemy(EnemyKind.Brute, t.CX, t.CY - 5);
        for (int k = 0; k < 80; k++) s.Step();
        Check(s.ArrowsFired == 5, $"fired its 5 arrows, fired {s.ArrowsFired}");
        Check(t.Ammo == 0 && s.DryShots > 0, "then dry");
        Check(s.Alerts.Any(a => a.Text.Contains("out of arrows")), "an alert says so");
    }

    private static void NoCrewNoFire()
    {
        var s = Rich();
        var t = CrewedTower(s, Kind.ArcherTower, 35, 27, 60);
        s.Settlers = 2;                          // both kept free as carriers
        s.AssignWorkers();
        Check(t.Workers == 0, "no crew");
        s.SpawnEnemy(EnemyKind.Brute, t.CX, t.CY - 5);
        for (int k = 0; k < 4; k++) s.Step();
        Check(s.ArrowsFired == 0, "silent without a crew");
    }

    private static void ArmorAndPierce()
    {
        var s = Rich();
        var brute = s.SpawnEnemy(EnemyKind.Brute, 60, 60);
        float hp = brute.Hp;
        s.Damage(brute, 9, brute.Def.Armor);
        Check(Math.Abs(brute.Hp - (hp - 3)) < 0.01f, "an arrow does 3 to a brute");
        var b = CrewedTower(s, Kind.Ballista, 35, 28, 20);
        var line = Enumerable.Range(0, 3).Select(k => s.SpawnEnemy(EnemyKind.Husk, b.CX + 0.2f, b.CY - 4 - k * 1.5f)).ToList();
        for (int k = 0; k < 5; k++) s.Step();
        Check(s.BoltsFired == 1, $"one bolt, fired {s.BoltsFired}");
        Check(line.All(e => e.Dead || e.Hp < e.Def.Hp), "the bolt hit the whole line");
    }

    private static void CatapultRules()
    {
        var s = Rich();
        var c = CrewedTower(s, Kind.Catapult, 35, 28, 12);
        s.SpawnEnemy(EnemyKind.Crow, c.CX + 6, c.CY - 6);
        s.SpawnEnemy(EnemyKind.Husk, c.CX + 2.5f, c.CY);
        for (int k = 0; k < 3; k++) s.Step();
        Check(s.StonesFired == 0, "nothing in reach: one too close, one flying");
        s.Enemies.Clear();
        var crowd = Enumerable.Range(0, 5).Select(k => s.SpawnEnemy(EnemyKind.Brute, c.CX + (k % 3) * 0.4f, c.CY - 10 + (k / 3) * 0.4f)).ToList();
        for (int k = 0; k < 40; k++) s.Step();
        Check(s.StonesFired >= 1, "fired at the crowd");
        Check(crowd.Count(e => e.Hp < e.Def.Hp) >= 3, "one stone hurt several");
    }

    // ---------- the horde ----------

    private static void HuskBreaksBuilding()
    {
        var s = Rich();
        var house = Build(s, Kind.House, 46, 44);
        for (int k = 0; k < 4; k++) s.SpawnEnemy(EnemyKind.Husk, 51.5f + k * 0.3f, 42.5f);
        for (int t = 0; t < 600 && !house.Dead; t++) RunDay(s, Config.Tick);
        Check(house.Dead, $"the house fell (hp {house.Hp})");
        Check(s.Hall.Hp == s.Hall.Def.Hp, "the hall was not the first target");
    }

    private static void WallsDivertOrGetBroken()
    {
        // A short wall: they walk round it.
        var s = Rich();
        var house = Build(s, Kind.House, 46, 44);
        for (int x = 46; x <= 48; x++) Build(s, Kind.Palisade, x, 47);
        s.SpawnEnemy(EnemyKind.Husk, 47.5f, 52);
        RunDay(s, 30);
        var walls = s.Buildings.Where(b => b.Kind == Kind.Palisade).ToList();
        Check(walls.All(w => w.Hp == w.Def.Hp), "the short wall was not attacked");
        Check(house.Hp < house.Def.Hp, "the house was reached round the wall");

        // A closed ring: they must break through.
        var s2 = Rich();
        var h2 = Build(s2, Kind.House, 46, 44);
        for (int x = 45; x <= 48; x++) { Build(s2, Kind.Palisade, x, 43); Build(s2, Kind.Palisade, x, 46); }
        Build(s2, Kind.Palisade, 45, 44); Build(s2, Kind.Palisade, 45, 45);
        Build(s2, Kind.Palisade, 48, 44); Build(s2, Kind.Palisade, 48, 45);
        s2.SpawnEnemy(EnemyKind.Husk, 47f, 51);
        RunDay(s2, 20);
        Check(s2.Buildings.Any(b => b.Def.IsWall && b.Hp < b.Def.Hp) || s2.Score.BuildingsLost > 0, "the ring was attacked");
    }

    private static void GateRules()
    {
        var s = Rich();
        var g = Build(s, Kind.Gate, 44, 44);
        int i = s.Map.Index(44, 44);
        Check(s.Paths.Walkable(i), "carriers walk through a gate");
        Check(s.Paths.HordeCost(i) > 4, "the horde must break it");
        var w = Build(s, Kind.Palisade, 45, 44);
        Check(!s.Paths.Walkable(s.Map.Index(45, 44)), "carriers cannot walk through a palisade");
    }

    private static void RunnersHuntCarriers()
    {
        var s = Rich();
        for (int k = 0; k < 6; k++) s.Step();
        var c = s.Carriers.First(cc => !cc.Dead);
        var r = s.SpawnEnemy(EnemyKind.Runner, c.X + 5, c.Y + 0.5f);
        float d0 = Paths.Dist(r.X, r.Y, c.X, c.Y);
        for (int k = 0; k < 8; k++) s.Step();
        Check(c.Dead || Paths.Dist(r.X, r.Y, c.X, c.Y) < d0 - 1, "the runner closed in");
        for (int k = 0; k < 40; k++) s.Step();
        Check(s.Carriers.Any(cc => cc.State is CarrierState.Fleeing or CarrierState.Sheltered) || s.Score.SettlersLost > 0, "carriers ran");
    }

    private static void CrowsFlyOverWalls()
    {
        var s = Rich();
        for (int x = 25; x <= 46; x++) Build(s, Kind.Palisade, x, 24);
        var crow = s.SpawnEnemy(EnemyKind.Crow, 35.5f, 20);
        for (int k = 0; k < 40; k++) s.Step();
        Check(crow.Dead || crow.Y > 25, $"the crow crossed the wall (y {crow.Y:0.0})");
    }

    // ---------- food, waves, blight ----------

    private static void FoodAndGrowth()
    {
        var s = Rich();
        RunDay(s, 120);
        Check(s.Settlers > Config.StartSettlers, $"grew to {s.Settlers}");
        var h = new Sim(2026);
        h.Hall.Stock[(int)Good.Food] = 0;
        RunDay(h, 75);
        Check(h.Hungry, "hungry without food");
        Check(h.Settlers == Config.StartSettlers, "no growth while hungry");
    }

    private static void WaveComposition()
    {
        var s = new Sim(2026);
        var d1 = s.Composition(1, false);
        Check(d1.All(k => k == EnemyKind.Husk) && d1.Count == 5, $"day 1 is five husks, got {d1.Count}");
        Check(s.Composition(2, false).Contains(EnemyKind.Runner), "runners on day 2");
        Check(!s.Composition(3, false).Contains(EnemyKind.Brute), "no brutes on day 3");
        Check(s.Composition(4, false).Contains(EnemyKind.Brute), "brutes on day 4");
        Check(s.Composition(5, false).Contains(EnemyKind.Crow), "crows on day 5");
        Check(s.Composition(6, false).Contains(EnemyKind.Wallbreaker), "wallbreakers on day 6");
        int prev = 0;
        for (int d = 1; d <= 7; d++)
        {
            int cost = s.Composition(d, false).Sum(k => Defs.Of(k).Cost);
            Check(cost > prev, "the budget grows");
            prev = cost;
        }
        Check(s.Composition(8, true).Count > s.Composition(8, false).Count * 2, "the final siege is much bigger");
        var easy = new Sim(2026, Difficulty.Easy);
        var hard = new Sim(2026, Difficulty.Hard);
        Check(easy.Composition(5, false).Count < hard.Composition(5, false).Count, "difficulty scales the horde");
    }

    private static void DuskAndDawn()
    {
        var s = Rich();
        s.Time = Config.NightStart - 1;
        for (int k = 0; k < 40; k++) s.Step();
        Check(s.WavesStarted == 1 && s.IsNight, "the horn at dusk");
        s.Run(14);
        Check(s.Enemies.Count > 0, "the wave set out");
        s.Time = Config.DayLength - 0.3f;
        for (int k = 0; k < 5; k++) s.Step();
        Check(s.Day == 2 && s.Enemies.Count == 0, "gone at dawn");
        Check(s.Outcome == Outcome.Playing, "still playing");
    }

    private static void BlightHalvesHarvest()
    {
        var s = Rich();
        var farm = Build(s, Kind.Farm, Spot(s, Kind.Farm, 34, 43).X, Spot(s, Kind.Farm, 34, 43).Y);
        float clean = s.YieldAt(farm);
        for (int y = farm.Y; y < farm.Y + 3; y++)
        for (int x = farm.X; x < farm.X + 3; x++) s.Map.Blight[s.Map.Index(x, y)] = 1;
        Check(Math.Abs(s.YieldAt(farm) - clean * 0.5f) < 0.01f, "blight halves the yield");

        var b = new Sim(2026);
        b.Time = Config.DayLength * 3 + 10;
        for (int k = 0; k < 25; k++) b.Step();
        var north = b.Map.Nests[0];
        Check(b.Map.Blight[b.Map.Index(north.X, north.Y + 4)] > 0.9f, "blighted next to the nest");
        Check(b.Map.Blight[b.Map.Index(b.Map.HallX, b.Map.HallY)] == 0, "the hall is clean");
    }

    // ---------- outcome ----------

    private static void LoseHall()
    {
        var s = Rich();
        s.Hall.Hp = 5;
        s.SpawnEnemy(EnemyKind.Brute, s.Hall.X - 0.6f, s.Hall.CY);
        RunDay(s, 5);
        Check(s.Outcome == Outcome.Defeat, "defeat");
    }

    private static void WinAtFinalDawn()
    {
        var s = new Sim(2026, Difficulty.Normal, days: 2);
        s.Time = Config.DayLength * 2 - 0.5f;
        for (int k = 0; k < 10; k++) s.Step();
        Check(s.Outcome == Outcome.Victory, $"victory at dawn, got {s.Outcome}");
        Check(s.Score.DaysSurvived == 2 && s.Score.Total > 0, "a score");
    }

    private static void DemolishRefunds()
    {
        var s = new Sim(2026);
        var (x, y) = Spot(s, Kind.House, 40, 40);
        var site = s.Place(Kind.House, x, y)!;
        Check(s.Uncommitted(Good.Log) == 50, "10 logs promised");
        s.Hall.Stock[0] -= 6;
        site.Delivered[0] = 6;
        s.Demolish(site);
        Check(s.Hall.Stock[0] == 60, "delivered logs come back");
        Check(s.BuildingAt(x, y) == null, "the tiles are free");
    }

    private static void SameSeedSameGame()
    {
        string Run()
        {
            var s = new Sim(3);
            var bot = new Bot(s);
            for (int t = 0; t < 2600; t++) { bot.Update(Config.Tick); s.Step(); }
            return $"{s.Settlers} {s.Total(Good.Log)} {s.Total(Good.Arrows, true)} {s.Buildings.Count} {s.Score.Kills} " +
                   $"{s.Carriers.Sum(c => c.X + c.Y):0.000} {s.Enemies.Sum(e => e.X):0.000}";
        }
        string a = Run(), b = Run();
        Check(a == b, $"{a} != {b}");
    }

    private static void BotSurvivesNormal()
    {
        var s = new Sim(2026);
        var bot = new Bot(s);
        int lastDay = 0;
        while (s.Outcome == Outcome.Playing && s.Time < Config.DayLength * (s.Days + 1))
        {
            bot.Update(Config.Tick);
            s.Step();
            if (s.Day != lastDay || (s.IsNight && s.DayTime < Config.NightStart + Config.Tick))
            {
                lastDay = s.Day;
                Report(s, bot);
            }
        }
        Report(s, bot);
        Check(s.Outcome == Outcome.Victory, $"outcome {s.Outcome}: {s.OutcomeReason}");
    }

    private static void Report(Sim s, Bot bot)
    {
        var towers = s.Buildings.Where(b => b.Def.Ammo != null && b.Built).ToList();
        Console.WriteLine(
            $"        day {s.Day} {(s.IsNight ? "night" : "dawn ")} t={s.Time,6:0} settlers {s.Settlers,2}/{s.Housing,-2} carriers {s.Carriers.Count,2} " +
            $"logs {s.Total(Good.Log),3} stone {s.Total(Good.Stone),3} food {s.Total(Good.Food),3} arrows {s.Total(Good.Arrows, true),4} " +
            $"shot {s.Total(Good.Shot, true),3} bolts {s.Total(Good.Bolts, true),3} | towers {towers.Count} dry {towers.Count(t => t.Ammo == 0)} " +
            $"| kills {s.Score.Kills,3} lost {s.Score.SettlersLost}/{s.Score.BuildingsLost} enemies {s.Enemies.Count,3} | placed {bot.Placed} hall {s.Hall.Hp:0}");
    }
}
