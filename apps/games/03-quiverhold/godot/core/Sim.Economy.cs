using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>Settlers, workers, food and production chains.</summary>
public sealed partial class Sim
{
    public int WorkersAssigned { get; private set; }
    public int WorkersWanted { get; private set; }
    private float _foodDebt;
    private float _growth;

    /// <summary>
    /// Settlers are a number, not characters. A share stays free as carriers and builders;
    /// the rest crew towers first, then production by priority. Carriers already on a job
    /// are never pulled off it.
    /// </summary>
    public void AssignWorkers()
    {
        int busy = Carriers.Count(c => !c.Dead && c.State != CarrierState.Idle);
        int reserve = Math.Max(2, (int)MathF.Ceiling(Settlers * CarrierShare));
        int pool = Math.Max(0, Settlers - Math.Max(reserve, busy));
        WorkersWanted = 0;
        var order = Buildings
            .Where(b => b.Built && !b.Dead && b.Def.Workers > 0)
            .OrderBy(b => b.Def.IsTower ? 0 : 1)
            .ThenByDescending(b => b.Priority)
            .ThenBy(b => b.Id);
        int assigned = 0;
        foreach (var b in order)
        {
            int want = b.Paused ? 0 : b.Def.Workers;
            WorkersWanted += want;
            int give = Math.Min(want, pool - assigned);
            b.Workers = Math.Max(0, give);
            assigned += b.Workers;
        }
        WorkersAssigned = assigned;
    }

    public int CarriersWanted => Math.Max(0, Settlers - WorkersAssigned);

    /// <summary>Spawn or retire carrier figures so they match the free settlers.</summary>
    private void SyncCarriers()
    {
        int want = CarriersWanted;
        int have = Carriers.Count(c => !c.Dead);
        while (have < want)
        {
            var home = Hall;
            var c = new Carrier { Id = _nextId++ };
            float a = Rng.Range(0f, MathF.Tau);
            c.X = c.PrevX = home.CX + MathF.Cos(a) * (home.Size / 2f + 0.6f);
            c.Y = c.PrevY = home.CY + MathF.Sin(a) * (home.Size / 2f + 0.6f);
            Carriers.Add(c);
            have++;
        }
        for (int k = Carriers.Count - 1; k >= 0 && have > want; k--)
        {
            var c = Carriers[k];
            if (c.Dead || c.State != CarrierState.Idle) continue;
            c.Dead = true;            // gone to work in a building
            have--;
        }
    }

    private void UpdatePopulation(float dt)
    {
        _foodDebt += Settlers * Config.FoodPerSettlerPerMinute / 60f * dt;
        while (_foodDebt >= 1)
        {
            if (!TakeFood(1)) { Hungry = true; _foodDebt = 0; break; }
            _foodDebt -= 1;
            Hungry = false;
        }
        if (Hungry && Ticks % 200 == 0) AddAlert("hungry", "No food: settlers work at half speed and none are born", Hall.CX, Hall.CY, Severity.Danger);
        _growth += dt;
        if (_growth < Config.GrowthInterval) return;
        _growth = 0;
        if (Settlers >= Housing || Hungry || Total(Good.Food) < Config.GrowthFood + 8) return;
        TakeFood(Config.GrowthFood);
        Settlers++;
    }

    /// <summary>Food is eaten straight from storage (settlers fetch their own meals).</summary>
    private bool TakeFood(int n)
    {
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead || !b.Def.IsStorage) continue;
            int i = (int)Good.Food;
            int take = Math.Min(n, b.Available(Good.Food));
            b.Stock[i] -= take;
            n -= take;
            if (n == 0) return true;
        }
        return n == 0;
    }

    /// <summary>Resource tiles a harvester at this spot can reach.</summary>
    public List<int> ResourceTiles(int x, int y, BuildingDef d)
    {
        var list = new List<int>();
        if (d.Resource is not { } res) return list;
        float cx = x + d.Size / 2f, cy = y + d.Size / 2f;
        int r = d.ResourceRadius;
        for (int yy = (int)cy - r - 1; yy <= cy + r; yy++)
        for (int xx = (int)cx - r - 1; xx <= cx + r; xx++)
        {
            if (!Map.In(xx, yy)) continue;
            int i = Map.Index(xx, yy);
            if (Map.Terrain[i] != res || Map.Amount[i] <= 0) continue;
            float dx = xx + 0.5f - cx, dy = yy + 0.5f - cy;
            if (dx * dx + dy * dy <= r * r) list.Add(i);
        }
        return list;
    }

    private void Produce(Building b, float dt)
    {
        var d = b.Def;
        if (d.Output is not { } output) return;
        if (b.Paused) { b.Status = "Paused"; return; }
        if (b.Workers == 0) { b.Status = "No workers"; return; }
        if (b.Stock[(int)output] + d.OutputAmount > d.OutputCap) { b.Status = "Full: waiting for carriers"; return; }

        if (!b.HasBatch)
        {
            if (!StartBatch(b, dt)) return;
        }
        float rate = b.Workers / (float)d.Workers * (Hungry ? 0.5f : 1f) * YieldAt(b);
        b.Cycle += dt * rate;
        b.Status = "Working";
        b.IdleFor = 0;
        if (b.Cycle < d.CycleTime) return;
        b.Cycle = 0;
        b.HasBatch = false;
        b.Stock[(int)output] += d.OutputAmount;
    }

    /// <summary>Take inputs (or claim a resource tile) for the next batch.</summary>
    private bool StartBatch(Building b, float dt)
    {
        var d = b.Def;
        if (d.Resource != null)
        {
            var tiles = ResourceTiles(b.X, b.Y, d);
            if (tiles.Count == 0)
            {
                b.Status = $"Idle: no {d.Resource.ToString()!.ToLower()} left in reach";
                Idle(b, dt, $"{d.Name} has nothing left to harvest");
                return false;
            }
            // Take from the nearest tile so the forest edge recedes from the camp.
            int best = tiles.OrderBy(i => MathF.Abs(Map.X(i) + 0.5f - b.CX) + MathF.Abs(Map.Y(i) + 0.5f - b.CY)).First();
            Harvests++;
            if (--Map.Amount[best] <= 0)
            {
                Map.Amount[best] = 0;
                if (Map.Terrain[best] == Terrain.Forest) Map.Terrain[best] = Terrain.Grass;
                else Map.Terrain[best] = Terrain.Grass;
                _flowDirty = true;
                ResourcesChanged++;
            }
            b.HasBatch = true;
            return true;
        }
        if (d.Input is { } input && b.Stock[(int)input] < 1)
        {
            b.Status = $"Idle: no {Goods.Name(input).ToLower()}";
            Idle(b, dt, $"{d.Name} idle: no {Goods.Name(input).ToLower()}");
            return false;
        }
        if (d.Input2 is { } input2 && b.Stock[(int)input2] < 1)
        {
            b.Status = $"Idle: no {Goods.Name(input2).ToLower()}";
            Idle(b, dt, $"{d.Name} idle: no {Goods.Name(input2).ToLower()}");
            return false;
        }
        if (d.Input is { } a) b.Stock[(int)a]--;
        if (d.Input2 is { } c) b.Stock[(int)c]--;
        b.HasBatch = true;
        return true;
    }

    /// <summary>Counts every time a resource tile runs out (the view redraws trees and rocks).</summary>
    public int ResourcesChanged;

    /// <summary>Counts every harvest (trees shrink as a tile is felled).</summary>
    public int Harvests;

    private void Idle(Building b, float dt, string alert)
    {
        b.IdleFor += dt;
        if (b.IdleFor > 12) AddAlert("idle" + b.Id, alert, b.CX, b.CY, Severity.Warning);
    }

    /// <summary>Farms grow better on fertile soil; blight halves any harvest.</summary>
    public float YieldAt(Building b)
    {
        float y = 1;
        int fertile = 0, n = 0;
        float blight = 0;
        for (int yy = b.Y; yy < b.Y + b.Size; yy++)
        for (int xx = b.X; xx < b.X + b.Size; xx++)
        {
            int i = Map.Index(xx, yy);
            n++;
            blight += Map.Blight[i];
            if (Map.Terrain[i] == Terrain.Fertile) fertile++;
        }
        if (b.Kind == Kind.Farm) y *= 1f + 0.5f * fertile / n;
        if (b.Def.Resource != null || b.Kind == Kind.Farm) y *= 1f - 0.5f * MathF.Min(1, blight / n * 2);
        return y;
    }
}
