using System;

namespace Undermound.Core;

/// <summary>
/// One storm and one windfall each year, so the middle of a year has moments to plan for. Both are
/// announced: a storm a minute ahead (heavy rain, a real test of the nest's drainage), a windfall
/// as it lands (a big picnic crumb far from the nest, worth a painted trail).
/// </summary>
public sealed partial class Sim
{
    /// <summary>How hard it is raining, 1 for ordinary rain; more in a storm.</summary>
    public float RainIntensity = 1f;
    public float WindfallX { get; private set; } = -1;
    public float WindfallUntil { get; private set; }
    /// <summary>Rains the colony came through with its queen alive (for the journal).</summary>
    public int RainsWeathered;

    private float _stormAt = -1, _windfallAt = -1;
    private bool _stormWarned;

    /// <summary>When this year's storm and windfall are due (negative once they have happened).</summary>
    public float NextStormAt => _stormAt;
    public float NextWindfallAt => _windfallAt;

    public bool StormComing => _stormWarned && _stormAt > 0 && !Raining;
    public float StormIn => StormComing ? MathF.Max(0, _stormAt - Time) : -1;
    public bool InStorm => Raining && RainIntensity > 1.01f;
    public bool WindfallNews => WindfallX >= 0 && Time < WindfallUntil;

    /// <summary>Choose when this year's storm and windfall happen.</summary>
    private void PlanYearEvents()
    {
        float y0 = (Year - 1) * YearLength;
        _stormAt = y0 + SeasonLength * (0.55f + 0.9f * _rng.NextFloat());      // late spring to mid summer
        _windfallAt = y0 + SeasonLength * (1.15f + 0.6f * _rng.NextFloat());   // summer
        _stormWarned = false;
    }

    private void UpdateEvents()
    {
        if (_stormAt == -1) PlanYearEvents();
        // The tutorial holds the weather back; so do scripted scenes with automatic weather off.
        bool held = !AutoWeather || NextRainIn > 50_000;
        if (held) return;
        if (_stormAt > 0 && !_stormWarned && Time >= _stormAt - SimConfig.StormWarningSeconds)
        {
            if (Raining || Melting) _stormAt += 60;
            else
            {
                _stormWarned = true;
                Say("A storm is coming! Heavy rain in a minute: get the brood high and dry.");
            }
        }
        if (_stormWarned && _stormAt > 0 && Time >= _stormAt && !Raining)
        {
            _stormAt = -2;   // this year's storm is done
            _stormWarned = false;
            RainIntensity = SimConfig.StormIntensity;
            StartRain(SimConfig.StormSeconds);
            Say("The storm breaks!");
        }
        if (_windfallAt > 0 && Time >= _windfallAt)
        {
            _windfallAt = -2;
            SpawnWindfall();
        }
    }

    private void SpawnWindfall()
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float x = _rng.Range(8f, World.Width - 8f);
            if (NearOpening(x, (int)SimConfig.WindfallMinDistance) || World.FoodAt(x) != null) continue;
            World.Food.Add(new FoodSource { X = x, Amount = SimConfig.WindfallFood, Max = SimConfig.WindfallFood, Kind = FoodKind.Crumb });
            WindfallX = x;
            WindfallUntil = Time + 25f;
            Say("A picnic crumb has fallen far out in the garden! Paint a trail to lead your foragers to it.");
            return;
        }
    }

    /// <summary>This year's results so far, the same measures as the year report.</summary>
    public YearReport YearSoFar() => new()
    {
        Year = Year,
        QueensFlown = QueensFlown - _yearStart.QueensFlown,
        PeakColony = PeakColony,
        CellsDug = CellsDug - _yearStart.CellsDug,
        FoodGathered = FoodGathered - _yearStart.FoodGathered,
        AntsLost = WorkersDied - _yearStart.AntsLost,
        BroodLost = BroodDrowned - _yearStart.BroodLost,
        SpidersDrivenOff = SpidersDrivenOff - _yearStart.SpidersDrivenOff,
    };
}
