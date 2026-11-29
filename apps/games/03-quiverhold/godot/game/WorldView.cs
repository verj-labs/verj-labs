using System;
using System.Collections.Generic;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// The land: a ground mesh coloured from a texture the sim's grid is painted into (each
/// resource's ground colour, roads, blight), fog of war, hills beyond the map edge, water, the
/// nests, and resources drawn by their "model" archetype (tree, rock, ore) as MultiMeshes.
/// Redraws only what changed.
/// </summary>
public partial class WorldView : Node3D
{
    private const int Px = 4;            // ground texture pixels per tile
    private const int Skirt = 26;        // tiles of scenery beyond the map edge

    private Sim _sim = null!;
    private Image _ground = null!, _overlay = null!;
    private ImageTexture _groundTex = null!, _overlayTex = null!;
    private MultiMeshInstance3D _pines = null!, _broad = null!, _stumps = null!, _rocks = null!, _ore = null!;
    private int _terrainVersion = -1, _blightVersion = -1, _harvests = -1, _fogVersion = -1, _seen = -1, _roadHash, _territoryHash;
    private sbyte[] _startRes = Array.Empty<sbyte>();
    private readonly List<Transform3D> _skirtPines = new(), _skirtBroad = new(), _skirtRocks = new();
    private readonly List<MeshInstance3D> _nests = new();
    private float _fogTimer;
    private bool _fogOn;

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
        Mats.Terrain.SetShaderParameter("fog", sim.Fog ? 1f : 0f);

        AddChild(new MeshInstance3D { Mesh = GroundMesh(), MaterialOverride = Mats.Terrain });
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(n, n) },
            MaterialOverride = Mats.Water,
            Position = new Vector3(n / 2f, -0.2f, n / 2f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        _pines = Multi(Models.Pine());
        _broad = Multi(Models.Broadleaf());
        _stumps = Multi(Models.Stump());
        _rocks = Multi(Models.Rock(false));
        _ore = Multi(Models.Rock(true));
        _startRes = (sbyte[])sim.Map.Res.Clone();
        Scenery();
        foreach (var nest in sim.Map.Nests)
        {
            var mi = new MeshInstance3D { Mesh = Models.Nest(), MaterialOverride = Models.MaterialFor(Models.Nest()), Position = new Vector3(nest.X + 0.5f, 0, nest.Y + 0.5f) };
            AddChild(mi);
            _nests.Add(mi);
        }
        Refresh(force: true);
    }

    private MultiMeshInstance3D Multi(Mesh mesh)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        var inst = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Models.MaterialFor(mesh) };
        AddChild(inst);
        return inst;
    }

    public void Refresh(bool force = false, double delta = 0)
    {
        var m = _sim.Map;
        int roads = 17, territory = 0;
        for (int i = 0; i < m.Road.Length; i++) if (m.Road[i]) roads = roads * 31 + i;
        foreach (var b in _sim.Buildings)
            if (b.Def.Territory > 0 && b.Built) territory = territory * 31 + b.Id;
        bool terrain = _sim.TerrainVersion != _terrainVersion;
        if (force || terrain || roads != _roadHash || _sim.BlightVersion != _blightVersion) PaintGround();
        // While choosing where to land, the whole valley is shown (scouted from the road in).
        bool fogOn = _sim.Fog && _sim.Phase != Phase.Landing;
        Mats.Terrain.SetShaderParameter("fog", fogOn ? 1f : 0f);
        if (fogOn != _fogOn) { _fogOn = fogOn; force = true; }
        _fogTimer -= (float)delta;
        bool fog = _sim.FogVersion != _fogVersion && _fogTimer <= 0;
        int seen = fog || force ? CountSeen() : _seen;
        if (force || terrain || _sim.Harvests != _harvests || seen != _seen) PlaceNature();
        if (force || fog || territory != _territoryHash || _sim.BlightVersion != _blightVersion)
        {
            PaintOverlay();
            _fogTimer = 0.25f;
            _fogVersion = _sim.FogVersion;
        }
        _terrainVersion = _sim.TerrainVersion;
        _harvests = _sim.Harvests;
        _seen = seen;
        _roadHash = roads;
        _territoryHash = territory;
        _blightVersion = _sim.BlightVersion;
        for (int k = 0; k < _nests.Count; k++)
        {
            var n = _sim.Map.Nests[k];
            _nests[k].Visible = !_fogOn || _sim.Map.Seen[m.Index(n.X, n.Y)];
        }
    }

    private int CountSeen()
    {
        int n = 0;
        foreach (bool s in _sim.Map.Seen) if (s) n++;
        return n;
    }

    private void PaintGround()
    {
        var m = _sim.Map;
        int w = m.W * Px;
        var data = new byte[w * m.H * Px * 3];
        for (int y = 0; y < m.H; y++)
        for (int x = 0; x < m.W; x++)
        {
            int i = m.Index(x, y);
            var r = m.ResAt(i);
            var baseCol = r == null ? Palette.Grass : Models.Hex(r.Ground);
            for (int py = 0; py < Px; py++)
            for (int px = 0; px < Px; px++)
            {
                float h = Rng.Hash(x * Px + px, y * Px + py, 5);
                Color c = r == null
                    ? (h < 0.5f ? Palette.Grass : Palette.Grass.Lerp(Palette.GrassDark, 0.5f))
                    : r.Fertile ? (py % 2 == 0 ? baseCol : baseCol.Lightened(0.1f)) : baseCol.Darkened(h * 0.12f);
                if (m.Road[i])
                {
                    bool edge = px == 0 && !Road(x - 1, y) || px == Px - 1 && !Road(x + 1, y) || py == 0 && !Road(x, y - 1) || py == Px - 1 && !Road(x, y + 1);
                    var road = _sim.C.RoadDef != null ? Models.Hex(_sim.C.RoadDef.Color) : Palette.Road;
                    c = edge ? road.Darkened(0.15f) : road.Darkened(h * 0.1f);
                }
                float bl = m.Blight[i];
                if (bl > 0)
                {
                    float finger = Math.Clamp(bl * 1.6f - 0.3f + (h - 0.5f) * 0.5f, 0, 1);
                    c = c.Lerp(Palette.Blight.Lerp(Palette.BlightGlow, h > 0.92f ? 0.35f : 0), finger);
                }
                int o = ((y * Px + py) * w + x * Px + px) * 3;
                data[o] = (byte)(c.R * 255);
                data[o + 1] = (byte)(c.G * 255);
                data[o + 2] = (byte)(c.B * 255);
            }
        }
        _ground.SetData(w, m.H * Px, false, Image.Format.Rgb8, data);
        _groundTex.Update(_ground);
    }

    private bool Road(int x, int y) => _sim.Map.In(x, y) && _sim.Map.Road[_sim.Map.Index(x, y)];

    /// <summary>R: territory, G: blight, B: explored, A: in sight now.</summary>
    private void PaintOverlay()
    {
        var m = _sim.Map;
        var data = new byte[m.W * m.H * 4];
        for (int y = 0; y < m.H; y++)
        for (int x = 0; x < m.W; x++)
        {
            int i = m.Index(x, y);
            int o = i * 4;
            data[o] = (byte)(_sim.HallOrNull != null && _sim.InTerritory(x, y) ? 255 : 0);
            data[o + 1] = (byte)(m.Blight[i] * 255);
            data[o + 2] = (byte)(!_sim.Fog || m.Seen[i] ? 255 : 0);
            data[o + 3] = (byte)(!_sim.Fog || m.Visible[i] ? 255 : 0);
        }
        _overlay.SetData(m.W, m.H, false, Image.Format.Rgba8, data);
        _overlayTex.Update(_overlay);
    }

    /// <summary>Trees, rocks and ore by their resource's model archetype; nothing in unexplored fog.</summary>
    private void PlaceNature()
    {
        var m = _sim.Map;
        var pines = new List<Transform3D>(); var broad = new List<Transform3D>(); var stumps = new List<Transform3D>();
        var rocks = new List<Transform3D>(); var ore = new List<Transform3D>();
        for (int i = 0; i < m.Res.Length; i++)
        {
            if (_fogOn && !m.Seen[i]) continue;
            int x = m.X(i), y = m.Y(i);
            float h1 = Rng.Hash(x, y, 1), h2 = Rng.Hash(x, y, 2), h3 = Rng.Hash(x, y, 3);
            var r = m.ResAt(i);
            switch (r?.Model)
            {
                case "tree":
                {
                    float full = r.Amount > 0 ? m.Amount[i] / (float)r.Amount : 1;
                    int trees = full >= 0.6f ? 2 : 1;
                    for (int t = 0; t < trees; t++)
                    {
                        float ox = t == 0 ? 0.3f + h1 * 0.4f : 0.15f + h3 * 0.3f, oz = t == 0 ? 0.3f + h2 * 0.4f : 0.55f + h1 * 0.3f;
                        float s = (0.75f + h3 * 0.5f) * (0.3f + 0.7f * full) * (t == 0 ? 1.1f : 0.85f);
                        var xf = Xf(x + ox, y + oz, s, h2 * 6);
                        if (Rng.Hash(x, y + t * 3, 9) < 0.72f) pines.Add(xf); else broad.Add(xf);
                    }
                    break;
                }
                case "rock": rocks.Add(Xf(x + 0.5f, y + 0.5f, 0.85f + h1 * 0.5f, h2 * 6)); break;
                case "ore": ore.Add(Xf(x + 0.5f, y + 0.5f, 0.85f + h1 * 0.5f, h2 * 6)); break;
                case null:
                    if (_startRes[i] >= 0 && _sim.C.Resources[_startRes[i]].Model == "tree" && m.BuildingAt[i] < 0 && !m.Road[i] && Rng.Hash(i, 7, 3) < 0.45f)
                        stumps.Add(Xf(x + 0.3f + h1 * 0.4f, y + 0.3f + h2 * 0.4f, 1, h3 * 6));
                    break;
            }
        }
        Fill(_pines, _skirtPines, pines);
        Fill(_broad, _skirtBroad, broad);
        Fill(_stumps, null, stumps);
        Fill(_rocks, _skirtRocks, rocks);
        Fill(_ore, null, ore);
    }

    private static Transform3D Xf(float x, float z, float scale, float yaw) =>
        new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * scale), new Vector3(x, 0, z));

    private static void Fill(MultiMeshInstance3D mmi, List<Transform3D>? first, List<Transform3D> rest)
    {
        var mm = mmi.Multimesh;
        mm.InstanceCount = (first?.Count ?? 0) + rest.Count;
        int k = 0;
        if (first != null) foreach (var t in first) mm.SetInstanceTransform(k++, t);
        foreach (var t in rest) mm.SetInstanceTransform(k++, t);
    }

    /// <summary>Forest and hills beyond the map edge, so the valley sits in a landscape.</summary>
    private void Scenery()
    {
        var m = _sim.Map;
        for (int y = -Skirt; y < m.H + Skirt; y++)
        for (int x = -Skirt; x < m.W + Skirt; x++)
        {
            if (m.In(x, y)) continue;
            float d = MathF.Max(MathF.Max(-x, x - m.W + 1), MathF.Max(-y, y - m.H + 1));
            float h = Rng.Hash(x, y, 21);
            float dens = Rng.ValueNoise(x / 5f, y / 5f, 4);
            if (h < 0.25f + dens * 0.5f && d > 1)
            {
                var xf = Xf(x + 0.5f, y + 0.5f, 0.9f + Rng.Hash(x, y, 22) * 0.7f, h * 20);
                xf.Origin = new Vector3(xf.Origin.X, Height(x + 0.5f, y + 0.5f), xf.Origin.Z);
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
            if (m.In(x, z) && m.ResAt(m.Index(x, z))?.Model == "water") return true;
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
