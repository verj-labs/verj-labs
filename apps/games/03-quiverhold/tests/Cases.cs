using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Quiverhold.Core;

namespace Quiverhold.Tests;

public static partial class T
{
    public static IEnumerable<(string Name, Action Body)> All() => new (string, Action)[]
    {
        ("content: the medieval pack loads and every reference resolves", PackLoads),
        ("content: a broken reference is reported with where it is", ValidationCatchesErrors),
        ("content: a second theme (neon) runs on the same engine: bullets from scrap", NeonPackPlays),
        ("map: every map has a valid landing, reachable nests, wood and stone in reach", EveryMapIsPlayable),
        ("landing: the clock waits until the hall is placed, never next to a nest", Landing),
        ("place: territory, rock, occupied, unexplored, locked, disabled and limits", PlacementRules),
        ("place: costs check uncommitted goods; gold is paid at once", CostsAndGold),
        ("construction: carriers bring materials, then a builder puts it up", ConstructionCompletes),
        ("workers: towers are crewed first, the rest free as carriers", WorkersCrewTowersFirst),
        ("forest: camps fell grown trees, foresters plant saplings that grow back", ForestCycle),
        ("chain: logs become arrows and arrows reach the tower", ArrowsReachTower),
        ("chain: arrows and pitch become fire arrows; towers prefer them and enemies burn", FireArrows),
        ("chain: ore, charcoal, iron, bolts", IronChain),
        ("food: fisheries and foragers never use up their source", RenewableFood),
        ("logistics: a dry tower is served before a workshop", DryTowerFirst),
        ("logistics: ammunition goes to the depot first", AmmoToDepot),
        ("carts: a stable's carts carry four loads along roads", CartsOnRoads),
        ("market: sells surplus for gold and buys what is short", MarketTrades),
        ("tower: fires while it has ammo, then falls silent and says so", TowerRunsDry),
        ("tower: no crew, no fire", NoCrewNoFire),
        ("tower: armour blunts arrows; a piercing bolt hits a line", ArmorAndPierce),
        ("tower: catapult splash; cannot hit close or flying", CatapultRules),
        ("tower: the pitch cauldron sets everything below it alight", CauldronBurns),
        ("upgrade: goods are carried, a builder fits it, the tower reaches further", TowerUpgrade),
        ("horde: husks follow the flow field to the nearest building and break it", HuskBreaksBuilding),
        ("horde: goes around a short wall, breaks through a closed ring", WallsDivertOrBreak),
        ("horde: a gate lets carriers through and stops the horde", GateRules),
        ("horde: runners hunt carriers; carriers run for shelter", RunnersHuntCarriers),
        ("horde: crows fly over walls", CrowsFlyOverWalls),
        ("horde: gnawers go for stores and eat them", GnawersEatStores),
        ("people: settlers eat and grow; without food they go hungry", FoodAndGrowth),
        ("gold: taxes at dawn and bounties for kills", IncomeAndBounty),
        ("waves: the budget grows and new types join on their day", WaveComposition),
        ("waves: horn at dusk, the horde burns away at dawn", DuskAndDawn),
        ("waves: an endless map never ends and has a boss every tenth night", EndlessNeverEnds),
        ("outcome: losing the hall loses; surviving the final night wins", WinAndLose),
        ("blight: creeps from the nests and halves a harvest", BlightHalvesHarvest),
        ("fog: buildings reveal around them; a watchtower sees far and warns", FogAndWatchtower),
        ("tutorial: objectives advance as the player does each step", TutorialObjectives),
        ("doctrines and difficulty change numbers through modifiers", ModifiersWork),
        ("profile: winning opens maps, unlocks rewards and earns achievements", ProfileProgress),
        ("demolish: a site refunds what was delivered", DemolishRefunds),
        ("save: a loaded game continues exactly like the original", SaveLoadRoundTrip),
        ("determinism: the same seed gives the same game", SameSeedSameGame),
        ("performance: 2,000 enemies step in budget", Benchmark),
        ("bot: a plain player wins Ashen Vale on Normal", BotWinsAshenVale),
        ("bot: a plain player on every campaign map (Easy)", BotOnEveryMap),
    };

    // ---------- content ----------

    private static void PackLoads()
    {
        var c = Pack();
        Check(c.Validate().Count == 0, string.Join("; ", c.Validate()));
        Check(c.Maps.Count >= 10, $"maps: {c.Maps.Count}");
        Check(c.Maps.Count(m => m.Kind == "campaign") >= 5, "five or more campaign maps");
        Check(c.Maps.Any(m => m.Kind == "tutorial") && c.Maps.Any(m => m.Kind == "endless") && c.Maps.Count(m => m.Kind == "challenge") >= 3, "tutorial, endless, challenges");
        Check(c.Buildings.Any(b => b.Planter != null), "a forester");
        Check(c.Buildings.Any(b => b.Market != null) && c.Buildings.Any(b => b.Carts > 0), "market and stable");
        Check(c.Currency?.Id == "gold", "gold is the currency");
    }

    private static void ValidationCatchesErrors()
    {
        try
        {
            PackWith("buildings.json", t => t.Replace("\"out\": { \"arrows\": 10 }", "\"out\": { \"arrowz\": 10 }"));
            Check(false, "loaded a broken pack");
        }
        catch (ContentException e)
        {
            Check(e.Message.Contains("arrowz") && e.Message.Contains("fletcher"), e.Message);
        }
    }

    private static void NeonPackPlays()
    {
        var c = Pack("neon");
        Check(c.Pack.Title != Pack().Pack.Title, "its own name");
        var s = New(c.Pack.DefaultMap, pack: "neon");
        var bot = new Bot(s);
        for (int t = 0; t < Config.DayLength * 2.5f / Config.Tick && s.Outcome == Outcome.Playing; t++) { bot.Update(Config.Tick); s.Step(); }
        Check(s.StatOf("made.bullets") > 0, "bullets were made from scrap");
        Check(s.StatOf("kills") > 0, $"turrets killed (kills {s.StatOf("kills")})");
        Check(s.Outcome != Outcome.Defeat, "survived two nights");
    }

    // ---------- maps and placing ----------

    private static void EveryMapIsPlayable()
    {
        foreach (var m in Pack().Maps)
        {
            var land = New(m.Id, landing: true);
            Check(land.CanPlace(land.C.Hall, m.HallX, m.HallY) == PlaceError.None, $"{m.Id}: landing spot ({land.CanPlace(land.C.Hall, m.HallX, m.HallY)})");
            var s = New(m.Id);
            for (int k = 0; k < 4; k++) s.Step();
            foreach (var n in s.Map.Nests)
                Check(s.Paths.Flow()[s.Map.Index(n.X, n.Y)] < Paths.Unreachable, $"{m.Id}: nest {n.Name} cannot reach the settlement");
            Check(Bot.FindSpot(s, "lumber_camp", s.Map.HallX, s.Map.HallY, 14) != null, $"{m.Id}: no forest in reach");
            Check(s.ResourceTiles(s.Hall.X, s.Hall.Y, 3, "rock", 18, 1).Count > 0, $"{m.Id}: no stone within 18 tiles");
        }
    }

    private static void Landing()
    {
        var s = New(landing: true);
        Check(s.Phase == Phase.Landing && s.HallOrNull == null, "landing first");
        s.Step();
        Check(s.Time == 0, "the clock waits");
        var nest = s.Map.Nests[0];
        Check(s.CanPlace(s.C.Hall, nest.X, nest.Y + 6) == PlaceError.TooCloseToNest, "not next to a nest");
        Check(s.CanPlace(B(s, "house"), 30, 30) == PlaceError.NotNow, "nothing else before the hall");
        Check(s.PlaceHall(s.Def.HallX, s.Def.HallY), "the hall lands");
        s.Run(1);
        Check(s.Phase == Phase.Playing && s.Time > 0 && s.Carriers.Count > 0, "and the game starts");
    }

    private static void PlacementRules()
    {
        var s = Rich();
        Check(s.CanPlace(B(s, "house"), 64, 64) == PlaceError.OutsideTerritory, "outside territory");
        Check(s.CanPlace(B(s, "house"), s.Map.HallX, s.Map.HallY) == PlaceError.Occupied, "on the hall");
        int rock = Enumerable.Range(0, s.Map.Res.Length).First(i => s.Map.ResAt(i)?.Id == "rock" && s.InTerritory(s.Map.X(i), s.Map.Y(i)));
        Check(s.CanPlace(B(s, "palisade"), s.Map.X(rock), s.Map.Y(rock)) == PlaceError.Blocked, "on rock");
        var (hx, hy) = Spot(s, "house", 40, 40);
        s.Map.Seen[s.Map.Index(hx, hy)] = false;
        var fogged = New(fog: true);
        int far = fogged.Map.Index(fogged.Map.HallX + 12, fogged.Map.HallY);
        fogged.Map.Seen[far] = false;
        Check(fogged.CanPlace(B(fogged, "palisade"), fogged.Map.X(far), fogged.Map.Y(far)) is PlaceError.Unexplored or PlaceError.Blocked, "unexplored");
        var locked = New(unlocked: new HashSet<string>());
        var (sx, sy) = Spot(s, "house", 38, 40);
        Check(locked.CanPlace(B(locked, "stable"), sx, sy) == PlaceError.Locked, "the stable is locked until earned");
        Check(locked.CanPlace(B(locked, "house"), sx, sy, checkCost: false) == PlaceError.None, "a house is not");
        var arrows = New("arrows_only");
        Check(arrows.CanPlace(B(arrows, "catapult"), sx, sy) == PlaceError.Disabled, "catapults are off in Arrows Only");
        var one = New("one_depot");
        one.Hall.Stock[G(one, "log")] = 120; one.Hall.Stock[G(one, "stone")] = 120;
        var (dx, dy) = Spot(one, "depot", 38, 30);
        var (dx2, dy2) = Spot(one, "depot", 32, 42);
        Check(one.Place(B(one, "depot"), dx, dy) != null, "one depot");
        Check(one.CanPlace(B(one, "depot"), dx2, dy2) == PlaceError.LimitReached, "not two");
    }

    private static void CostsAndGold()
    {
        var s = New();                               // 60 logs, 50 gold
        int placed = 0;
        for (int k = 0; k < 6; k++)
        {
            var spot = Bot.FindSpot(s, "archer_tower", 36 + k * 3, 29);
            if (spot != null && s.Place(B(s, "archer_tower"), spot.Value.X, spot.Value.Y) != null) placed++;
        }
        Check(placed == 4, $"60 logs pay for four 14-log towers, placed {placed}");
        Check(s.Uncommitted(G(s, "log")) == 4, $"4 logs left uncommitted, got {s.Uncommitted(G(s, "log"))}");
        var r = Rich();
        float gold = r.Treasury;
        var (x, y) = Spot(r, "stable", 40, 40);
        Check(r.Place(B(r, "stable"), x, y) != null, "a stable");
        Check(MathF.Abs(r.Treasury - (gold - 30)) < 0.01f, $"30 gold paid at once: {gold} -> {r.Treasury}");
    }

    // ---------- economy ----------

    private static void ConstructionCompletes()
    {
        var s = Rich();
        var (x, y) = Spot(s, "house", 40, 40);
        var site = s.Place(B(s, "house"), x, y)!;
        Check(!site.Built && site.HasOrder, "a site with a work order");
        int housing = s.Housing;
        RunDay(s, 60);
        Check(site.Built && !site.HasOrder, $"built after a minute (delivered {site.OrderDelivered.Sum()}, progress {site.Progress:0.0})");
        Check(s.Housing == housing + 5, "a house adds housing");
    }

    private static void WorkersCrewTowersFirst()
    {
        var s = New();                               // 8 settlers: 3 kept free, 5 work
        for (int k = 0; k < 3; k++) BuildNear(s, "lumber_camp", 25, 30 + k * 4);
        var t1 = BuildNear(s, "archer_tower", 35, 27);
        var t2 = BuildNear(s, "archer_tower", 40, 28);
        s.AssignWorkers();
        Check(t1.Workers == 1 && t2.Workers == 1, "towers crewed");
        Check(s.WorkersAssigned == 5 && s.CarriersWanted == 3, $"5 workers, 3 carriers (got {s.WorkersAssigned}, {s.CarriersWanted})");
    }

    private static void ForestCycle()
    {
        var s = Rich();
        s.Hall.Stock[G(s, "log")] = 20;
        var camp = BuildNear(s, "lumber_camp", 25, 34);
        var tiles = s.ResourceTiles(camp.X, camp.Y, 2, "forest", 6, 1);
        int before = tiles.Sum(i => s.Map.Amount[i]);
        int logs = s.Total("log");
        RunDay(s, 60);
        Check(s.ResourceTiles(camp.X, camp.Y, 2, "forest", 6, 1).Sum(i => s.Map.Amount[i]) < before - 6, "trees felled");
        Check(s.Total("log") > logs, "more logs");
        var forester = BuildNear(s, "forester", (int)camp.CX + 3, (int)camp.CY + 3);
        RunDay(s, 60);
        Check(s.StatOf("planted") >= 5, $"saplings planted: {s.StatOf("planted")}");
        int young = Enumerable.Range(0, s.Map.Res.Length).Count(i => s.Map.ResAt(i)?.Id == "forest" && s.Map.Amount[i] < 6);
        int grownBefore = Enumerable.Range(0, s.Map.Res.Length).Where(i => s.Map.ResAt(i)?.Id == "forest").Sum(i => s.Map.Amount[i]);
        camp.Paused = true;
        RunDay(s, 60);
        int grownAfter = Enumerable.Range(0, s.Map.Res.Length).Where(i => s.Map.ResAt(i)?.Id == "forest").Sum(i => s.Map.Amount[i]);
        Check(young > 0 && grownAfter > grownBefore, $"young trees grow ({grownBefore} -> {grownAfter})");
        _ = forester;
    }

    private static void ArrowsReachTower()
    {
        var s = New();
        s.Hall.Stock[G(s, "arrows")] = 0;
        BuildNear(s, "fletcher", 30, 38);
        var t = BuildNear(s, "archer_tower", 35, 28);
        RunDay(s, 90);
        Check(t.Stock[G(s, "arrows")] >= 20, $"arrows in the tower: {t.Stock[G(s, "arrows")]}");
        Check(s.StatOf("made.arrows") >= 10, "arrows were made");
    }

    private static void FireArrows()
    {
        var s = Rich();
        s.Hall.Stock[G(s, "fire_arrows")] = 0;
        var f = BuildNear(s, "fletcher", 30, 38);
        s.SetRecipe(f, 1);
        RunDay(s, 60);
        Check(s.StatOf("made.fire_arrows") >= 10, "fire arrows made from arrows and pitch");
        var t = Crewed(s, "archer_tower", 35, 27, 10);
        t.Stock[G(s, "fire_arrows")] = 5;
        var e = s.SpawnEnemy("brute", t.CX, t.CY - 5);
        for (int k = 0; k < 15; k++) s.Step();
        Check(t.Stock[G(s, "fire_arrows")] < 5 && t.Stock[G(s, "arrows")] == 10, "fire arrows are fired first");
        Check(e.BurnTime > 0 || e.Dead, "the target burns");
    }

    private static void IronChain()
    {
        var s = Rich();
        s.Hall.Stock[G(s, "ore")] = 20;
        BuildNear(s, "charcoal_kiln", 30, 40);
        BuildNear(s, "smelter", 40, 40);
        BuildNear(s, "blacksmith", 40, 30);
        RunDay(s, 150);
        Check(s.StatOf("made.charcoal") > 0, "charcoal");
        Check(s.StatOf("made.iron") > 0, "iron");
        Check(s.StatOf("made.bolts") > 0, $"bolts (iron {s.Total("iron")})");
    }

    private static void RenewableFood()
    {
        var s = Rich();
        int water = Enumerable.Range(0, s.Map.Res.Length).First(i => s.Map.ResAt(i)?.Id == "water");
        Building? fish = null;
        for (int dy = -4; dy <= 3 && fish == null; dy++)
        for (int dx = -4; dx <= 3 && fish == null; dx++)
        {
            int fx = s.Map.X(water) + dx, fy = s.Map.Y(water) + dy;
            bool open = true;
            for (int k = 0; k < 4; k++)
            {
                int i = s.Map.Index(fx + k % 2, fy + k / 2);
                if (s.Map.Res[i] >= 0 || s.Map.BuildingAt[i] >= 0) open = false;
            }
            if (open && s.ResourceTiles(fx, fy, 2, "water", 4, 1).Count > 3) fish = Build(s, "fishery", fx, fy);
        }
        Check(fish != null, "a spot by the water");
        var forager = BuildNear(s, "forager", 26, 36);
        int forest = s.ResourceTiles(forager.X, forager.Y, 2, "forest", 5, 1).Sum(i => s.Map.Amount[i]);
        RunDay(s, 60);
        Check(s.StatOf("made.fish") > 0, "fish caught");
        Check(s.StatOf("made.food") > 0, "food foraged");
        Check(s.ResourceTiles(forager.X, forager.Y, 2, "forest", 5, 1).Sum(i => s.Map.Amount[i]) >= forest, "the forest was not felled");
        Check(s.Map.ResAt(water)?.Id == "water", "the water is still there");
        _ = fish;
    }

    // ---------- logistics ----------

    private static void DryTowerFirst()
    {
        var s = Rich();
        BuildNear(s, "fletcher", 30, 38);
        var t = BuildNear(s, "archer_tower", 35, 28);
        s.Settlers = 1;
        for (int k = 0; k < 5; k++) s.Step();
        var c = s.Carriers.Single(cc => !cc.Dead);
        Check(c.Job != null && c.Job.Dest == t && s.C.Goods[c.Job.Good].IsAmmo, $"the one carrier serves the dry tower (job to {c.Job?.Dest.Def.Name})");
    }

    private static void AmmoToDepot()
    {
        var s = Rich();
        var f = BuildNear(s, "fletcher", 30, 38);
        f.Stock[G(s, "arrows")] = 60;
        var depot = BuildNear(s, "depot", 36, 30);
        RunDay(s, 40);
        Check(depot.Stock[G(s, "arrows")] > 0, "arrows went to the depot");
        Check(f.Stock[G(s, "arrows")] < 60, "the fletcher was emptied");
    }

    private static void CartsOnRoads()
    {
        var s = Rich();
        int y = s.Hall.Y + 5;
        s.PlaceLine(B(s, "road"), s.Hall.X - 8, y, s.Hall.X + 10, y);
        var stable = Build(s, "stable", s.Hall.X, y + 1);
        var f = Build(s, "fletcher", s.Hall.X - 7, y + 1);
        var depot = Build(s, "depot", s.Hall.X + 8, y + 1);
        f.Stock[G(s, "arrows")] = 100;
        s.Settlers = 14;
        int most = 0;
        for (int t = 0; t < 400; t++)
        {
            s.Step();
            foreach (var c in s.Carriers) if (c.IsCart) most = Math.Max(most, c.Amount);
        }
        Check(s.Carriers.Count(c => c.IsCart) == 2, $"two carts (stable {stable.Workers})");
        Check(most > s.C.Good("arrows").Carry, $"a cart carried more than one load: {most}");
        Check(depot.Stock[G(s, "arrows")] > 0, "the arrows arrived");
    }

    private static void MarketTrades()
    {
        var s = Rich();
        var m = BuildNear(s, "market", 38, 40);
        s.SetTrade(m, G(s, "stone"), 40, -1);
        float gold = s.Treasury;
        int stone = s.Total("stone");
        RunDay(s, 60);
        Check(s.Total("stone") < stone && s.Treasury > gold, $"sold stone: {stone} -> {s.Total("stone")}, gold {gold:0} -> {s.Treasury:0}");
        Check(s.StatOf("goodsTraded") > 0, "counted");
        s.SetTrade(m, G(s, "stone"), -1, -1);
        s.Hall.Stock[G(s, "iron")] = 0;
        s.SetTrade(m, G(s, "iron"), -1, 20);
        gold = s.Treasury;
        RunDay(s, 40);
        Check(s.Total("iron") > 0 && s.Treasury < gold, $"bought iron: {s.Total("iron")}, gold {gold:0} -> {s.Treasury:0}");
    }

    // ---------- towers ----------

    private static void TowerRunsDry()
    {
        var s = Rich();
        var t = Crewed(s, "archer_tower", 35, 27, 5);
        s.SpawnEnemy("brute", t.CX, t.CY - 5);
        for (int k = 0; k < 80; k++) s.Step();
        Check(s.StatOf("ammoFired") == 5, $"fired its 5 arrows, fired {s.StatOf("ammoFired")}");
        Check(s.Loaded(t) == 0 && s.DryShots > 0, "then dry");
        Check(s.Alerts.Any(a => a.Text.Contains("out of ammunition")), "an alert says so");
    }

    private static void NoCrewNoFire()
    {
        var s = Rich();
        var t = Crewed(s, "archer_tower", 35, 27, 60);
        s.Settlers = 2;
        s.AssignWorkers();
        s.SpawnEnemy("brute", t.CX, t.CY - 5);
        for (int k = 0; k < 4; k++) s.Step();
        Check(t.Workers == 0 && s.StatOf("ammoFired") == 0, "silent without a crew");
    }

    private static void ArmorAndPierce()
    {
        var s = Rich();
        var brute = s.SpawnEnemy("brute", 60, 60);
        float hp = brute.Hp;
        s.Hurt(brute, 9, brute.Def.Armor);
        Check(MathF.Abs(brute.Hp - (hp - 3)) < 0.01f, "an arrow does 3 to a brute");
        var b = Crewed(s, "ballista", 35, 28, 20);
        var line = Enumerable.Range(0, 3).Select(k => s.SpawnEnemy("husk", b.CX + 0.2f, b.CY - 4 - k * 1.5f)).ToList();
        for (int k = 0; k < 5; k++) s.Step();
        Check(s.ShotsFired.GetValueOrDefault("bolt") == 1, "one bolt");
        Check(line.All(e => e.Dead || e.Hp < e.MaxHp), "the bolt hit the whole line");
    }

    private static void CatapultRules()
    {
        var s = Rich();
        var c = Crewed(s, "catapult", 35, 28, 12);
        s.SpawnEnemy("crow", c.CX + 6, c.CY - 6);
        s.SpawnEnemy("husk", c.CX + 2.5f, c.CY);
        for (int k = 0; k < 3; k++) s.Step();
        Check(s.ShotsFired.GetValueOrDefault("arc") == 0, "nothing in reach: one too close, one flying");
        s.Enemies.Clear();
        var crowd = Enumerable.Range(0, 5).Select(k => s.SpawnEnemy("brute", c.CX + (k % 3) * 0.4f, c.CY - 10 + (k / 3) * 0.4f)).ToList();
        for (int k = 0; k < 40; k++) s.Step();
        Check(s.ShotsFired.GetValueOrDefault("arc") >= 1, "fired at the crowd");
        Check(crowd.Count(e => e.Hp < e.MaxHp) >= 3, "one stone hurt several");
    }

    private static void CauldronBurns()
    {
        var s = Rich();
        var c = Crewed(s, "pitch_cauldron", 35, 28, 6);
        var (x, y) = Open(s, (int)c.CX, (int)c.CY - 3);
        var e = s.SpawnEnemy("brute", x, y);
        for (int k = 0; k < 15; k++) s.Step();
        Check(s.ShotsFired.GetValueOrDefault("pour") >= 1, "poured");
        Check(e.BurnTime > 0 || e.Dead, "burning");
    }

    private static void TowerUpgrade()
    {
        var s = Rich();
        var t = BuildNear(s, "archer_tower", 35, 27);
        float range = s.Range(t);
        int mag = s.Magazine(t);
        Check(s.Upgrade(t), "upgrade ordered");
        Check(!s.Upgrade(t), "only one at a time");
        RunDay(s, 60);
        Check(t.Level == 1 && !t.HasOrder, $"upgraded (level {t.Level}, delivered {t.OrderDelivered.Sum()})");
        Check(s.Range(t) > range && s.Magazine(t) > mag && t.MaxHp > t.Def.Hp, "further, bigger, tougher");
    }

    // ---------- the horde ----------

    /// <summary>An area of open ground at a distance from the hall: (x, y) with nothing within r.</summary>
    private static (int X, int Y) Clearing(Sim s, float minHall, int r)
    {
        for (int y = r; y < s.Map.H - r; y++)
        for (int x = r; x < s.Map.W - r; x++)
        {
            if (Map.Dist(x, y, s.Hall.CX, s.Hall.CY) < minHall || !s.InTerritory(x, y)) continue;
            bool clear = true;
            for (int dy = -r; dy <= r && clear; dy++)
            for (int dx = -r; dx <= r && clear; dx++)
            {
                int i = s.Map.Index(x + dx, y + dy);
                if (s.Map.Res[i] >= 0 || s.Map.BuildingAt[i] >= 0) clear = false;
            }
            if (clear) return (x, y);
        }
        throw new Exception("no clearing");
    }

    private static void HuskBreaksBuilding()
    {
        var s = Rich();
        var (x, y) = Clearing(s, 9, 4);
        var house = Build(s, "house", x - 1, y - 1);
        float ox = s.Hall.CX - x, oy = s.Hall.CY - y, len = MathF.Sqrt(ox * ox + oy * oy);
        for (int k = 0; k < 4; k++) s.SpawnEnemy("husk", x - ox / len * 3.5f + k * 0.2f, y - oy / len * 3.5f);
        for (int t = 0; t < 600 && !house.Dead; t++) RunDay(s, Config.Tick);
        Check(house.Dead, $"the house fell (hp {house.Hp})");
        Check(s.Hall.Hp == s.Hall.MaxHp, "the hall was not the first target");
    }

    private static void WallsDivertOrBreak()
    {
        var s = Rich();
        var (x, y) = Clearing(s, 9, 4);
        var house = Build(s, "house", x - 1, y - 1);
        // Spawn on the far side from the hall, a short wall between.
        float ox = x - s.Hall.CX, oy = y - s.Hall.CY;
        bool vertical = MathF.Abs(ox) > MathF.Abs(oy);
        int sx = vertical ? Math.Sign(ox) : 0, sy = vertical ? 0 : Math.Sign(oy);
        for (int k = -1; k <= 1; k++) Build(s, "palisade", x + sx * 2 + (vertical ? 0 : k), y + sy * 2 + (vertical ? k : 0));
        s.SpawnEnemy("husk", x + sx * 4 + 0.5f, y + sy * 4 + 0.5f);
        RunDay(s, 30);
        Check(s.Buildings.Where(b => b.Def.Wall).All(w => w.Hp == w.MaxHp), "the short wall was not attacked");
        Check(house.Hp < house.MaxHp, "the house was reached round the wall");

        var s2 = Rich();
        var (x2, y2) = Clearing(s2, 12, 4);
        var h2 = Build(s2, "house", x2 - 1, y2 - 1);
        for (int k = -2; k <= 1; k++) { Build(s2, "palisade", x2 + k, y2 - 2); Build(s2, "palisade", x2 + k, y2 + 1); }
        Build(s2, "palisade", x2 - 2, y2 - 1); Build(s2, "palisade", x2 - 2, y2); Build(s2, "palisade", x2 + 1, y2 - 1); Build(s2, "palisade", x2 + 1, y2);
        float ax = x2 - s2.Hall.CX, ay = y2 - s2.Hall.CY, al = MathF.Sqrt(ax * ax + ay * ay);
        s2.SpawnEnemy("husk", x2 + 0.5f + ax / al * 3f, y2 + 0.5f + ay / al * 3f);
        RunDay(s2, 25);
        Check(s2.Buildings.Any(b => b.Def.Wall && b.Hp < b.MaxHp) || s2.StatOf("buildingsLost") > 0, "the ring was attacked");
        _ = h2;
    }

    private static void GateRules()
    {
        var s = Rich();
        var (x, y) = Clearing(s, 6, 2);
        Build(s, "gate", x, y);
        Build(s, "palisade", x + 1, y);
        int i = s.Map.Index(x, y);
        Check(s.Paths.Walkable(i), "carriers walk through a gate");
        Check(s.Paths.HordeCost(i) > 4, "the horde must break it");
        Check(!s.Paths.Walkable(s.Map.Index(x + 1, y)), "but not through a palisade");
    }

    private static void RunnersHuntCarriers()
    {
        var s = Rich();
        for (int k = 0; k < 6; k++) s.Step();
        var c = s.Carriers.First(cc => !cc.Dead);
        var r = s.SpawnEnemy("runner", c.X + 5, c.Y + 0.5f);
        float d0 = Map.Dist(r.X, r.Y, c.X, c.Y);
        for (int k = 0; k < 8; k++) s.Step();
        Check(c.Dead || Map.Dist(r.X, r.Y, c.X, c.Y) < d0 - 1, "the runner closed in");
        for (int k = 0; k < 40; k++) s.Step();
        Check(s.Carriers.Any(cc => cc.State is CarrierState.Fleeing or CarrierState.Sheltered) || s.StatOf("settlersLost") > 0, "carriers ran");
    }

    private static void CrowsFlyOverWalls()
    {
        var s = Rich();
        int wy = s.Hall.Y - 10;
        for (int x = s.Hall.X - 10; x <= s.Hall.X + 12; x++)
            if (s.Map.Res[s.Map.Index(x, wy)] < 0) Build(s, "palisade", x, wy);
        var crow = s.SpawnEnemy("crow", s.Hall.CX, wy - 4);
        for (int k = 0; k < 40; k++) s.Step();
        Check(crow.Dead || crow.Y > wy + 1, $"the crow crossed the wall (y {crow.Y:0.0})");
    }

    private static void GnawersEatStores()
    {
        var s = Rich();
        var (x, y) = Clearing(s, 9, 4);
        var house = Build(s, "house", x - 1, y - 1);
        float ox = x - s.Hall.CX, oy = y - s.Hall.CY, len = MathF.Sqrt(ox * ox + oy * oy);
        var store = Build(s, "stockpile", (int)(x - oy / len * 5) - 1, (int)(y + ox / len * 5) - 1);
        store.Stock[G(s, "log")] = 40;
        s.SpawnEnemy("gnawer", x + ox / len * 3, y + oy / len * 3);
        for (int k = 0; k < 400; k++) s.Step();
        Check(s.StatOf("eaten") > 0, "stores eaten");
        Check(house.Hp == house.MaxHp, "the house nearer it was left alone");
    }

    // ---------- people and gold ----------

    private static void FoodAndGrowth()
    {
        var s = Rich();
        RunDay(s, 120);
        Check(s.Settlers > s.Def.StartSettlers, $"grew to {s.Settlers}");
        var h = New();
        foreach (var g in h.C.Goods.Where(g => g.IsFood)) h.Hall.Stock[g.Index] = 0;
        RunDay(h, 75);
        Check(h.Hungry && h.Settlers == h.Def.StartSettlers, "hungry and no growth");
    }

    private static void IncomeAndBounty()
    {
        var s = Rich();
        BuildNear(s, "house", 40, 40);
        float gold = s.Treasury;
        s.Time = Config.DayLength - 0.3f;
        for (int k = 0; k < 5; k++) s.Step();
        Check(MathF.Abs(s.Treasury - (gold + 5 + 2)) < 0.01f, $"hall 5 + house 2 at dawn: {gold} -> {s.Treasury}");
        gold = s.Treasury;
        var e = s.SpawnEnemy("brute", 60, 60);
        s.Hurt(e, 1000, 0);
        Check(MathF.Abs(s.Treasury - (gold + 5)) < 0.01f, "5 gold for a brute");
    }

    // ---------- waves and the world ----------

    private static void WaveComposition()
    {
        var s = New();
        var d1 = s.Composition(1, false);
        Check(d1.All(k => k.Id == "husk") && d1.Count == 5, $"day 1 is five husks, got {d1.Count}");
        Check(s.Composition(2, false).Any(e => e.Id == "runner"), "runners on day 2");
        Check(s.Composition(3, false).Any(e => e.Id == "gnawer") && s.Composition(3, false).All(e => e.Id != "brute"), "gnawers on 3, no brutes");
        Check(s.Composition(4, false).Any(e => e.Id == "brute"), "brutes on day 4");
        Check(s.Composition(6, false).Any(e => e.Id == "wallbreaker"), "wallbreakers on day 6");
        int prev = 0;
        for (int d = 1; d <= 7; d++)
        {
            int cost = s.Composition(d, false).Sum(k => k.Cost);
            Check(cost > prev, "the budget grows");
            prev = cost;
        }
        Check(s.Composition(8, true).Count > s.Composition(8, false).Count * 2, "the final siege is much bigger");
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
        Check(s.Day == 2 && s.Enemies.Count == 0 && s.Outcome == Outcome.Playing, "gone at dawn");
    }

    private static void EndlessNeverEnds()
    {
        var s = New("endless_plains");
        Check(s.Endless && !s.FinalNight, "no final night");
        Check(s.BossNight(10) && !s.BossNight(9), "a boss every tenth night");
        s.Time = Config.DayLength * 30 - 0.3f;
        for (int k = 0; k < 5; k++) s.Step();
        Check(s.Outcome == Outcome.Playing && s.Day == 31, "still playing on day 31");
        Check(s.TonightFrom.Count >= 3, "more nests as the days go on");
    }

    private static void WinAndLose()
    {
        var s = Rich();
        s.Hall.Hp = 5;
        s.SpawnEnemy("brute", s.Hall.X - 0.6f, s.Hall.CY);
        RunDay(s, 5);
        Check(s.Outcome == Outcome.Defeat, "defeat");
        var w = new Sim(Pack(), new SimOptions { Map = "ashen_vale", Days = 2 });
        w.Time = Config.DayLength * 2 - 0.5f;
        for (int k = 0; k < 10; k++) w.Step();
        Check(w.Outcome == Outcome.Victory, $"victory at dawn, got {w.Outcome}");
        Check(w.StatOf("daysSurvived") == 2 && w.Score > 0, "a score");
    }

    private static void BlightHalvesHarvest()
    {
        var s = Rich();
        var farm = BuildNear(s, "farm", 34, 43);
        float clean = s.YieldAt(farm);
        for (int y = farm.Y; y < farm.Y + 3; y++)
        for (int x = farm.X; x < farm.X + 3; x++) s.Map.Blight[s.Map.Index(x, y)] = 1;
        Check(MathF.Abs(s.YieldAt(farm) - clean * 0.5f) < 0.01f, "blight halves the yield");
        var b = New();
        b.Time = Config.DayLength * 3 + 10;
        for (int k = 0; k < 25; k++) b.Step();
        var north = b.Map.Nests[0];
        Check(b.Map.Blight[b.Map.Index(north.X, north.Y + 4)] > 0.9f, "blighted next to the nest");
        Check(b.Map.Blight[b.Map.Index(b.Map.HallX, b.Map.HallY)] == 0, "the hall is clean");
    }

    private static void FogAndWatchtower()
    {
        var s = New(fog: true);
        s.Hall.Stock[G(s, "log")] = 100; s.Hall.Stock[G(s, "stone")] = 50;
        int far = s.Map.Index(s.Map.HallX + 1, s.Map.HallY - 22);
        Check(!s.Map.Seen[far], "the north is unexplored");
        var w = Build(s, "watchtower", s.Map.HallX + 1, s.Map.HallY - 9);
        s.UpdateFog(force: true);
        Check(s.Map.Seen[far] && s.Map.Visible[far], "a watchtower sees 15 tiles");
        s.Time = Config.NightStart + 1;
        s.SpawnEnemy("husk", w.CX, w.CY - 8);
        for (int k = 0; k < 12; k++) s.Step();
        Check(s.Alerts.Any(a => a.Key == "warn"), "and warns of the horde");
    }

    private static void TutorialObjectives()
    {
        var s = New("first_light", landing: true);
        Check(s.CurrentObjective?.Type == "place_hall", "first: land");
        s.PlaceHall(s.Def.HallX, s.Def.HallY);
        for (int k = 0; k < 6; k++) s.Step();
        Check(s.CurrentObjective?.Target == "lumber_camp", $"then a lumber camp (at {s.Objective})");
        BuildNear(s, "lumber_camp", s.Map.HallX - 8, s.Map.HallY);
        BuildNear(s, "fletcher", s.Map.HallX - 3, s.Map.HallY + 5);
        BuildNear(s, "archer_tower", s.Map.HallX, s.Map.HallY - 7);
        for (int k = 0; k < 6; k++) s.Step();
        Check(s.CurrentObjective?.Type == "event", $"then the supply view (at {s.Objective})");
        s.UiEvents.Add("supply_view");
        for (int k = 0; k < 6; k++) s.Step();
        Check(s.CurrentObjective?.Target == "house", "then a house");
    }

    private static void ModifiersWork()
    {
        var plain = Rich();
        var guild = new Sim(Pack(), new SimOptions { Map = "ashen_vale", Doctrines = new[] { "fletchers_guild" } });
        foreach (var s in new[] { plain, guild })
        {
            s.Hall.Stock[G(s, "log")] = 100;
            s.Hall.Stock[G(s, "arrows")] = 0;
            var f = BuildNear(s, "fletcher", 30, 38);
            f.Stock[G(s, "log")] = 5;
            s.AssignWorkers();
            for (int k = 0; k < 70; k++) s.Step();
        }
        Check(guild.StatOf("made.arrows") == 12 && plain.StatOf("made.arrows") == 10, $"one log: 12 arrows with the guild, 10 without ({guild.StatOf("made.arrows")}/{plain.StatOf("made.arrows")})");
        Check(guild.CostOf(B(guild, "catapult"))[G(guild, "stone")] > plain.CostOf(B(plain, "catapult"))[G(plain, "stone")], "and stone costs more");
        var easy = New(difficulty: "easy");
        var hard = New(difficulty: "hard");
        Check(easy.Composition(5, false).Count < hard.Composition(5, false).Count, "difficulty scales the horde");
        Check(hard.SpawnEnemy("husk", 1, 1).MaxHp > easy.SpawnEnemy("husk", 1, 1).MaxHp, "and its health");
    }

    private static void ProfileProgress()
    {
        var c = Pack();
        var p = Profile.New(c);
        Check(!p.IsOpen(c.Map("riverbend")) && p.IsOpen(c.Map("ashen_vale")), "riverbend starts locked");
        var o = p.Options(c, "ashen_vale", "normal", new[] { "fletchers_guild", "masons_lodge", "harvest_festival" });
        Check(o.Doctrines.Length == 2 && !o.Unlocked!.Contains("stable"), "two doctrines, no stable yet");
        var s = new Sim(c, o);
        s.End(Outcome.Victory, "test");
        var gained = p.Record(s);
        Check(p.IsOpen(c.Map("riverbend")) && p.IsOpen(c.Map("arrows_only")), "maps opened");
        Check(p.Unlocked.Contains("pitch_cauldron") && p.Unlocked.Contains("roadwardens"), "rewards unlocked");
        Check(p.Achievements.Contains("valley_holds") && p.Achievements.Contains("no_losses"), "achievements: " + string.Join(", ", p.Achievements));
        Check(gained.Count >= 4, "the end screen lists them");
        var again = Profile.Load(c, p.Save());
        Check(again.MapsWon.Contains("ashen_vale") && again.BestScores.ContainsKey("ashen_vale"), "saved and loaded");
    }

    private static void DemolishRefunds()
    {
        var s = New();
        var (x, y) = Spot(s, "house", 40, 40);
        var site = s.Place(B(s, "house"), x, y)!;
        Check(s.Uncommitted(G(s, "log")) == 50, "10 logs promised");
        s.Hall.Stock[G(s, "log")] -= 6;
        site.OrderDelivered[G(s, "log")] = 6;
        s.Demolish(site);
        Check(s.Hall.Stock[G(s, "log")] == 60 && s.BuildingAt(x, y) == null, "delivered logs come back, tiles free");
    }

    // ---------- whole games ----------

    private static Sim Played(string map, float seconds, string difficulty = "normal", int seed = 3)
    {
        var s = New(map, difficulty, seed);
        var bot = new Bot(s);
        for (int t = 0; t < seconds / Config.Tick && s.Outcome == Outcome.Playing; t++) { bot.Update(Config.Tick); s.Step(); }
        return s;
    }

    private static void SaveLoadRoundTrip()
    {
        var a = Played("ashen_vale", Config.DayLength * 2 + Config.NightStart + 25);
        Check(a.Enemies.Count > 0 && a.Carriers.Any(c => c.Job != null), "mid-wave, carriers busy");
        string json = a.Save();
        var b = Sim.Load(Pack(), json);
        Check(b.Save() == json, "loads to the same state");
        for (int t = 0; t < 600; t++) { a.Step(); b.Step(); }
        Check(a.Save() == b.Save(), "and goes on exactly the same for a minute");
        Check(a.Time > Config.DayLength * 3, "past dawn");
    }

    private static void SameSeedSameGame()
    {
        string Run() => Played("ashen_vale", 260).Save();
        Check(Run() == Run(), "two runs differ");
    }

    private static void Benchmark()
    {
        var s = Played("ashen_vale", Config.DayLength * 3 + 20);
        var husk = s.C.Enemy("husk");
        for (int k = 0; k < 2000; k++)
        {
            var n = s.Map.Nests[k % s.Map.Nests.Count];
            s.SpawnEnemy(husk, n.X + 0.5f + s.Rng.Range(-3f, 3f), n.Y + 0.5f + s.Rng.Range(-3f, 3f));
        }
        s.Time = Config.NightStart + 5 + (s.Day - 1) * Config.DayLength;
        for (int k = 0; k < 5; k++) s.Step();
        var w = Stopwatch.StartNew();
        int ticks = 50;
        for (int k = 0; k < ticks; k++) s.Step();
        double ms = w.Elapsed.TotalMilliseconds / ticks;
        Console.WriteLine($"        {s.Enemies.Count} enemies, {s.Buildings.Count} buildings, {s.Carriers.Count} carriers: {ms:0.0} ms per tick (budget 100)");
        Check(ms < 100, $"{ms:0.0} ms per 100 ms tick");
    }

    private static void Report(Sim s)
    {
        var towers = s.Buildings.Where(b => b.Def.Tower != null && !b.Def.Hall && b.Built).ToList();
        Console.WriteLine(
            $"        {s.Def.Id,-14} day {s.Day,2} {(s.IsNight ? "night" : "day  ")} settlers {s.Settlers,2}/{s.Housing,-2} " +
            $"log {s.Total("log"),3} stone {s.Total("stone"),3} food {s.FoodTotal(),3} gold {s.Treasury,4:0} " +
            $"ammo {s.C.Goods.Where(g => g.IsAmmo).Sum(g => s.Total(g.Index, true)),4} towers {towers.Count,2} dry {towers.Count(t => s.Loaded(t) == 0)} " +
            $"bld {s.Buildings.Count,3} kills {s.StatOf("kills"),4} lost {s.StatOf("settlersLost")}/{s.StatOf("buildingsLost")} hall {s.HallOrNull?.Hp ?? 0:0} -> {s.Outcome}");
    }

    private static Sim PlayOut(string map, string difficulty, int seed = 2026)
    {
        var s = New(map, difficulty, seed);
        var bot = new Bot(s);
        int lastDay = 0;
        while (s.Outcome == Outcome.Playing && s.Time < Config.DayLength * (Math.Min(s.Days, 12) + 1))
        {
            bot.Update(Config.Tick);
            s.Step();
            if (s.Day != lastDay) { lastDay = s.Day; if (Environment.GetEnvironmentVariable("QH_VERBOSE") != null) Report(s); }
        }
        Report(s);
        return s;
    }

    private static void BotWinsAshenVale()
    {
        var s = PlayOut("ashen_vale", "normal");
        Check(s.Outcome == Outcome.Victory, $"outcome {s.Outcome}: {s.OutcomeReason}");
    }

    private static void BotOnEveryMap()
    {
        foreach (var m in Pack().Maps.Where(m => m.Kind == "campaign" && m.Id != "ashen_vale"))
        {
            var s = PlayOut(m.Id, "easy");
            Check(s.StatOf("daysSurvived") >= Math.Min(4, s.Days) || s.Outcome == Outcome.Victory, $"{m.Id}: fell on day {s.Day}");
        }
    }
}
