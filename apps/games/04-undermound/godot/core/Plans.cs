using System;

namespace Undermound.Core;

/// <summary>
/// Ready-made dig orders: the sensible nest a decent player builds in the first spring. Used by
/// the screenshot script, the balance tool and the tests, so they all play the same colony.
/// </summary>
public static class Plans
{
    /// <summary>
    /// A gallery to a big granary on the left, a deep shaft to a nursery with a sump below it,
    /// and a store branch on the right.
    /// </summary>
    public static void GoodNest(Sim sim)
    {
        int ex = SimConfig.Width / 2;
        DigLine(sim, ex - 6, 13, ex - 22, 22);
        Rect(sim, ex - 34, 20, ex - 22, 25, dig: true);
        Rect(sim, ex - 34, 20, ex - 22, 25, room: Room.Store);
        for (int y = 14; y <= 31; y++) sim.PaintDig(ex, y, 0, true);
        Rect(sim, ex - 7, 32, ex + 7, 35, dig: true);
        Rect(sim, ex - 7, 33, ex + 7, 35, room: Room.Nursery);
        // The sump: a pit below the far end of the nursery that the water reaches first.
        for (int y = 36; y <= 41; y++) sim.PaintDig(ex + 7, y, 0, true);
        Rect(sim, ex + 5, 40, ex + 12, 42, dig: true);
        DigLine(sim, ex + 12, 6, ex + 26, 12);
        Rect(sim, ex + 26, 11, ex + 34, 14, dig: true);
        Rect(sim, ex + 26, 12, ex + 34, 14, room: Room.Store);
    }

    /// <summary>The small chamber a founding queen digs: a shaft and a little nursery at its foot.</summary>
    public static void FoundingChamber(Sim sim)
    {
        int ex = SimConfig.Width / 2;
        for (int y = 1; y <= 9; y++) sim.PaintDig(ex, y, 0, true);
        Rect(sim, ex - 2, 10, ex + 1, 11, dig: true, room: Room.Nursery);
        // A little pit below the chamber catches the first rain (workers dig it after she seals in).
        for (int y = 12; y <= 13; y++) sim.PaintDig(ex - 1, y, 0, true);
        Rect(sim, ex - 2, 14, ex, 14, dig: true);
    }

    /// <summary>
    /// After founding, grow the nest to the size of the old starter nest (a nursery, a sump and a
    /// store) and then on to the good nest. Used by the balance tool and the tests.
    /// </summary>
    public static void AfterFounding(Sim sim)
    {
        int ex = SimConfig.Width / 2;
        Rect(sim, ex - 5, 11, ex + 4, 13, dig: true, room: Room.Nursery);
        for (int y = 14; y <= 16; y++) sim.PaintDig(ex, y, 0, true);
        Rect(sim, ex - 2, 17, ex + 2, 18, dig: true);
        Rect(sim, ex + 1, 6, ex + 6, 6, dig: true);
        Rect(sim, ex + 7, 5, ex + 11, 7, dig: true, room: Room.Store);
        GoodNest(sim);
    }

    public static void Rect(Sim sim, int x0, int y0, int x1, int y1, bool dig = false, Room room = Room.None)
    {
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            if (dig) sim.PaintDig(x, y, 0, true);
            if (room != Room.None) sim.PaintRoom(x, y, 0, room);
        }
    }

    /// <summary>Order a tunnel from one cell to another as a connected staircase.</summary>
    public static void DigLine(Sim sim, int x0, int y0, int x1, int y1)
    {
        int x = x0, y = y0;
        sim.PaintDig(x, y, 0, true);
        while (x != x1 || y != y1)
        {
            float tx = x1 == x0 ? 1 : (float)(x - x0) / (x1 - x0);
            float ty = y1 == y0 ? 1 : (float)(y - y0) / (y1 - y0);
            if (x != x1 && (tx <= ty || y == y1)) x += Math.Sign(x1 - x0);
            else y += Math.Sign(y1 - y0);
            sim.PaintDig(x, y, 0, true);
        }
    }
}
