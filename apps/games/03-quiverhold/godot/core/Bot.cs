using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>
/// A simple player that follows a fixed build order on Ashen Vale: wood and arrows first,
/// towers toward each nest as it wakes, food and houses, stone and catapults, palisades,
/// then outposts toward the iron and ballistae. It is the balance check (can a plain build
/// order survive?) and it plays the scripted screenshot run.
/// </summary>
public sealed class Bot
{
    private sealed class Step
    {
        public Kind Kind;
        public int X, Y, X2, Y2;
        public int Day = 1;
        public bool IsLine;
    }

    private readonly Sim _sim;
    private readonly List<Step> _steps = new();
    private int _next;
    private float _wait;

    public int Placed { get; private set; }
    public bool Finished => _next >= _steps.Count;

    public Bot(Sim sim)
    {
        _sim = sim;
        // Day 1: wood, food, arrows, a tower toward the north nest, houses.
        At(Kind.LumberCamp, 25, 34);
        At(Kind.Farm, 34, 43);
        At(Kind.Fletcher, 30, 38);
        At(Kind.ArcherTower, 35, 27);
        At(Kind.LumberCamp, 25, 29);
        At(Kind.House, 39, 39);
        At(Kind.ArcherTower, 39, 28);
        At(Kind.House, 41, 36);
        // Day 2: stone, a depot behind the north towers, the east side.
        At(Kind.Quarry, 42, 33, day: 2);
        At(Kind.Depot, 37, 31, day: 2);
        At(Kind.Stockpile, 29, 33, day: 2);
        At(Kind.ArcherTower, 31, 28, day: 2);
        At(Kind.ArcherTower, 45, 39, day: 2);
        At(Kind.House, 37, 42, day: 2);
        At(Kind.Farm, 30, 45, day: 2);
        // Day 3: shot, catapults and a palisade to the north.
        At(Kind.Stonecutter, 41, 42, day: 3);
        At(Kind.Catapult, 35, 30, day: 3);
        At(Kind.ArcherTower, 46, 33, day: 3);
        At(Kind.Depot, 43, 29, day: 3);
        LineOf(Kind.Palisade, 28, 24, 44, 24, day: 3);
        At(Kind.Fletcher, 31, 41, day: 3);
        At(Kind.House, 42, 45, day: 3);
        LineOf(Kind.Palisade, 49, 27, 49, 44, day: 3);
        // Day 4: outposts toward the iron, the south-west, more houses.
        At(Kind.Catapult, 45, 36, day: 4);
        At(Kind.Outpost, 28, 27, day: 4);
        At(Kind.ArcherTower, 27, 42, day: 4);
        At(Kind.ArcherTower, 24, 45, day: 4);
        At(Kind.House, 38, 45, day: 4);
        At(Kind.Outpost, 22, 21, day: 4);
        At(Kind.Mine, 19, 17, day: 4);
        At(Kind.Forge, 27, 37, day: 5);
        At(Kind.Ballista, 37, 26, day: 5);
        At(Kind.Depot, 28, 45, day: 5);
        At(Kind.Catapult, 30, 47, day: 5);
        At(Kind.House, 33, 47, day: 5);
        LineOf(Kind.Palisade, 20, 40, 20, 52, day: 5);
        LineOf(Kind.Palisade, 21, 53, 30, 53, day: 5);
        At(Kind.Ballista, 46, 42, day: 6);
        At(Kind.ArcherTower, 26, 49, day: 6);
        At(Kind.Farm, 37, 48, day: 6);
        At(Kind.LumberCamp, 18, 31, day: 6);
        At(Kind.Ballista, 31, 50, day: 6);
        At(Kind.ArcherTower, 42, 26, day: 6);
        At(Kind.House, 44, 47, day: 6);
        LineOf(Kind.StoneWall, 28, 23, 44, 23, day: 7);
        At(Kind.Ballista, 32, 25, day: 7);
        At(Kind.Catapult, 40, 30, day: 7);
    }

    private void At(Kind k, int x, int y, int day = 1) => _steps.Add(new Step { Kind = k, X = x, Y = y, Day = day });

    private void LineOf(Kind k, int x0, int y0, int x1, int y1, int day) =>
        _steps.Add(new Step { Kind = k, X = x0, Y = y0, X2 = x1, Y2 = y1, Day = day, IsLine = true });

    /// <summary>Call every tick; it thinks once a second.</summary>
    public void Update(float dt)
    {
        _wait -= dt;
        if (_wait > 0) return;
        _wait = 1;
        ManageAmmo();
        if (Finished) return;
        for (int tries = 0; tries < 3 && !Finished; tries++)
        {
            var s = _steps[_next];
            if (_sim.Day < s.Day) return;
            if (s.IsLine)
            {
                var d = Defs.Of(s.Kind);
                int tiles = Sim.Line(s.X, s.Y, s.X2, s.Y2).Count;
                if (_sim.Uncommitted(Good.Log) < d.Wood * tiles || _sim.Uncommitted(Good.Stone) < d.Stone * tiles) return;
                int mid = (s.X + s.X2) / 2, midY = (s.Y + s.Y2) / 2;
                _sim.PlaceLine(s.Kind, s.X, s.Y, s.X2, s.Y2);
                // A gate in the middle so carriers can still get out.
                var wall = _sim.BuildingAt(mid, midY);
                if (wall != null && !wall.Built) { _sim.Demolish(wall); _sim.Place(Kind.Gate, mid, midY); }
                Placed++;
                _next++;
                continue;
            }
            if (!_sim.CanAfford(s.Kind)) return;
            var spot = FindSpot(_sim, s.Kind, s.X, s.Y);
            var placed = spot != null ? _sim.Place(s.Kind, spot.Value.X, spot.Value.Y) : null;
            if (placed != null)
            {
                Placed++;
                if (s.Kind is Kind.Farm or Kind.LumberCamp) placed.Priority = Priority.High;
            }
            _next++;
        }
    }

    /// <summary>Like a player would: pause ammo makers when there is plenty, so logs go to building.</summary>
    private void ManageAmmo()
    {
        int archers = 0, catapults = 0, ballistae = 0;
        foreach (var b in _sim.Buildings)
        {
            if (b.Kind == Kind.ArcherTower) archers++;
            else if (b.Kind == Kind.Catapult) catapults++;
            else if (b.Kind == Kind.Ballista) ballistae++;
        }
        int arrows = _sim.Total(Good.Arrows, true), shot = _sim.Total(Good.Shot, true), bolts = _sim.Total(Good.Bolts, true);
        foreach (var b in _sim.Buildings)
        {
            if (!b.Built) continue;
            bool plenty = b.Kind switch
            {
                Kind.Fletcher => arrows > 150 + 80 * archers,
                Kind.Stonecutter => shot > 24 + 16 * catapults,
                Kind.Forge => bolts > 30 + 26 * ballistae,
                _ => b.Paused,
            };
            b.Paused = plenty;
        }
    }

    /// <summary>The valid spot nearest the wish that leaves a lane free around it.</summary>
    public static (int X, int Y)? FindSpot(Sim sim, Kind k, int wx, int wy, int radius = 7)
    {
        var d = Defs.Of(k);
        (int, int)? best = null;
        float bestScore = float.MaxValue;
        for (int y = wy - radius; y <= wy + radius; y++)
        for (int x = wx - radius; x <= wx + radius; x++)
        {
            if (sim.CanPlace(k, x, y, checkCost: false) != PlaceError.None) continue;
            if (!LaneFree(sim, x, y, d.Size)) continue;
            float score = MathF.Abs(x - wx) + MathF.Abs(y - wy);
            if (d.Resource != null) score -= MathF.Min(12, sim.ResourceTiles(x, y, d).Count) * 0.25f;
            if (score < bestScore) { bestScore = score; best = (x, y); }
        }
        return best;
    }

    private static bool LaneFree(Sim sim, int x, int y, int size)
    {
        for (int yy = y - 1; yy <= y + size; yy++)
        for (int xx = x - 1; xx <= x + size; xx++)
        {
            bool edge = xx == x - 1 || yy == y - 1 || xx == x + size || yy == y + size;
            if (!edge || !sim.Map.In(xx, yy)) continue;
            var b = sim.BuildingAt(xx, yy);
            if (b != null && !b.Def.IsWall) return false;
            if (sim.Map.Solid(sim.Map.Index(xx, yy)) && size > 1) continue;
        }
        return true;
    }
}
