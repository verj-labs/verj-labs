using System;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// The land: a ground mesh coloured from a texture the sim's grid is painted into (terrain,
/// fields, roads, blight), hills beyond the map edge, water, trees and rocks as MultiMeshes,
/// and the nests. Redraws only what changed.
/// </summary>
public partial class WorldView : Node3D
{
    private const int Px = 4;            // ground texture pixels per tile
    private const int Skirt = 26;        // tiles of scenery beyond the map edge

    private Sim _sim = null!;
    private Image _ground = null!, _overlay = null!;
    private ImageTexture _groundTex = null!, _overlayTex = null!;
    private MultiMeshInstance3D _pines = null!, _broad = null!, _stumps = null!, _rocks = null!, _iron = null!;
    private int _terrainVersion = -1, _blightVersion = -1, _roadHash, _territoryHash;

    public bool ShowTerritory { set => Mats.Terrain.SetShaderParameter("show_territory", value ? 1f : 0f); }
    public float Supply { set => Mats.Terrain.SetShaderParameter("supply", value); }
    public float Night { set => Mats.Terrain.SetShaderParameter("night", value); }

    public void Init(Sim sim)
    {
        _sim = sim;
        int n = sim.Map.W;
        _ground = Image.CreateEmpty(n * Px, n * Px, false, Image.Format.Rgb8);
        _overlay = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        _groundTex = ImageTexture.CreateFromImage(_ground);
        _overlayTex = ImageTexture.CreateFromImage(_overlay);
        Mats.Terrain.SetShaderParameter("ground", _groundTex);
        Mats.Terrain.SetShaderParameter("overlay", _overlayTex);
        Mats.Terrain.SetShaderParameter("map_size", (float)n);

        AddChild(new MeshInstance3D { Mesh = GroundMesh(), MaterialOverride = Mats.Terrain });
        var water = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(n, n) },
            MaterialOverride = Mats.Water,
            Position = new Vector3(n / 2f, -0.2f, n / 2f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(water);

        _pines = Multi(Models.Pine());
        _broad = Multi(Models.Broadleaf());
        _stumps = Multi(Models.Stump());
        _rocks = Multi(Models.Rock(false));
        _iron = Multi(Models.Rock(true));
        Scenery();
        foreach (var nest in sim.Map.Nests)
            AddChild(new MeshInstance3D { Mesh = Models.Nest(), MaterialOverride = Models.MaterialFor(Models.Nest()), Position = new Vector3(nest.X + 0.5f, 0, nest.Y + 0.5f) });
        Refresh(force: true);
    }

    private MultiMeshInstance3D Multi(Mesh mesh)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        var inst = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Models.MaterialFor(mesh) };
        AddChild(inst);
        return inst;
    }

    public void Refresh(bool force = false)
    {
        int roads = 17, territory = 0;
        var m = _sim.Map;
        for (int i = 0; i < m.Road.Length; i += 1) if (m.Road[i]) roads = roads * 31 + i;
        foreach (var b in _sim.Buildings)
            if (b.Def.Territory > 0 && b.Built) territory = territory * 31 + b.Id;
        int terrainVersion = _sim.TerrainVersion;
        if (force || terrainVersion != _terrainVersion || roads != _roadHash || _sim.BlightVersion != _blightVersion)
        {
            PaintGround();
            if (force || terrainVersion != _terrainVersion) PlaceNature();
        }
        if (force || territory != _territoryHash || _sim.BlightVersion != _blightVersion) PaintOverlay();
        _terrainVersion = terrainVersion;
        _roadHash = roads;
        _territoryHash = territory;
        _blightVersion = _sim.BlightVersion;
    }

    private void PaintGround()
    {
        var m = _sim.Map;
        for (int y = 0; y < m.H; y++)
        for (int x = 0; x < m.W; x++)
        {
            int i = m.Index(x, y);
            for (int py = 0; py < Px; py++)
            for (int px = 0; px < Px; px++)
            {
                float h = Rng.Hash(x * Px + px, y * Px + py, 5);
                Color c = m.Terrain[i] switch
                {
                    Terrain.Fertile => (py % 2 == 0 ? Palette.Fertile : Palette.Fertile.Lightened(0.1f)),
                    Terrain.Forest => Palette.ForestFloor,
                    Terrain.Rock or Terrain.Iron => Palette.RockFloor.Darkened(h * 0.15f),
                    Terrain.Water => Palette.Dirt.Darkened(0.4f),
                    _ => h < 0.5f ? Palette.Grass : Palette.Grass.Lerp(Palette.GrassDark, 0.5f),
                };
                if (m.Road[i])
                {
                    bool edge = px == 0 && !Road(x - 1, y) || px == Px - 1 && !Road(x + 1, y) || py == 0 && !Road(x, y - 1) || py == Px - 1 && !Road(x, y + 1);
                    c = edge ? Palette.Road.Darkened(0.15f) : Palette.Road.Darkened(h * 0.1f);
                }
                float bl = m.Blight[i];
                if (bl > 0)
                {
                    float finger = Math.Clamp(bl * 1.6f - 0.3f + (h - 0.5f) * 0.5f, 0, 1);
                    c = c.Lerp(Palette.Blight.Lerp(Palette.BlightGlow, h > 0.92f ? 0.35f : 0), finger);
                }
                _ground.SetPixel(x * Px + px, y * Px + py, c);
            }
        }
        _groundTex.Update(_ground);
    }

    private bool Road(int x, int y) => _sim.Map.In(x, y) && _sim.Map.Road[_sim.Map.Index(x, y)];

    private void PaintOverlay()
    {
        var m = _sim.Map;
        for (int y = 0; y < m.H; y++)
        for (int x = 0; x < m.W; x++)
            _overlay.SetPixel(x, y, new Color(_sim.InTerritory(x, y) ? 1 : 0, m.Blight[m.Index(x, y)], 0, 1));
        _overlayTex.Update(_overlay);
    }

    private void PlaceNature()
    {
        var m = _sim.Map;
        var pines = new System.Collections.Generic.List<Transform3D>();
        var broad = new System.Collections.Generic.List<Transform3D>();
        var stumps = new System.Collections.Generic.List<Transform3D>();
        var rocks = new System.Collections.Generic.List<Transform3D>();
        var iron = new System.Collections.Generic.List<Transform3D>();
        for (int i = 0; i < m.Terrain.Length; i++)
        {
            int x = m.X(i), y = m.Y(i);
            float h1 = Rng.Hash(x, y, 1), h2 = Rng.Hash(x, y, 2), h3 = Rng.Hash(x, y, 3);
            switch (m.Terrain[i])
            {
                case Terrain.Forest:
                {
                    float full = m.Amount[i] / (float)Map.ForestWood;
                    int trees = m.Amount[i] >= 4 ? 2 : 1;
                    for (int t = 0; t < trees; t++)
                    {
                        float ox = t == 0 ? 0.3f + h1 * 0.4f : 0.15f + h3 * 0.3f, oz = t == 0 ? 0.3f + h2 * 0.4f : 0.55f + h1 * 0.3f;
                        float s = (0.75f + h3 * 0.5f) * (0.55f + 0.45f * full) * (t == 0 ? 1.1f : 0.85f);
                        var xf = Xf(x + ox, y + oz, s, h2 * 6);
                        if (Rng.Hash(x, y + t * 3, 9) < 0.72f) pines.Add(xf); else broad.Add(xf);
                    }
                    break;
                }
                case Terrain.Rock: rocks.Add(Xf(x + 0.5f, y + 0.5f, 0.85f + h1 * 0.5f, h2 * 6)); break;
                case Terrain.Iron: iron.Add(Xf(x + 0.5f, y + 0.5f, 0.85f + h1 * 0.5f, h2 * 6)); break;
                case Terrain.Grass when _stumpsWas(i):
                    stumps.Add(Xf(x + 0.3f + h1 * 0.4f, y + 0.3f + h2 * 0.4f, 1, h3 * 6));
                    break;
            }
        }
        // Scenery beyond the edge stays in the first slots.
        Fill(_pines, _skirtPines, pines);
        Fill(_broad, _skirtBroad, broad);
        Fill(_stumps, null, stumps);
        Fill(_rocks, _skirtRocks, rocks);
        Fill(_iron, null, iron);
    }

    /// <summary>A grass tile that was forest at the start (felled) shows a stump.</summary>
    private bool _stumpsWas(int i) => _startForest != null && _startForest[i] && _sim.Map.BuildingAt[i] < 0 && !_sim.Map.Road[i]
                                      && Rng.Hash(i, 7, 3) < 0.45f;

    private bool[]? _startForest;
    private readonly System.Collections.Generic.List<Transform3D> _skirtPines = new(), _skirtBroad = new(), _skirtRocks = new();

    private static Transform3D Xf(float x, float z, float scale, float yaw) =>
        new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * scale), new Vector3(x, 0, z));

    private static void Fill(MultiMeshInstance3D mmi, System.Collections.Generic.List<Transform3D>? first, System.Collections.Generic.List<Transform3D> rest)
    {
        var mm = mmi.Multimesh;
        int n = (first?.Count ?? 0) + rest.Count;
        mm.InstanceCount = n;
        int k = 0;
        if (first != null) foreach (var t in first) mm.SetInstanceTransform(k++, t);
        foreach (var t in rest) mm.SetInstanceTransform(k++, t);
    }

    /// <summary>Forest and hills beyond the map edge, so the valley sits in a landscape.</summary>
    private void Scenery()
    {
        var m = _sim.Map;
        _startForest = new bool[m.Terrain.Length];
        for (int i = 0; i < m.Terrain.Length; i++) _startForest[i] = m.Terrain[i] == Terrain.Forest;
        for (int y = -Skirt; y < m.H + Skirt; y++)
        for (int x = -Skirt; x < m.W + Skirt; x++)
        {
            if (m.In(x, y)) continue;
            float d = MathF.Max(MathF.Max(-x, x - m.W + 1), MathF.Max(-y, y - m.H + 1));
            float h = Rng.Hash(x, y, 21);
            float dens = Rng.ValueNoise(x / 5f, y / 5f, 4);
            if (h < 0.25f + dens * 0.5f && d > 1)
            {
                float hgt = Height(x + 0.5f, y + 0.5f);
                var xf = Xf(x + 0.5f, y + 0.5f, 0.9f + Rng.Hash(x, y, 22) * 0.7f, h * 20);
                xf.Origin = new Vector3(xf.Origin.X, hgt, xf.Origin.Z);
                if (Rng.Hash(x, y, 23) < 0.75f) _skirtPines.Add(xf); else _skirtBroad.Add(xf);
            }
            else if (h > 0.97f)
            {
                var xf = Xf(x + 0.5f, y + 0.5f, 1 + h, h * 30);
                xf.Origin = new Vector3(xf.Origin.X, Height(x + 0.5f, y + 0.5f), xf.Origin.Z);
                _skirtRocks.Add(xf);
            }
        }
    }

    /// <summary>Flat inside the map (water tiles dip), rolling hills outside.</summary>
    public float Height(float x, float z)
    {
        var m = _sim.Map;
        float d = MathF.Max(MathF.Max(-x, x - m.W), MathF.Max(-z, z - m.H));
        if (d <= 0) return 0;
        float hill = Rng.ValueNoise(x / 9f, z / 9f, 31) * 4f + Rng.ValueNoise(x / 3.5f, z / 3.5f, 32) * 0.8f;
        return hill * Math.Clamp(d / 10f, 0, 1);
    }

    private ArrayMesh GroundMesh()
    {
        var m = _sim.Map;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int x0 = -Skirt, x1 = m.W + Skirt;
        int n = x1 - x0 + 1;
        var pos = new Vector3[n, n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = x0 + i, z = x0 + j;
            float y = Height(x, z);
            if (WaterAround((int)x, (int)z)) y = -0.55f;
            pos[i, j] = new Vector3(x, y, z);
        }
        for (int j = 0; j < n - 1; j++)
        for (int i = 0; i < n - 1; i++)
        {
            var a = pos[i, j]; var b = pos[i + 1, j]; var c = pos[i + 1, j + 1]; var d = pos[i, j + 1];
            float hh = (a.Y + c.Y) * 0.5f;
            var col = Palette.Grass.Lerp(Palette.GrassDark, Rng.Hash(i, j, 40) * 0.6f).Lerp(new Color(0.45f, 0.5f, 0.3f), Math.Clamp(hh / 5f, 0, 0.5f));
            Tri(st, a, c, b, col);
            Tri(st, a, d, c, col);
        }
        return st.Commit();
    }

    private bool WaterAround(int vx, int vz)
    {
        var m = _sim.Map;
        for (int dz = -1; dz <= 0; dz++)
        for (int dx = -1; dx <= 0; dx++)
        {
            int x = vx + dx, z = vz + dz;
            if (m.In(x, z) && m.Terrain[m.Index(x, z)] == Terrain.Water) return true;
        }
        return false;
    }

    private static void Tri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        var n = (c - a).Cross(b - a).Normalized();
        if (n.Y < 0) n = -n;
        foreach (var v in new[] { a, b, c })
        {
            st.SetColor(col);
            st.SetNormal(n);
            st.AddVertex(v);
        }
    }
}
