using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>Settlers, workers, food, production (recipes and harvesting), planting and regrowth.</summary>
public sealed partial class Sim
{
    public int WorkersAssigned { get; private set; }
    public int WorkersWanted { get; private set; }
    public int ResourcesChanged;          // a tile's resource type changed (the view redraws the ground)
    public int Harvests;                  // amounts changed (the view resizes trees)
    private float _foodDebt, _growth;

    /// <summary>
    /// Settlers are a number. A share stays free as carriers and builders; the rest crew
    /// towers first, then other buildings by priority. Busy carriers are never pulled off a job.
    /// </summary>
    public void AssignWorkers()
    {
        int busy = Carriers.Count(c => !c.Dead && c.State != CarrierState.Idle);
        int reserve = Math.Max(2, (int)MathF.Ceiling(Settlers * CarrierShare));
        int pool = Math.Max(0, Settlers - Math.Max(reserve, busy));
        WorkersWanted = 0;
        int assigned = 0;
        foreach (var b in Buildings
                     .Where(b => b.Built && !b.Dead && b.Def.Workers > 0)
                     .OrderBy(b => b.Def.Tower != null ? 0 : 1)
                     .ThenByDescending(b => b.Priority)
                     .ThenBy(b => b.Id))
        {
            int want = b.Paused ? 0 : b.Def.Workers;
            WorkersWanted += want;
            b.Workers = Math.Max(0, Math.Min(want, pool - assigned));
            assigned += b.Workers;
        }
        WorkersAssigned = assigned;
    }

    public int CarriersWanted => Math.Max(0, Settlers - WorkersAssigned);

    /// <summary>Match carrier figures to free settlers, and turn some into carts at stables.</summary>
    private void SyncCarriers()
    {
        if (HallOrNull == null) return;
        int want = CarriersWanted;
        int have = Carriers.Count(c => !c.Dead);
        while (have < want)
        {
            var c = new Carrier { Id = _nextId++ };
            float a = Rng.Range(0f, MathF.Tau);
            var h = HallOrNull;
            c.X = c.PrevX = h.CX + MathF.Cos(a) * (h.Size / 2f + 0.6f);
            c.Y = c.PrevY = h.CY + MathF.Sin(a) * (h.Size / 2f + 0.6f);
            Carriers.Add(c);
            have++;
        }
        for (int k = Carriers.Count - 1; k >= 0 && have > want; k--)
        {
            var c = Carriers[k];
            if (c.Dead || c.State != CarrierState.Idle) continue;
            c.Dead = true;
            have--;
        }
        SyncCarts();
    }

    private void SyncCarts()
    {
        var stables = Buildings.Where(b => b.Built && !b.Dead && b.Def.Carts > 0 && Paths.RoadBeside(b)).ToList();
        foreach (var c in Carriers)
            if (c.IsCart && c.State == CarrierState.Idle && (c.Stable < 0 || ById(c.Stable) == null)) { c.IsCart = false; c.Stable = -1; }
        foreach (var s in stables)
        {
            int carts = Carriers.Count(c => c.IsCart && c.Stable == s.Id && !c.Dead);
            int free = Carriers.Count(c => !c.IsCart && !c.Dead);
            while (carts < s.Def.Carts && free > 2)
            {
                var c = Carriers.FirstOrDefault(x => !x.IsCart && !x.Dead && x.State == CarrierState.Idle);
                if (c == null) break;
                c.IsCart = true;
                c.Stable = s.Id;
                carts++;
                free--;
            }
        }
    }

    private void UpdatePopulation(float dt)
    {
        _foodDebt += Settlers * Config.FoodPerSettlerPerMinute * Mods.Get("food.eat") / 60f * dt;
        while (_foodDebt >= 1)
        {
            if (!TakeFood(1)) { Hungry = true; _foodDebt = 0; break; }
            _foodDebt -= 1;
            Hungry = false;
        }
        if (Hungry && Ticks % 200 == 0 && HallOrNull != null)
            AddAlert("hungry", C.Text("alert.hungry", "No food: settlers work at half speed and none are born"), Hall.CX, Hall.CY, Severity.Danger);
        _growth += dt;
        if (_growth < Config.GrowthInterval * Mods.Get("growth.interval")) return;
        _growth = 0;
        if (Settlers >= Housing || Hungry || FoodTotal() < Config.GrowthFood + 8) return;
        TakeFood(Config.GrowthFood);
        Settlers++;
    }

    public int FoodTotal() => C.Goods.Where(g => g.IsFood).Sum(g => Total(g.Index));

    /// <summary>Settlers eat straight from storage, any food good.</summary>
    private bool TakeFood(int n)
    {
        foreach (var g in C.Goods)
        {
            if (!g.IsFood) continue;
            foreach (var b in Buildings)
            {
                if (!b.Built || b.Dead || !b.Def.IsStorage || b.Def.Market != null) continue;
                int take = Math.Min(n, b.Available(g.Index));
                b.Stock[g.Index] -= take;
                n -= take;
                if (n == 0) return true;
            }
        }
        return n == 0;
    }

    /// <summary>Tiles of a resource within reach of a footprint, holding at least minAmount.</summary>
    public List<int> ResourceTiles(int x, int y, int size, string resource, int radius, int minAmount)
    {
        var list = new List<int>();
        var res = C.Resource(resource);
        float cx = x + size / 2f, cy = y + size / 2f;
        for (int yy = (int)cy - radius - 1; yy <= cy + radius; yy++)
        for (int xx = (int)cx - radius - 1; xx <= cx + radius; xx++)
        {
            if (!Map.In(xx, yy)) continue;
            int i = Map.Index(xx, yy);
            if (!Map.Is(i, res)) continue;
            if (res.Amount > 0 && Map.Amount[i] < minAmount) continue;
            float dx = xx + 0.5f - cx, dy = yy + 0.5f - cy;
            if (dx * dx + dy * dy <= radius * radius) list.Add(i);
        }
        return list;
    }

    /// <summary>The outputs, batch time and output cap of a building's current work.</summary>
    private bool Work(Building b, out (int Good, int N)[] outs, out float time, out int cap)
    {
        var d = b.Def;
        if (d.Harvester is { } h) { outs = h.Outs; time = h.Time; cap = h.OutputCap; return true; }
        if (d.Producer is { } p && p.Recipes.Length > 0)
        {
            var r = p.Recipes[Math.Clamp(b.Recipe, 0, p.Recipes.Length - 1)];
            outs = r.Outs; time = r.Time; cap = p.OutputCap;
            return true;
        }
        outs = Array.Empty<(int, int)>(); time = 1; cap = 0;
        return false;
    }

    private void Produce(Building b, float dt)
    {
        if (!Work(b, out var outs, out float time, out int cap)) return;
        var d = b.Def;
        if (b.Paused) { b.Status = "Paused"; return; }
        if (d.Workers > 0 && b.Workers == 0) { b.Status = "No workers"; return; }
        foreach (var (g, n) in outs)
            if (b.Stock[g] + n > cap) { b.Status = "Full: waiting for carriers"; return; }
        if (!b.HasBatch && !StartBatch(b, dt)) return;
        float crew = d.Workers == 0 ? 1 : b.Workers / (float)d.Workers;
        float speed = (1 + b.UpgradeSum(u => u.Speed)) / Mods.Get("time.production", "time." + d.Id);
        b.Cycle += dt * crew * speed * (Hungry ? 0.5f : 1f) * YieldAt(b);
        b.Status = "Working";
        b.IdleFor = 0;
        if (b.Cycle < time) return;
        b.Cycle = 0;
        b.HasBatch = false;
        foreach (var (g, n) in outs)
        {
            b.Frac[g] += n * Mods.Get("out." + C.Goods[g].Id);
            int whole = (int)b.Frac[g];
            b.Frac[g] -= whole;
            b.Stock[g] += whole;
            Stat("made." + C.Goods[g].Id, whole);
        }
    }

    /// <summary>Claim a resource tile, or take a recipe's inputs, for the next batch.</summary>
    private bool StartBatch(Building b, float dt)
    {
        var d = b.Def;
        if (d.Harvester is { } h)
        {
            var res = C.Resource(h.Resource);
            var tiles = ResourceTiles(b.X, b.Y, b.Size, h.Resource, h.Radius, res.HarvestMin);
            if (tiles.Count == 0)
            {
                b.Status = $"Idle: no {res.Name.ToLower()} in reach";
                Idle(b, dt, $"{d.Name} has nothing left to harvest");
                return false;
            }
            if (h.Depletes && res.Amount > 0)
            {
                int best = tiles.OrderBy(i => MathF.Abs(Map.X(i) + 0.5f - b.CX) + MathF.Abs(Map.Y(i) + 0.5f - b.CY)).First();
                Harvests++;
                if (--Map.Amount[best] <= 0)
                {
                    Map.SetRes(best, null);
                    ResourcesChanged++;
                    _flowDirty = true;
                }
            }
            b.HasBatch = true;
            return true;
        }
        var r = d.Producer!.Recipes[Math.Clamp(b.Recipe, 0, d.Producer.Recipes.Length - 1)];
        foreach (var (g, n) in r.Ins)
        {
            if (b.Stock[g] >= n) continue;
            string name = C.Goods[g].Name.ToLower();
            b.Status = $"Idle: no {name}";
            Idle(b, dt, $"{d.Name} idle: no {name}");
            return false;
        }
        foreach (var (g, n) in r.Ins) b.Stock[g] -= n;
        b.HasBatch = true;
        return true;
    }

    private void Idle(Building b, float dt, string alert)
    {
        b.IdleFor += dt;
        if (b.IdleFor > 12) AddAlert("idle" + b.Id, alert, b.CX, b.CY, Severity.Warning);
    }

    /// <summary>Fertile soil helps buildings that say so; blight hurts harvesters and fields.</summary>
    public float YieldAt(Building b)
    {
        var d = b.Def;
        int fertile = 0, n = 0;
        float blight = 0;
        for (int yy = b.Y; yy < b.Y + b.Size; yy++)
        for (int xx = b.X; xx < b.X + b.Size; xx++)
        {
            int i = Map.Index(xx, yy);
            n++;
            blight += Map.Blight[i];
            if (Map.ResAt(i)?.Fertile == true) fertile++;
        }
        float y = 1 + d.FertileBonus * fertile / n;
        float penalty = d.BlightPenalty >= 0 ? d.BlightPenalty : (d.Harvester != null || d.FertileBonus > 0 ? 0.5f : 0);
        y *= 1 - penalty * MathF.Min(1, blight / n * 2);
        return y;
    }

    /// <summary>A planter (forester) turns open ground near it into young growth of its resource.</summary>
    private void Plant(Building b, float dt)
    {
        if (b.Def.Planter is not { } p || b.Paused || (b.Def.Workers > 0 && b.Workers == 0)) return;
        float speed = (1 + b.UpgradeSum(u => u.Speed)) * (Hungry ? 0.5f : 1f) * (b.Def.Workers == 0 ? 1 : b.Workers / (float)b.Def.Workers);
        b.Cycle += dt * speed;
        b.Status = "Planting";
        if (b.Cycle < p.Time * Mods.Get("time." + b.Def.Id)) return;
        b.Cycle = 0;
        var res = C.Resource(p.Resource);
        int best = -1;
        float bestScore = float.MaxValue;
        for (int y = b.Y - p.Radius; y <= b.Y + b.Size + p.Radius; y++)
        for (int x = b.X - p.Radius; x <= b.X + b.Size + p.Radius; x++)
        {
            if (!Map.In(x, y)) continue;
            int i = Map.Index(x, y);
            if (Map.Res[i] >= 0 || Map.BuildingAt[i] >= 0 || Map.Road[i] || Map.Blight[i] > 0.5f) continue;
            float d = Map.Dist(x + 0.5f, y + 0.5f, b.CX, b.CY);
            if (d > p.Radius + b.Size / 2f || d < b.Size / 2f + 1) continue;
            if (AdjacentBuilding(i) != null) continue;
            int near = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (Map.In(x + dx, y + dy) && Map.Is(Map.Index(x + dx, y + dy), res)) near++;
            float score = d - near * 1.5f + Rng.Hash(x, y, (int)Ticks) * 0.5f;
            if (score < bestScore) { bestScore = score; best = i; }
        }
        if (best < 0) { b.Status = "Idle: no room to plant"; return; }
        Map.SetRes(best, res);
        Map.Amount[best] = 1;
        ResourcesChanged++;
        Stat("planted");
    }

    /// <summary>Young growth gains one amount every GrowEvery seconds up to its full amount.</summary>
    private void GrowResources(float dt)
    {
        for (int i = 0; i < Map.Res.Length; i++)
        {
            if (Map.Res[i] < 0) continue;
            var r = C.Resources[Map.Res[i]];
            if (r.GrowEvery <= 0 || Map.Amount[i] >= r.Amount) continue;
            Map.Growth[i] += dt;
            if (Map.Growth[i] < r.GrowEvery * Mods.Get("grow." + r.Id)) continue;
            Map.Growth[i] = 0;
            Map.Amount[i]++;
            Harvests++;
        }
    }
}
