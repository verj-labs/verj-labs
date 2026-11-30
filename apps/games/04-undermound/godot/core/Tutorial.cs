using System;
using System.Collections.Generic;

namespace Undermound.Core;

/// <summary>
/// The guided first spring: a few steps, each checked against the colony, that teach digging,
/// rooms, trails, priorities and the rain. Rain and the spider are held back until the lesson
/// that needs them. The step number lives in the Sim (TutorialStep) so it is saved with the game.
/// </summary>
public sealed class Tutorial
{
    public sealed record Step(string Title, string Text, Func<Sim, Tutorial, bool>? Done, Action<Sim>? Enter = null);

    private readonly Sim _sim;
    private int _baseDug, _baseStore;
    private bool _sawRain;

    public readonly List<Step> Steps;

    public Tutorial(Sim sim)
    {
        _sim = sim;
        Steps = new List<Step>
        {
            new("A queen lands",
                "After her wedding flight, a young queen has come down in your garden. For now she is the whole colony. "
                + "You don't command single ants: you give the colony orders and the ants carry them out.\n\n"
                + "Watch her land and break off her wings. Right-drag or WASD moves the camera; the wheel zooms.",
                null),
            new("Her founding chamber",
                "She must dig a small chamber alone and carry every crumb of soil up herself. A simple chamber is marked "
                + "for her (the striped cells). Change it with Dig (key 1) if you like; Shift-drag erases an order.\n\n"
                + "Help her dig until she can seal herself in.",
                (s, _) => s.Founding is FoundingStage.Sealed or FoundingStage.None),
            new("The first eggs",
                "Sealed in, she lays her first eggs and raises them on the reserves in her own body. Her first workers will "
                + "be small, and they will all be workers.\n\nWhile you wait, paint where the nest should grow: orders wait "
                + "until there are workers. Press + to speed time up.",
                (s, _) => s.Founding == FoundingStage.None),
            new("Dig a tunnel",
                "The colony is born. Choose Dig (key 1) and paint into the soil next to a tunnel. Workers dig what you paint "
                + "and carry the soil up to build a mound at the entrance. [ and ] change the brush.\n\n"
                + "Have the workers dig 12 more cells.",
                (s, t) => s.CellsDug >= t._baseDug + 12,
                s => _baseDug = s.CellsDug),
            new("Build a granary",
                "Food is kept in store rooms: every store cell holds 4 food, and winter is long. "
                + "Dig a chamber and paint it with Store (key 3).\n\nMark 12 store cells and let the workers dig them.",
                (s, t) => s.World.CountRoomCells(Room.Store) >= t._baseStore + 12,
                s => _baseStore = s.World.CountRoomCells(Room.Store)),
            new("A deep, warm nursery",
                "The queen lays in the nursery, and brood grows fastest where it is warm. Deep soil stays near 11°C all "
                + "year, so a deep nursery keeps the brood alive through winter. But water runs downhill: a pit below it (a sump) "
                + "keeps it dry.\n\nDig a chamber about twice as deep as her first one and mark it Nursery (key 2).",
                (s, _) => DeepNursery(s)),
            new("Lead the foragers",
                "Foragers find food by scent and lay trails home when they find it. You can paint a trail for them: "
                + "choose Trail (key 4) and paint along the surface from the entrance toward food. "
                + "Avoid (key 5) marks places they must not walk past.\n\nPaint a trail at least 8 steps long.",
                (s, _) => TrailLength(s) >= 8),
            new("Set the colony's priorities",
                "The sliders on the left decide how workers split their time between digging, foraging and nursing. "
                + "Soldiers sets how much new brood grows into soldiers, who guard the entrance from the wolf spider.\n\n"
                + "Space pauses; + and - change the speed. Look (key 7) shows what an ant is doing. "
                + "J opens your field journal: the goal at the top of the screen comes from it.",
                null),
            new("Here comes the rain",
                "Rain runs down open shafts, pools in low places and soaks away. Brood and the queen drown if they "
                + "stay under water; workers carry them to dry rooms if they can. A sump catches the first water, and the "
                + "mound around the entrance keeps some out.\n\nWatch where the water goes.",
                (s, t) => t.RainPassed(s),
                s => { s.NextRainIn = 20; _sawRain = false; }),
            new("The year ahead",
                "Summer: grow past 40 ants to raise winged queens. They fly after a summer rain, and each one is a "
                + "daughter you may follow into a new garden, where she lands and starts again, as your queen did.\n"
                + "Autumn: fill the stores. Nothing new is found in winter.\n"
                + "Winter: the colony sleeps deep in the soil. Shallow tunnels freeze.\n\n"
                + "Watch for storms and windfalls in summer. Esc opens the menu. The year is yours.",
                null),
        };
    }

    public bool Active => _sim.TutorialStep >= 0 && _sim.TutorialStep < Steps.Count;
    public Step? Current => Active ? Steps[_sim.TutorialStep] : null;
    public int Index => _sim.TutorialStep;

    /// <summary>Begin the tutorial on a fresh colony: hold the rain and the spider back.</summary>
    public static Sim NewColony(int seed, float seasonLength = SimConfig.SeasonSeconds)
    {
        var sim = Sim.CreateFounding(seed, seasonLength);
        sim.ColonyName = "The first colony";
        sim.TutorialStep = 0;
        HoldThreats(sim);
        return sim;
    }

    /// <summary>Called after loading a saved game that was in the tutorial.</summary>
    public void Resume()
    {
        if (!Active) return;
        HoldThreats(_sim);
        Current!.Enter?.Invoke(_sim);
    }

    private static void HoldThreats(Sim sim)
    {
        sim.NextRainIn = Math.Max(sim.NextRainIn, 100_000);   // also holds the storm and windfall
        sim.DelaySpider(100_000);
    }

    /// <summary>Check the current step; returns true when it moved on.</summary>
    public bool Update()
    {
        var step = Current;
        if (step == null) return false;
        if (_sim.Raining) _sawRain = true;
        if (step.Done == null || !step.Done(_sim, this)) return false;
        Advance();
        return true;
    }

    /// <summary>Move to the next step (the Next button on steps with nothing to check).</summary>
    public void Advance()
    {
        if (!Active) return;
        _sim.TutorialStep++;
        if (!Active)
        {
            Finish();
            return;
        }
        Current!.Enter?.Invoke(_sim);
    }

    /// <summary>End the tutorial (finished or skipped): the garden goes back to its normal rhythm.</summary>
    public void Finish()
    {
        _sim.TutorialStep = -1;
        _sim.NextRainIn = Math.Min(_sim.NextRainIn, SimConfig.RainMinGapSeconds);
        _sim.DelaySpider(-1);
    }

    private bool RainPassed(Sim s) => _sawRain && !s.Raining;

    private static bool DeepNursery(Sim s)
    {
        var w = s.World;
        for (int y = 22; y < w.Height; y++)
        for (int x = 0; x < w.Width; x++)
        {
            int i = w.Index(x, y);
            if (w.Rooms[i] == Room.Nursery && w.Cells[i] == CellType.Tunnel && s.ToSurface.Reachable(i)) return true;
        }
        return false;
    }

    private static int TrailLength(Sim s)
    {
        int n = 0;
        foreach (float g in s.World.Guide) if (g > 1f) n++;
        return n;
    }
}
