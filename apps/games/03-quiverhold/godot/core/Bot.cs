using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>
/// A plain player that works on any map and any content pack. It reads the buildings'
/// components rather than their names: it fells wood with whatever harvests forest-like
/// resources for a building material, grows food, makes each tower's ammunition, and puts
/// towers, depots and walls toward every nest that is awake. It is the balance check (can a
/// simple player survive?) and it plays the scripted screenshot run.
/// </summary>
public sealed class Bot
{
    private readonly Sim _s;
    private float _wait;
    private readonly HashSet<string> _walled = new();
    private bool _marketSet;

    public int Placed { get; private set; }

    public Bot(Sim sim) => _s = sim;

    private Content C => _s.C;

    public void Update(float dt)
    {
        _wait -= dt;
        if (_wait > 0) return;
        _wait = 1;
        if (_s.Phase == Phase.Landing) { _s.PlaceHall(_s.Def.HallX, _s.Def.HallY); return; }
        if (_s.Phase != Phase.Playing) return;
        ManageProduction();
        SetUpMarket();
        for (int k = 0; k < 2; k++) if (!BuildSomething()) break;
        if (_s.Day >= 4 && _s.Time % 10 < 1) UpgradeSomething();
    }

    // ---------- the plan ----------

    private bool BuildSomething()
    {
        int day = _s.Day;
        var fronts = Fronts();
        int settlers = _s.Settlers;

        // Wood first: every building costs it.
        var wood = Harvesters(MainMaterial());
        if (wood != null && Count(wood) < Math.Min(5, 1 + day / 2 + (_s.Total(MainMaterial()) < 20 ? 1 : 0)) && Try(wood, ResourceSpot(wood))) return true;
        // Food for the people.
        if (FoodMakers() < 1 + settlers / 11 && TryFood()) return true;
        // Ammunition makers for the towers we have or will build.
        if (TryAmmoMakers(day)) return true;
        // Houses before the town is full.
        var house = C.Buildings.Where(b => b.Housing > 0 && !b.Hall && Usable(b)).OrderBy(b => Cost(b)).FirstOrDefault();
        if (house != null && settlers >= _s.Housing - 3 && _s.Housing < 70 && Try(house, Near(Hall, 6))) return true;
        // Towers toward every awake nest.
        foreach (var f in fronts)
            if (TryTowers(f, day)) return true;
        // A depot behind each front, and a road to it.
        var depot = C.Buildings.FirstOrDefault(b => b.Storage?.Front == true && Usable(b));
        if (depot != null && day >= 2)
            foreach (var f in fronts)
                if (CountNear(depot, f.Point(8), 5) == 0 && Try(depot, f.Point(8))) { Road(f.Point(8)); return true; }
        // A watchtower to see each front coming.
        var watch = C.Buildings.FirstOrDefault(b => b.Warns && Usable(b));
        if (watch != null && day >= 2)
            foreach (var f in fronts)
                if (CountNear(watch, f.Point(12), 5) == 0 && Try(watch, f.Point(12))) return true;
        // Stone, and planting trees back.
        var quarry = C.Buildings.FirstOrDefault(b => b.Harvester != null && b.Harvester.Outs.Any(o => C.Goods[o.Good].Has("material") && o.Good != MainMaterial()) && Usable(b));
        if (quarry != null && day >= 2 && Count(quarry) < 1 + day / 3 && HasResourceInReach(quarry) && Try(quarry, ResourceSpot(quarry))) return true;
        var planter = C.Buildings.FirstOrDefault(b => b.Planter != null && Usable(b));
        if (planter != null && day >= 2 && wood != null && Count(planter) < Math.Min(3, Count(wood)))
        {
            var camp = _s.Buildings.Where(b => b.Def == wood && b.Built).OrderBy(b => b.Id).Skip(Count(planter)).FirstOrDefault();
            if (camp != null && Try(planter, ((int)camp.CX, (int)camp.CY))) return true;
        }
        // Walls in an arc across each front from day 3.
        if (day >= 3)
            foreach (var f in fronts)
                if (!_walled.Contains(f.Nest.Name) && TryWall(f)) return true;
        // Reach further: outposts toward iron when a tower needs it.
        if (day >= 4 && NeedsOutpost() && TryOutpost()) return true;
        // Trade and carts.
        var market = C.Buildings.FirstOrDefault(b => b.Market != null && Usable(b));
        if (market != null && day >= 3 && Count(market) == 0 && Try(market, Near(Hall, 7))) return true;
        var stable = C.Buildings.FirstOrDefault(b => b.Carts > 0 && Usable(b));
        if (stable != null && day >= 5 && Count(stable) == 0 && _s.Treasury > 60)
        {
            var at = Near(Hall, 5);
            if (Try(stable, at)) { RoadRing(); return true; }
        }
        return false;
    }

    private sealed class Front
    {
        public NestDef Nest = null!;
        public float DX, DY;
        public float HX, HY;
        public (int, int) Point(float r, float side = 0) =>
            ((int)(HX + DX * r - DY * side), (int)(HY + DY * r + DX * side));
    }

    /// <summary>Nests awake by tomorrow, as directions from the hall.</summary>
    private List<Front> Fronts()
    {
        var h = Hall;
        return _s.Map.Nests.Where(n => n.FirstDay <= _s.Day + 1).Select(n =>
        {
            float dx = n.X + 0.5f - h.CX, dy = n.Y + 0.5f - h.CY, d = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
            return new Front { Nest = n, DX = dx / d, DY = dy / d, HX = h.CX, HY = h.CY };
        }).ToList();
    }

    private bool TryTowers(Front f, int day)
    {
        var towers = C.Buildings.Where(b => b.Tower != null && !b.Hall && Usable(b) && b.Tower.Ammo.Length > 0).ToList();
        if (towers.Count == 0) return false;
        int wantTotal = Math.Min(7, 1 + day / 2 + (day >= 4 ? 1 : 0));
        int have = _s.Buildings.Count(b => !b.Dead && b.Def.Tower != null && !b.Def.Hall && FrontOf(b) == f.Nest);
        if (have >= wantTotal) return false;
        // Mix: mostly the cheapest tower; splash and piercing ones once their ammo can be made.
        var basic = towers.Where(t => !t.Tower!.Pierce && t.Tower.Splash <= 0).OrderBy(Cost).FirstOrDefault() ?? towers[0];
        var pick = basic;
        if (day >= 3 && have % 3 == 2)
        {
            var heavy = towers.Where(t => (t.Tower!.Pierce || t.Tower.Splash > 0) && t.Tower.Range > 5 && CanMakeAmmo(t)).OrderBy(Cost).ToList();
            if (heavy.Count > 0) pick = heavy[(have / 3) % heavy.Count];
        }
        float side = ((have % 3) - 1) * 4.5f;
        return Try(pick, f.Point(10 + have / 3 * 1.5f, side));
    }


    private NestDef? FrontOf(Building b)
    {
        float best = float.MaxValue;
        NestDef? nest = null;
        foreach (var f in Fronts())
        {
            float dx = b.CX - f.HX, dy = b.CY - f.HY;
            float along = dx * f.DX + dy * f.DY;
            if (along <= 0) continue;
            float off = MathF.Abs(-dx * f.DY + dy * f.DX);
            float score = off - along * 0.2f;
            if (score < best) { best = score; nest = f.Nest; }
        }
        return nest;
    }

    private bool TryWall(Front f)
    {
        var wall = C.Buildings.Where(b => b.Wall && !b.Gate && Usable(b)).OrderBy(Cost).FirstOrDefault();
        var gate = C.Buildings.FirstOrDefault(b => b.Gate && Usable(b));
        if (wall == null) return false;
        float r = 13;
        var pts = new List<(int, int)>();
        for (int k = -3; k <= 3; k++)
        {
            float a = MathF.Atan2(f.DY, f.DX) + k * 0.16f;
            pts.Add(((int)(f.HX + MathF.Cos(a) * r), (int)(f.HY + MathF.Sin(a) * r)));
        }
        int tiles = 0;
        for (int k = 0; k + 1 < pts.Count; k++) tiles += Sim.Line(pts[k].Item1, pts[k].Item2, pts[k + 1].Item1, pts[k + 1].Item2).Count;
        var cost = _s.CostOf(wall);
        for (int g = 0; g < cost.Length; g++)
            if (cost[g] > 0 && _s.Uncommitted(g) < cost[g] * tiles + 20) return false;
        for (int k = 0; k + 1 < pts.Count; k++) _s.PlaceLine(wall, pts[k].Item1, pts[k].Item2, pts[k + 1].Item1, pts[k + 1].Item2);
        if (gate != null)
        {
            var (gx, gy) = pts[3];
            var w = _s.BuildingAt(gx, gy);
            if (w != null && !w.Built) { _s.Demolish(w); _s.Place(gate, gx, gy); }
            Road((gx, gy));
        }
        _walled.Add(f.Nest.Name);
        Placed++;
        return true;
    }

    // ---------- economy ----------

    /// <summary>The material most buildings cost (logs, in the medieval pack).</summary>
    private int MainMaterial()
    {
        var sum = new int[C.Goods.Count];
        foreach (var b in C.Buildings) for (int g = 0; g < sum.Length; g++) sum[g] += b.CostArr[g];
        if (C.CurrencyIndex >= 0) sum[C.CurrencyIndex] = 0;
        return Array.IndexOf(sum, sum.Max());
    }

    private BuildingDef? Harvesters(int good) =>
        C.Buildings.Where(b => b.Harvester != null && b.Harvester.Depletes && b.Harvester.Outs.Any(o => o.Good == good) && Usable(b)).OrderBy(Cost).FirstOrDefault();

    private int FoodMakers() => _s.Buildings.Count(b => !b.Dead && MakesFood(b.Def));

    private bool MakesFood(BuildingDef d) =>
        (d.Harvester?.Outs.Any(o => C.Goods[o.Good].IsFood) ?? false) ||
        (d.Producer?.Recipes.Any(r => r.Ins.Length == 0 && r.Outs.Any(o => C.Goods[o.Good].IsFood)) ?? false);

    private bool TryFood()
    {
        var field = C.Buildings.FirstOrDefault(b => b.Producer != null && b.FertileBonus > 0 && MakesFood(b) && Usable(b));
        if (field != null && Try(field, FertileSpot(field))) return true;
        foreach (var d in C.Buildings.Where(b => b.Harvester != null && MakesFood(b) && Usable(b)).OrderBy(Cost))
            if (Try(d, ResourceSpot(d))) return true;
        return field != null && Try(field, Near(Hall, 8));
    }

    /// <summary>For each tower type in use (or about to be), the chain that makes its first ammo.</summary>
    private bool TryAmmoMakers(int day)
    {
        foreach (var t in C.Buildings.Where(b => b.Tower != null && !b.Hall && Usable(b)))
        {
            bool used = Count(t) > 0 || (day >= 1 && t.Tower!.Splash <= 0 && !t.Tower.Pierce && t.Size > 1);
            if (!used) continue;
            foreach (var a in t.Tower!.Ammo.Reverse())     // the basic ammo is listed last
                if (TryChain(a.GoodIndex, depth: 0, want: Count(t) > 3 ? 2 : 1)) return true;
        }
        return false;
    }

    private bool CanMakeAmmo(BuildingDef tower) => tower.Tower!.Ammo.Any(a => Makeable(a.GoodIndex, 0));

    private bool Makeable(int good, int depth)
    {
        if (depth > 4) return false;
        foreach (var d in C.Buildings.Where(Usable))
        {
            if (d.Harvester != null && d.Harvester.Outs.Any(o => o.Good == good)) return HasResourceInReach(d) || depth == 0;
            if (d.Producer != null)
                foreach (var r in d.Producer.Recipes)
                    if (r.Outs.Any(o => o.Good == good) && r.Ins.All(i => Makeable(i.Good, depth + 1) || _s.Total(i.Good) > 0)) return true;
        }
        return false;
    }

    private bool TryChain(int good, int depth, int want)
    {
        if (depth > 4) return false;
        foreach (var d in C.Buildings.Where(Usable))
        {
            if (d.Harvester != null && d.Harvester.Outs.Any(o => o.Good == good))
            {
                if (Count(d) >= want) return false;
                if (!HasResourceInReach(d)) return false;
                return Try(d, ResourceSpot(d));
            }
            if (d.Producer == null) continue;
            var r = d.Producer.Recipes.FirstOrDefault(x => x.Outs.Any(o => o.Good == good) && x.Ins.All(i => i.Good != good));
            if (r == null) continue;
            foreach (var (ig, _) in r.Ins)
                if (_s.Total(ig) < 10 && TryChain(ig, depth + 1, 1)) return true;
            if (Count(d) >= want || r.Ins.Any(i => !Makeable(i.Good, depth + 1) && _s.Total(i.Good) == 0)) return false;
            return Try(d, Near(Hall, 7));
        }
        return false;
    }

    private bool HasResourceInReach(BuildingDef d)
    {
        var h = d.Harvester!;
        var res = C.Resource(h.Resource);
        for (int i = 0; i < _s.Map.Res.Length; i++)
            if (_s.Map.Is(i, res) && _s.InTerritory(_s.Map.X(i), _s.Map.Y(i))) return true;
        return false;
    }

    private bool NeedsOutpost()
    {
        foreach (var t in _s.Buildings.Where(b => b.Def.Tower != null && !b.Def.Hall).Select(b => b.Def).Distinct())
        foreach (var a in t.Tower!.Ammo)
            if (!Makeable(a.GoodIndex, 0)) return true;
        return C.Buildings.Any(b => b.Harvester != null && Usable(b) && b.Harvester.Depletes && !HasResourceInReach(b) && b.Harvester.Resource != "forest");
    }

    private bool TryOutpost()
    {
        var outpost = C.Buildings.FirstOrDefault(b => b.Territory > 0 && !b.Hall && Usable(b));
        if (outpost == null || Count(outpost) >= 3) return false;
        // Toward the nearest tile of a resource we cannot reach yet.
        var missing = C.Buildings.Where(b => b.Harvester != null && Usable(b) && b.Harvester.Depletes && !HasResourceInReach(b))
            .Select(b => C.Resource(b.Harvester!.Resource)).ToList();
        int best = -1;
        float bd = float.MaxValue;
        for (int i = 0; i < _s.Map.Res.Length; i++)
        {
            if (_s.Map.Res[i] < 0 || !missing.Any(r => _s.Map.Is(i, r))) continue;
            float d = Map.Dist(_s.Map.X(i), _s.Map.Y(i), Hall.CX, Hall.CY);
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0) return false;
        float tx = _s.Map.X(best), ty = _s.Map.Y(best);
        // Step out from the territory edge toward it.
        float dx = tx - Hall.CX, dy = ty - Hall.CY, len = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        foreach (var b in _s.Buildings.Where(b => b.Def == outpost && b.Built))
            if (Map.Dist(b.CX, b.CY, tx, ty) < len) { dx = tx - b.CX; dy = ty - b.CY; len = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy)); }
        for (float r = 11; r >= 5; r -= 1.5f)
        {
            var origin = _s.Buildings.Where(b => b.Def.Territory > 0 && b.Built).OrderBy(b => Map.Dist(b.CX, b.CY, tx, ty)).First();
            var at = ((int)(origin.CX + dx / len * r), (int)(origin.CY + dy / len * r));
            if (Try(outpost, at)) return true;
        }
        return false;
    }

    // ---------- running things ----------

    /// <summary>Like a player: pause makers of ammo that is plentiful, and dip fire arrows when pitch is around.</summary>
    private void ManageProduction()
    {
        foreach (var b in _s.Buildings)
        {
            if (!b.Built || b.Dead || b.Def.Producer is not { } p) continue;
            int best = 0;
            for (int r = p.Recipes.Length - 1; r >= 0; r--)
                if (p.Recipes[r].Ins.Length > 0 && p.Recipes[r].Ins.All(i => _s.Total(i.Good) >= i.N * 3)) { best = r; break; }
            if (p.Recipes.Length > 1) _s.SetRecipe(b, best);
            var outs = p.Recipes[b.Recipe].Outs;
            bool ammo = outs.All(o => C.Goods[o.Good].IsAmmo);
            if (!ammo) { b.Paused = false; continue; }
            int towers = _s.Buildings.Count(t => !t.Dead && t.Def.Tower != null && outs.Any(o => Sim.IsAmmoOf(t.Def, o.Good)));
            int stock = outs.Sum(o => _s.Total(o.Good, true));
            int per = outs.Max(o => C.Goods[o.Good].Carry) * 4;
            b.Paused = stock > per * 2 + per * towers;
        }
    }

    private void SetUpMarket()
    {
        if (_marketSet) return;
        var m = _s.Buildings.FirstOrDefault(b => b.Def.Market != null && b.Built);
        if (m == null) return;
        _marketSet = true;
        foreach (var g in C.Goods)
        {
            if (g.IsCurrency) continue;
            if (g.IsFood && !g.Hud) _s.SetTrade(m, g.Index, 80, -1);
            else if (g.Has("material") && !g.IsAmmo && g.Index != MainMaterial()) _s.SetTrade(m, g.Index, 150, -1);
        }
        var food = C.Goods.First(g => g.IsFood && g.Hud);
        _s.SetTrade(m, food.Index, -1, 25);
    }

    private void UpgradeSomething()
    {
        foreach (var b in _s.Buildings.Where(b => b.Built && !b.Dead && !b.HasOrder && b.NextUpgrade != null)
                     .OrderBy(b => b.Def.Tower != null ? 0 : 1).ThenBy(b => b.Level).ThenBy(b => b.Id))
        {
            var cost = _s.Scaled(b.NextUpgrade!.CostArr);
            bool spare = true;
            for (int g = 0; g < cost.Length; g++)
                if (cost[g] > 0 && _s.Uncommitted(g) < cost[g] * 2 + 20) spare = false;
            if (spare && _s.Upgrade(b)) return;
        }
    }

    // ---------- placing ----------

    private Building Hall => _s.Hall;
    private bool Usable(BuildingDef d) => !d.Hall && !d.Road && _s.IsUnlocked(d) && !_s.IsDisabled(d);
    private int Count(BuildingDef d) => _s.Count(d);
    private int Cost(BuildingDef d) => d.CostArr.Sum();

    private int CountNear(BuildingDef d, (int X, int Y) p, float r) =>
        _s.Buildings.Count(b => !b.Dead && b.Def == d && Map.Dist(b.CX, b.CY, p.X, p.Y) < r);

    private (int, int) Near(Building b, float r)
    {
        float a = (_s.Buildings.Count * 2.39996f) % MathF.Tau;
        return ((int)(b.CX + MathF.Cos(a) * r), (int)(b.CY + MathF.Sin(a) * r));
    }

    private (int, int) ResourceSpot(BuildingDef d)
    {
        var res = C.Resource(d.Harvester!.Resource);
        int best = -1;
        float bd = float.MaxValue;
        for (int i = 0; i < _s.Map.Res.Length; i++)
        {
            if (!_s.Map.Is(i, res)) continue;
            int x = _s.Map.X(i), y = _s.Map.Y(i);
            if (!_s.InTerritory(x, y)) continue;
            float dist = Map.Dist(x, y, Hall.CX, Hall.CY) + CountNear(d, (x, y), d.Harvester.Radius * 1.6f) * 10;
            if (dist < bd) { bd = dist; best = i; }
        }
        return best < 0 ? Near(Hall, 8) : (_s.Map.X(best), _s.Map.Y(best));
    }

    private (int, int) FertileSpot(BuildingDef d)
    {
        int best = -1;
        float bd = float.MaxValue;
        for (int i = 0; i < _s.Map.Res.Length; i++)
        {
            if (_s.Map.ResAt(i)?.Fertile != true || _s.Map.BuildingAt[i] >= 0) continue;
            int x = _s.Map.X(i), y = _s.Map.Y(i);
            if (!_s.InTerritory(x, y)) continue;
            float dist = Map.Dist(x, y, Hall.CX, Hall.CY);
            if (dist < bd) { bd = dist; best = i; }
        }
        return best < 0 ? Near(Hall, 8) : (_s.Map.X(best), _s.Map.Y(best));
    }

    private bool Try(BuildingDef d, (int X, int Y) wish)
    {
        if (!_s.CanAfford(d)) return false;
        var spot = FindSpot(_s, d, wish.X, wish.Y);
        if (spot == null) return false;
        var b = _s.Place(d, spot.Value.X, spot.Value.Y);
        if (b == null) return false;
        Placed++;
        if (d.Harvester != null || MakesFood(d)) b.Priority = Priority.High;
        return true;
    }

    private void Road((int X, int Y) to)
    {
        var road = C.RoadDef;
        if (road == null) return;
        _s.PlaceLine(road, (int)Hall.CX, Hall.Y + Hall.Size, to.X, to.Y);
    }

    private void RoadRing()
    {
        var road = C.RoadDef;
        if (road == null) return;
        int x0 = Hall.X - 4, y0 = Hall.Y - 4, x1 = Hall.X + Hall.Size + 3, y1 = Hall.Y + Hall.Size + 3;
        _s.PlaceLine(road, x0, y0, x1, y0);
        _s.PlaceLine(road, x1, y0, x1, y1);
        _s.PlaceLine(road, x1, y1, x0, y1);
        _s.PlaceLine(road, x0, y1, x0, y0);
    }

    /// <summary>The valid spot nearest the wish that leaves a lane free around it.</summary>
    public static (int X, int Y)? FindSpot(Sim sim, BuildingDef d, int wx, int wy, int radius = 7)
    {
        (int, int)? best = null;
        float bestScore = float.MaxValue;
        for (int y = wy - radius; y <= wy + radius; y++)
        for (int x = wx - radius; x <= wx + radius; x++)
        {
            if (sim.CanPlace(d, x, y, checkCost: false) != PlaceError.None) continue;
            if (!d.Wall && !LaneFree(sim, x, y, d.Size)) continue;
            float score = MathF.Abs(x - wx) + MathF.Abs(y - wy);
            if (d.Harvester != null) score -= MathF.Min(12, sim.ResourceTiles(x, y, d.Size, d.Harvester.Resource, d.Harvester.Radius, 1).Count) * 0.25f;
            if (score < bestScore) { bestScore = score; best = (x, y); }
        }
        return best;
    }

    public static (int X, int Y)? FindSpot(Sim sim, string id, int wx, int wy, int radius = 7) => FindSpot(sim, sim.C.Building(id), wx, wy, radius);

    private static bool LaneFree(Sim sim, int x, int y, int size)
    {
        for (int yy = y - 1; yy <= y + size; yy++)
        for (int xx = x - 1; xx <= x + size; xx++)
        {
            bool edge = xx == x - 1 || yy == y - 1 || xx == x + size || yy == y + size;
            if (!edge || !sim.Map.In(xx, yy)) continue;
            var b = sim.BuildingAt(xx, yy);
            if (b != null && !b.Def.Wall && !b.Def.Road) return false;
        }
        return true;
    }
}
