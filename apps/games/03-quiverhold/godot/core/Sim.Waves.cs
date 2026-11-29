using System;
using System.Collections.Generic;
using System.Linq;

namespace Quiverhold.Core;

/// <summary>
/// Days and nights, the waves and the Blight. Each day announces where tonight's wave comes
/// from; at dusk a horn sounds and the nests empty; at dawn the Hollowed burn away. The last
/// night is the final siege: survive it and the map is won.
/// </summary>
public sealed partial class Sim
{
    public readonly List<Nest> TonightFrom = new();
    public int WaveSize;                        // enemies announced for tonight
    public int WavesStarted;                    // counts horns (for sound)
    public int DawnsSeen;
    private int _plannedDay;
    private bool _nightStarted;
    private readonly List<(float At, EnemyKind Kind, Nest Nest)> _queue = new();

    private void UpdateDay()
    {
        if (Day != _plannedDay) Dawn();
        if (IsNight && !_nightStarted) Dusk();
        if (Ticks % 20 == 0) UpdateBlight();
    }

    private void Dawn()
    {
        if (_plannedDay > 0)
        {
            DawnsSeen++;
            if (_plannedDay >= Days) { End(Outcome.Victory, "Dawn breaks over the final siege. The valley is yours."); return; }
            foreach (var e in Enemies)
            {
                if (e.Dead) continue;
                e.Dead = true;
                AddEffect(EffectKind.Burned, e.X, e.Y, (int)MathF.Ceiling(e.Def.Radius * 2));
            }
            _queue.Clear();
        }
        PlanDay();
    }

    private void PlanDay()
    {
        _plannedDay = Day;
        _nightStarted = false;
        TonightFrom.Clear();
        var active = Map.Nests.Where(n => n.FirstDay <= Day).ToList();
        if (FinalNight) TonightFrom.AddRange(Map.Nests);
        else if (Day <= 2 || active.Count == 1) TonightFrom.Add(active[(Day - 1) % active.Count]);
        else
        {
            // Two nests a night, rotating so every side gets tested.
            int a = Rng.Range(0, active.Count);
            TonightFrom.Add(active[a]);
            TonightFrom.Add(active[(a + 1 + Rng.Range(0, active.Count - 1)) % active.Count]);
        }
        WaveSize = Composition(Day, FinalNight).Count;
        string from = string.Join(" and ", TonightFrom.Select(n => n.Name));
        string what = FinalNight ? "THE FINAL SIEGE tonight: every nest empties" : $"Day {Day}: tonight the Hollowed come from {from}";
        var first = TonightFrom[0];
        AddAlert("day", what, first.X, first.Y, FinalNight ? Severity.Danger : Severity.Info);
    }

    private void Dusk()
    {
        _nightStarted = true;
        WavesStarted++;
        var kinds = Composition(Day, FinalNight);
        float spread = FinalNight ? 30 : 14;
        for (int k = 0; k < kinds.Count; k++)
        {
            var nest = TonightFrom[k % TonightFrom.Count];
            _queue.Add((Time + spread * k / Math.Max(1, kinds.Count), kinds[k], nest));
        }
        if (FinalNight)
            foreach (var nest in Map.Nests.Take(1))
                _queue.Add((Time + 4, EnemyKind.Heart, nest));
        var n0 = TonightFrom[0];
        AddAlert("dusk", FinalNight ? "The horn! The final siege begins" : $"The horn! {kinds.Count} Hollowed are coming", n0.X, n0.Y, Severity.Danger);
    }

    private void SpawnQueued()
    {
        for (int k = _queue.Count - 1; k >= 0; k--)
        {
            var (at, kind, nest) = _queue[k];
            if (Time < at) continue;
            _queue.RemoveAt(k);
            float x = nest.X + 0.5f + Rng.Range(-1.5f, 1.5f), y = nest.Y + 0.5f + Rng.Range(-1.5f, 1.5f);
            x = Math.Clamp(x, 0.2f, Map.W - 0.2f);
            y = Math.Clamp(y, 0.2f, Map.H - 0.2f);
            SpawnEnemy(kind, x, y);
        }
    }

    public int Pending => _queue.Count;

    /// <summary>
    /// Tonight's enemies. A budget grows by day; new types join on their day (runners 2,
    /// brutes 4, crows 5, wallbreakers 6). The final siege is two and a half times a normal
    /// night, plus the Blight Heart.
    /// </summary>
    public List<EnemyKind> Composition(int day, bool final)
    {
        float mult = Difficulty switch { Difficulty.Easy => 0.7f, Difficulty.Hard => 1.35f, _ => 1f };
        int d = day - 1;
        float budget = (5 + 4 * d + 1.1f * d * d) * mult * (final ? 2.5f : 1f);
        var list = new List<EnemyKind>();
        var rng = new Rng((ulong)(day * 7919 + (final ? 13 : 0)));
        void Spend(EnemyKind k, float share)
        {
            int cost = Defs.Of(k).Cost;
            int n = (int)(budget * share / cost);
            for (int i = 0; i < n; i++) list.Add(k);
        }
        if (day >= 2) Spend(EnemyKind.Runner, 0.18f);
        if (day >= 4) Spend(EnemyKind.Brute, 0.2f);
        if (day >= 5) Spend(EnemyKind.Crow, 0.12f);
        if (day >= 6) Spend(EnemyKind.Wallbreaker, 0.12f);
        int spent = list.Sum(k => Defs.Of(k).Cost);
        int husks = Math.Max(1, (int)budget - spent);
        for (int i = 0; i < husks; i++) list.Add(EnemyKind.Husk);
        // Shuffle so the types arrive mixed, deterministically.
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
            float r = 3 + awake * 1.6f;
            int ir = (int)r + 3;
            for (int y = nest.Y - ir; y <= nest.Y + ir; y++)
            for (int x = nest.X - ir; x <= nest.X + ir; x++)
            {
                if (!Map.In(x, y)) continue;
                float d = Paths.Dist(x, y, nest.X, nest.Y);
                float wobble = (Rng.ValueNoise(x / 2.2f, y / 2.2f, 99) - 0.5f) * 5f;
                float v = Math.Clamp((r + wobble - d) / 2.5f, 0, 1);
                int i = Map.Index(x, y);
                if (v > Map.Blight[i] + 0.02f) { Map.Blight[i] = v; changed = true; }
            }
        }
        if (changed) BlightVersion++;
    }

    public int BlightVersion;
}
