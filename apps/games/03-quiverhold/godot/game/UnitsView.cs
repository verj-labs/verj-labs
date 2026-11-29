using System;
using System.Collections.Generic;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Everything that moves, drawn with MultiMeshes so hundreds cost little: carriers and what
/// they carry, the Hollowed, arrows, stones and bolts, and short-lived puffs (hits, dust,
/// smoke, the Hollowed burning at dawn). In the supply view, carriers' routes are drawn.
/// </summary>
public partial class UnitsView : Node3D
{
    private Sim _sim = null!;
    private MultiMesh _carriers = null!;
    private readonly MultiMesh[] _goods = new MultiMesh[Goods.Count];
    private readonly Dictionary<EnemyKind, MultiMesh> _enemies = new();
    private readonly MultiMesh[] _shots = new MultiMesh[3];
    private MultiMesh _puffs = null!;
    private MeshInstance3D _routes = null!;
    private ImmediateMesh _routeMesh = null!;
    private float _time;
    private readonly Dictionary<int, float> _smoke = new();
    private readonly Random _rng = new(3);

    private struct Puff
    {
        public Vector3 P, V;
        public float Life, Max, S0, S1;
        public Color C;
    }

    private readonly List<Puff> _live = new();

    public bool SupplyView;

    public void Init(Sim sim)
    {
        _sim = sim;
        _carriers = Multi(Models.SettlerMesh(), true);
        for (int g = 0; g < Goods.Count; g++) _goods[g] = Multi(Models.Carried((Good)g), false);
        foreach (EnemyKind k in Enum.GetValues(typeof(EnemyKind))) _enemies[k] = Multi(Models.Enemy(k), true);
        for (int s = 0; s < 3; s++) _shots[s] = Multi(Models.Shot((ShotKind)s), false);
        var puffMesh = new MeshKit().Blob(Vector3.Zero, Vector3.One * 0.5f, Colors.White, 5, 9).Commit();
        var pm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = puffMesh };
        AddChild(new MultiMeshInstance3D { Multimesh = pm, MaterialOverride = Mats.Puff, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _puffs = pm;
        _routeMesh = new ImmediateMesh();
        _routes = new MeshInstance3D { Mesh = _routeMesh, MaterialOverride = Mats.Line, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_routes);
    }

    private MultiMesh Multi(Mesh mesh, bool custom)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = custom, Mesh = mesh };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Models.MaterialFor(mesh) });
        return mm;
    }

    private static Vector3 Lerp(float px, float py, float x, float y, float a, float h = 0) =>
        new(px + (x - px) * a, h, py + (y - py) * a);

    public void Draw(float alpha, double delta)
    {
        _time += (float)delta;
        DrawCarriers(alpha);
        DrawEnemies(alpha);
        DrawShots(alpha);
        Effects();
        Smoke((float)delta);
        DrawPuffs((float)delta);
        DrawRoutes(alpha);
    }

    private void DrawCarriers(float alpha)
    {
        int n = 0;
        foreach (var c in _sim.Carriers) if (!c.Dead && c.Visible) n++;
        _carriers.InstanceCount = n;
        var counts = new int[Goods.Count];
        foreach (var c in _sim.Carriers) if (!c.Dead && c.Visible && c.Amount > 0) counts[(int)c.Carrying]++;
        for (int g = 0; g < Goods.Count; g++) _goods[g].InstanceCount = counts[g];
        Array.Clear(counts);
        int k = 0;
        foreach (var c in _sim.Carriers)
        {
            if (c.Dead || !c.Visible) continue;
            bool moving = c.Moving;
            float bob = moving ? MathF.Abs(MathF.Sin(c.Walk * 4.5f)) * 0.05f : 0;
            float sway = moving ? MathF.Sin(c.Walk * 4.5f) * 0.12f : 0;
            var pos = Lerp(c.PrevX, c.PrevY, c.X, c.Y, alpha, bob);
            var basis = new Basis(Vector3.Up, -c.Facing) * new Basis(Vector3.Right, sway);
            var xf = new Transform3D(basis, pos);
            _carriers.SetInstanceTransform(k, xf);
            _carriers.SetInstanceCustomData(k, new Color(c.State == CarrierState.Fleeing ? 0.35f : 0, 0, 0, 0));
            k++;
            if (c.Amount <= 0) continue;
            int g = (int)c.Carrying;
            _goods[g].SetInstanceTransform(counts[g]++, xf);
        }
    }

    private void DrawEnemies(float alpha)
    {
        var counts = new Dictionary<EnemyKind, int>();
        foreach (var k in _enemies.Keys) counts[k] = 0;
        foreach (var e in _sim.Enemies) if (!e.Dead) counts[e.Kind]++;
        foreach (var (k, mm) in _enemies) mm.InstanceCount = counts[k];
        foreach (var k in _enemies.Keys) counts[k] = 0;
        foreach (var e in _sim.Enemies)
        {
            if (e.Dead) continue;
            var mm = _enemies[e.Kind];
            float t = e.Anim;
            float h = 0, pitch = 0, scale = 1;
            Vector3 stretch = Vector3.One;
            switch (e.Kind)
            {
                case EnemyKind.Crow:
                    h = 1.4f + MathF.Sin(_time * 3 + e.Id) * 0.2f;
                    stretch = new Vector3(1, 1, 0.35f + 0.65f * MathF.Abs(MathF.Sin(_time * 14 + e.Id)));
                    break;
                case EnemyKind.Heart:
                    scale = 1 + MathF.Sin(_time * 2.5f) * 0.06f;
                    break;
                default:
                    h = MathF.Abs(MathF.Sin(t * 3)) * 0.04f;
                    pitch = MathF.Sin(t * 3) * 0.08f;
                    break;
            }
            if (e.Attacking) pitch += MathF.Max(0, MathF.Sin(_time * 9 + e.Id)) * 0.35f;
            // Rising out of the nest for the first second.
            if (e.Age < 1 && !e.Def.Flying) h -= (1 - e.Age) * 0.8f;
            var pos = Lerp(e.PrevX, e.PrevY, e.X, e.Y, alpha, h);
            var basis = new Basis(Vector3.Up, -e.Facing) * new Basis(Vector3.Back, -pitch);
            basis = basis.Scaled(stretch * scale);
            int i = counts[e.Kind]++;
            mm.SetInstanceTransform(i, new Transform3D(basis, pos));
            mm.SetInstanceCustomData(i, new Color(e.HitFlash, 0, 0, 0));
        }
    }

    private void DrawShots(float alpha)
    {
        var counts = new int[3];
        foreach (var p in _sim.Projectiles) if (!p.Done) counts[(int)p.Kind]++;
        for (int s = 0; s < 3; s++) _shots[s].InstanceCount = counts[s];
        Array.Clear(counts);
        foreach (var p in _sim.Projectiles)
        {
            if (p.Done) continue;
            var prev = new Vector3(p.PrevX, p.PrevZ, p.PrevY);
            var cur = new Vector3(p.X, p.Z, p.Y);
            var pos = prev.Lerp(cur, alpha);
            var dir = cur - prev;
            if (dir.LengthSquared() < 1e-6f) dir = new Vector3(p.ToX - p.FromX, 0, p.ToY - p.FromY);
            if (dir.LengthSquared() < 1e-6f) dir = Vector3.Right;
            var x = dir.Normalized();
            var side = MathF.Abs(x.Y) > 0.98f ? Vector3.Forward : Vector3.Up;
            var z = x.Cross(side).Normalized();
            var y = z.Cross(x);
            var basis = p.Kind == ShotKind.Stone ? new Basis(Vector3.Up, _time * 5) : new Basis(x, y, z);
            _shots[(int)p.Kind].SetInstanceTransform(counts[(int)p.Kind]++, new Transform3D(basis, pos));
        }
    }

    // ---------- puffs ----------

    private void Effects()
    {
        foreach (var fx in _sim.Effects)
        {
            var at = new Vector3(fx.X, 0.3f, fx.Y);
            switch (fx.Kind)
            {
                case EffectKind.Hit: Burst(at + Vector3.Up * 0.3f, 3, new Color(0.35f, 0.2f, 0.35f), 0.12f, 0.3f, 0.35f, 1.2f); break;
                case EffectKind.Splash: Burst(at, 10, new Color(0.62f, 0.55f, 0.42f), 0.4f, 1.1f, 0.9f, 2.4f); break;
                case EffectKind.EnemyDied: Burst(at, 6, new Color(0.4f, 0.25f, 0.45f), 0.2f * fx.Size + 0.1f, 0.6f * fx.Size + 0.3f, 0.8f, 1.2f); break;
                case EffectKind.CarrierDied: Burst(at, 5, new Color(0.7f, 0.25f, 0.2f), 0.15f, 0.45f, 0.7f, 1f); break;
                case EffectKind.BuildingLost: Burst(at, 10 + fx.Size * 6, new Color(0.5f, 0.45f, 0.4f), 0.4f, 1.0f + fx.Size * 0.5f, 1.6f, 2f); break;
                case EffectKind.Built: Burst(at + Vector3.Up, 8 + fx.Size * 2, new Color(1f, 0.85f, 0.4f), 0.15f, 0.05f, 1.0f, 1.6f, rise: 1.5f); break;
                case EffectKind.Burned: Burst(at, 6, new Color(1f, 0.55f, 0.2f), 0.2f, 0.5f, 1.4f, 0.8f, rise: 1.2f); break;
                case EffectKind.Spawned: Burst(at, 8, new Color(0.45f, 0.75f, 0.35f), 0.25f, 0.7f, 1.0f, 1.8f); break;
            }
        }
        _sim.Effects.Clear();
    }

    private void Burst(Vector3 at, int n, Color c, float s0, float s1, float life, float speed, float rise = 0.6f)
    {
        for (int k = 0; k < n && _live.Count < 900; k++)
        {
            float a = (float)_rng.NextDouble() * MathF.Tau;
            float r = 0.3f + (float)_rng.NextDouble() * 0.7f;
            _live.Add(new Puff
            {
                P = at + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 0.15f,
                V = new Vector3(MathF.Cos(a) * speed * r, rise * (0.5f + (float)_rng.NextDouble()), MathF.Sin(a) * speed * r),
                Life = life * (0.7f + 0.6f * (float)_rng.NextDouble()),
                Max = life,
                S0 = s0,
                S1 = s1,
                C = c.Lightened((float)_rng.NextDouble() * 0.15f),
            });
        }
    }

    /// <summary>Workshops smoke while they work, so a busy settlement looks busy.</summary>
    private void Smoke(float dt)
    {
        foreach (var b in _sim.Buildings)
        {
            if (!b.Built || b.Dead || b.Status != "Working") continue;
            if (b.Kind is not (Kind.Fletcher or Kind.Forge or Kind.Stonecutter or Kind.House or Kind.LumberCamp)) continue;
            _smoke.TryGetValue(b.Id, out float t);
            t -= dt;
            if (t <= 0)
            {
                t = 0.9f + (float)_rng.NextDouble() * 0.6f;
                var at = new Vector3(b.CX + 0.3f, b.Kind == Kind.Forge ? 1.9f : 1.45f, b.CY - 0.45f);
                _live.Add(new Puff { P = at, V = new Vector3(0.15f, 0.6f, 0.05f), Life = 2.6f, Max = 2.6f, S0 = 0.2f, S1 = 0.75f, C = new Color(0.6f, 0.58f, 0.56f) });
            }
            _smoke[b.Id] = t;
        }
    }

    private void DrawPuffs(float dt)
    {
        for (int k = _live.Count - 1; k >= 0; k--)
        {
            var p = _live[k];
            p.Life -= dt;
            if (p.Life <= 0) { _live.RemoveAt(k); continue; }
            p.P += p.V * dt;
            p.V *= 1 - 2.2f * dt;
            _live[k] = p;
        }
        _puffs.InstanceCount = _live.Count;
        for (int k = 0; k < _live.Count; k++)
        {
            var p = _live[k];
            float t = 1 - p.Life / p.Max;
            float s = p.S0 + (p.S1 - p.S0) * t;
            _puffs.SetInstanceTransform(k, new Transform3D(Basis.Identity.Scaled(Vector3.One * s), p.P));
            float fadeIn = Math.Min(1, t * 6);
            _puffs.SetInstanceCustomData(k, new Color(p.C.R, p.C.G, p.C.B, 0.5f * (1 - t) * fadeIn));
        }
    }

    // ---------- supply routes ----------

    private void DrawRoutes(float alpha)
    {
        _routeMesh.ClearSurfaces();
        if (!SupplyView) return;
        bool any = false;
        foreach (var c in _sim.Carriers)
        {
            if (c.Dead || !c.Visible || !c.Moving || c.Job == null) continue;
            var col = c.Amount > 0 ? Palette.GoodColor(c.Carrying) : new Color(1, 1, 1, 0.5f);
            if (c.Amount > 0 && Goods.IsAmmo(c.Carrying)) col = new Color(1f, 0.85f, 0.3f);
            if (!any) { _routeMesh.SurfaceBegin(Mesh.PrimitiveType.Lines); any = true; }
            var prev = Lerp(c.PrevX, c.PrevY, c.X, c.Y, alpha, 0.12f);
            for (int k = c.PathIndex; k < c.Path.Count; k++)
            {
                int i = c.Path[k];
                var p = new Vector3(_sim.Map.X(i) + 0.5f, 0.12f, _sim.Map.Y(i) + 0.5f);
                float dash = (k + _time * 3) % 2 < 1 ? 1 : 0.45f;
                _routeMesh.SurfaceSetColor(col with { A = 0.9f * dash });
                _routeMesh.SurfaceAddVertex(prev);
                _routeMesh.SurfaceSetColor(col with { A = 0.9f * dash });
                _routeMesh.SurfaceAddVertex(p);
                prev = p;
            }
        }
        if (any) _routeMesh.SurfaceEnd();
    }
}
