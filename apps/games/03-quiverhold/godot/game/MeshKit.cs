using System;
using Godot;

namespace Quiverhold.Game;

/// <summary>
/// A tiny low-poly modelling kit: boxes, prisms, cylinders, cones and blobs with flat shading
/// and vertex colours. Every part gets outward normals from its own centre, and materials draw
/// both sides, so the winding order never matters.
/// </summary>
public sealed class MeshKit
{
    private readonly SurfaceTool _st = new();
    private Transform3D _xf = Transform3D.Identity;

    public MeshKit()
    {
        _st.Begin(Mesh.PrimitiveType.Triangles);
    }

    public ArrayMesh Commit() => _st.Commit();

    /// <summary>Everything added after this is moved by the transform (until reset).</summary>
    public MeshKit With(Transform3D xf)
    {
        _xf = xf;
        return this;
    }

    public MeshKit Reset() => With(Transform3D.Identity);

    private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 centre, Color col)
    {
        a = _xf * a; b = _xf * b; c = _xf * c; centre = _xf * centre;
        var n = (b - a).Cross(c - a);
        if (n.LengthSquared() < 1e-12f) return;
        n = n.Normalized();
        if (n.Dot((a + b + c) / 3f - centre) < 0) { n = -n; (b, c) = (c, b); }
        _st.SetColor(col);
        _st.SetNormal(n);
        _st.AddVertex(a);
        _st.SetNormal(n);
        _st.AddVertex(c);
        _st.SetNormal(n);
        _st.AddVertex(b);
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 centre, Color col)
    {
        Tri(a, b, c, centre, col);
        Tri(a, c, d, centre, col);
    }

    /// <summary>A box standing on its base centre, turned by yaw (radians).</summary>
    public MeshKit Box(Vector3 baseCentre, Vector3 size, Color col, float yaw = 0, float taper = 1)
    {
        var rot = new Basis(Vector3.Up, yaw);
        Vector3 P(float x, float y, float z)
        {
            float t = y > 0 ? taper : 1;
            return baseCentre + rot * new Vector3(x * size.X * 0.5f * t, y * size.Y, z * size.Z * 0.5f * t);
        }
        var c = baseCentre + Vector3.Up * size.Y * 0.5f;
        var p000 = P(-1, 0, -1); var p100 = P(1, 0, -1); var p110 = P(1, 1, -1); var p010 = P(-1, 1, -1);
        var p001 = P(-1, 0, 1); var p101 = P(1, 0, 1); var p111 = P(1, 1, 1); var p011 = P(-1, 1, 1);
        Quad(p000, p100, p110, p010, c, col);
        Quad(p001, p101, p111, p011, c, col);
        Quad(p000, p001, p011, p010, c, col);
        Quad(p100, p101, p111, p110, c, col);
        Quad(p010, p110, p111, p011, c, col);
        Quad(p000, p100, p101, p001, c, col);
        return this;
    }

    /// <summary>A gable roof: a triangular prism along X, sitting on its base centre.</summary>
    public MeshKit Roof(Vector3 baseCentre, float width, float depth, float height, Color col, float yaw = 0, Color? gable = null)
    {
        var rot = new Basis(Vector3.Up, yaw);
        Vector3 P(float x, float y, float z) => baseCentre + rot * new Vector3(x, y, z);
        float hw = width / 2, hd = depth / 2;
        var c = baseCentre + Vector3.Up * height * 0.3f;
        var a0 = P(-hw, 0, -hd); var a1 = P(hw, 0, -hd); var b0 = P(-hw, 0, hd); var b1 = P(hw, 0, hd);
        var r0 = P(-hw, height, 0); var r1 = P(hw, height, 0);
        Quad(a0, a1, r1, r0, c, col);
        Quad(b0, b1, r1, r0, c, col);
        var g = gable ?? col.Darkened(0.15f);
        Tri(a0, b0, r0, c, g);
        Tri(a1, b1, r1, c, g);
        return this;
    }

    /// <summary>A pyramid roof (four slopes) over a square.</summary>
    public MeshKit Pyramid(Vector3 baseCentre, float width, float height, Color col, float yaw = 0)
    {
        var rot = new Basis(Vector3.Up, yaw);
        float h = width / 2;
        var top = baseCentre + Vector3.Up * height;
        var c = baseCentre + Vector3.Up * height * 0.3f;
        var p = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) };
        for (int k = 0; k < 4; k++)
            Tri(baseCentre + rot * p[k], baseCentre + rot * p[(k + 1) % 4], top, c, k % 2 == 0 ? col : col.Darkened(0.08f));
        return this;
    }

    /// <summary>A cylinder (or a frustum, with a different top radius) on its base centre.</summary>
    public MeshKit Cylinder(Vector3 baseCentre, float radius, float height, Color col, int sides = 8, float topRadius = -1, bool caps = true)
    {
        if (topRadius < 0) topRadius = radius;
        var c = baseCentre + Vector3.Up * height * 0.5f;
        var top = baseCentre + Vector3.Up * height;
        for (int k = 0; k < sides; k++)
        {
            float a0 = Mathf.Tau * k / sides, a1 = Mathf.Tau * (k + 1) / sides;
            var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
            var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            Quad(baseCentre + d0 * radius, baseCentre + d1 * radius, top + d1 * topRadius, top + d0 * topRadius, c, col);
            if (!caps) continue;
            if (topRadius > 0.001f) Tri(top, top + d0 * topRadius, top + d1 * topRadius, c, col.Lightened(0.05f));
            Tri(baseCentre, baseCentre + d0 * radius, baseCentre + d1 * radius, c, col.Darkened(0.2f));
        }
        return this;
    }

    public MeshKit Cone(Vector3 baseCentre, float radius, float height, Color col, int sides = 7) =>
        Cylinder(baseCentre, radius, height, col, sides, 0);

    /// <summary>A cylinder between two points (beams, poles, logs, arrows).</summary>
    public MeshKit Beam(Vector3 a, Vector3 b, float radius, Color col, int sides = 5)
    {
        var dir = b - a;
        float len = dir.Length();
        if (len < 1e-4f) return this;
        var up = dir / len;
        var side = Mathf.Abs(up.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
        var x = up.Cross(side).Normalized();
        var z = x.Cross(up).Normalized();
        var c = (a + b) / 2;
        for (int k = 0; k < sides; k++)
        {
            float a0 = Mathf.Tau * k / sides, a1 = Mathf.Tau * (k + 1) / sides;
            var d0 = (x * Mathf.Cos(a0) + z * Mathf.Sin(a0)) * radius;
            var d1 = (x * Mathf.Cos(a1) + z * Mathf.Sin(a1)) * radius;
            Quad(a + d0, a + d1, b + d1, b + d0, c, col);
            Tri(a, a + d0, a + d1, c, col.Darkened(0.15f));
            Tri(b, b + d0, b + d1, c, col.Lightened(0.05f));
        }
        return this;
    }

    /// <summary>A faceted blob (low-poly sphere), squashed by radii, jittered by a seed.</summary>
    public MeshKit Blob(Vector3 centre, Vector3 radii, Color col, int rings = 4, int segs = 6, int seed = 0, float jitter = 0)
    {
        var rng = new Random(seed);
        var pts = new Vector3[rings + 1, segs];
        for (int i = 0; i <= rings; i++)
        for (int j = 0; j < segs; j++)
        {
            float v = Mathf.Pi * i / rings, u = Mathf.Tau * j / segs + (i % 2) * Mathf.Pi / segs;
            var p = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            float jit = i == 0 || i == rings ? 1 : 1 + ((float)rng.NextDouble() - 0.5f) * jitter;
            pts[i, j] = centre + p * radii * jit;
        }
        for (int i = 0; i < rings; i++)
        for (int j = 0; j < segs; j++)
        {
            int j1 = (j + 1) % segs;
            var shade = (i + j) % 3 == 0 ? col.Darkened(0.06f) : col;
            if (i == 0) Tri(pts[0, j], pts[1, j], pts[1, j1], centre, shade);
            else if (i == rings - 1) Tri(pts[i, j], pts[i, j1], pts[rings, j], centre, shade);
            else Quad(pts[i, j], pts[i, j1], pts[i + 1, j1], pts[i + 1, j], centre, shade);
        }
        return this;
    }

    /// <summary>A flat, double-sided quad (a flag or a banner) from a corner along two edges.</summary>
    public MeshKit Panel(Vector3 corner, Vector3 u, Vector3 v, Color col)
    {
        var n = u.Cross(v).Normalized();
        var c = corner + (u + v) / 2 - n * 0.01f;
        Quad(corner, corner + u, corner + u + v, corner + v, c, col);
        return this;
    }
}
