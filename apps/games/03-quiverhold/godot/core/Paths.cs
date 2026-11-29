using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>
/// Pathfinding on the grid. Carriers use A* (roads are cheaper; carts may only use roads).
/// The horde reads flow fields, one per target group ("any" building, "storage"...), that lead
/// every tile to the nearest target, through walls only when that is shorter.
/// </summary>
public sealed class Paths
{
    private readonly Map _m;
    private readonly Func<int, Building?> _building;
    private readonly float[] _g;
    private readonly int[] _from, _stamp;
    private int _run;
    private readonly PriorityQueue<int, float> _open = new();
    private readonly Dictionary<string, float[]> _flows = new();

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
    }

    // ---------- carriers and carts ----------

    public bool Walkable(int i)
    {
        if (_m.Solid(i)) return false;
        var b = _building(i);
        return b == null || b.Def.Gate || b.Def.Road;
    }

    private bool CartWay(int i) => _m.Road[i] && Walkable(i);

    private float StepCost(int i) => 1f / MathF.Max(0.2f, _m.WalkSpeed(i));

    /// <summary>A path from a tile to a tile next to the target's footprint (excludes the start).
    /// Carts keep to roads and must end on a road next to the target.</summary>
    public bool FindPath(int start, Building target, List<int> path, bool cart = false)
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
        int found = -1, guard = 0;
        while (_open.Count > 0 && guard++ < 30000)
        {
            int cur = _open.Dequeue();
            int cx = _m.X(cur), cy = _m.Y(cur);
            if (cx >= tx0 && cx <= tx1 && cy >= ty0 && cy <= ty1 && !target.Covers(cx, cy) && (!cart || _m.Road[cur])) { found = cur; break; }
            float gc = _g[cur];
            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d], ny = cy + DY[d];
                if (!_m.In(nx, ny)) continue;
                int ni = _m.Index(nx, ny);
                if (!Walkable(ni)) continue;
                if (d >= 4 && (!Walkable(_m.Index(cx + DX[d], cy)) || !Walkable(_m.Index(cx, cy + DY[d])))) continue;
                // A cart keeps to roads; it only leaves one to get back onto it (at a high cost).
                float step = cart ? (_m.Road[ni] ? 0.6f : 8f) : StepCost(ni);
                float ng = gc + step * (d >= 4 ? 1.4142f : 1f);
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

    /// <summary>Is any tile next to the building a road (so a cart can reach it)?</summary>
    public bool RoadBeside(Building b)
    {
        for (int y = b.Y - 1; y <= b.Y + b.Size; y++)
        for (int x = b.X - 1; x <= b.X + b.Size; x++)
        {
            if (!_m.In(x, y) || b.Covers(x, y)) continue;
            if (CartWay(_m.Index(x, y))) return true;
        }
        return false;
    }

    // ---------- the horde ----------

    public float HordeCost(int i)
    {
        if (_m.Solid(i)) return Unreachable;
        var b = _building(i);
        if (b != null && b.Def.Wall) return 4f + b.Hp / 30f;
        var r = _m.ResAt(i);
        return r?.HordeCost ?? 1f;
    }

    public bool HasFlow => _flows.ContainsKey("any");

    public float[] Flow(string group = "any") => _flows.TryGetValue(group, out var f) ? f : _flows["any"];

    /// <summary>Rebuild the flow field of a group: Dijkstra from every target building's tiles.</summary>
    public void BuildFlow(string group, Func<Building, bool> isTarget)
    {
        if (!_flows.TryGetValue(group, out var flow)) _flows[group] = flow = new float[_m.W * _m.H];
        Array.Fill(flow, Unreachable);
        _open.Clear();
        bool any = false;
        for (int i = 0; i < flow.Length; i++)
        {
            var b = _building(i);
            if (b == null || b.Def.Wall || b.Def.Road || !isTarget(b)) continue;
            flow[i] = 0;
            _open.Enqueue(i, 0);
            any = true;
        }
        if (!any && group != "any") { Array.Copy(Flow("any"), flow, flow.Length); return; }
        while (_open.TryDequeue(out int cur, out float dist))
        {
            if (dist > flow[cur]) continue;
            int cx = _m.X(cur), cy = _m.Y(cur);
            float leave = EnterCost(cur, flow);
            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d], ny = cy + DY[d];
                if (!_m.In(nx, ny)) continue;
                int ni = _m.Index(nx, ny);
                if (_m.Solid(ni)) continue;
                if (d >= 4 && (_m.Solid(_m.Index(cx + DX[d], cy)) || _m.Solid(_m.Index(cx, cy + DY[d])))) continue;
                float nd = flow[cur] + leave * (d >= 4 ? 1.4142f : 1f);
                if (nd < flow[ni]) { flow[ni] = nd; _open.Enqueue(ni, nd); }
            }
        }
    }

    /// <summary>Stepping onto a target costs 1 (the attack); other buildings and walls cost by strength.</summary>
    private float EnterCost(int i, float[] flow)
    {
        if (flow[i] == 0) return 1f;
        var b = _building(i);
        if (b != null && !b.Def.Wall && !b.Def.Road) return 3f + b.Hp / 60f;
        return HordeCost(i);
    }

    /// <summary>The neighbour a horde member on this tile should step to, or -1.</summary>
    public int Downhill(int i, string group = "any")
    {
        var flow = Flow(group);
        int cx = _m.X(i), cy = _m.Y(i);
        int best = -1;
        float bestV = flow[i] >= Unreachable ? Unreachable : flow[i] + 0.01f;
        for (int d = 0; d < 8; d++)
        {
            int nx = cx + DX[d], ny = cy + DY[d];
            if (!_m.In(nx, ny)) continue;
            int ni = _m.Index(nx, ny);
            if (_m.Solid(ni)) continue;
            if (d >= 4 && (Blocks(_m.Index(cx + DX[d], cy)) || Blocks(_m.Index(cx, cy + DY[d])))) continue;
            float v = flow[ni] + EnterCost(ni, flow) * (d >= 4 ? 1.4142f : 1f);
            if (v < bestV) { bestV = v; best = ni; }
        }
        return best;
    }

    private bool Blocks(int i)
    {
        if (_m.Solid(i)) return true;
        var b = _building(i);
        return b != null && !b.Def.Road;
    }

    /// <summary>Is there a wall or gate on the straight line between two points?</summary>
    public bool WallBetween(float ax, float ay, float bx, float by)
    {
        float d = Map.Dist(ax, ay, bx, by);
        int steps = Math.Max(1, (int)(d * 2.5f));
        for (int s = 1; s < steps; s++)
        {
            float t = s / (float)steps;
            int x = (int)(ax + (bx - ax) * t), y = (int)(ay + (by - ay) * t);
            if (!_m.In(x, y)) continue;
            var b = _building(_m.Index(x, y));
            if (b != null && b.Def.Wall) return true;
        }
        return false;
    }
}

/// <summary>Buckets enemies by area so "who is near this point" does not scan the whole horde.</summary>
public sealed class SpatialGrid
{
    private const int Cell = 4;
    private readonly int _cw, _ch;
    private readonly List<Enemy>[] _cells;

    public SpatialGrid(int w, int h)
    {
        _cw = w / Cell + 1;
        _ch = h / Cell + 1;
        _cells = new List<Enemy>[_cw * _ch];
        for (int i = 0; i < _cells.Length; i++) _cells[i] = new List<Enemy>();
    }

    public void Rebuild(List<Enemy> enemies)
    {
        foreach (var c in _cells) c.Clear();
        foreach (var e in enemies)
        {
            if (e.Dead) continue;
            int cx = Math.Clamp((int)e.X / Cell, 0, _cw - 1), cy = Math.Clamp((int)e.Y / Cell, 0, _ch - 1);
            _cells[cy * _cw + cx].Add(e);
        }
    }

    /// <summary>Calls f for every live enemy whose cell is within r of the point (check distance yourself).</summary>
    public void Near(float x, float y, float r, Action<Enemy> f)
    {
        int x0 = Math.Max(0, (int)((x - r) / Cell)), x1 = Math.Min(_cw - 1, (int)((x + r) / Cell));
        int y0 = Math.Max(0, (int)((y - r) / Cell)), y1 = Math.Min(_ch - 1, (int)((y + r) / Cell));
        for (int cy = y0; cy <= y1; cy++)
        for (int cx = x0; cx <= x1; cx++)
            foreach (var e in _cells[cy * _cw + cx])
                if (!e.Dead) f(e);
    }

    public bool Any(float x, float y, float r, Func<Enemy, bool> pred)
    {
        int x0 = Math.Max(0, (int)((x - r) / Cell)), x1 = Math.Min(_cw - 1, (int)((x + r) / Cell));
        int y0 = Math.Max(0, (int)((y - r) / Cell)), y1 = Math.Min(_ch - 1, (int)((y + r) / Cell));
        for (int cy = y0; cy <= y1; cy++)
        for (int cx = x0; cx <= x1; cx++)
            foreach (var e in _cells[cy * _cw + cx])
                if (!e.Dead && pred(e)) return true;
        return false;
    }
}
