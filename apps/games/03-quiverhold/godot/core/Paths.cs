using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>
/// Pathfinding on the grid. Carriers use A* with cheaper roads; the horde reads a flow field
/// that leads every tile to the nearest building, through walls only when that is shorter.
/// </summary>
public sealed class Paths
{
    private readonly Map _m;
    private readonly Func<int, Building?> _building;
    private readonly float[] _g;
    private readonly int[] _from;
    private readonly int[] _stamp;
    private int _run;
    private readonly PriorityQueue<int, float> _open = new();

    public readonly float[] Flow;           // horde: cost to reach the nearest building
    public const float Unreachable = 1e9f;

    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

    public Paths(Map m, Func<int, Building?> building)
    {
        _m = m;
        _building = building;
        int n = m.W * m.H;
        _g = new float[n];
        _from = new int[n];
        _stamp = new int[n];
        Flow = new float[n];
    }

    // ---------- carriers ----------

    /// <summary>Can a carrier walk on this tile? Gates and roads yes; walls and buildings no.</summary>
    public bool Walkable(int i)
    {
        if (_m.Solid(i)) return false;
        var b = _building(i);
        return b == null || b.Kind == Kind.Gate;
    }

    private float StepCost(int i)
    {
        if (_m.Road[i]) return 1f / Config.RoadSpeed;
        if (_m.Terrain[i] == Terrain.Forest) return 1f / Config.ForestSpeed;
        return 1f;
    }

    /// <summary>
    /// A path from a tile to any tile next to a building's footprint. Returns false if there is
    /// none. The path excludes the start tile.
    /// </summary>
    public bool FindPath(int start, Building target, List<int> path)
    {
        path.Clear();
        _run++;
        _open.Clear();
        int tx0 = target.X - 1, ty0 = target.Y - 1, tx1 = target.X + target.Size, ty1 = target.Y + target.Size;
        float gx = target.CX, gy = target.CY;
        _g[start] = 0;
        _from[start] = -1;
        _stamp[start] = _run;
        _open.Enqueue(start, 0);
        int found = -1;
        int guard = 0;
        while (_open.Count > 0 && guard++ < 20000)
        {
            int cur = _open.Dequeue();
            int cx = _m.X(cur), cy = _m.Y(cur);
            if (cx >= tx0 && cx <= tx1 && cy >= ty0 && cy <= ty1 && !target.Covers(cx, cy)) { found = cur; break; }
            float gc = _g[cur];
            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d], ny = cy + DY[d];
                if (!_m.In(nx, ny)) continue;
                int ni = _m.Index(nx, ny);
                if (!Walkable(ni)) continue;
                if (d >= 4 && (!Walkable(_m.Index(cx + DX[d], cy)) || !Walkable(_m.Index(cx, cy + DY[d])))) continue;
                float ng = gc + StepCost(ni) * (d >= 4 ? 1.4142f : 1f);
                if (_stamp[ni] == _run && ng >= _g[ni]) continue;
                _stamp[ni] = _run;
                _g[ni] = ng;
                _from[ni] = cur;
                float h = MathF.Max(MathF.Abs(nx + 0.5f - gx), MathF.Abs(ny + 0.5f - gy)) * 0.66f;
                _open.Enqueue(ni, ng + h);
            }
        }
        if (found < 0) return false;
        for (int c = found; c != start && c >= 0; c = _from[c]) path.Add(c);
        path.Reverse();
        return true;
    }

    /// <summary>Straight-line walking distance estimate between two points.</summary>
    public static float Dist(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx, dy = ay - by;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    // ---------- the horde ----------

    /// <summary>What it costs the horde to enter a tile: walls cost by their strength.</summary>
    public float HordeCost(int i)
    {
        if (_m.Solid(i)) return Unreachable;
        var b = _building(i);
        if (b != null && b.Def.IsWall) return 4f + b.Hp / 30f;
        if (_m.Terrain[i] == Terrain.Forest) return 1.6f;
        return 1f;
    }

    /// <summary>Stepping onto a target building costs 1 (the attack); walls cost by strength.</summary>
    private float EnterCost(int i)
    {
        var b = _building(i);
        return b != null && !b.Def.IsWall ? 1f : HordeCost(i);
    }

    /// <summary>Dijkstra from every building tile (walls excluded) outward.</summary>
    public void BuildFlow()
    {
        Array.Fill(Flow, Unreachable);
        _open.Clear();
        int n = Flow.Length;
        for (int i = 0; i < n; i++)
        {
            var b = _building(i);
            if (b == null || b.Def.IsWall) continue;
            Flow[i] = 0;
            _open.Enqueue(i, 0);
        }
        while (_open.TryDequeue(out int cur, out float dist))
        {
            if (dist > Flow[cur]) continue;
            int cx = _m.X(cur), cy = _m.Y(cur);
            float leave = EnterCost(cur);
            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d], ny = cy + DY[d];
                if (!_m.In(nx, ny)) continue;
                int ni = _m.Index(nx, ny);
                if (_m.Solid(ni)) continue;
                if (d >= 4 && (_m.Solid(_m.Index(cx + DX[d], cy)) || _m.Solid(_m.Index(cx, cy + DY[d])))) continue;
                float nd = Flow[cur] + leave * (d >= 4 ? 1.4142f : 1f);
                if (nd < Flow[ni]) { Flow[ni] = nd; _open.Enqueue(ni, nd); }
            }
        }
    }

    /// <summary>The neighbour a horde member on this tile should step to, or -1.</summary>
    public int Downhill(int i)
    {
        int cx = _m.X(i), cy = _m.Y(i);
        int best = -1;
        float bestV = Flow[i] >= Unreachable ? Unreachable : Flow[i] + 0.01f;
        for (int d = 0; d < 8; d++)
        {
            int nx = cx + DX[d], ny = cy + DY[d];
            if (!_m.In(nx, ny)) continue;
            int ni = _m.Index(nx, ny);
            if (_m.Solid(ni)) continue;
            if (d >= 4 && (Blocks(_m.Index(cx + DX[d], cy)) || Blocks(_m.Index(cx, cy + DY[d])))) continue;
            float v = Flow[ni] + EnterCost(ni) * (d >= 4 ? 1.4142f : 1f);
            if (v < bestV) { bestV = v; best = ni; }
        }
        return best;
    }

    private bool Blocks(int i) => _m.Solid(i) || _building(i) != null;

    /// <summary>Is there a wall or gate on the straight line between two points?</summary>
    public bool WallBetween(float ax, float ay, float bx, float by)
    {
        float d = Dist(ax, ay, bx, by);
        int steps = Math.Max(1, (int)(d * 2.5f));
        for (int s = 1; s < steps; s++)
        {
            float t = s / (float)steps;
            int x = (int)(ax + (bx - ax) * t), y = (int)(ay + (by - ay) * t);
            if (!_m.In(x, y)) continue;
            var b = _building(_m.Index(x, y));
            if (b != null && b.Def.IsWall) return true;
        }
        return false;
    }
}
