using Godot;

namespace Quiverhold.Game;

/// <summary>Shared materials. Everything is vertex-coloured; vertex alpha below 0.5 glows.</summary>
public static class Mats
{
    private const string SolidCode = @"
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_schlick_ggx;
uniform float glow = 0.4;
instance uniform float dim = 0.0;
instance uniform float flash = 0.0;
instance uniform float fade = 1.0;
varying float hit;
void vertex() {
    hit = INSTANCE_CUSTOM.r;
}
vec3 lin(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }
void fragment() {
    vec3 c = lin(COLOR.rgb);
    float e = COLOR.a < 0.5 ? 1.0 : 0.0;
    c = mix(c, vec3(dot(c, vec3(0.3, 0.5, 0.2))) * 0.3, dim);
    ALBEDO = c * fade;
    ROUGHNESS = 0.88;
    SPECULAR = 0.2;
    EMISSION = c * e * (0.6 + 2.4 * glow) * (1.0 - dim * 0.7) + vec3(1.0, 0.92, 0.8) * max(hit, flash) * 0.9;
}";

    private const string TerrainCode = @"
shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
uniform sampler2D ground : source_color, filter_nearest, repeat_disable;
uniform sampler2D overlay : filter_linear, repeat_disable;
uniform float show_territory = 0.0;
uniform float supply = 0.0;
uniform float map_size = 72.0;
uniform float night = 0.0;
uniform float fog = 0.0;
varying vec3 wpos;
void vertex() {
    wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void fragment() {
    vec2 uv = wpos.xz / map_size;
    bool inside = uv.x >= 0.0 && uv.y >= 0.0 && uv.x <= 1.0 && uv.y <= 1.0;
    vec3 c = inside ? texture(ground, uv).rgb : pow(COLOR.rgb, vec3(2.2));
    c *= 0.94 + 0.12 * hash(floor(wpos.xz * 3.0));
    vec4 o = texture(overlay, uv);
    if (inside) {
        // Blight glows faintly at night.
        EMISSION = vec3(0.012, 0.03, 0.006) * o.g * night;
        if (show_territory > 0.5) {
            c = mix(c, c * vec3(0.5, 0.45, 0.5), (1.0 - smoothstep(0.35, 0.65, o.r)) * 0.75);
            float edge = 1.0 - smoothstep(0.0, 0.12, abs(o.r - 0.5));
            c = mix(c, vec3(1.0, 0.88, 0.45), edge * 0.85);
        }
    }
    c = mix(c, c * 0.3 + vec3(0.004, 0.006, 0.01), supply * 0.85);
    if (inside && fog > 0.5) {
        // Unexplored: dark; explored but out of sight: dimmed.
        float seen = smoothstep(0.3, 0.7, o.b), sight = smoothstep(0.3, 0.7, o.a);
        c = mix(c * 0.08, c * mix(0.6, 1.0, sight), seen);
        EMISSION *= seen;
    }
    ALBEDO = c;
    ROUGHNESS = 0.96;
}";

    private const string BarCode = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, shadows_disabled;
instance uniform float fill = 1.0;
instance uniform vec4 bar_color : source_color = vec4(0.4, 0.9, 0.4, 1.0);
void vertex() {
    // Face the camera.
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}
void fragment() {
    vec2 uv = UV;
    float border = step(uv.x, 0.04) + step(0.96, uv.x) + step(uv.y, 0.12) + step(0.88, uv.y);
    vec3 c = uv.x < fill ? bar_color.rgb : vec3(0.08, 0.07, 0.07);
    float pips = step(0.85, fract(uv.x * 6.0)) * 0.35;
    c = mix(c, c * 0.6, pips);
    ALBEDO = mix(c, vec3(0.02), min(border, 1.0));
    ALPHA = 0.92;
}";

    private const string GhostCode = @"
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
uniform vec4 tint : source_color = vec4(0.4, 1.0, 0.5, 0.45);
void fragment() {
    ALBEDO = mix(pow(COLOR.rgb, vec3(2.2)), tint.rgb, 0.65);
    ALPHA = tint.a;
}";

    private const string PuffCode = @"
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
varying vec4 col;
void vertex() { col = INSTANCE_CUSTOM; }
void fragment() {
    ALBEDO = pow(col.rgb, vec3(2.2));
    ALPHA = col.a;
}";

    public static readonly ShaderMaterial Solid = Make(SolidCode);
    public static readonly ShaderMaterial Terrain = Make(TerrainCode);
    public static readonly ShaderMaterial Bar = Make(BarCode);
    public static readonly ShaderMaterial Puff = Make(PuffCode);

    public static ShaderMaterial Ghost(Color tint)
    {
        var m = Make(GhostCode);
        m.SetShaderParameter("tint", tint);
        return m;
    }

    public static readonly StandardMaterial3D Water = new()
    {
        AlbedoColor = new Color(0.16f, 0.36f, 0.5f, 0.85f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.15f,
        Metallic = 0.1f,
    };

    public static readonly StandardMaterial3D Line = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        NoDepthTest = false,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private static ShaderMaterial Make(string code) => new() { Shader = new Shader { Code = code } };
}
