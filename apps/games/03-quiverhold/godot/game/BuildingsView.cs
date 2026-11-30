using System.Collections.Generic;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Buildings and sites. Towers show an ammo bar that flashes amber when low; when a tower is
/// dry its flag drops. Weapons turn to their target; torches light at night. In the supply
/// view everything but towers and stores is dimmed.
/// </summary>
public partial class BuildingsView : Node3D
{
    private sealed class View
    {
        public Building B = null!;
        public Node3D Root = null!;
        public MeshInstance3D Body = null!;
        public MeshInstance3D? Scaffold;
        public MeshInstance3D? Weapon;
        public MeshInstance3D? AmmoBar, HpBar;
        public MeshInstance3D? Flag;
        public OmniLight3D? Light;
        public int WallMask = -1;
        public float Recoil;
        public float LastShot;
    }

    private Sim _sim = null!;
    private readonly Dictionary<int, View> _views = new();
    private static readonly QuadMesh BarQuad = new() { Size = new Vector2(1.3f, 0.17f) };
    private static ArrayMesh? _flagMesh;
    private float _time;

    public bool SupplyView;
    public float Night;

    public void Init(Sim sim) => _sim = sim;

    public static float WeaponHeight(BuildingDef d) => d.Model switch
    {
        "tower" => 2.72f,
        "platform" => 0.53f,
        "bastion" => 0.98f,
        "cauldron" => 0.58f,
        _ => (d.Tower?.Height ?? 1.2f) * 0.8f,
    };

    private static bool HasAmmo(BuildingDef d) => d.Tower != null && !d.Tower.Infinite;

    public void Sync(float alpha, double delta)
    {
        _time += (float)delta;
        var seen = new HashSet<int>();
        foreach (var b in _sim.Buildings)
        {
            if (b.Dead) continue;
            seen.Add(b.Id);
            if (!_views.TryGetValue(b.Id, out var v)) _views[b.Id] = v = Create(b);
            Update(v, (float)delta);
        }
        var gone = new List<int>();
        foreach (var (id, v) in _views)
            if (!seen.Contains(id)) { v.Root.QueueFree(); gone.Add(id); }
        foreach (var id in gone) _views.Remove(id);
    }

    private View Create(Building b)
    {
        var root = new Node3D { Position = new Vector3(b.CX, 0, b.CY) };
        AddChild(root);
        var v = new View { B = b, Root = root };
        v.Body = new MeshInstance3D();
        if (!b.Def.Wall) SetMesh(v.Body, Models.Building(b.Def));
        root.AddChild(v.Body);
        if (b.Def.Tower != null && !b.Def.Hall)
        {
            v.Weapon = new MeshInstance3D { Position = new Vector3(0, WeaponHeight(b.Def), 0) };
            SetMesh(v.Weapon, Models.Weapon(b.Def));
            root.AddChild(v.Weapon);
        }
        if (HasAmmo(b.Def))
        {
            float top = b.Def.Model == "tower" ? 4.6f : WeaponHeight(b.Def) + 1.5f;
            v.AmmoBar = Bar(root, top);
            v.Flag = new MeshInstance3D { Mesh = FlagMesh(), MaterialOverride = Mats.Solid };
            root.AddChild(v.Flag);
        }
        v.HpBar = Bar(root, b.Def.Wall ? 1.9f : b.Def.Hall ? 4.6f : HasAmmo(b.Def) ? (b.Def.Model == "tower" ? 4.35f : WeaponHeight(b.Def) + 1.25f) : 2.0f);
        v.HpBar.SetInstanceShaderParameter("bar_color", Palette.Bad);
        if (b.Def.Hall || b.Def.Tower != null || b.Def.Storage?.Front == true || b.Def.Territory > 0 || b.Def.Model == "forge")
        {
            v.Light = new OmniLight3D
            {
                LightColor = Palette.Fire,
                OmniRange = b.Def.Hall ? 9 : 6,
                LightEnergy = 0,
                ShadowEnabled = false,
                Position = new Vector3(b.Size * 0.45f, b.Def.Model == "tower" ? 3.1f : 1.6f, b.Size * 0.45f),
            };
            root.AddChild(v.Light);
        }
        return v;
    }

    private static MeshInstance3D Bar(Node3D root, float y)
    {
        var bar = new MeshInstance3D
        {
            Mesh = BarQuad,
            MaterialOverride = Mats.Bar,
            Position = new Vector3(0, y, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        root.AddChild(bar);
        return bar;
    }

    private static ArrayMesh FlagMesh()
    {
        if (_flagMesh != null) return _flagMesh;
        var m = new MeshKit();
        m.Beam(new Vector3(0, 0, 0), new Vector3(0, 0.9f, 0), 0.025f, Palette.WoodDark);
        m.Panel(new Vector3(0, 0.55f, 0), new Vector3(0.45f, 0, 0), new Vector3(0, 0.3f, 0), Palette.Banner);
        return _flagMesh = m.Commit();
    }

    private void Update(View v, float dt)
    {
        var b = v.B;
        // Sites rise as they are built.
        float built = b.Built ? 1 : Mathf.Clamp(b.Progress / Mathf.Max(0.1f, b.Def.BuildTime), 0, 1);
        if (!b.Built)
        {
            if (v.Scaffold == null)
            {
                v.Scaffold = new MeshInstance3D();
                SetMesh(v.Scaffold, Models.Scaffold(b.Size));
                v.Root.AddChild(v.Scaffold);
            }
            v.Body.Scale = new Vector3(1, Mathf.Max(0.04f, built), 1);
            v.Body.Visible = built > 0.01f;
        }
        else if (v.Scaffold != null)
        {
            v.Scaffold.QueueFree();
            v.Scaffold = null;
            v.Body.Scale = Vector3.One;
            v.Body.Visible = true;
        }
        if (b.Def.Wall) UpdateWall(v);

        bool supplyThing = HasAmmo(b.Def) || b.Def.IsStorage;
        float dim = SupplyView && !supplyThing ? 0.85f : 0;
        float flash = Mathf.Clamp(1 - (_sim.Time - b.DamagedAt) * 4, 0, 1) * 0.6f;
        v.Body.SetInstanceShaderParameter("dim", dim);
        v.Body.SetInstanceShaderParameter("flash", flash);

        if (v.Weapon != null)
        {
            v.Weapon.Visible = b.Built && (b.Def.Tower!.Shot != "arrow" || _sim.Crewed(b));
            float yaw = b.Def.Tower!.Shot == "arrow" ? -b.Aim : -(b.Aim + Mathf.Pi / 2);
            var cur = v.Weapon.Rotation;
            v.Weapon.Rotation = new Vector3(0, Mathf.LerpAngle(cur.Y, yaw, Mathf.Min(1, dt * 8)), 0);
            if (b.LastShot > v.LastShot) { v.LastShot = b.LastShot; v.Recoil = 1; }
            v.Recoil = Mathf.Max(0, v.Recoil - dt * 4);
            var basePos = new Vector3(0, WeaponHeight(b.Def), 0);
            var back = new Vector3(Mathf.Cos(b.Aim), 0, Mathf.Sin(b.Aim)) * -0.12f * v.Recoil;
            v.Weapon.Position = basePos + back;
            v.Weapon.SetInstanceShaderParameter("dim", dim * 0.5f);
        }
        if (v.AmmoBar != null)
        {
            float f = _sim.AmmoFraction(b);
            bool low = f <= Config.CriticalAmmo;
            var col = Palette.AmmoColor(f);
            if (low && f > 0 && Mathf.PosMod(_time, 0.8f) < 0.4f) col = col.Lightened(0.45f);
            v.AmmoBar.Visible = b.Built;
            v.AmmoBar.SetInstanceShaderParameter("fill", f);
            v.AmmoBar.SetInstanceShaderParameter("bar_color", col);
            v.AmmoBar.Scale = Vector3.One * (SupplyView ? 1.6f : 1f);
            // The flag flies while there is ammo and drops when the tower is dry.
            bool dry = _sim.Loaded(b) == 0;
            float top = b.Def.Model == "tower" ? 3.75f : WeaponHeight(b.Def) + 0.05f;
            var target = new Vector3(-0.75f, dry ? top - 0.55f : top, -0.75f);
            v.Flag!.Position = v.Flag.Position.Lerp(target, Mathf.Min(1, dt * 3));
            v.Flag.Visible = b.Built;
            v.Flag.SetInstanceShaderParameter("dim", dry ? 0.6f : 0f);
        }
        if (v.HpBar != null)
        {
            bool show = b.Hp < b.MaxHp - 1 && b.Built && !SupplyView;
            v.HpBar.Visible = show;
            if (show) v.HpBar.SetInstanceShaderParameter("fill", b.Hp / b.MaxHp);
        }
        if (v.Light != null)
        {
            float flicker = 0.85f + 0.15f * Mathf.Sin(_time * 9 + b.Id) * Mathf.Sin(_time * 5.3f + b.Id * 2);
            v.Light.LightEnergy = b.Built ? Night * 1.6f * flicker : 0;
            v.Light.Visible = Night > 0.05f && b.Built;
        }
    }

    private void UpdateWall(View v)
    {
        var b = v.B;
        int mask = 0;
        int[] dx = { 0, 1, 0, -1 }, dy = { -1, 0, 1, 0 };
        for (int d = 0; d < 4; d++)
        {
            var n = _sim.BuildingAt(b.X + dx[d], b.Y + dy[d]);
            if (n != null && n.Def.Wall) mask |= 1 << d;
        }
        if (mask == v.WallMask) return;
        v.WallMask = mask;
        SetMesh(v.Body, Models.Wall(b.Def, mask));
    }

    private static void SetMesh(MeshInstance3D mi, Mesh? mesh)
    {
        mi.Mesh = mesh;
        mi.MaterialOverride = Models.MaterialFor(mesh);
    }
}
