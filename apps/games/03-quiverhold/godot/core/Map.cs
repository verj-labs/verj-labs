using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>Multipliers on numbers, by key ("tower.damage", "out.arrows", "enemy.hp.brute").
/// Difficulty, doctrines and map rules all add to the same table.</summary>
public sealed class Mods
{
    private readonly Dictionary<string, float> _m = new();

    public void Add(IReadOnlyDictionary<string, float>? d)
    {
        if (d == null) return;
        foreach (var (k, v) in d) _m[k] = Get(k) * v;
    }

    public float Get(string key) => _m.TryGetValue(key, out var v) ? v : 1f;
    public float Get(string a, string b) => Get(a) * Get(b);
    public IReadOnlyDictionary<string, float> All => _m;
}

/// <summary>
/// The tile grid under the 3D art: what resource is on each tile and how much is left, the
/// building on it, roads, blight and fog. 1 tile is about 2 m.
/// </summary>
public sealed class Map
{
    public readonly Content C;
    public readonly int W, H;
    public readonly sbyte[] Res;           // resource index, -1 = open ground
    public readonly int[] Amount;
    public readonly float[] Growth;        // seconds toward the next +1 of a growing tile
    public readonly int[] BuildingAt;      // building id, or -1
    public readonly bool[] Road;
    public readonly float[] Blight;        // 0..1
    public readonly bool[] Seen;           // explored
    public readonly bool[] Visible;        // in sight now
    public readonly List<NestDef> Nests = new();
    public int HallX, HallY;

    public Map(Content c, int w, int h)
    {
        C = c;
        W = w;
        H = h;
        int n = w * h;
        Res = new sbyte[n];
        Amount = new int[n];
        Growth = new float[n];
        BuildingAt = new int[n];
        Road = new bool[n];
        Blight = new float[n];
        Seen = new bool[n];
        Visible = new bool[n];
        Array.Fill(Res, (sbyte)-1);
        Array.Fill(BuildingAt, -1);
    }

    public int Index(int x, int y) => y * W + x;
    public int X(int i) => i % W;
    public int Y(int i) => i / W;
    public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;

    public ResourceDef? ResAt(int i) => Res[i] < 0 ? null : C.Resources[Res[i]];
    public bool Is(int i, ResourceDef r) => Res[i] == r.Index;

    /// <summary>Cannot be walked on (rock, water...).</summary>
    public bool Solid(int i) => Res[i] >= 0 && !C.Resources[Res[i]].Walkable;
    public bool Buildable(int i) => Res[i] < 0 || C.Resources[Res[i]].Buildable;
    public float WalkSpeed(int i) => Road[i] ? 1.5f : Res[i] < 0 ? 1 : C.Resources[Res[i]].Speed;

    public void SetRes(int i, ResourceDef? r)
    {
        Res[i] = (sbyte)(r?.Index ?? -1);
        Amount[i] = r?.Amount ?? 0;
        Growth[i] = 0;
    }

    // ---------- generation ----------

    /// <summary>Build a map from its definition: terrain operations in order, then nests.</summary>
    public static Map Generate(Content c, MapDef def, int seed)
    {
        var m = new Map(c, def.Size, def.Size);
        m.HallX = def.HallX;
        m.HallY = def.HallY;
        int hs = c.Hall.Size;
        float hx = def.HallX + hs / 2f, hy = def.HallY + hs / 2f;
        foreach (var op in def.Terrain) m.Apply(op, seed, hx, hy);
        foreach (var n in def.Nests)
        {
            m.Nests.Add(n);
            m.Circle(n.X + 0.5f, n.Y + 0.5f, 3.5f, null, null);
        }
        if (!def.ChooseLanding) m.Circle(hx, hy, 4, null, null);
        return m;
    }

    private ResourceDef? ResOf(string? id) => id == null || id == "none" ? null : C.Resource(id);

    private bool OnlyOk(int i, string? only) =>
        only == null || (only == "none" ? Res[i] < 0 : Res[i] >= 0 && C.Resources[Res[i]].Id == only);

    private void Apply(TerrainOp op, int seed, float hx, float hy)
    {
        var r = ResOf(op.Resource);
        int s = seed + op.Seed;
        switch (op.Op)
        {
            case "noise":
                ForRect(op, (x, y, i) =>
                {
                    float d = Dist(x + 0.5f, y + 0.5f, hx, hy);
                    if (d < op.MinDist || d > op.MaxDist || !OnlyOk(i, op.Only)) return;
                    float mix = op.Mix;                              // weight of the coarse octave
                    float n = Rng.ValueNoise(x / op.Scale, y / op.Scale, s) * mix
                              + Rng.ValueNoise(x / Fine(op), y / Fine(op), s + 7) * (1 - mix);
                    if (n > op.Threshold) SetRes(i, r);
                });
                break;
            case "rect":
                ForRect(op, (x, y, i) => { if (OnlyOk(i, op.Only)) SetRes(i, r); });
                break;
            case "blob":
                Blob(op.X, op.Y, op.R, r, s);
                break;
            case "clear":
            case "circle":
                Circle(op.X, op.Y, op.R, r, op.Only);
                break;
            case "line":
                Line(op, r);
                break;
            case "scatter":
            {
                var rng = new Rng((ulong)(s * 7919 + 13));
                var rect = op.Rect ?? new float[] { 0, 0, W - 1, H - 1 };
                for (int k = 0; k < op.Count; k++)
                {
                    float x = rng.Range(rect[0], rect[2]), y = rng.Range(rect[1], rect[3]);
                    if (Dist(x, y, hx, hy) < op.MinDist) continue;
                    Blob(x, y, op.R * rng.Range(0.7f, 1.3f), r, s + k);
                }
                break;
            }
            default:
                throw new ContentException($"Unknown terrain op '{op.Op}'");
        }
    }

    private static float Fine(TerrainOp op) => op.Scale2 > 0 ? op.Scale2 : op.Scale * 0.385f;

    private void ForRect(TerrainOp op, Action<int, int, int> f)
    {
        var rect = op.Rect ?? new float[] { 0, 0, W - 1, H - 1 };
        for (int y = Math.Max(0, (int)rect[1]); y <= Math.Min(H - 1, (int)rect[3]); y++)
        for (int x = Math.Max(0, (int)rect[0]); x <= Math.Min(W - 1, (int)rect[2]); x++)
            f(x, y, Index(x, y));
    }

    public void Blob(float bx, float by, float r, ResourceDef? res, int seed)
    {
        for (int y = (int)(by - r - 2); y <= by + r + 2; y++)
        for (int x = (int)(bx - r - 2); x <= bx + r + 2; x++)
        {
            if (!In(x, y)) continue;
            float d = Dist(x + 0.5f, y + 0.5f, bx, by);
            if (d < r + (Rng.Hash(x, y, seed) - 0.5f) * 1.4f) SetRes(Index(x, y), res);
        }
    }

    public void Circle(float cx, float cy, float r, ResourceDef? res, string? only)
    {
        for (int y = Math.Max(0, (int)(cy - r - 1)); y <= Math.Min(H - 1, (int)(cy + r + 1)); y++)
        for (int x = Math.Max(0, (int)(cx - r - 1)); x <= Math.Min(W - 1, (int)(cx + r + 1)); x++)
        {
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            int i = Index(x, y);
            if (dx * dx + dy * dy < r * r && OnlyOk(i, only)) SetRes(i, res);
        }
    }

    /// <summary>A river or ridge along points, with fords left open at the gap points.</summary>
    private void Line(TerrainOp op, ResourceDef? r)
    {
        if (op.Points == null || op.Points.Length < 2) return;
        for (int k = 0; k + 1 < op.Points.Length; k++)
        {
            var a = op.Points[k];
            var b = op.Points[k + 1];
            float len = Dist(a[0], a[1], b[0], b[1]);
            int steps = Math.Max(1, (int)(len * 3));
            for (int t = 0; t <= steps; t++)
            {
                float f = t / (float)steps;
                float x = a[0] + (b[0] - a[0]) * f, y = a[1] + (b[1] - a[1]) * f;
                float wob = (Rng.ValueNoise(x / 4f, y / 4f, op.Seed + 5) - 0.5f) * 1.2f;
                Circle(x + wob, y, op.Width / 2f + 0.5f, r, op.Only);
            }
        }
        if (op.Gaps == null) return;
        foreach (int g in op.Gaps)
        {
            if (g < 0 || g >= op.Points.Length) continue;
            Circle(op.Points[g][0], op.Points[g][1], op.Width / 2f + 1.6f, null, null);
        }
    }

    public static float Dist(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx, dy = ay - by;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
