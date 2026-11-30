using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>
/// Days and nights, waves, the Blight, fog of war, the market, objectives and dawn income.
/// Each day announces where tonight's wave comes from; at dusk the nests empty; at dawn the
/// horde burns away. The last night is the final siege; an endless map never ends.
/// </summary>
public sealed partial class Sim
{
    public readonly List<NestDef> TonightFrom = new();
    public int WaveSize, WavesStarted, DawnsSeen, BlightVersion, FogVersion;
    private int _plannedDay;
    private bool _nightStarted, _warned;
    private readonly List<(float At, EnemyDef Def, NestDef Nest)> _queue = new();
    public readonly HashSet<string> UiEvents = new();   // things the player did in the interface (tutorial)

    public int Pending => _queue.Count;
    public bool BossNight(int day) => Waves.Boss != null && (FinalNightOf(day) || (Endless && day % 10 == 0));
    private bool FinalNightOf(int day) => !Endless && day >= Days;

    private void UpdateDay()
    {
        if (Day != _plannedDay) Dawn();
        if (Phase != Phase.Playing) return;
        if (IsNight && !_nightStarted) Dusk();
        if (Ticks % 20 == 0) UpdateBlight();
    }

    private void Dawn()
    {
        if (_plannedDay > 0)
        {
            DawnsSeen++;
            if (FinalNightOf(_plannedDay)) { End(Outcome.Victory, C.Text("win", "Dawn breaks over the final siege. The valley is yours.")); return; }
            foreach (var e in Enemies)
            {
                if (e.Dead) continue;
                e.Dead = true;
                AddEffect(EffectKind.Burned, e.X, e.Y, (int)MathF.Ceiling(e.Def.Radius * 2));
            }
            _queue.Clear();
            Stat("daysSurvived", DawnsSeen, set: true);
            PayIncome();
        }
        PlanDay();
    }

    private void PayIncome()
    {
        float income = Buildings.Where(b => b.Built && !b.Dead).Sum(b => b.Def.Income) * Mods.Get("income");
        if (income <= 0) return;
        Treasury += income;
        Stat("goldEarned", income);
    }

    private void PlanDay()
    {
        _plannedDay = Day;
        _nightStarted = false;
        _warned = false;
        TonightFrom.Clear();
        var active = Map.Nests.Where(n => n.FirstDay <= Day).ToList();
        if (active.Count == 0) active.Add(Map.Nests[0]);
        int want = FinalNight ? Map.Nests.Count : Day <= 2 ? 1 : Endless ? Math.Min(active.Count, 1 + Day / 4) : Math.Min(2, active.Count);
        if (want >= active.Count) TonightFrom.AddRange(FinalNight ? Map.Nests : active);
        else
        {
            int a = Day <= 2 ? (Day - 1) % active.Count : Rng.Range(0, active.Count);
            for (int k = 0; k < want; k++) TonightFrom.Add(active[(a + k) % active.Count]);
        }
        WaveSize = Composition(Day, FinalNight).Count;
        string from = string.Join(" and ", TonightFrom.Select(n => n.Name));
        string what = FinalNight
            ? C.Text("final.announce", "THE FINAL SIEGE tonight: every nest empties")
            : $"Day {Day}: tonight {C.Pack.EnemyName} come from {from}";
        var first = TonightFrom[0];
        AddAlert("day", what, first.X, first.Y, FinalNight ? Severity.Danger : Severity.Info);
    }

    private void Dusk()
    {
        _nightStarted = true;
        WavesStarted++;
        var kinds = Composition(Day, FinalNight);
        float spread = FinalNight ? Waves.FinalSpread : Waves.Spread;
        for (int k = 0; k < kinds.Count; k++)
            _queue.Add((Time + spread * k / Math.Max(1, kinds.Count), kinds[k], TonightFrom[k % TonightFrom.Count]));
        if (BossNight(Day)) _queue.Add((Time + 4, C.Enemy(Waves.Boss!), TonightFrom[0]));
        var n0 = TonightFrom[0];
        AddAlert("dusk", FinalNight ? C.Text("final.horn", "The horn! The final siege begins") : $"The horn! {kinds.Count} {C.Pack.EnemyOne} are coming", n0.X, n0.Y, Severity.Danger);
    }

    private void SpawnQueued()
    {
        for (int k = _queue.Count - 1; k >= 0; k--)
        {
            var (at, def, nest) = _queue[k];
            if (Time < at) continue;
            _queue.RemoveAt(k);
            float x = Math.Clamp(nest.X + 0.5f + Rng.Range(-1.5f, 1.5f), 0.2f, Map.W - 0.2f);
            float y = Math.Clamp(nest.Y + 0.5f + Rng.Range(-1.5f, 1.5f), 0.2f, Map.H - 0.2f);
            SpawnEnemy(def, x, y);
        }
    }

    /// <summary>
    /// Tonight's enemies: a budget that grows by day buys the mix's types (each from its first
    /// day) by share, and the filler type with the rest. The final night multiplies it.
    /// </summary>
    public List<EnemyDef> Composition(int day, bool final)
    {
        int d = day - 1;
        float budget = (Waves.Base + Waves.PerDay * d + Waves.PerDaySq * d * d) * Mods.Get("wave.budget") * (final ? Waves.FinalMultiplier : 1f);
        var list = new List<EnemyDef>();
        foreach (var mix in Waves.Mix)
        {
            if (day < mix.FirstDay) continue;
            var def = C.Enemy(mix.Enemy);
            int n = (int)(budget * mix.Share / Math.Max(1, def.Cost));
            for (int i = 0; i < n; i++) list.Add(def);
        }
        var filler = C.Enemy(Waves.Filler);
        int spent = list.Sum(k => k.Cost);
        int fill = Math.Max(1, (int)((budget - spent) / Math.Max(1, filler.Cost)));
        for (int i = 0; i < fill; i++) list.Add(filler);
        var rng = new Rng((ulong)(day * 7919 + (final ? 13 : 0)));
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    /// <summary>The Blight creeps out of every awake nest in soft fingers, a little each day.</summary>
    private void UpdateBlight()
    {
        float days = Time / Config.DayLength;
        bool changed = false;
        foreach (var nest in Map.Nests)
        {
            float awake = days - (nest.FirstDay - 1) + 1;
            if (awake <= 0) continue;
            float r = (3 + awake * 1.6f) * Mods.Get("blight.spread");
            int ir = (int)r + 3;
            for (int y = nest.Y - ir; y <= nest.Y + ir; y++)
            for (int x = nest.X - ir; x <= nest.X + ir; x++)
            {
                if (!Map.In(x, y)) continue;
                float d = Map.Dist(x, y, nest.X, nest.Y);
                float wobble = (Rng.ValueNoise(x / 2.2f, y / 2.2f, 99) - 0.5f) * 5f;
                float v = Math.Clamp((r + wobble - d) / 2.5f, 0, 1);
                int i = Map.Index(x, y);
                if (v > Map.Blight[i] + 0.02f) { Map.Blight[i] = v; changed = true; }
            }
        }
        if (changed) BlightVersion++;
    }

    // ---------- fog of war ----------

    public float SightOf(Building b)
    {
        float s = b.Def.Sight > 0 ? b.Def.Sight : b.Size + 2.5f;
        if (b.Def.Tower != null && b.Built) s = MathF.Max(s, Range(b) + 1.5f);
        return s * Mods.Get("sight");
    }

    /// <summary>Buildings (and sites) reveal what is around them; watchtowers warn of the horde.</summary>
    public void UpdateFog(bool force = false)
    {
        if (!Fog)
        {
            if (!Map.Seen[0]) { Array.Fill(Map.Seen, true); Array.Fill(Map.Visible, true); FogVersion++; }
            return;
        }
        Array.Fill(Map.Visible, false);
        foreach (var b in Buildings)
        {
            if (b.Dead) continue;
            float r = b.Built ? SightOf(b) : b.Size + 1.5f;
            Reveal(b.CX, b.CY, r);
        }
        foreach (var c in Carriers) if (!c.Dead && c.Visible) Reveal(c.X, c.Y, 2.5f);
        FogVersion++;
        if (_warned || !IsNight) return;
        foreach (var b in Buildings)
        {
            if (!b.Built || b.Dead || !b.Def.Warns) continue;
            float r = SightOf(b);
            Enemy? seen = null;
            Grid.Near(b.CX, b.CY, r, e => { if (seen == null && Map.Dist(e.X, e.Y, b.CX, b.CY) < r) seen = e; });
            if (seen == null) continue;
            _warned = true;
            AddAlert("warn", $"{b.Def.Name} sees {C.Pack.EnemyName} approaching!", seen.X, seen.Y, Severity.Danger);
            break;
        }
    }

    private void Reveal(float cx, float cy, float r)
    {
        int x0 = Math.Max(0, (int)(cx - r)), x1 = Math.Min(Map.W - 1, (int)(cx + r));
        int y0 = Math.Max(0, (int)(cy - r)), y1 = Math.Min(Map.H - 1, (int)(cy + r));
        float r2 = r * r;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            if (dx * dx + dy * dy > r2) continue;
            int i = Map.Index(x, y);
            Map.Visible[i] = true;
            Map.Seen[i] = true;
        }
    }

    public bool IsVisible(float x, float y) => !Fog || Visible(x, y);

    // ---------- the market ----------

    public float SellPrice(Building m, int g) => C.Goods[g].Value * m.Def.Market!.SellRate * Mods.Get("market.sell");
    public float BuyPrice(Building m, int g) => C.Goods[g].Value * m.Def.Market!.BuyRate * Mods.Get("market.buy");

    /// <summary>A market sells what its carriers bring when the settlement has more than the line,
    /// and buys (traders deliver to the market) when it has less, if the treasury can pay.</summary>
    private void Trade(Building b, float dt)
    {
        var m = b.Def.Market;
        if (m == null || b.Paused || (b.Def.Workers > 0 && b.Workers == 0)) return;
        b.TradeTimer += dt;
        if (b.TradeTimer < m.Interval) return;
        b.TradeTimer = 0;
        for (int g = 0; g < GoodCount; g++)
        {
            if (b.SellAbove[g] >= 0 && b.Stock[g] > 0)
            {
                int n = Math.Min(Math.Min(m.Lot, b.Stock[g]), Total(g) - b.SellAbove[g]);
                if (n <= 0) continue;
                float gold = n * SellPrice(b, g);
                b.Stock[g] -= n;
                Treasury += gold;
                Stat("goodsTraded", n);
                Stat("goldEarned", gold);
                AddEffect(EffectKind.Trade, b.CX, b.CY);
            }
            else if (b.BuyBelow[g] >= 0 && Total(g) < b.BuyBelow[g])
            {
                float price = BuyPrice(b, g);
                int n = Math.Min(Math.Min(m.Lot, b.BuyBelow[g] - Total(g)), Space(b, g));
                n = Math.Min(n, (int)(Treasury / MathF.Max(0.01f, price)));
                if (n <= 0) continue;
                Treasury -= n * price;
                b.Stock[g] += n;
                Stat("goodsTraded", n);
                Stat("goldSpent", n * price);
                AddEffect(EffectKind.Trade, b.CX, b.CY);
            }
        }
    }

    // ---------- objectives ----------

    public ObjectiveDef? CurrentObjective => Objective < Def.Objectives.Length ? Def.Objectives[Objective] : null;

    public bool ObjectiveDone(ObjectiveDef o) => o.Type switch
    {
        "place_hall" => HallOrNull != null,
        "build" => o.Target != null && Count(C.Building(o.Target), builtOnly: true) >= o.Count,
        "have" => o.Target != null && Total(C.Good(o.Target).Index, true) >= o.Count,
        "survive" => DawnsSeen >= o.Count,
        "upgrade" => StatOf("upgrades") >= o.Count,
        "trade" => StatOf("goodsTraded") >= o.Count,
        "kill" => StatOf(o.Target == null ? "kills" : "kills." + o.Target) >= o.Count,
        "roads" => Map.Road.Count(r => r) >= o.Count,
        "event" => o.Target != null && UiEvents.Contains(o.Target),
        "settlers" => Settlers >= o.Count,
        _ => false,
    };

    private void CheckObjectives()
    {
        int guard = 0;
        while (CurrentObjective is { } o && ObjectiveDone(o) && guard++ < 10)
        {
            Objective++;
            Stat("objectives");
            var next = CurrentObjective;
            float x = HallOrNull?.CX ?? Map.W / 2f, y = HallOrNull?.CY ?? Map.H / 2f;
            AddAlert("objective" + Objective, next == null ? "All objectives complete!" : "Next: " + next.Text, x, y, Severity.Info);
        }
    }
}
