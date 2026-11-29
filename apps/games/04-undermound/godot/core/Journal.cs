using System;
using System.Collections.Generic;

namespace Undermound.Core;

/// <summary>One entry in the field journal: a moment in a colony's life worth writing down.</summary>
public sealed record Milestone(int Bit, string Title, string Goal, Func<Sim, bool> Done, Func<Sim, string>? Progress = null);

/// <summary>
/// The field journal: the milestones of a colony's life, in the order a colony usually reaches
/// them. The first one not yet reached is the player's next goal, shown on screen at all times.
/// Reached milestones are kept in the Sim (a bit each) and saved with the game.
/// </summary>
public static class Journal
{
    public static readonly Milestone[] All =
    {
        new(0, "The colony is born", "Help the queen dig her chamber and raise her first workers",
            s => s.Founding == FoundingStage.None && s.Ants.Count > 0,
            s => s.Founding switch
            {
                FoundingStage.Landing => "she is landing",
                FoundingStage.Digging => $"chamber {Math.Min(s.World.CountRoomCells(Room.Nursery), SimConfig.FoundingChamberCells)}/{SimConfig.FoundingChamberCells} cells",
                FoundingStage.Sealed => $"{s.Eggs} eggs, {s.Larvae} larvae",
                _ => "",
            }),
        new(1, "First forager home", "Let a forager bring food home",
            s => s.FoodGathered >= 1),
        new(2, "A real nest", "Dig 60 cells of tunnels and rooms",
            s => s.CellsDug >= 60, s => $"{s.CellsDug}/60 cells"),
        new(3, "A granary", "Dig and mark 20 store cells",
            s => s.World.CountRoomCells(Room.Store) >= 20, s => $"{s.World.CountRoomCells(Room.Store)}/20 store cells"),
        new(4, "Weathered the rain", "Bring the colony through a rain with the queen safe",
            s => s.RainsWeathered >= 1, s => s.Raining ? "it is raining now" : "wait for the rain"),
        new(5, "Fifty ants", "Grow the colony to 50 ants",
            s => s.Ants.Count >= 50, s => $"{s.Ants.Count}/50 ants"),
        new(6, "A soldier", "Raise a soldier (Soldiers slider)",
            s => s.Soldiers >= 1),
        new(7, "Spider driven off", "Drive off or kill the wolf spider",
            s => s.SpidersDrivenOff >= 1),
        new(8, "A winged queen", "Raise a winged queen: 40+ ants in early summer and a store 40% full",
            s => s.Alates >= 1 || s.QueensFlown >= 1, s => s.Season == Season.Summer ? $"{s.Ants.Count} ants, store {s.Food / MathF.Max(1, s.FoodCapacity) * 100:0}% full" : "wait for summer"),
        new(9, "The nuptial flight", "Watch your winged queens fly after a summer rain",
            s => s.QueensFlown >= 1),
        new(10, "A hundred ants", "Grow the colony to 100 ants",
            s => s.Ants.Count >= 100, s => $"{s.Ants.Count}/100 ants"),
        new(11, "Ready for winter", "Store 150 food before winter",
            s => s.Food >= 150 && s.Season is Season.Autumn or Season.Winter, s => $"{s.Food:0}/150 food"),
        new(12, "Through the winter", "Bring the colony through its first winter",
            s => s.Year >= 2 && s.QueenAlive),
        new(13, "Ten daughters", "Fly 10 winged queens in one year",
            s => s.YearSoFar().QueensFlown >= 10 || s.Report != null && s.Report.QueensFlown >= 10,
            s => $"{s.YearSoFar().QueensFlown}/10 this year"),
        new(14, "Two hundred ants", "Grow the colony to 200 ants",
            s => s.Ants.Count >= 200, s => $"{s.Ants.Count}/200 ants"),
    };

    public static bool Has(Sim sim, Milestone m) => (sim.Milestones & (1UL << m.Bit)) != 0;

    public static int Count(Sim sim)
    {
        int n = 0;
        foreach (var m in All) if (Has(sim, m)) n++;
        return n;
    }

    /// <summary>The next goal: the first milestone not yet reached, or null when all are done.</summary>
    public static Milestone? Next(Sim sim)
    {
        foreach (var m in All) if (!Has(sim, m)) return m;
        return null;
    }

    /// <summary>Check every milestone; record and announce the ones just reached.</summary>
    public static void Update(Sim sim)
    {
        if (sim.GameOver != null) return;
        foreach (var m in All)
        {
            if (Has(sim, m) || !m.Done(sim)) continue;
            sim.Milestones |= 1UL << m.Bit;
            sim.NewMilestones.Add(m);
        }
    }
}
