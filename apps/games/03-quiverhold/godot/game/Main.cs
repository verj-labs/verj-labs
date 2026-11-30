using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Builds the scene for one game, steps the simulation at a fixed rate, lights day and
/// night, and turns mouse and keys into commands: landing, placing buildings (drag for walls
/// and roads), selecting, the supply view, speed, saving and loading. With no game to start
/// it shows the main menu over a quiet valley. With --shots=DIR it plays a scripted map and
/// saves pictures; with --uitest it drives itself and checks the controls.
/// </summary>
public partial class Main : Node3D
{
    // What the next scene load should start (set before reloading the scene).
    private static Func<Sim>? _next;

    public Sim Sim { get; private set; } = null!;
    public CameraRig Rig { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public WorldView World { get; private set; } = null!;
    public BuildingsView BuildingsView { get; private set; } = null!;
    public UnitsView Units { get; private set; } = null!;
    public bool InMenu { get; private set; }

    private Sfx _sfx = null!;
    private DirectionalLight3D _sun = null!;
    private Godot.Environment _env = null!;
    private ProceduralSkyMaterial _sky = null!;
    private MeshInstance3D _ghost = null!;
    private MultiMeshInstance3D _lineGhost = null!;
    private ImmediateMesh _rings = null!;
    private Label _fps = null!;
    private readonly ShaderMaterial _ghostOk = Mats.Ghost(new Color(0.45f, 1f, 0.5f, 0.5f));
    private readonly ShaderMaterial _ghostBad = Mats.Ghost(new Color(1f, 0.35f, 0.3f, 0.5f));

    private double _acc;
    private int _speed = 1;
    private static readonly float[] SpeedScale = { 0, 1, 2, 3 };
    private bool _shotMode, _endShown;
    private BuildingDef? _tool;
    private Building? _selected;
    private Vector2I? _dragStart;
    private Vector2I _hover;
    private bool _supply;
    private Vector2 _rightDown;
    private int _lastDay = 1;
    private bool _wasNight;
    private float _menuOrbit;
    public float NightAmount { get; private set; }

    private Content C => Data.C;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.FirstOrDefault(a => a.StartsWith("--pack="))?.Substring("--pack=".Length) is { } pack) Data.UsePackForRun(pack);
        Data.Apply();
        DisplayServer.WindowSetTitle(C.Pack.Title);
        string? shots = args.FirstOrDefault(a => a.StartsWith("--shots="))?.Substring("--shots=".Length);
        bool uitest = args.Contains("--uitest");
        _shotMode = shots != null;

        if (_next != null) { Sim = _next(); _next = null; }
        else if (shots != null && args.FirstOrDefault(a => a.StartsWith("--map="))?.Substring("--map=".Length) is { } map)
            Sim = new Sim(C, new SimOptions { Map = map, ChooseLanding = true });
        else if (shots != null) Sim = new Sim(C, new SimOptions { Map = C.Pack.DefaultMap, Fog = false, Difficulty = "easy" });
        else if (uitest) Sim = new Sim(C, new SimOptions { Map = C.Pack.DefaultMap, Fog = false });
        else
        {
            InMenu = true;
            Sim = new Sim(C, new SimOptions { Map = C.Pack.DefaultMap, Fog = false });
        }
        BuildEnvironment();
        BuildScene();
        Hud = new Hud();
        AddChild(Hud);
        Hud.Camera = Rig.Camera;
        WireHud();
        _fps = new Label { Position = new Vector2(10, 870), Visible = Data.Settings.ShowFps };
        Hud.AddChild(_fps);

        if (shots != null)
        {
            if (Sim.Phase == Phase.Landing) SetTool(C.Hall);
            AddChild(new ShotDirector(this, shots));
            return;
        }
        if (uitest) { AddChild(new UiTest(this)); return; }
        if (InMenu)
        {
            Hud.SetBarVisible(false);
            Hud.ShowMainMenu();
            return;
        }
        if (Sim.Phase == Phase.Landing)
        {
            SetTool(C.Hall);
            Hud.Banner(Sim.Def.Name, null, 5);
            Hud.SetHint(C.Text("landing", "Choose where to land."));
        }
        else Hud.Banner($"{Sim.Def.Name}: day {Sim.Day}", null, 4);
    }

    private void BuildScene()
    {
        World = new WorldView();
        AddChild(World);
        World.Init(Sim);
        BuildingsView = new BuildingsView();
        AddChild(BuildingsView);
        BuildingsView.Init(Sim);
        Units = new UnitsView();
        AddChild(Units);
        Units.Init(Sim);
        _sfx = new Sfx();
        AddChild(_sfx);
        _ghost = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_ghost);
        _lineGhost = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_lineGhost);
        _rings = new ImmediateMesh();
        AddChild(new MeshInstance3D { Mesh = _rings, MaterialOverride = Mats.Line, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Rig = new CameraRig { MapSize = Sim.Map.W };
        AddChild(Rig);
        var at = Sim.HallOrNull;
        Rig.Target = at != null ? new Vector3(at.CX, 0, at.CY + 2) : new Vector3(Sim.Def.HallX + 1.5f, 0, Sim.Def.HallY + 3);
        Rig.Distance = at != null ? 36 : 60;
        Rig.EdgePan = Data.Settings.EdgePan && !InMenu;
        Rig.SpeedScale = Data.Settings.CameraSpeed;
    }

    private void WireHud()
    {
        Hud.BuildPicked += d => SetTool(d);
        Hud.SpeedPicked += s => _speed = s;
        Hud.SupplyToggled += ToggleSupply;
        Hud.AlertClicked += a => LookAt(a.X, a.Y);
        Hud.PriorityPicked += (b, p) => Sim.SetPriority(b, p);
        Hud.PauseToggled += b => Sim.TogglePause(b);
        Hud.DemolishPressed += b => { Sim.Demolish(b); Select(null); };
        Hud.UpgradePressed += b => Sim.Upgrade(b);
        Hud.RecipePicked += (b, r) => Sim.SetRecipe(b, r);
        Hud.TradeSet += (b, g, sell, buy) => Sim.SetTrade(b, g, sell, buy);
        Hud.CarrierShareChanged += v => Sim.CarrierShare = v;
        Hud.MenuPressed += () => Hud.ShowPause();
        Hud.StartRequested += o => Start(() => new Sim(C, o));
        Hud.LoadRequested += slot => { if (Data.LoadGame(slot) is { } s) Start(() => s); else Hud.Banner("Could not load that save", Palette.Bad, 3); };
        Hud.SaveRequested += slot => Data.SaveGame(Sim, slot);
        Hud.MainMenuRequested += () => { _next = null; GetTree().ReloadCurrentScene(); };
        Hud.QuitRequested += () => GetTree().Quit();
        Hud.PackChosen += pack => { Data.UsePack(pack); _next = null; GetTree().ReloadCurrentScene(); };
    }

    /// <summary>Start a game: reload the scene so every view is built fresh for it.</summary>
    public void Start(Func<Sim> make)
    {
        _next = make;
        GetTree().ReloadCurrentScene();
    }

    private void BuildEnvironment()
    {
        _sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.38f, 0.56f, 0.8f),
            SkyHorizonColor = new Color(0.86f, 0.8f, 0.68f),
            GroundHorizonColor = new Color(0.5f, 0.48f, 0.38f),
            GroundBottomColor = new Color(0.2f, 0.18f, 0.14f),
        };
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.5f,
            AmbientLightColor = new Color(0.8f, 0.7f, 0.6f),
            AmbientLightEnergy = 0.7f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            SsaoEnabled = true, SsaoRadius = 1.2f, SsaoIntensity = 1.4f,
            GlowEnabled = true, GlowIntensity = 0.45f, GlowBloom = 0.0f, GlowHdrThreshold = 1.2f,
            FogEnabled = true, FogLightColor = new Color(0.75f, 0.78f, 0.85f), FogDensity = 0.0022f, FogSkyAffect = 0.15f,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.1f, AdjustmentContrast = 1.05f,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        _sun = new DirectionalLight3D
        {
            LightColor = new Color(1f, 0.92f, 0.78f), LightEnergy = 1.4f, ShadowEnabled = Data.Settings.Shadows,
            DirectionalShadowMaxDistance = 140, RotationDegrees = new Vector3(-50, -35, 0),
        };
        AddChild(_sun);
    }

    // ---------- the frame ----------

    public override void _Process(double delta)
    {
        bool running = !InMenu && !_shotMode && !Hud.ModalOpen && Sim.Outcome == Outcome.Playing && Sim.Phase == Phase.Playing;
        _acc += running ? delta * SpeedScale[_speed] : 0;
        int steps = 0;
        while (_acc >= Config.Tick && steps < 12)
        {
            _acc -= Config.Tick;
            Sim.Step();
            steps++;
        }
        if (steps == 12) _acc = 0;
        float alpha = running && _speed > 0 ? (float)(_acc / Config.Tick) : 1f;
        if (InMenu) OrbitMenu(delta);
        DrawWorld(alpha, delta);
        _fps.Visible = Data.Settings.ShowFps;
        if (_fps.Visible) _fps.Text = $"{Engine.GetFramesPerSecond()} fps";
        if (_shotMode || InMenu) return;
        _sfx.Update(Sim, delta, running);
        Announce();
        if (Sim.Outcome != Outcome.Playing && !_endShown)
        {
            _endShown = true;
            var gained = Data.Profile.Record(Sim);
            Data.SaveProfile();
            Hud.ShowEnd(Sim, gained);
        }
    }

    private void OrbitMenu(double delta)
    {
        _menuOrbit += (float)delta * 3;
        Rig.Yaw = _menuOrbit;
        Rig.PitchOverride = -38;
        Rig.Snap();
    }

    /// <summary>Update every view from the sim (also used by the screenshot director).</summary>
    public void DrawWorld(float alpha, double delta)
    {
        Light();
        World.Refresh(delta: delta);
        BuildingsView.SupplyView = _supply;
        BuildingsView.Night = NightAmount;
        BuildingsView.Sync(alpha, delta);
        Units.SupplyView = _supply;
        Units.Draw(alpha, delta);
        World.Supply = _supply ? 1 : 0;
        World.ShowTerritory = _tool != null && !_tool.Hall;
        UpdateGhost();
        DrawRings();
        Hud.Show(Sim, _speed, _supply, delta);
    }

    private void Announce()
    {
        if (Sim.Phase != Phase.Playing) return;
        if (Sim.Day != _lastDay)
        {
            _lastDay = Sim.Day;
            Hud.Banner(Sim.FinalNight ? $"Day {Sim.Day}. The final siege comes tonight." : $"Dawn of day {Sim.Day}. {Cap(C.Pack.EnemyName)} burn away.", null, 5);
        }
        if (Sim.IsNight && !_wasNight)
            Hud.Banner(Sim.FinalNight ? C.Text("final.banner", "THE FINAL SIEGE") : $"The horn sounds. {Cap(C.Pack.EnemyName)} are coming!", Palette.Bad, 4);
        _wasNight = Sim.IsNight;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>Day and night: a warm sun that sets at dusk, a cold moon, torches lit at night.</summary>
    private void Light()
    {
        float t = Sim.DayTime;
        float dusk = Mathf.SmoothStep(140, 172, t);
        float dawn = Mathf.SmoothStep(226, 240, t);
        NightAmount = dusk * (1 - dawn);
        float day = t / Config.NightStart;
        _sun.RotationDegrees = new Vector3(Mathf.Lerp(-62, -24, Math.Clamp(day, 0, 1)) * (1 - NightAmount) + -55 * NightAmount, -70 + 120 * Math.Clamp(day, 0, 1), 0);
        _sun.LightColor = new Color(1f, 0.92f, 0.78f).Lerp(new Color(1f, 0.6f, 0.35f), Mathf.SmoothStep(110, 165, t) * (1 - NightAmount)).Lerp(new Color(0.55f, 0.65f, 1f), NightAmount);
        _sun.LightEnergy = Mathf.Lerp(1.3f, 0.42f, NightAmount);
        _sun.ShadowEnabled = Data.Settings.Shadows;
        _env.AmbientLightEnergy = Mathf.Lerp(0.7f, 0.5f, NightAmount);
        Mats.Water.AlbedoColor = new Color(0.16f, 0.36f, 0.5f, 0.85f).Lerp(new Color(0.03f, 0.06f, 0.12f, 0.9f), NightAmount);
        _env.AmbientLightColor = new Color(0.8f, 0.7f, 0.6f).Lerp(new Color(0.45f, 0.5f, 0.8f), NightAmount);
        _sky.SkyTopColor = new Color(0.38f, 0.56f, 0.8f).Lerp(new Color(0.04f, 0.05f, 0.12f), NightAmount);
        _sky.SkyHorizonColor = new Color(0.86f, 0.8f, 0.68f).Lerp(new Color(0.95f, 0.55f, 0.35f), Mathf.SmoothStep(130, 165, t) * (1 - NightAmount * 0.7f)).Lerp(new Color(0.12f, 0.12f, 0.2f), NightAmount);
        _env.FogLightColor = new Color(0.75f, 0.78f, 0.85f).Lerp(new Color(0.12f, 0.12f, 0.2f), NightAmount);
        Mats.Solid.SetShaderParameter("glow", NightAmount);
        World.Night = NightAmount;
    }

    // ---------- input ----------

    public override void _UnhandledInput(InputEvent e)
    {
        if (_shotMode || InMenu) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key) { Key(key); return; }
        if (Hud.ModalOpen) return;
        if (e is InputEventMouseMotion mm)
        {
            var t = TileAt(mm.Position);
            if (t != null) _hover = t.Value;
        }
        else if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                var t = TileAt(mb.Position);
                if (t == null) return;
                _hover = t.Value;
                if (mb.Pressed) LeftDown(t.Value);
                else LeftUp(t.Value);
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed) _rightDown = mb.Position;
                else if (mb.Position.DistanceTo(_rightDown) < 6 && Sim.Phase == Phase.Playing) { if (_tool != null) Hud.PickTool(null); else Select(null); }
            }
        }
    }

    private void Key(InputEventKey key)
    {
        if (key.Keycode == Godot.Key.Escape)
        {
            if (Hud.ModalOpen) { if (Sim.Outcome == Outcome.Playing) Hud.Back(); }
            else if (_tool != null && Sim.Phase == Phase.Playing) Hud.PickTool(null);
            else if (_selected != null) Select(null);
            else Hud.ShowPause();
            return;
        }
        if (Hud.ModalOpen) return;
        switch (key.Keycode)
        {
            case Godot.Key.Space: _speed = _speed == 0 ? 1 : 0; break;
            case Godot.Key.Key1: _speed = 1; break;
            case Godot.Key.Key2: _speed = 2; break;
            case Godot.Key.Key3: _speed = 3; break;
            case Godot.Key.Tab: ToggleSupply(); break;
            case Godot.Key.F1: Hud.ShowHelp(); break;
            case Godot.Key.F5: Data.SaveGame(Sim, 1); Hud.Banner("Saved to slot 1", null, 2); break;
            case Godot.Key.F9: if (Data.LoadGame(1) is { } s) Start(() => s); break;
            case Godot.Key.Delete: if (_selected != null) { Sim.Demolish(_selected); Select(null); } break;
        }
    }

    private void LeftDown(Vector2I t)
    {
        if (Sim.Phase == Phase.Landing)
        {
            var o = Origin(C.Hall, t);
            if (Sim.PlaceHall(o.X, o.Y))
            {
                _tool = null;
                Hud.SetHint(C.Text("start.hint", ""));
                Hud.Banner($"Day 1. Tonight {C.Pack.EnemyName} come from {Sim.TonightFrom[0].Name}.", null, 6);
            }
            else Hud.SetHint(Sim.Explain(Sim.CanPlace(C.Hall, o.X, o.Y)), true);
            return;
        }
        if (_tool is not { } k) { Select(Sim.BuildingAt(t.X, t.Y)); return; }
        if (IsLineTool(k)) { _dragStart = t; return; }
        var origin = Origin(k, t);
        var err = Sim.CanPlace(k, origin.X, origin.Y);
        if (err != PlaceError.None) { Hud.SetHint(Sim.Explain(err), true); return; }
        Sim.Place(k, origin.X, origin.Y);
        if (!Input.IsKeyPressed(Godot.Key.Shift)) Hud.PickTool(null);
    }

    private void LeftUp(Vector2I t)
    {
        if (_tool is not { } k || _dragStart is not { } start || !IsLineTool(k)) return;
        var end = Snap(start, t);
        if (Input.IsKeyPressed(Godot.Key.Ctrl) && k.Road)
            foreach (var (x, y) in Sim.Line(start.X, start.Y, end.X, end.Y)) Sim.RemoveRoad(x, y);
        else if (Sim.PlaceLine(k, start.X, start.Y, end.X, end.Y) == 0)
            Hud.SetHint("Nothing placed: " + Sim.Explain(Sim.CanPlace(k, start.X, start.Y)), true);
        _dragStart = null;
    }

    /// <summary>Lines snap to straight or 45-degree runs, like drawing a wall should.</summary>
    private static Vector2I Snap(Vector2I a, Vector2I b)
    {
        var d = b - a;
        if (Math.Abs(d.X) > Math.Abs(d.Y) * 2) return new Vector2I(b.X, a.Y);
        if (Math.Abs(d.Y) > Math.Abs(d.X) * 2) return new Vector2I(a.X, b.Y);
        int n = Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
        return a + new Vector2I(Math.Sign(d.X) * n, Math.Sign(d.Y) * n);
    }

    private static bool IsLineTool(BuildingDef d) => d.Size == 1 && (d.Wall || d.Road);

    private static Vector2I Origin(BuildingDef d, Vector2I hover) => new(hover.X - (d.Size - 1) / 2, hover.Y - (d.Size - 1) / 2);

    private Vector2I? TileAt(Vector2 screen)
    {
        var p = Rig.Ground(screen);
        if (p == null) return null;
        return new Vector2I(Mathf.FloorToInt(p.Value.X), Mathf.FloorToInt(p.Value.Z));
    }

    public void SetTool(BuildingDef? d)
    {
        if (Sim.Phase == Phase.Landing) d = C.Hall;
        _tool = d;
        _dragStart = null;
        if (d != null) Select(null);
        Hud.SetHint(d == null ? "" : d.Hall ? C.Text("landing", "Choose where to land.") : ToolHint(d));
    }

    private static string ToolHint(BuildingDef d) => IsLineTool(d)
        ? $"Drag to draw a line of {d.Name}. Right-click to stop." + (d.Road ? " Ctrl-drag removes." : "")
        : $"Click to place {("AEIOU".Contains(d.Name[0]) ? "an" : "a")} {d.Name}. Hold Shift to place several. Right-click to cancel.";

    public Building? Selected => _selected;

    public void Select(Building? b)
    {
        _selected = b;
        Hud.Select(b);
    }

    public void ToggleSupply()
    {
        _supply = !_supply;
        Sim.UiEvents.Add("supply_view");
    }

    public void SetSupply(bool on) => _supply = on;

    public void LookAt(float x, float y)
    {
        Rig.Target = new Vector3(x, 0, y);
        Rig.Apply();
    }

    // ---------- ghost and rings ----------

    private void UpdateGhost()
    {
        _ghost.Visible = false;
        _lineGhost.Multimesh.InstanceCount = 0;
        if (_tool is not { } k || InMenu) return;
        if (IsLineTool(k))
        {
            var start = _dragStart ?? _hover;
            var end = _dragStart != null ? Snap(start, _hover) : _hover;
            var tiles = Sim.Line(start.X, start.Y, end.X, end.Y);
            var mm = _lineGhost.Multimesh;
            mm.Mesh = k.Road ? new BoxMesh { Size = new Vector3(0.95f, 0.05f, 0.95f) } : Models.Wall(k, 0);
            bool allOk = tiles.All(p => Sim.CanPlace(k, p.X, p.Y, checkCost: false) == PlaceError.None);
            var cost = Sim.CostOf(k);
            bool afford = Enumerable.Range(0, cost.Length).All(g => cost[g] == 0 || Sim.Uncommitted(g) >= cost[g] * tiles.Count);
            _lineGhost.MaterialOverride = allOk && afford ? _ghostOk : _ghostBad;
            mm.InstanceCount = tiles.Count;
            for (int i = 0; i < tiles.Count; i++)
                mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(tiles[i].X + 0.5f, 0.02f, tiles[i].Y + 0.5f)));
            if (_dragStart != null)
            {
                var total = cost.Select(c => c * tiles.Count).ToArray();
                Hud.SetHint($"{tiles.Count} tiles · " + string.Join(", ", Enumerable.Range(0, total.Length).Where(g => total[g] > 0).Select(g => $"{total[g]} {C.Goods[g].Name.ToLower()}")) + (afford ? "" : " · not enough!"), !afford);
            }
            return;
        }
        var o = Origin(k, _hover);
        var err = Sim.CanPlace(k, o.X, o.Y);
        _ghost.Mesh = Models.Building(k);
        _ghost.MaterialOverride = err == PlaceError.None ? _ghostOk : _ghostBad;
        _ghost.Position = new Vector3(o.X + k.Size / 2f, 0.02f, o.Y + k.Size / 2f);
        _ghost.Visible = true;
        if (err != PlaceError.None) Hud.SetHint(Sim.Explain(err), true);
        else if (k.Harvester is { } h)
            Hud.SetHint($"{Sim.ResourceTiles(o.X, o.Y, k.Size, h.Resource, h.Radius, 1).Count} tiles of {C.Resource(h.Resource).Name.ToLower()} in reach. Click to place.");
        else Hud.SetHint(k.Hall ? C.Text("landing", "Choose where to land.") : ToolHint(k));
    }

    private void DrawRings()
    {
        _rings.ClearSurfaces();
        var lines = new List<(Vector3, Vector3, Color)>();
        if (_selected != null && !_selected.Dead)
        {
            var b = _selected;
            Square(lines, b.X, b.Y, b.Size, new Color(1f, 0.85f, 0.4f, 0.95f));
            Ranges(lines, b.Def, b.CX, b.CY, b.Built && b.Def.Tower != null ? Sim.Range(b) : -1);
        }
        if (_tool is { } k && !IsLineTool(k))
        {
            var o = Origin(k, _hover);
            Ranges(lines, k, o.X + k.Size / 2f, o.Y + k.Size / 2f, -1);
            if (k.Hall)
                foreach (var n in Sim.Map.Nests)
                    Circle(lines, n.X + 0.5f, n.Y + 0.5f, Sim.Def.LandingNestDistance, new Color(1f, 0.35f, 0.3f, 0.6f));
        }
        if (_supply)
            foreach (var b in Sim.Buildings)
                if (b.Built && b.Def.Tower is { Infinite: false })
                    Circle(lines, b.CX, b.CY, b.Size * 0.85f, Palette.AmmoColor(Sim.AmmoFraction(b)));
        if (lines.Count == 0) return;
        _rings.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (var (a, b, c) in lines)
        {
            _rings.SurfaceSetColor(c);
            _rings.SurfaceAddVertex(a);
            _rings.SurfaceSetColor(c);
            _rings.SurfaceAddVertex(b);
        }
        _rings.SurfaceEnd();
    }

    private void Ranges(List<(Vector3, Vector3, Color)> lines, BuildingDef d, float cx, float cy, float range)
    {
        if (d.Tower != null) Circle(lines, cx, cy, range > 0 ? range : d.Tower.Range, new Color(1f, 0.85f, 0.4f, 0.8f));
        if (d.Tower is { MinRange: > 0 }) Circle(lines, cx, cy, d.Tower.MinRange, new Color(1f, 0.5f, 0.3f, 0.6f));
        if (d.Harvester != null) Circle(lines, cx, cy, d.Harvester.Radius, new Color(0.6f, 1f, 0.5f, 0.7f));
        if (d.Planter != null) Circle(lines, cx, cy, d.Planter.Radius, new Color(0.4f, 0.9f, 0.4f, 0.7f));
        if (d.Territory > 0 && !d.Hall) Circle(lines, cx, cy, d.Territory, new Color(0.9f, 0.9f, 1f, 0.5f));
        if (d.Warns) Circle(lines, cx, cy, d.Sight, new Color(0.7f, 0.8f, 1f, 0.5f));
    }

    private static void Circle(List<(Vector3, Vector3, Color)> l, float x, float y, float r, Color c)
    {
        int n = Math.Max(24, (int)(r * 8));
        for (int k = 0; k < n; k++)
        {
            float a0 = Mathf.Tau * k / n, a1 = Mathf.Tau * (k + 1) / n;
            for (float h = 0.06f; h < 0.2f; h += 0.06f)
                l.Add((new Vector3(x + Mathf.Cos(a0) * r, h, y + Mathf.Sin(a0) * r), new Vector3(x + Mathf.Cos(a1) * r, h, y + Mathf.Sin(a1) * r), c));
        }
    }

    private static void Square(List<(Vector3, Vector3, Color)> l, int x, int y, int s, Color c)
    {
        var p = new[] { new Vector3(x, 0.08f, y), new Vector3(x + s, 0.08f, y), new Vector3(x + s, 0.08f, y + s), new Vector3(x, 0.08f, y + s) };
        for (int k = 0; k < 4; k++) l.Add((p[k], p[(k + 1) % 4], c));
    }

    // ---------- for the screenshot director and the UI test ----------

    public void SetToolForShot(BuildingDef? d, Vector2I hover, Vector2I? dragStart = null)
    {
        SetTool(d);
        _hover = hover;
        _dragStart = dragStart;
    }

    public int Speed => _speed;
}
