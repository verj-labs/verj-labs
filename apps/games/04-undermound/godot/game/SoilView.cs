using System.Collections.Generic;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Draws the soil slab of the ant farm: the cut face of the soil at the front, hollow tunnels
/// with walls and a darker back wall, and a wooden frame. Built in chunks; a chunk is rebuilt
/// only when its cells change.
/// </summary>
public partial class SoilView : Node3D
{
    private World _world = null!;
    private MeshInstance3D[] _chunks = null!;
    private int[] _built = null!;
    private ShaderMaterial _material = null!;

    private readonly List<Vector3> _v = new();
    private readonly List<Vector3> _n = new();
    private readonly List<Color> _c = new();

    public void Init(World world)
    {
        _world = world;
        _chunks = new MeshInstance3D[world.ChunksX * world.ChunksY];
        _built = new int[_chunks.Length];
        System.Array.Fill(_built, -1);
        _material = new ShaderMaterial { Shader = new Shader { Code = SoilShader } };
        _material.SetShaderParameter("soil_map", SoilMap(world));
        _material.SetShaderParameter("map_size", new Vector2(world.Width, world.Height));
        _material.SetShaderParameter("half_width", Layout.HalfWidth);
        for (int k = 0; k < _chunks.Length; k++)
        {
            _chunks[k] = new MeshInstance3D
            {
                MaterialOverride = _material,
                // The slab would shade every tunnel; let light in so the nest reads clearly.
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_chunks[k]);
        }
        BuildFrame();
        Refresh();
    }

    public void Refresh()
    {
        for (int k = 0; k < _chunks.Length; k++)
        {
            if (_built[k] == _world.ChunkVersion[k]) continue;
            _built[k] = _world.ChunkVersion[k];
            BuildChunk(k);
        }
    }

    /// <summary>
    /// Soil detail drawn per pixel: fine grain, crumbs, pebbles and a little lit relief on the
    /// cut face, plus broad variation that hides the cell grid. The vertex colour carries the
    /// soil layer, strata and depth.
    /// </summary>
    private const string SoilShader = @"
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D soil_map : filter_nearest, source_color;
uniform vec2 map_size;
uniform float half_width;
varying vec3 wpos;

void vertex() {
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x),
               mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

float fbm(vec2 p) {
    float v = 0.0, a = 0.5;
    for (int k = 0; k < 4; k++) { v += a * vnoise(p); p = p * 2.03 + 7.1; a *= 0.5; }
    return v;
}

// Distance to the nearest pebble centre (a cheap cellular noise).
float pebbles(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    float d = 1.0;
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++) {
        vec2 g = vec2(float(x), float(y));
        vec2 o = vec2(hash(i + g), hash(i + g + 17.0)) * 0.8 + 0.1;
        d = min(d, length(g + o - f));
    }
    return d;
}

float height(vec2 p) {
    float stones = 1.0 - smoothstep(0.05, 0.3, pebbles(p * 2.6));
    return fbm(p * 3.5) * 0.65 + stones * 0.45;
}

void fragment() {
    vec3 wn = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
    vec3 an = abs(wn);
    vec2 p = an.y > 0.7 ? wpos.xz : (an.x > 0.7 ? wpos.zy : wpos.xy);
    float h = height(p);
    float broad = fbm(p * 0.7 + 3.0);
    vec3 col;
    if (COLOR.a > 0.5) {
        // The cut face: the soil layer comes from the map, sampled through a noise warp so
        // layers meet in crisp, ragged edges instead of blurred cell steps.
        vec2 cell = vec2(wpos.x + half_width, -wpos.y + 1.0);
        vec2 warp = vec2(fbm(p * 0.6 + 11.0), fbm(p * 0.6 + 23.0)) - 0.5;
        warp = warp * 1.6 + (vec2(vnoise(p * 3.0), vnoise(p * 3.0 + 5.0)) - 0.5) * 0.35;
        vec3 layer = vec3(0.0);
        for (int k = 0; k < 4; k++) {
            vec2 o = vec2(float(k % 2), float(k / 2)) * 0.3 - 0.15;
            layer += texture(soil_map, (cell + warp + o) / map_size).rgb;
        }
        col = layer * 0.25 * COLOR.r;
    } else {
        col = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
    }
    col *= 0.74 + 0.42 * h + 0.22 * (broad - 0.5);
    // Light and dark crumbs.
    float c = hash(floor(p * 34.0));
    if (c > 0.965) col *= 1.35;
    else if (c < 0.03) col *= 0.6;
    ALBEDO = col;
    ROUGHNESS = 0.93;
    SPECULAR = 0.25;
    // Relief on the cut face: tilt the normal along the height field.
    if (an.z > 0.7) {
        float e = 0.015;
        float hx = height(p + vec2(e, 0.0)) - h;
        float hy = height(p + vec2(0.0, e)) - h;
        vec3 n = normalize(vec3(-hx / e * 0.035, -hy / e * 0.035, 1.0) * vec3(1.0, 1.0, sign(wn.z)));
        NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    }
}";

    /// <summary>The soil each cell was made of (it never changes: digging only hollows it out).</summary>
    private static ImageTexture SoilMap(World w)
    {
        var img = Image.CreateEmpty(w.Width, w.Height, false, Image.Format.Rgb8);
        for (int y = 0; y < w.Height; y++)
        for (int x = 0; x < w.Width; x++)
        {
            var m = w.Base[w.Index(x, Mathf.Max(1, y))];
            img.SetPixel(x, y, Palette.Soil(m));
        }
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildChunk(int k)
    {
        _v.Clear(); _n.Clear(); _c.Clear();
        int cx = k % _world.ChunksX, cy = k / _world.ChunksX;
        int x0 = cx * World.ChunkSize, y0 = cy * World.ChunkSize;
        for (int y = y0; y < y0 + World.ChunkSize && y < _world.Height; y++)
        for (int x = x0; x < x0 + World.ChunkSize && x < _world.Width; x++)
        {
            if (y == 0) continue;
            int i = _world.Index(x, y);
            if (_world.Cells[i] == CellType.Tunnel) AddTunnel(x, y, i);
            else AddSolid(x, y, i);
        }
        if (_v.Count == 0) { _chunks[k].Mesh = null; return; }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _chunks[k].Mesh = mesh;
    }

    /// <summary>Light and shade of a corner of the cut face (grey, alpha 1: the shader takes the layer colour from the map).</summary>
    private Color FaceShade(CellType m, int cx, int cy)
    {
        float grain = 0.6f * Rng.ValueNoise(cx * 0.35f, cy * 0.35f, 3) + 0.4f * Rng.Hash(cx, cy, 5);
        float band = 1f + 0.06f * Mathf.Sin(cy * 1.3f + 4f * Rng.ValueNoise(cx * 0.05f, 0, 9));
        float depth = 1f - 0.32f * cy / _world.Height;
        float f = (0.88f + 0.24f * grain) * band * depth;
        return new Color(f, f, f, 1f);
    }

    // Colour of a cell corner: soil colour, grain, strata bands and darkening with depth.
    private Color CornerColour(CellType m, int cx, int cy, float shade)
    {
        var baseColour = Blend(cx, cy, m);
        float grain = 0.6f * Rng.ValueNoise(cx * 0.35f, cy * 0.35f, 3) + 0.4f * Rng.Hash(cx, cy, 5);
        float band = 1f + 0.06f * Mathf.Sin(cy * 1.3f + 4f * Rng.ValueNoise(cx * 0.05f, 0, 9));
        float depth = 1f - 0.32f * cy / _world.Height;
        float f = (0.8f + 0.4f * grain) * band * depth * shade;
        if (m == CellType.Rock) f *= 0.85f + 0.4f * Rng.Hash(cx * 3, cy * 7, 2);
        return new Color(baseColour.R * f, baseColour.G * f, baseColour.B * f, 0f);
    }

    /// <summary>Average soil colour of the four cells that share a corner, so layers blend softly.</summary>
    private Color Blend(int cx, int cy, CellType fallback)
    {
        float r = 0, g = 0, b = 0;
        for (int dy = 0; dy <= 1; dy++)
        for (int dx = -1; dx <= 0; dx++)
        {
            int x = cx + dx, y = cy + dy;
            var c = Palette.Soil(x >= 0 && x < _world.Width && y >= 1 && y < _world.Height ? Mat(_world.Index(x, y)) : fallback);
            r += c.R; g += c.G; b += c.B;
        }
        return new Color(r / 4, g / 4, b / 4);
    }

    private CellType Mat(int i) => _world.Cells[i] == CellType.Tunnel ? _world.Base[i] : _world.Cells[i];

    private void AddSolid(int x, int y, int i)
    {
        var m = Mat(i);
        float l = Layout.CellLeft(x), r = l + 1, t = Layout.RowTop(y), b = t - 1;
        float z = Layout.FrontZ;
        AddQuad(new Vector3(l, t, z), new Vector3(r, t, z), new Vector3(r, b, z), new Vector3(l, b, z), Vector3.Back,
            FaceShade(m, x, y - 1), FaceShade(m, x + 1, y - 1),
            FaceShade(m, x + 1, y), FaceShade(m, x, y));
        if (y == 1)
        {
            // The top of the slab: soil with a hint of moss.
            var top = new Color(0.30f, 0.24f, 0.13f) * (0.85f + 0.3f * Rng.Hash(x, 0, 4));
            top.A = 0;
            AddQuad(new Vector3(l, 0, Layout.BackZ), new Vector3(r, 0, Layout.BackZ),
                new Vector3(r, 0, z), new Vector3(l, 0, z), Vector3.Up, top, top, top, top);
        }
    }

    private void AddTunnel(int x, int y, int i)
    {
        var m = Mat(i);
        float l = Layout.CellLeft(x), r = l + 1, t = Layout.RowTop(y), b = t - 1;
        float zb = Layout.BackZ, zf = Layout.FrontZ;
        const float back = 0.4f;
        var room = _world.Rooms[i];
        AddQuad(new Vector3(l, t, zb), new Vector3(r, t, zb), new Vector3(r, b, zb), new Vector3(l, b, zb), Vector3.Back,
            Tint(CornerColour(m, x, y - 1, back), room), Tint(CornerColour(m, x + 1, y - 1, back), room),
            Tint(CornerColour(m, x + 1, y, back), room), Tint(CornerColour(m, x, y, back), room));

        AddFillets(x, y, l, r, t, b);

        // Walls toward solid neighbours (the world edge counts as solid).
        if (Solid(x - 1, y)) Wall(new Vector3(l, t, zb), new Vector3(l, t, zf), new Vector3(l, b, zf), new Vector3(l, b, zb), Vector3.Right, WallColour(x - 1, y));
        if (Solid(x + 1, y)) Wall(new Vector3(r, t, zf), new Vector3(r, t, zb), new Vector3(r, b, zb), new Vector3(r, b, zf), Vector3.Left, WallColour(x + 1, y));
        if (Solid(x, y + 1)) Wall(new Vector3(l, b, zf), new Vector3(r, b, zf), new Vector3(r, b, zb), new Vector3(l, b, zb), Vector3.Up, WallColour(x, y + 1));
        if (y > 1 && Solid(x, y - 1)) Wall(new Vector3(l, t, zb), new Vector3(r, t, zb), new Vector3(r, t, zf), new Vector3(l, t, zf), Vector3.Down, WallColour(x, y - 1));
    }

    /// <summary>
    /// Round off the tunnel's inside corners on the cut face: where both neighbours of a corner
    /// are soil, a small soil-coloured triangle covers it, so tunnels look dug, not stamped.
    /// </summary>
    private void AddFillets(int x, int y, float l, float r, float t, float b)
    {
        const float f = 0.38f;
        float z = Layout.FrontZ + 0.002f;
        bool up = y == 1 ? false : Solid(x, y - 1), down = Solid(x, y + 1), left = Solid(x - 1, y), right = Solid(x + 1, y);
        void Tri(Vector3 a, Vector3 bb, Vector3 c, int nx, int ny)
        {
            var col = FaceShade(_world.InBounds(nx, ny) ? Mat(_world.Index(nx, ny)) : CellType.Clay, nx, ny);
            _v.Add(a); _v.Add(bb); _v.Add(c);
            for (int k = 0; k < 3; k++) { _n.Add(Vector3.Back); _c.Add(col); }
        }
        if (up && left) Tri(new Vector3(l, t, z), new Vector3(l + f, t, z), new Vector3(l, t - f, z), x - 1, y);
        if (up && right) Tri(new Vector3(r, t, z), new Vector3(r, t - f, z), new Vector3(r - f, t, z), x + 1, y);
        if (down && left) Tri(new Vector3(l, b, z), new Vector3(l, b + f, z), new Vector3(l + f, b, z), x - 1, y);
        if (down && right) Tri(new Vector3(r, b, z), new Vector3(r - f, b, z), new Vector3(r, b + f, z), x + 1, y);
    }

    /// <summary>Rooms show as a warm tint on the back wall: rosy for the nursery, amber for a store.</summary>
    private static Color Tint(Color c, Room room) => room switch
    {
        Room.Nursery => c.Lerp(new Color(0.62f, 0.36f, 0.34f, 0f), 0.35f),
        Room.Store => c.Lerp(new Color(0.62f, 0.46f, 0.2f, 0f), 0.35f),
        _ => c,
    };

    private bool Solid(int x, int y) => !_world.InBounds(x, y) || !_world.IsWalkable(_world.Index(x, y));

    private Color WallColour(int x, int y)
    {
        var m = _world.InBounds(x, y) ? Mat(_world.Index(x, y)) : CellType.Clay;
        return CornerColour(m, x, y, 0.75f);
    }

    private void Wall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
    {
        var dark = new Color(col.R * 0.7f, col.G * 0.7f, col.B * 0.7f, 0f);
        // Darker toward the back wall, so the cavity reads as deep.
        bool aBack = a.Z < 0, bBack = b.Z < 0, cBack = c.Z < 0, dBack = d.Z < 0;
        // Wound the other way round from the face quads, so Godot sees the lit side as the front.
        AddQuad(d, c, b, a, n, dBack ? dark : col, cBack ? dark : col, bBack ? dark : col, aBack ? dark : col);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color ca, Color cb, Color cc, Color cd)
    {
        _v.Add(a); _v.Add(b); _v.Add(c);
        _v.Add(a); _v.Add(c); _v.Add(d);
        for (int k = 0; k < 6; k++) _n.Add(n);
        _c.Add(ca); _c.Add(cb); _c.Add(cc);
        _c.Add(ca); _c.Add(cc); _c.Add(cd);
    }

    /// <summary>A wooden frame around the slab, like a real ant farm.</summary>
    private void BuildFrame()
    {
        var wood = new StandardMaterial3D
        {
            AlbedoColor = Palette.Wood,
            Roughness = 0.55f,
            AlbedoTexture = WoodGrain(),
            Uv1Triplanar = true,
            Uv1Scale = new Vector3(0.12f, 0.6f, 0.12f),
        };
        float h = _world.Height - 1, w = _world.Width;
        float depth = Layout.SlabDepth + 0.8f;
        void Box(Vector3 centre, Vector3 size)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = size },
                Position = centre,
                MaterialOverride = wood,
            });
        }
        Box(new Vector3(-w / 2 - 0.8f, -h / 2 + 0.6f, 0), new Vector3(1.6f, h + 2.8f, depth));
        Box(new Vector3(w / 2 + 0.8f, -h / 2 + 0.6f, 0), new Vector3(1.6f, h + 2.8f, depth));
        Box(new Vector3(0, -h - 0.8f, 0), new Vector3(w + 3.2f, 1.6f, depth));

    }

    private static NoiseTexture2D WoodGrain()
    {
        var g = new Gradient();
        g.SetColor(0, new Color(0.75f, 0.72f, 0.7f));
        g.SetColor(1, new Color(1.1f, 1.05f, 1f));
        return new NoiseTexture2D
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            ColorRamp = g,
            Noise = new FastNoiseLite { Frequency = 0.02f, FractalOctaves = 3, NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular },
        };
    }
}
