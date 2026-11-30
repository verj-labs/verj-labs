using System.Collections.Generic;
using Godot;
using Quiverhold.Core;
using P = Quiverhold.Game.Palette;

namespace Quiverhold.Game;

/// <summary>
/// Every model in the game. The ones made here are PLACEHOLDERS (plain shapes from MeshKit) until
/// the art direction is set. To replace one, drop a model at <c>res://art/&lt;slot&gt;</c> with any of
/// the extensions in <see cref="Extensions"/> (for example <c>art/buildings/archer_tower.glb</c>);
/// it is used instead, with its own materials, and nothing else changes. The slot names are listed
/// in art/README.md. Conventions: 1 unit = 1 tile (about 2 m), standing on y = 0, centred on the
/// footprint, facing +X (weapons, people and the Hollowed turn about Y).
/// </summary>
public static class Models
{
    public const string ArtRoot = "res://art/";
    public static readonly string[] Extensions = { ".glb", ".gltf", ".tscn", ".obj", ".tres", ".res", ".mesh" };

    private static readonly Dictionary<string, Mesh> Cache = new();
    private static readonly HashSet<Mesh> Placeholders = new();

    private static Mesh Cached(string slot, string key, System.Func<ArrayMesh> make)
    {
        if (Cache.TryGetValue(key, out var m)) return m;
        m = LoadArt(slot);
        if (m == null)
        {
            m = make();
            Placeholders.Add(m);
        }
        return Cache[key] = m;
    }

    private static Mesh Cached(string slot, System.Func<ArrayMesh> make) => Cached(slot, slot, make);

    /// <summary>The material to draw a model with: placeholders use the shared vertex-colour
    /// material; real art keeps its own (null = no override).</summary>
    public static Material? MaterialFor(Mesh? mesh) => mesh == null || Placeholders.Contains(mesh) ? Mats.Solid : null;

    /// <summary>A model from the art folder, or null. A scene contributes its first mesh.</summary>
    private static Mesh? LoadArt(string slot)
    {
        foreach (var ext in Extensions)
        {
            string path = ArtRoot + slot + ext;
            if (!ResourceLoader.Exists(path)) continue;
            var res = ResourceLoader.Load(path);
            if (res is Mesh mesh) return mesh;
            if (res is not PackedScene scene) continue;
            var root = scene.Instantiate();
            var found = FirstMesh(root);
            root.Free();
            if (found != null) return found;
        }
        return null;
    }

    private static Mesh? FirstMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
        foreach (var c in n.GetChildren())
            if (FirstMesh(c) is { } m) return m;
        return null;
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    // ---------- buildings ----------

    public static Color Hex(string c)
    {
        try { return Color.FromHtml(c); }
        catch { return P.Wood; }
    }

    /// <summary>The placeholder for a building, picked by its "model" archetype and scaled to its size.</summary>
    public static Mesh Building(BuildingDef d) => Cached("buildings/" + d.Id, () =>
    {
        var m = new MeshKit();
        int nominal = d.Model is "hall" or "field" ? 3 : d.Model is "watchtower" or "cauldron" or "wall" or "stonewall" or "gate" or "road" ? 1 : 2;
        if (d.Size != nominal) m.With(new Transform3D(Basis.Identity.Scaled(Vector3.One * d.Size / nominal), Vector3.Zero));
        var accent = Hex(d.Color);
        switch (d.Model)
        {
            case "hall": TownHall(m); break;
            case "house": House(m); break;
            case "camp": LumberCamp(m); break;
            case "quarry": Quarry(m); break;
            case "mine": Mine(m); break;
            case "field": Farm(m); break;
            case "workshop": Workshop(m, accent); break;
            case "forge": Forge(m); break;
            case "kiln": Kiln(m); break;
            case "stockpile": Stockpile(m); break;
            case "depot": Depot(m); break;
            case "tower": ArcherTower(m); break;
            case "platform": m.Box(V(0, 0, 0), V(1.7f, 0.45f, 1.7f), P.StoneDark).Box(V(0, 0.45f, 0), V(1.5f, 0.08f, 1.5f), P.WoodDark); break;
            case "bastion": m.Box(V(0, 0, 0), V(1.6f, 0.9f, 1.6f), P.Stone, taper: 0.9f).Box(V(0, 0.9f, 0), V(1.5f, 0.08f, 1.5f), P.WoodDark); Crenels(m, 0.98f, 0.72f, P.Stone); break;
            case "cauldron": m.Cylinder(V(0, 0, 0), 0.42f, 0.5f, P.StoneDark, 8).Cylinder(V(0, 0.5f, 0), 0.36f, 0.08f, P.Stone, 8); break;
            case "outpost": Outpost(m); break;
            case "watchtower": Watchtower(m); break;
            case "forester": Hut(m, accent); for (int k = 0; k < 3; k++) m.Cone(V(0.55f, 0, -0.5f + k * 0.45f), 0.16f, 0.4f, new Color(0.25f, 0.45f, 0.22f), 6); break;
            case "fishery": Hut(m, accent); m.Beam(V(-0.7f, 0, 0.7f), V(-0.7f, 0.7f, 0.7f), 0.03f, P.WoodDark).Beam(V(0.4f, 0, 0.7f), V(0.4f, 0.7f, 0.7f), 0.03f, P.WoodDark).Panel(V(-0.7f, 0.25f, 0.7f), V(1.1f, 0, 0), V(0, 0.4f, 0), new Color(0.6f, 0.6f, 0.5f)); break;
            case "forager": Hut(m, accent); for (int k = 0; k < 3; k++) m.Cylinder(V(0.5f, 0, -0.4f + k * 0.4f), 0.14f, 0.18f, P.Thatch, 7); break;
            case "tarpit": m.Blob(V(0, -0.1f, 0), V(0.7f, 0.2f, 0.6f), new Color(0.12f, 0.09f, 0.07f), 2, 8).Box(V(0.6f, 0, -0.55f), V(0.4f, 0.5f, 0.4f), P.WoodDark); for (int k = 0; k < 2; k++) m.Cylinder(V(-0.6f + k * 0.35f, 0, 0.6f), 0.14f, 0.36f, P.Wood, 8); break;
            case "market": Market(m, accent); break;
            case "stable": Stable(m, accent); break;
            default: m.Box(V(0, 0, 0), V(1.5f, 0.9f, 1.3f), accent).Roof(V(0, 0.9f, 0), 1.7f, 1.5f, 0.55f, accent.Darkened(0.3f)); break;
        }
        return m.Commit();
    });

    /// <summary>The part of a defence that turns to aim (built around its pivot).</summary>
    public static Mesh? Weapon(BuildingDef d) => d.Tower?.Shot switch
    {
        "arrow" => Cached("weapons/" + d.Id, () => Settler(new MeshKit(), P.TunicRed, bow: true).Commit()),
        "arc" => Cached("weapons/" + d.Id, () =>
        {
            var m = new MeshKit();
            m.Box(V(0, 0, 0), V(1.0f, 0.18f, 1.2f), P.Wood);
            for (int s = -1; s <= 1; s += 2) m.Beam(V(s * 0.4f, 0.15f, 0.3f), V(s * 0.4f, 0.95f, 0), 0.07f, P.WoodDark).Beam(V(s * 0.4f, 0.15f, -0.4f), V(s * 0.4f, 0.95f, 0), 0.07f, P.WoodDark);
            m.Beam(V(-0.45f, 0.9f, 0), V(0.45f, 0.9f, 0), 0.06f, P.WoodDark);
            m.Beam(V(0, 0.9f, 0), V(0, 0.4f, 0.75f), 0.07f, P.WoodLight);   // the arm, cocked back
            m.Beam(V(0, 0.9f, 0), V(0, 1.35f, -0.45f), 0.07f, P.WoodLight);
            m.Blob(V(0, 0.45f, 0.8f), V(0.16f, 0.12f, 0.16f), P.Stone);
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2) m.Cylinder(V(s * 0.52f, 0.12f, f * 0.42f), 0.14f, 0.06f, P.WoodDark, 7);
            return m.Commit();
        }),
        "bolt" => Cached("weapons/" + d.Id, () =>
        {
            var m = new MeshKit();
            m.Beam(V(0, 0, 0), V(0, 0.45f, 0), 0.08f, P.WoodDark);
            m.Box(V(0, 0.45f, 0.1f), V(0.18f, 0.14f, 1.2f), P.Wood);          // stock along -z..+z, aims to -z
            m.Beam(V(-0.7f, 0.55f, -0.3f), V(0, 0.55f, -0.5f), 0.05f, P.WoodDark).Beam(V(0.7f, 0.55f, -0.3f), V(0, 0.55f, -0.5f), 0.05f, P.WoodDark);
            m.Beam(V(-0.7f, 0.55f, -0.3f), V(0, 0.56f, 0.35f), 0.012f, P.Plaster).Beam(V(0.7f, 0.55f, -0.3f), V(0, 0.56f, 0.35f), 0.012f, P.Plaster);
            m.Beam(V(0, 0.62f, 0.35f), V(0, 0.62f, -0.75f), 0.035f, P.Iron);
            m.Cone(V(0, 0.62f, -0.75f), 0.06f, 0.0f, P.Iron);
            m.Box(V(0, 0.52f, -0.7f), V(0.16f, 0.12f, 0.08f), P.Iron);
            return m.Commit();
        }),
        "pour" => Cached("weapons/" + d.Id, () =>
        {
            var m = new MeshKit();
            for (int s = 0; s < 3; s++)
            {
                float a = Mathf.Tau * s / 3;
                m.Beam(V(Mathf.Cos(a) * 0.35f, 0, Mathf.Sin(a) * 0.35f), V(0, 0.75f, 0), 0.03f, P.Iron);
            }
            m.Blob(V(0, 0.45f, 0), V(0.3f, 0.24f, 0.3f), P.Iron, 3, 8).Blob(V(0, 0.62f, 0), V(0.22f, 0.05f, 0.22f), new Color(1f, 0.45f, 0.1f, 0.2f), 2, 8);
            return m.Commit();
        }),
        _ => null,
    };

    /// <summary>A site: a ground plan, posts and a pile of materials.</summary>
    public static Mesh Scaffold(int size) => Cached("buildings/site_" + size, () =>
    {
        var m = new MeshKit();
        float h = size / 2f - 0.15f;
        m.Box(V(0, 0, 0), V(size - 0.2f, 0.06f, size - 0.2f), P.Dirt);
        if (size == 1) { m.Box(V(0.15f, 0.06f, 0.1f), V(0.35f, 0.12f, 0.3f), P.WoodLight); return m.Commit(); }
        foreach (var (x, z) in new[] { (-h, -h), (h, -h), (h, h), (-h, h) })
            m.Beam(V(x, 0, z), V(x, 1.4f, z), 0.05f, P.WoodLight);
        m.Beam(V(-h, 1.3f, -h), V(h, 1.3f, -h), 0.04f, P.WoodLight).Beam(V(-h, 1.3f, h), V(h, 1.3f, h), 0.04f, P.WoodLight);
        m.Beam(V(-h, 0.1f, -h), V(h, 1.3f, -h), 0.03f, P.Wood);
        for (int k = 0; k < 3; k++) m.Beam(V(-0.4f, 0.12f + k * 0.1f, h - 0.3f), V(0.3f, 0.12f + k * 0.1f, h - 0.3f), 0.05f, P.Wood);
        return m.Commit();
    });

    private static void TownHall(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(2.8f, 0.35f, 2.8f), P.StoneDark);
        m.Box(V(0, 0.35f, 0.15f), V(2.2f, 1.25f, 1.6f), P.Plaster);
        for (int k = -2; k <= 2; k++) m.Box(V(k * 0.53f, 0.35f, 0.96f), V(0.09f, 1.25f, 0.04f), P.WoodDark);
        m.Box(V(0, 1.1f, 0.96f), V(2.2f, 0.08f, 0.05f), P.WoodDark);
        m.Roof(V(0, 1.6f, 0.15f), 2.45f, 1.95f, 1.05f, P.RoofRed);
        m.Box(V(0, 0.35f, 0.98f), V(0.5f, 0.65f, 0.06f), P.WoodDark);       // door
        // A corner keep tower with a pyramid roof and a banner.
        m.Box(V(-0.95f, 0.35f, -0.85f), V(0.85f, 2.4f, 0.85f), P.Stone, taper: 0.92f);
        Crenels(m, 2.75f, 0.42f, P.Stone, cx: -0.95f, cz: -0.85f);
        m.Pyramid(V(-0.95f, 2.85f, -0.85f), 0.78f, 0.75f, P.RoofRed);
        m.Beam(V(-0.95f, 3.5f, -0.85f), V(-0.95f, 4.2f, -0.85f), 0.03f, P.WoodDark);
        m.Panel(V(-0.95f, 3.85f, -0.85f), V(0.55f, 0, 0), V(0, 0.32f, 0), P.Banner);
        m.Box(V(1.0f, 0.35f, -0.9f), V(0.5f, 0.5f, 0.5f), P.Wood);             // crates
        m.Cylinder(V(0.45f, 0.35f, -1.05f), 0.18f, 0.42f, P.WoodDark, 8);
    }

    private static void House(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.45f, 0.12f, 1.15f), P.StoneDark);
        m.Box(V(0, 0.12f, 0), V(1.3f, 0.8f, 1.0f), P.Plaster);
        m.Box(V(-0.64f, 0.12f, 0), V(0.06f, 0.8f, 1.02f), P.WoodDark).Box(V(0.64f, 0.12f, 0), V(0.06f, 0.8f, 1.02f), P.WoodDark);
        m.Roof(V(0, 0.92f, 0), 1.55f, 1.35f, 0.75f, P.Thatch);
        m.Box(V(0.15f, 0.12f, 0.52f), V(0.3f, 0.5f, 0.05f), P.WoodDark);
        m.Box(V(-0.35f, 0.5f, 0.52f), V(0.22f, 0.2f, 0.04f), new Color(1f, 0.85f, 0.45f, 0.3f));
        m.Box(V(0.45f, 1.0f, -0.25f), V(0.2f, 0.7f, 0.2f), P.StoneDark);
    }

    private static void LumberCamp(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.05f, 1.7f), P.Dirt);
        foreach (var (x, z) in new[] { (-0.7f, -0.6f), (0.2f, -0.6f), (-0.7f, 0.3f), (0.2f, 0.3f) })
            m.Beam(V(x, 0, z), V(x, z < 0 ? 1.15f : 0.85f, z), 0.06f, P.WoodDark);
        m.Box(V(-0.25f, 0.95f, -0.15f), V(1.2f, 0.07f, 1.25f), P.Thatch);
        for (int r = 0; r < 3; r++)
        for (int k = 0; k < 4 - r; k++)
            m.Beam(V(0.45f, 0.1f + r * 0.17f, -0.45f + k * 0.2f + r * 0.1f), V(0.85f + (k % 2) * 0.05f, 0.1f + r * 0.17f, -0.45f + k * 0.2f + r * 0.1f), 0.085f, k % 2 == 0 ? P.Wood : P.WoodLight, 6);
        m.Cylinder(V(-0.25f, 0.05f, 0.65f), 0.2f, 0.25f, P.Wood, 7);
        m.Beam(V(-0.25f, 0.3f, 0.65f), V(-0.1f, 0.55f, 0.55f), 0.02f, P.WoodDark).Box(V(-0.12f, 0.45f, 0.53f), V(0.12f, 0.1f, 0.03f), P.Iron);
    }

    private static void Quarry(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.05f, 1.7f), P.RockFloor);
        m.Box(V(-0.4f, 0.05f, 0.3f), V(0.5f, 0.35f, 0.45f), P.Stone).Box(V(0.2f, 0.05f, 0.5f), V(0.45f, 0.3f, 0.35f), P.Stone.Darkened(0.08f));
        m.Box(V(-0.2f, 0.4f, 0.35f), V(0.4f, 0.28f, 0.35f), P.Stone.Lightened(0.08f));
        m.Beam(V(0.5f, 0, -0.6f), V(0.25f, 1.6f, -0.2f), 0.06f, P.WoodDark).Beam(V(0.0f, 0, -0.6f), V(0.25f, 1.6f, -0.2f), 0.06f, P.WoodDark);
        m.Beam(V(0.25f, 1.55f, -0.2f), V(-0.4f, 1.3f, 0.3f), 0.04f, P.Wood).Beam(V(-0.4f, 1.3f, 0.3f), V(-0.4f, 0.75f, 0.3f), 0.01f, P.WoodDark);
        m.Box(V(-0.55f, 0.05f, -0.5f), V(0.55f, 0.55f, 0.5f), P.Wood).Roof(V(-0.55f, 0.6f, -0.5f), 0.65f, 0.6f, 0.3f, P.Thatch);
    }

    private static void Mine(MeshKit m)
    {
        m.Blob(V(0.1f, 0, -0.2f), V(0.85f, 0.9f, 0.7f), P.StoneDark, 4, 7, seed: 3, jitter: 0.25f);
        m.Box(V(0.1f, 0, 0.45f), V(0.7f, 0.7f, 0.25f), P.Iron.Darkened(0.5f));
        m.Beam(V(-0.22f, 0, 0.6f), V(-0.22f, 0.75f, 0.6f), 0.06f, P.WoodDark).Beam(V(0.42f, 0, 0.6f), V(0.42f, 0.75f, 0.6f), 0.06f, P.WoodDark);
        m.Beam(V(-0.32f, 0.75f, 0.6f), V(0.52f, 0.75f, 0.6f), 0.07f, P.Wood);
        m.Beam(V(-0.05f, 0.02f, 0.6f), V(-0.05f, 0.02f, 0.85f), 0.02f, P.Iron).Beam(V(0.25f, 0.02f, 0.6f), V(0.25f, 0.02f, 0.85f), 0.02f, P.Iron);
        m.Box(V(-0.55f, 0.08f, 0.6f), V(0.35f, 0.25f, 0.3f), P.WoodDark).Blob(V(-0.55f, 0.36f, 0.6f), V(0.14f, 0.08f, 0.12f), P.Rust);
    }

    private static void Farm(MeshKit m)
    {
        for (int r = 0; r < 6; r++)
            m.Box(V(-0.35f, 0, -1.2f + r * 0.42f), V(2.1f, 0.14f, 0.2f), r % 2 == 0 ? P.Crop : P.Crop.Darkened(0.1f));
        m.Box(V(1.05f, 0, -0.75f), V(0.7f, 0.65f, 0.85f), P.WoodLight).Roof(V(1.05f, 0.65f, -0.75f), 0.8f, 0.95f, 0.45f, P.RoofRed, yaw: Mathf.Pi / 2);
        for (int k = 0; k < 6; k++) m.Beam(V(-1.4f + k * 0.42f, 0, 1.38f), V(-1.4f + k * 0.42f, 0.3f, 1.38f), 0.025f, P.WoodDark);
        m.Beam(V(-1.4f, 0.22f, 1.38f), V(0.7f, 0.22f, 1.38f), 0.02f, P.Wood);
    }

    private static void Workshop(MeshKit m, Color roof)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.08f, 1.7f), P.Dirt);
        m.Box(V(-0.15f, 0.08f, -0.2f), V(1.2f, 0.75f, 0.95f), P.Plaster);
        m.Roof(V(-0.15f, 0.83f, -0.2f), 1.4f, 1.15f, 0.6f, roof);
        m.Box(V(-0.15f, 0.08f, 0.28f), V(0.3f, 0.5f, 0.05f), P.WoodDark);
        for (int b = 0; b < 3; b++) m.Box(V(-0.5f + b * 0.4f, 0.08f, 0.62f), V(0.3f, 0.25f + (b % 2) * 0.1f, 0.28f), b % 2 == 0 ? P.Wood : roof.Lightened(0.2f));
    }

    private static void Kiln(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.08f, 1.7f), P.Dirt);
        m.Blob(V(-0.1f, 0.1f, -0.1f), V(0.65f, 0.7f, 0.65f), P.StoneDark, 4, 8);
        m.Box(V(-0.1f, 0.1f, 0.5f), V(0.3f, 0.3f, 0.1f), new Color(1f, 0.45f, 0.1f, 0.2f));
        m.Cylinder(V(0.2f, 0.6f, -0.3f), 0.12f, 0.6f, P.StoneDark, 6);
        for (int k = 0; k < 3; k++) m.Beam(V(0.45f, 0.1f + k * 0.12f, 0.35f), V(0.8f, 0.1f + k * 0.12f, 0.35f), 0.06f, P.Wood, 5);
    }

    private static void Hut(MeshKit m, Color roof)
    {
        m.Box(V(-0.2f, 0, -0.1f), V(0.9f, 0.6f, 0.8f), P.WoodLight);
        m.Roof(V(-0.2f, 0.6f, -0.1f), 1.05f, 1.0f, 0.45f, roof);
    }

    private static void Watchtower(MeshKit m)
    {
        foreach (var (x, z) in new[] { (-0.35f, -0.35f), (0.35f, -0.35f), (0.35f, 0.35f), (-0.35f, 0.35f) })
            m.Beam(V(x, 0, z), V(x * 0.6f, 3.4f, z * 0.6f), 0.05f, P.WoodDark);
        m.Box(V(0, 3.4f, 0), V(0.7f, 0.08f, 0.7f), P.Wood).Pyramid(V(0, 3.9f, 0), 0.8f, 0.4f, P.Thatch);
        for (int s = 0; s < 4; s++) m.Beam(V(s % 2 == 0 ? -0.3f : 0.3f, 3.4f, s < 2 ? -0.3f : 0.3f), V(s % 2 == 0 ? -0.3f : 0.3f, 3.9f, s < 2 ? -0.3f : 0.3f), 0.025f, P.WoodDark);
        m.Box(V(0.15f, 3.48f, 0), V(0.1f, 0.12f, 0.1f), new Color(1f, 0.7f, 0.3f, 0.2f));
    }

    private static void Market(MeshKit m, Color awning)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.06f, 1.7f), P.Road);
        for (int k = 0; k < 2; k++)
        {
            float z = -0.4f + k * 0.8f;
            m.Box(V(0, 0.06f, z), V(1.3f, 0.35f, 0.35f), P.Wood);
            m.Beam(V(-0.65f, 0, z - 0.2f), V(-0.65f, 0.9f, z - 0.2f), 0.03f, P.WoodDark).Beam(V(0.65f, 0, z - 0.2f), V(0.65f, 0.9f, z - 0.2f), 0.03f, P.WoodDark);
            m.Roof(V(0, 0.9f, z), 1.5f, 0.6f, 0.25f, k == 0 ? awning : P.Plaster);
            for (int c = 0; c < 3; c++) m.Blob(V(-0.4f + c * 0.4f, 0.48f, z), V(0.1f, 0.08f, 0.1f), c == 1 ? P.Crop : P.BannerGold, 2, 6);
        }
    }

    private static void Stable(MeshKit m, Color roof)
    {
        m.Box(V(0, 0, -0.3f), V(1.6f, 0.8f, 0.9f), P.Wood);
        m.Roof(V(0, 0.8f, -0.3f), 1.8f, 1.1f, 0.5f, roof);
        m.Box(V(0, 0.15f, 0.55f), V(0.7f, 0.18f, 0.4f), P.WoodLight);
        m.Cylinder(V(-0.35f, 0.15f, 0.55f), 0.15f, 0.04f, P.WoodDark, 8).Cylinder(V(0.35f, 0.15f, 0.55f), 0.15f, 0.04f, P.WoodDark, 8);
    }

    private static void Forge(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.08f, 1.7f), P.StoneDark);
        m.Box(V(-0.2f, 0.08f, -0.2f), V(1.15f, 0.8f, 1.0f), P.Stone);
        m.Roof(V(-0.2f, 0.88f, -0.2f), 1.35f, 1.2f, 0.5f, P.StoneDark);
        m.Box(V(0.3f, 0.6f, -0.45f), V(0.3f, 1.2f, 0.3f), P.StoneDark);
        m.Box(V(0.3f, 1.75f, -0.45f), V(0.22f, 0.06f, 0.22f), new Color(1f, 0.45f, 0.1f, 0.2f));
        m.Box(V(-0.2f, 0.12f, 0.31f), V(0.45f, 0.35f, 0.04f), new Color(1f, 0.5f, 0.15f, 0.2f));   // glowing hearth
        m.Box(V(0.5f, 0.08f, 0.55f), V(0.3f, 0.25f, 0.18f), P.Iron).Box(V(0.5f, 0.33f, 0.55f), V(0.4f, 0.08f, 0.16f), P.Iron);
    }

    private static void Stockpile(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.7f, 0.1f, 1.7f), P.WoodLight);
        m.Box(V(-0.45f, 0.1f, -0.45f), V(0.55f, 0.5f, 0.55f), P.Wood).Box(V(-0.45f, 0.6f, -0.45f), V(0.45f, 0.4f, 0.45f), P.WoodLight);
        m.Box(V(0.35f, 0.1f, -0.45f), V(0.6f, 0.4f, 0.5f), P.WoodDark);
        for (int k = 0; k < 3; k++) m.Cylinder(V(-0.5f + k * 0.38f, 0.1f, 0.45f), 0.16f, 0.45f, P.Wood, 8);
        m.Box(V(0.45f, 0.1f, 0.4f), V(0.5f, 0.25f, 0.5f), P.Crop);
    }

    private static void Depot(MeshKit m)
    {
        m.Box(V(0, 0, 0), V(1.75f, 0.15f, 1.75f), P.StoneDark);
        m.Box(V(0, 0.15f, -0.1f), V(1.45f, 1.0f, 1.2f), P.Stone);
        m.Roof(V(0, 1.15f, -0.1f), 1.65f, 1.4f, 0.65f, P.RoofRed);
        m.Box(V(0, 0.15f, 0.51f), V(0.55f, 0.7f, 0.06f), P.WoodDark);
        m.Panel(V(0.45f, 0.45f, 0.52f), V(0.25f, 0, 0), V(0, 0.45f, 0), P.Banner);
        m.Panel(V(-0.7f, 0.45f, 0.52f), V(0.25f, 0, 0), V(0, 0.45f, 0), P.Banner);
        for (int b = 0; b < 3; b++) ArrowBundle(m, V(-0.55f + b * 0.2f, 0.15f, 0.72f), 0.5f);
        m.Box(V(0.55f, 0.15f, 0.72f), V(0.35f, 0.25f, 0.25f), P.Wood);
    }

    private static void ArcherTower(MeshKit m)
    {
        float h = 2.6f;
        foreach (var (x, z) in new[] { (-0.6f, -0.6f), (0.6f, -0.6f), (0.6f, 0.6f), (-0.6f, 0.6f) })
            m.Beam(V(x, 0, z), V(x * 0.75f, h, z * 0.75f), 0.08f, P.WoodDark);
        m.Beam(V(-0.6f, 0.2f, -0.6f), V(0.52f, 1.4f, -0.52f), 0.035f, P.Wood).Beam(V(0.6f, 0.2f, 0.6f), V(-0.52f, 1.4f, 0.52f), 0.035f, P.Wood);
        m.Beam(V(-0.6f, 0.2f, 0.6f), V(0.52f, 1.4f, 0.52f), 0.035f, P.Wood).Beam(V(0.6f, 0.2f, -0.6f), V(-0.52f, 1.4f, -0.52f), 0.035f, P.Wood);
        m.Box(V(0, h, 0), V(1.35f, 0.12f, 1.35f), P.Wood);
        for (int s = 0; s < 4; s++)
        {
            float yaw = s * Mathf.Pi / 2;
            var basis = new Basis(Vector3.Up, yaw);
            m.Box(basis * V(0, 0, 0.62f) + V(0, h + 0.12f, 0), V(1.3f, 0.35f, 0.08f), P.WoodLight, yaw);
        }
        foreach (var (x, z) in new[] { (-0.6f, -0.6f), (0.6f, -0.6f), (0.6f, 0.6f), (-0.6f, 0.6f) })
            m.Beam(V(x, h, z), V(x, h + 1.05f, z), 0.04f, P.WoodDark);
        m.Pyramid(V(0, h + 1.05f, 0), 1.5f, 0.6f, P.Thatch);
    }

    private static void Outpost(MeshKit m)
    {
        for (int s = 0; s < 4; s++)
        {
            var basis = new Basis(Vector3.Up, s * Mathf.Pi / 2);
            for (int k = -3; k <= 3; k++)
            {
                if (s == 0 && k == 0) continue;
                var p = basis * V(k * 0.24f, 0, 0.8f);
                m.Beam(p, p + V(0, 0.7f, 0), 0.07f, P.Wood).Cone(p + V(0, 0.7f, 0), 0.07f, 0.12f, P.WoodLight, 5);
            }
        }
        m.Box(V(0, 0, -0.1f), V(0.6f, 1.6f, 0.6f), P.Wood, taper: 0.85f);
        m.Pyramid(V(0, 1.6f, -0.1f), 0.75f, 0.45f, P.Thatch);
        m.Beam(V(0, 2.0f, -0.1f), V(0, 2.6f, -0.1f), 0.025f, P.WoodDark);
        m.Panel(V(0, 2.3f, -0.1f), V(0.45f, 0, 0), V(0, 0.26f, 0), P.BannerGold);
    }

    private static void Crenels(MeshKit m, float y, float half, Color c, float cx = 0, float cz = 0)
    {
        for (int s = 0; s < 4; s++)
        {
            var basis = new Basis(Vector3.Up, s * Mathf.Pi / 2);
            for (int k = -1; k <= 1; k += 2)
                m.Box(V(cx, y, cz) + basis * V(k * half * 0.6f, 0, half), V(half * 0.5f, 0.22f, 0.12f), c, s * Mathf.Pi / 2);
        }
    }

    private static void ArrowBundle(MeshKit m, Vector3 at, float len)
    {
        m.Beam(at, at + V(0, len, 0), 0.06f, P.WoodLight, 6);
        m.Cone(at + V(0, len, 0), 0.08f, 0.1f, new Color(0.95f, 0.95f, 0.9f), 5);
        m.Box(at + V(0, len * 0.45f, 0), V(0.14f, 0.05f, 0.14f), P.Banner);
    }

    // ---------- walls ----------

    /// <summary>A wall tile joined toward its wall neighbours (bits: 1 north -z, 2 east +x, 4 south +z, 8 west -x).</summary>
    public static Mesh Wall(BuildingDef d, int mask) => Cached("walls/" + d.Id, $"wall{d.Id}{mask}", () =>
    {
        var m = new MeshKit();
        var dirs = new[] { V(0, 0, -1), V(1, 0, 0), V(0, 0, 1), V(-1, 0, 0) };
        if (d.Model == "wall")
        {
            Stake(m, V(0, 0, 0), 1.25f, 0);
            for (int d = 0; d < 4; d++)
            {
                if ((mask & (1 << d)) == 0) continue;
                for (int s = 1; s <= 2; s++) Stake(m, dirs[d] * (s * 0.2f + 0.02f), 1.1f + (s % 2) * 0.15f, d * 7 + s);
                var side = new Vector3(dirs[d].Z, 0, dirs[d].X) * 0.09f;
                m.Beam(side + V(0, 0.65f, 0), dirs[d] * 0.5f + side + V(0, 0.65f, 0), 0.035f, P.WoodDark);
            }
        }
        else if (d.Model == "stonewall")
        {
            m.Box(V(0, 0, 0), V(0.5f, 1.35f, 0.5f), P.Stone);
            m.Box(V(0, 1.35f, 0), V(0.56f, 0.2f, 0.56f), P.Stone.Lightened(0.05f));
            for (int d = 0; d < 4; d++)
            {
                if ((mask & (1 << d)) == 0) continue;
                var c = dirs[d] * 0.38f;
                bool alongX = d % 2 == 1;
                m.Box(c, alongX ? V(0.28f, 1.15f, 0.42f) : V(0.42f, 1.15f, 0.28f), (d % 2 == 0 ? P.Stone : P.Stone.Darkened(0.05f)));
                m.Box(c + V(0, 1.15f, 0), alongX ? V(0.12f, 0.2f, 0.42f) : V(0.42f, 0.2f, 0.12f), P.Stone.Lightened(0.05f));
            }
        }
        else
        {
            // A gate: two posts and doors across the line of the wall.
            bool alongX = (mask & 10) != 0 || (mask & 5) == 0;
            float yaw = alongX ? 0 : Mathf.Pi / 2;
            var b = new Basis(Vector3.Up, yaw);
            m.Box(b * V(-0.45f, 0, 0), V(0.22f, 1.6f, 0.3f), P.Stone, yaw).Box(b * V(0.45f, 0, 0), V(0.22f, 1.6f, 0.3f), P.Stone, yaw);
            m.Box(b * V(0, 1.45f, 0), V(1.0f, 0.22f, 0.32f), P.WoodDark, yaw);
            m.Box(b * V(-0.18f, 0, 0), V(0.34f, 1.25f, 0.1f), P.Wood, yaw).Box(b * V(0.18f, 0, 0), V(0.34f, 1.25f, 0.1f), P.WoodLight, yaw);
            m.Box(b * V(0, 0.75f, 0.06f), V(0.68f, 0.08f, 0.04f), P.Iron, yaw);
        }
        return m.Commit();
    });

    private static void Stake(MeshKit m, Vector3 at, float h, int seed)
    {
        float jitter = ((seed * 37) % 10) / 100f;
        m.Beam(at, at + V(0, h - jitter, 0), 0.09f, seed % 2 == 0 ? P.Wood : P.WoodLight, 6);
        m.Cone(at + V(0, h - jitter, 0), 0.09f, 0.2f, P.WoodLight, 6);
    }

    // ---------- nature ----------

    public static Mesh Pine() => Cached("nature/pine", () =>
    {
        var m = new MeshKit();
        m.Cylinder(V(0, 0, 0), 0.08f, 0.45f, P.WoodDark, 5);
        var green = new Color(0.2f, 0.4f, 0.2f);
        m.Cone(V(0, 0.3f, 0), 0.42f, 0.7f, green, 7);
        m.Cone(V(0, 0.65f, 0), 0.34f, 0.6f, green.Lightened(0.07f), 7);
        m.Cone(V(0, 0.98f, 0), 0.24f, 0.5f, green.Lightened(0.14f), 7);
        return m.Commit();
    });

    public static Mesh Broadleaf() => Cached("nature/broadleaf", () =>
    {
        var m = new MeshKit();
        m.Cylinder(V(0, 0, 0), 0.08f, 0.55f, P.WoodDark, 5, 0.06f);
        m.Blob(V(0, 0.85f, 0), V(0.45f, 0.42f, 0.45f), new Color(0.35f, 0.5f, 0.2f), 3, 6, seed: 1, jitter: 0.2f);
        m.Blob(V(0.18f, 1.1f, 0.1f), V(0.25f, 0.24f, 0.25f), new Color(0.42f, 0.56f, 0.24f), 3, 5, seed: 2, jitter: 0.2f);
        return m.Commit();
    });

    public static Mesh Stump() => Cached("nature/stump", () =>
        new MeshKit().Cylinder(V(0, 0, 0), 0.09f, 0.1f, P.WoodDark, 6).Blob(V(0.12f, 0.02f, 0.05f), V(0.1f, 0.03f, 0.08f), P.GrassDark, 2, 5).Commit());

    public static Mesh Rock(bool iron) => Cached(iron ? "nature/iron" : "nature/rock", () =>
    {
        var m = new MeshKit();
        var c = iron ? new Color(0.32f, 0.3f, 0.32f) : P.Stone;
        m.Blob(V(0, 0.1f, 0), V(0.5f, 0.45f, 0.45f), c, 3, 6, seed: iron ? 5 : 4, jitter: 0.35f);
        m.Blob(V(0.3f, 0.05f, 0.25f), V(0.25f, 0.22f, 0.22f), c.Lightened(0.06f), 3, 5, seed: 7, jitter: 0.3f);
        if (iron)
            for (int k = 0; k < 4; k++)
                m.Blob(V(-0.25f + k * 0.17f, 0.35f + (k % 2) * 0.1f, 0.3f - k * 0.12f), V(0.07f, 0.05f, 0.07f), P.Rust.Lightened(0.15f), 2, 4);
        return m.Commit();
    });

    /// <summary>The gash in the earth a nest comes out of.</summary>
    public static Mesh Nest() => Cached("nature/nest", () =>
    {
        var m = new MeshKit();
        m.Blob(V(0, -0.3f, 0), V(2.2f, 0.6f, 2.0f), P.Blight.Darkened(0.3f), 3, 9, seed: 11, jitter: 0.25f);
        for (int k = 0; k < 7; k++)
        {
            float a = Mathf.Tau * k / 7;
            var p = V(Mathf.Cos(a) * 1.8f, 0, Mathf.Sin(a) * 1.6f);
            m.Beam(p, p * 0.6f + V(0, 1.6f + (k % 3) * 0.4f, 0), 0.12f, P.Heart, 5);
        }
        m.Blob(V(0, 0.15f, 0), V(0.8f, 0.25f, 0.7f), P.BlightGlow with { A = 0.2f }, 2, 7);
        return m.Commit();
    });

    // ---------- people and the Hollowed ----------

    /// <summary>A settler about 0.6 tiles tall, facing +x (the view turns it).</summary>
    /// <summary>A cart from a stable, facing +x.</summary>
    public static Mesh Cart() => Cached("units/cart", () =>
    {
        var m = new MeshKit();
        m.Box(V(0, 0.2f, 0), V(0.7f, 0.18f, 0.42f), P.WoodLight);
        m.Box(V(0, 0.38f, 0.2f), V(0.7f, 0.12f, 0.03f), P.Wood).Box(V(0, 0.38f, -0.2f), V(0.7f, 0.12f, 0.03f), P.Wood);
        for (int s = -1; s <= 1; s += 2) m.Cylinder(V(-0.1f, 0.15f, s * 0.24f), 0.16f, 0.04f, P.WoodDark, 8);
        m.Beam(V(0.35f, 0.28f, 0.1f), V(0.75f, 0.28f, 0.1f), 0.02f, P.WoodDark).Beam(V(0.35f, 0.28f, -0.1f), V(0.75f, 0.28f, -0.1f), 0.02f, P.WoodDark);
        m.Blob(V(0.95f, 0.45f, 0), V(0.28f, 0.2f, 0.13f), new Color(0.45f, 0.32f, 0.22f), 3, 6);
        m.Blob(V(1.2f, 0.62f, 0), V(0.1f, 0.12f, 0.08f), new Color(0.4f, 0.28f, 0.2f), 3, 5);
        return m.Commit();
    });

    public static Mesh SettlerMesh() => Cached("units/settler", () => Settler(new MeshKit(), P.Tunic, false).Commit());

    private static MeshKit Settler(MeshKit m, Color tunic, bool bow)
    {
        m.Box(V(0, 0, -0.06f), V(0.09f, 0.22f, 0.08f), P.WoodDark).Box(V(0, 0, 0.06f), V(0.09f, 0.22f, 0.08f), P.WoodDark);
        m.Box(V(0, 0.2f, 0), V(0.18f, 0.24f, 0.26f), tunic, taper: 0.8f);
        m.Blob(V(0, 0.52f, 0), V(0.09f, 0.1f, 0.09f), P.Skin, 3, 6);
        m.Cone(V(0, 0.58f, 0), 0.12f, 0.1f, tunic.Darkened(0.3f), 6);
        if (bow)
        {
            m.Beam(V(0.14f, 0.25f, -0.18f), V(0.18f, 0.45f, 0), 0.015f, P.WoodDark).Beam(V(0.18f, 0.45f, 0), V(0.14f, 0.65f, 0.18f), 0.015f, P.WoodDark);
        }
        return m;
    }

    public static Mesh Enemy(EnemyDef d) => Cached("enemies/" + d.Id, () =>
    {
        var m = new MeshKit();
        var c = Hex(d.Color);
        switch (d.Model)
        {
            case "husk":
                m.Beam(V(-0.05f, 0, -0.08f), V(0, 0.28f, -0.07f), 0.045f, c.Darkened(0.2f)).Beam(V(0.05f, 0, 0.08f), V(0, 0.28f, 0.07f), 0.045f, c.Darkened(0.2f));
                m.Blob(V(0.04f, 0.42f, 0), V(0.14f, 0.18f, 0.16f), c, 3, 6, seed: 2, jitter: 0.2f);
                m.Blob(V(0.16f, 0.58f, 0), V(0.09f, 0.08f, 0.08f), c.Lightened(0.1f), 3, 5);
                m.Box(V(0.24f, 0.58f, -0.035f), V(0.02f, 0.03f, 0.03f), P.Eye).Box(V(0.24f, 0.58f, 0.035f), V(0.02f, 0.03f, 0.03f), P.Eye);
                m.Beam(V(0.08f, 0.5f, -0.14f), V(0.28f, 0.28f, -0.16f), 0.03f, c).Beam(V(0.08f, 0.5f, 0.14f), V(0.28f, 0.3f, 0.16f), 0.03f, c);
                break;
            case "runner":
                m.Beam(V(-0.12f, 0, -0.06f), V(0, 0.3f, -0.05f), 0.035f, c).Beam(V(0.12f, 0, 0.06f), V(0, 0.3f, 0.05f), 0.035f, c);
                m.Blob(V(0.08f, 0.38f, 0), V(0.18f, 0.08f, 0.09f), c, 3, 5, seed: 3, jitter: 0.2f);
                m.Blob(V(0.26f, 0.44f, 0), V(0.08f, 0.06f, 0.06f), c.Lightened(0.1f), 3, 5);
                m.Box(V(0.33f, 0.45f, -0.03f), V(0.02f, 0.025f, 0.025f), P.Eye).Box(V(0.33f, 0.45f, 0.03f), V(0.02f, 0.025f, 0.025f), P.Eye);
                break;
            case "brute":
                m.Beam(V(0, 0, -0.16f), V(0, 0.45f, -0.14f), 0.09f, c).Beam(V(0, 0, 0.16f), V(0, 0.45f, 0.14f), 0.09f, c);
                m.Blob(V(0, 0.75f, 0), V(0.3f, 0.38f, 0.38f), c, 3, 7, seed: 4, jitter: 0.15f);
                m.Box(V(0.05f, 0.65f, 0), V(0.5f, 0.35f, 0.62f), P.Plate, taper: 0.85f);
                m.Box(V(0.05f, 1.0f, -0.25f), V(0.25f, 0.12f, 0.25f), P.Plate).Box(V(0.05f, 1.0f, 0.25f), V(0.25f, 0.12f, 0.25f), P.Plate);
                m.Blob(V(0.22f, 1.12f, 0), V(0.13f, 0.12f, 0.13f), c.Lightened(0.1f), 3, 6);
                m.Box(V(0.34f, 1.13f, -0.05f), V(0.03f, 0.04f, 0.04f), P.Eye).Box(V(0.34f, 1.13f, 0.05f), V(0.03f, 0.04f, 0.04f), P.Eye);
                m.Beam(V(0.05f, 0.95f, -0.38f), V(0.3f, 0.45f, -0.42f), 0.07f, c).Beam(V(0.05f, 0.95f, 0.38f), V(0.3f, 0.45f, 0.42f), 0.07f, c);
                break;
            case "crow":
                m.Blob(V(0, 0, 0), V(0.14f, 0.06f, 0.06f), c, 3, 5);
                m.Blob(V(0.13f, 0.03f, 0), V(0.05f, 0.045f, 0.045f), c, 2, 5);
                m.Cone(V(0.17f, 0.03f, 0), 0.02f, 0.0f, c);
                m.Box(V(0.19f, 0.04f, 0), V(0.06f, 0.02f, 0.02f), new Color(0.85f, 0.7f, 0.3f));
                m.Panel(V(-0.06f, 0.02f, 0.03f), V(0.14f, 0, 0), V(-0.05f, 0.03f, 0.26f), c.Lightened(0.08f));
                m.Panel(V(-0.06f, 0.02f, -0.03f), V(0.14f, 0, 0), V(-0.05f, 0.03f, -0.26f), c.Lightened(0.08f));
                m.Box(V(0.15f, 0.05f, -0.02f), V(0.015f, 0.015f, 0.015f), P.Eye).Box(V(0.15f, 0.05f, 0.02f), V(0.015f, 0.015f, 0.015f), P.Eye);
                break;
            case "wallbreaker":
                m.Beam(V(0, 0, -0.2f), V(0, 0.5f, -0.18f), 0.11f, c).Beam(V(0, 0, 0.2f), V(0, 0.5f, 0.18f), 0.11f, c);
                m.Blob(V(-0.05f, 0.9f, 0), V(0.42f, 0.45f, 0.45f), c.Lightened(0.1f), 3, 7, seed: 5, jitter: 0.2f);
                m.Blob(V(0.3f, 1.2f, 0), V(0.16f, 0.14f, 0.16f), c.Lightened(0.15f), 3, 6);
                m.Box(V(0.44f, 1.22f, -0.06f), V(0.03f, 0.04f, 0.05f), P.Eye).Box(V(0.44f, 1.22f, 0.06f), V(0.03f, 0.04f, 0.05f), P.Eye);
                // A log ram carried in both arms.
                m.Beam(V(-0.35f, 0.8f, 0), V(0.85f, 0.75f, 0), 0.12f, P.WoodDark, 6);
                m.Box(V(0.82f, 0.63f, 0), V(0.12f, 0.24f, 0.28f), P.Iron);
                break;
            case "heart":
                m.Blob(V(0, 1.2f, 0), V(1.1f, 1.1f, 1.05f), c, 5, 9, seed: 6, jitter: 0.18f);
                m.Blob(V(0.2f, 1.5f, 0.1f), V(0.6f, 0.5f, 0.6f), c.Lightened(0.12f), 3, 7, seed: 8, jitter: 0.2f);
                for (int s = 0; s < 9; s++)
                {
                    float a = Mathf.Tau * s / 9;
                    var p = V(Mathf.Cos(a) * 0.9f, 0.9f + (s % 3) * 0.3f, Mathf.Sin(a) * 0.9f);
                    m.Beam(p, p * 1.6f + V(0, 0.4f, 0), 0.07f, P.Blight, 4);
                }
                for (int l = 0; l < 6; l++)
                {
                    float a = Mathf.Tau * l / 6 + 0.3f;
                    m.Beam(V(Mathf.Cos(a) * 0.6f, 0.6f, Mathf.Sin(a) * 0.6f), V(Mathf.Cos(a) * 1.3f, 0, Mathf.Sin(a) * 1.3f), 0.1f, c.Darkened(0.3f), 5);
                }
                m.Blob(V(0.95f, 1.35f, 0), V(0.22f, 0.22f, 0.22f), P.Eye, 3, 6);
                break;
            case "gnawer":
                m.Blob(V(0, 0.18f, 0), V(0.3f, 0.14f, 0.16f), c, 3, 6, seed: 9, jitter: 0.2f);
                m.Blob(V(0.3f, 0.2f, 0), V(0.1f, 0.08f, 0.08f), c.Lightened(0.1f), 3, 5);
                m.Beam(V(-0.28f, 0.15f, 0), V(-0.7f, 0.05f, 0.1f), 0.02f, c.Darkened(0.2f));
                for (int l = 0; l < 4; l++) m.Beam(V(-0.15f + (l / 2) * 0.3f, 0.1f, (l % 2 == 0 ? -1 : 1) * 0.1f), V(-0.15f + (l / 2) * 0.3f, 0, (l % 2 == 0 ? -1 : 1) * 0.16f), 0.025f, c.Darkened(0.3f));
                m.Box(V(0.38f, 0.23f, -0.04f), V(0.02f, 0.02f, 0.02f), P.Eye).Box(V(0.38f, 0.23f, 0.04f), V(0.02f, 0.02f, 0.02f), P.Eye);
                break;
            default:
                m.Blob(V(0, 0.4f + d.Radius, 0), V(d.Radius, d.Radius * 1.2f, d.Radius), c, 3, 7);
                m.Box(V(d.Radius * 0.9f, 0.5f + d.Radius, -0.05f), V(0.03f, 0.04f, 0.04f), P.Eye).Box(V(d.Radius * 0.9f, 0.5f + d.Radius, 0.05f), V(0.03f, 0.04f, 0.04f), P.Eye);
                break;
        }
        return m.Commit();
    });

    // ---------- goods and projectiles ----------

    /// <summary>What a carrier has on its back, placed for a settler facing +x.</summary>
    public static Mesh Carried(GoodDef g) => Cached("goods/" + g.Id, () =>
    {
        var m = new MeshKit();
        var c = Hex(g.Color);
        switch (g.Model)
        {
            case "log": m.Beam(V(-0.05f, 0.47f, -0.25f), V(0.05f, 0.5f, 0.25f), 0.07f, c, 6); break;
            case "stone": m.Blob(V(-0.13f, 0.42f, 0), V(0.11f, 0.1f, 0.11f), c, 3, 5, seed: 1, jitter: 0.3f); break;
            case "ore": m.Blob(V(-0.13f, 0.42f, 0), V(0.1f, 0.09f, 0.1f), c, 3, 5, seed: 2, jitter: 0.3f); break;
            case "sack": m.Blob(V(-0.13f, 0.4f, 0), V(0.1f, 0.13f, 0.1f), c, 3, 6); break;
            case "bundle":
                m.Beam(V(-0.15f, 0.22f, 0), V(-0.15f, 0.72f, 0), 0.06f, P.WoodLight, 6);
                m.Cone(V(-0.15f, 0.72f, 0), 0.08f, 0.1f, c, 5);
                m.Box(V(-0.15f, 0.44f, 0), V(0.14f, 0.05f, 0.14f), c);
                break;
            case "balls":
                m.Box(V(-0.15f, 0.28f, 0), V(0.16f, 0.12f, 0.18f), P.WoodDark);
                for (int k = 0; k < 3; k++) m.Blob(V(-0.15f, 0.43f, -0.05f + k * 0.05f), V(0.04f, 0.04f, 0.04f), c);
                break;
            case "bolts":
                for (int k = 0; k < 3; k++) m.Beam(V(-0.15f + k * 0.02f, 0.2f, -0.03f + k * 0.03f), V(-0.12f + k * 0.02f, 0.7f, -0.03f + k * 0.03f), 0.022f, c, 4);
                break;
            case "bars": for (int k = 0; k < 2; k++) m.Box(V(-0.14f, 0.3f + k * 0.07f, 0), V(0.1f, 0.06f, 0.22f), c); break;
            case "barrel": m.Cylinder(V(-0.15f, 0.25f, 0), 0.11f, 0.26f, c.Lightened(0.15f), 8); break;
            default: m.Box(V(-0.15f, 0.25f, 0), V(0.2f, 0.18f, 0.22f), c); break;
        }
        return m.Commit();
    });

    /// <summary>Projectiles point along +x.</summary>
    public static Mesh Shot(string shot) => Cached("shots/" + shot, () =>
    {
        var m = new MeshKit();
        switch (shot)
        {
            case "arrow":
                m.Beam(V(-0.32f, 0, 0), V(0.32f, 0, 0), 0.02f, P.WoodLight, 4);
                m.Box(V(-0.3f, -0.03f, 0), V(0.1f, 0.06f, 0.01f), new Color(0.95f, 0.95f, 0.95f));
                break;
            case "arc": m.Blob(V(0, -0.15f, 0), V(0.16f, 0.15f, 0.16f), P.Stone.Lightened(0.1f), 3, 6, seed: 3, jitter: 0.2f); break;
            case "pour": m.Blob(V(0, 0, 0), V(0.2f, 0.15f, 0.2f), new Color(0.15f, 0.1f, 0.05f), 3, 6); break;
            default:
                m.Beam(V(-0.5f, 0, 0), V(0.5f, 0, 0), 0.04f, P.WoodDark, 5);
                m.Cone(V(0.5f, 0, 0), 0.07f, 0.0f, P.Iron);
                m.Box(V(0.45f, -0.04f, 0), V(0.12f, 0.08f, 0.1f), P.Iron);
                break;
        }
        return m.Commit();
    });
}
