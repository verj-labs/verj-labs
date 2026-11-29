using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>A Blight nest at the edge of the map: where the horde comes from.</summary>
public sealed class Nest
{
    public string Name = "";
    public int X, Y;
    public int FirstDay;               // the first day it sends waves
}

/// <summary>
/// The tile grid under the 3D art: terrain, resources left on each tile, the building on it,
/// roads and blight. 1 tile is about 2 m.
/// </summary>
public sealed class Map
{
    public readonly int W, H;
    public readonly Terrain[] Terrain;
    public readonly int[] Amount;          // wood, stone or ore left on a resource tile
    public readonly int[] BuildingAt;      // building id, or -1
    public readonly bool[] Road;
    public readonly float[] Blight;        // 0..1
    public readonly List<Nest> Nests = new();
    public int HallX, HallY;               // where the Town Hall stands (top-left tile)

    public Map(int w, int h)
    {
        W = w;
        H = h;
        Terrain = new Terrain[w * h];
        Amount = new int[w * h];
        BuildingAt = new int[w * h];
        Road = new bool[w * h];
        Blight = new float[w * h];
        Array.Fill(BuildingAt, -1);
    }

    public int Index(int x, int y) => y * W + x;
    public int X(int i) => i % W;
    public int Y(int i) => i / W;
    public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;

    /// <summary>Rock, iron and water cannot be walked or built on.</summary>
    public bool Solid(int i) => Terrain[i] is Core.Terrain.Rock or Core.Terrain.Iron or Core.Terrain.Water;

    public const int ForestWood = 6, RockStone = 25, IronOre = 20;

    /// <summary>
    /// "Ashen Vale", the first map: a clearing in the middle, forest to the west, stone to the
    /// east, fertile fields to the south, iron in the far north-west next to a nest. Three nests:
    /// north, east and south-west. Made from a seed but shaped by hand.
    /// </summary>
    public static Map AshenVale(int seed)
    {
        var m = new Map(Config.MapSize, Config.MapSize);
        m.HallX = 34;
        m.HallY = 34;
        float cx = m.HallX + 1.5f, cy = m.HallY + 1.5f;
        for (int y = 0; y < m.H; y++)
        for (int x = 0; x < m.W; x++)
        {
            int i = m.Index(x, y);
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            float n = Rng.ValueNoise(x / 6.5f, y / 6.5f, seed) * 0.65f + Rng.ValueNoise(x / 2.5f, y / 2.5f, seed + 7) * 0.35f;
            float fert = Rng.ValueNoise(x / 9f, y / 9f, seed + 3);
            var t = Core.Terrain.Grass;
            if (fert > 0.55f && dy > 2) t = Core.Terrain.Fertile;
            // Forest: a band to the west of the hall, clumps elsewhere.
            bool westBand = dx < -6 && dx > -17 && MathF.Abs(dy) < 12 && n > 0.36f;
            bool clump = n > 0.63f && d > 10;
            if (westBand || clump) t = Core.Terrain.Forest;
            if (d < 6) t = Core.Terrain.Grass;
            m.Terrain[i] = t;
        }
        // Stone outcrops and iron veins as blobs, a pond and a long lake.
        m.Blob(46, 36, 2.6f, Core.Terrain.Rock, seed + 11);
        m.Blob(30, 52, 2.2f, Core.Terrain.Rock, seed + 12);
        m.Blob(60, 18, 3f, Core.Terrain.Rock, seed + 13);
        m.Blob(17, 15, 2.4f, Core.Terrain.Iron, seed + 14);
        m.Blob(58, 58, 2.2f, Core.Terrain.Iron, seed + 15);
        m.Blob(52, 50, 3.2f, Core.Terrain.Water, seed + 16);
        m.Blob(14, 44, 2.6f, Core.Terrain.Water, seed + 17);
        m.Blob(16, 41, 2.2f, Core.Terrain.Water, seed + 18);

        m.Nests.Add(new Nest { Name = "the north", X = 36, Y = 1, FirstDay = 1 });
        m.Nests.Add(new Nest { Name = "the east", X = 70, Y = 38, FirstDay = 3 });
        m.Nests.Add(new Nest { Name = "the south-west", X = 3, Y = 68, FirstDay = 5 });
        foreach (var nest in m.Nests) m.Clear(nest.X, nest.Y, 3.5f);
        m.Clear(cx, cy, 5);

        for (int i = 0; i < m.Terrain.Length; i++)
            m.Amount[i] = m.Terrain[i] switch
            {
                Core.Terrain.Forest => ForestWood,
                Core.Terrain.Rock => RockStone,
                Core.Terrain.Iron => IronOre,
                _ => 0,
            };
        return m;
    }

    private void Blob(float bx, float by, float r, Terrain t, int seed)
    {
        for (int y = (int)(by - r - 2); y <= by + r + 2; y++)
        for (int x = (int)(bx - r - 2); x <= bx + r + 2; x++)
        {
            if (!In(x, y)) continue;
            float d = MathF.Sqrt((x + 0.5f - bx) * (x + 0.5f - bx) + (y + 0.5f - by) * (y + 0.5f - by));
            if (d < r + (Rng.Hash(x, y, seed) - 0.5f) * 1.4f) Terrain[Index(x, y)] = t;
        }
    }

    private void Clear(float cx, float cy, float r)
    {
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            if (dx * dx + dy * dy < r * r) Terrain[Index(x, y)] = Core.Terrain.Grass;
        }
    }
}
