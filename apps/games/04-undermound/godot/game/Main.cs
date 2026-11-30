using System.Linq;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Builds the scene, steps the simulation at a fixed rate, turns input into colony orders, and
/// runs the game around it: the title and pause menus, saving, the year report and daughters,
/// the tutorial guide, the ant inspector. In screenshot mode (--shots=DIR) it plays a scripted
/// year and saves pictures.
/// </summary>
public partial class Main : Node3D
{
    public Sim Sim { get; private set; } = null!;
    public CameraRig Rig { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public WeatherView Weather { get; private set; } = null!;
    public Menus Menus { get; private set; } = null!;
    public Lineage Lineage { get; private set; } = null!;
    public string Version => (string)ProjectSettings.GetSetting("application/config/version", "0.3");

    private SoilView _soil = null!;
    private OverlayView _overlay = null!;
    private SurfaceView _surface = null!;
    private AntView _ants = null!;
    private Sfx _sfx = null!;
    private Music _music = null!;
    private DirectionalLight3D _sun = null!;
    private Environment _env = null!;
    private ProceduralSkyMaterial _sky = null!;
    private Tutorial? _tutorial;
    private DustView _dust = null!;
    private FoundingStage _lastFounding;
    private float _camEase;
    private Vector3 _camGoal;
    private float _camGoalDist;
    private Inspector _inspector = null!;
    public Inspector Inspector => _inspector;
    public bool Started => _started;
    public Tutorial? Tutorial => _tutorial;

    private double _accumulator;
    private int _speed = 1;                       // 0 paused, 1, 2, 3 = 1x, 2x, 4x
    private static readonly float[] SpeedScale = { 0, 1, 2, 4 };
    private Tool _tool = Tool.Dig;
    private int _brush = 1;
    private bool _painting;
    private bool _erasing;
    private bool _started;
    private bool _shotMode;
    private bool _gameOverShown;
    private bool _reportShown;
    private Season _lastSeason;

    public override void _Ready()
    {
        Settings.Load();
        _shotMode = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--shots="));
        bool flowCheck = OS.GetCmdlineUserArgs().Contains("--flow-check");
        if (flowCheck)
        {
            SaveSlot.Prefix = "flowcheck_";
            if (FlowCheck.Stage == 0) { SaveSlot.Delete(); LineageStore.Delete(); }
        }
        Lineage = LineageStore.Load();
        bool skipTitle = Session.SkipTitle;
        Session.SkipTitle = false;
        bool foundingScene = OS.GetCmdlineUserArgs().Contains("--scene=founding");
        if (Session.Next != null) { Sim = Session.Next; Session.Next = null; }
        else if (foundingScene) Sim = Sim.CreateFounding(2026);
        else Sim = Sim.CreateDefault(_shotMode ? 2026 : Session.NewSeed());   // the title screen's living colony
        _lastFounding = Sim.Founding;
        _lastSeason = Sim.Season;
        BuildEnvironment();

        _soil = new SoilView();
        AddChild(_soil);
        _soil.Init(Sim.World);
        _surface = new SurfaceView();
        AddChild(_surface);
        _surface.Init(Sim.World);
        _overlay = new OverlayView();
        AddChild(_overlay);
        _overlay.Init(Sim.World);
        _dust = new DustView();
        AddChild(_dust);
        _ants = new AntView();
        AddChild(_ants);
        _ants.Init(Sim, _surface);
        _surface.SetSpiderMesh(_ants.SpiderMesh, _ants.SpiderMaterial);
        Weather = new WeatherView();
        AddChild(Weather);
        Weather.Init(Sim, _env, _sun, _sky);
        _sfx = new Sfx();
        AddChild(_sfx);
        _music = new Music();
        AddChild(_music);

        Rig = new CameraRig();
        AddChild(Rig);
        Rig.Target = new Vector3(0, -10, 0);
        Rig.Distance = 55;

        Hud = new Hud();
        AddChild(Hud);
        Hud.Bind(Sim.Priorities);
        Hud.ToolPicked += t => _tool = t;
        Hud.SpeedPicked += s => _speed = s;
        Hud.RainPicked += () => { if (!Sim.Raining) Sim.StartRain(30); };
        Hud.ScentToggled += () => _overlay.ShowScent = !_overlay.ShowScent;
        Hud.MenuPressed += OpenMenu;
        Hud.JournalPressed += OpenJournal;
        Menus = new Menus(this);
        _inspector = new Inspector(this, _ants);
        AddChild(_inspector);

        if (Sim.TutorialStep >= 0)
        {
            _tutorial = new Tutorial(Sim);
            _tutorial.Resume();
        }

        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (!arg.StartsWith("--shots=")) continue;
            _started = true;
            AddChild(new ShotDirector(this, arg.Substring("--shots=".Length)));
        }
        if (flowCheck) AddChild(new FlowCheck(this));
        if (_shotMode) return;
        if (skipTitle) Begin();
        else Menus.Title();
    }

    // ---------- starting, saving and leaving ----------

    /// <summary>Start playing the colony on screen; a new colony gets its place in the lineage.</summary>
    private void Begin()
    {
        if (Sim.LineageId == 0 || Lineage.Find(Sim.LineageId) == null)
        {
            if (Sim.Generation == 1 && Sim.TutorialStep < 0)
                Sim.ColonyName = Lineage.Colonies.Count == 0 ? "The first colony" : Lineage.NewName(Sim.Seed);
            Lineage.Found(Sim);
            LineageStore.Save(Lineage);
        }
        _started = true;
        Hud.CloseModal();
        SaveNow(quiet: true);
        if (Sim.Report != null) _reportShown = false;
        if (Sim.Founding != FoundingStage.None) StartFoundingCamera();
    }

    /// <summary>Seasons for a new colony: half length when the player chose short years.</summary>
    public float NewSeasonLength => Settings.ShortYears ? SimConfig.SeasonSeconds / 2 : SimConfig.SeasonSeconds;

    /// <summary>Open on the founding queen in the sky and follow her down to her chamber.</summary>
    private void StartFoundingCamera()
    {
        _ants.Tick();
        var at = _ants.AntPosition(Sim.FounderId) ?? new Vector3(0, 20, 0);
        Rig.Target = at;
        Rig.Distance = 14;
        Rig.Apply();
        _inspector.Pick(Sim.FounderId, follow: true);
    }

    private void OnFoundingChanged(FoundingStage before, FoundingStage now)
    {
        if (now != FoundingStage.None || before == FoundingStage.None) return;
        // The colony is born: let go of the queen and pull back to show the nest.
        _inspector.Clear();
        if (_shotMode) return;
        _camGoal = new Vector3(0, -9, 0);
        _camGoalDist = 42;
        _camEase = 3f;
        if (!_shotMode) _sfx.Born();
    }

    public void OpenJournal()
    {
        if (_shotMode || !_started) return;
        if (Hud.ModalOpen) { if (Hud.ModalBack != null) Hud.ModalBack(); return; }
        Menus.Journal(Resume);
    }

    /// <summary>A new colony starts with its founding queen landing in a fresh garden.</summary>
    public void StartNewColony() => Reload(Sim.CreateFounding(Session.NewSeed(), NewSeasonLength));

    public void StartTutorial() => Reload(Tutorial.NewColony(Session.NewSeed(), NewSeasonLength));

    public void ContinueSaved()
    {
        var sim = SaveSlot.Read(out string? error);
        if (sim == null) { Hud.Toast(error ?? "Could not load.", error: true); Menus.Title(); return; }
        Reload(sim);
    }

    private void Reload(Sim next)
    {
        Session.Next = next;
        Session.SkipTitle = true;
        GetTree().ReloadCurrentScene();
    }

    public void SaveNow(bool quiet = false)
    {
        if (_shotMode || !_started || Sim.GameOver != null) return;
        Lineage.Update(Sim.LineageId, Sim);
        LineageStore.Save(Lineage);
        string? error = SaveSlot.Write(Sim);
        if (error != null) Hud.Toast(error, error: true);
        else if (!quiet) Hud.Toast("Colony saved");
    }

    public void Resume() => Hud.CloseModal();

    public void QuitToTitle()
    {
        Session.Next = null;
        Session.SkipTitle = false;
        GetTree().ReloadCurrentScene();
    }

    public void Quit()
    {
        Settings.Save();
        GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) SaveNow(quiet: true);
    }

    public void OpenMenu()
    {
        if (_shotMode || !_started) return;
        if (Hud.ModalOpen) Hud.ModalBack?.Invoke();
        else Menus.Pause();
    }

    // ---------- the year, daughters, the end ----------

    public void ContinueYear()
    {
        Sim.Report = null;
        _reportShown = false;
        Hud.CloseModal();
        SaveNow(quiet: true);
    }

    public void FollowDaughter(Daughter d)
    {
        Lineage.Update(Sim.LineageId, Sim);
        var (sim, _) = Lineage.Follow(Sim.LineageId, d, Session.NewSeed(), NewSeasonLength);
        LineageStore.Save(Lineage);
        SaveSlot.Write(sim);
        Reload(sim);
    }

    /// <summary>The colony's whole life as one report, for choosing a daughter after it is lost.</summary>
    public YearReport LifeReport() => new()
    {
        Year = Sim.Year, QueensFlown = Sim.QueensFlown, PeakColony = Sim.PeakColony, CellsDug = Sim.CellsDug,
        FoodGathered = Sim.FoodGathered, AntsLost = Sim.WorkersDied, BroodLost = Sim.BroodDrowned,
        SpidersDrivenOff = Sim.SpidersDrivenOff,
    };

    private void OnGameOver()
    {
        _gameOverShown = true;
        Lineage.Update(Sim.LineageId, Sim, $"Lost in year {Sim.Year}: {Sim.GameOver}");
        LineageStore.Save(Lineage);
        SaveSlot.Delete();
        Hud.HideGuide();
        Menus.GameOver();
    }

    private void BuildEnvironment()
    {
        _sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.36f, 0.55f, 0.82f),
            SkyHorizonColor = new Color(0.85f, 0.82f, 0.72f),
            GroundHorizonColor = new Color(0.55f, 0.48f, 0.36f),
            GroundBottomColor = new Color(0.2f, 0.16f, 0.1f),
            SunAngleMax = 30,
        };
        _env = new Environment
        {
            BackgroundMode = Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Environment.AmbientSource.Sky,
            AmbientLightColor = new Color(0.75f, 0.62f, 0.5f),
            AmbientLightSkyContribution = 0.6f,
            AmbientLightEnergy = 0.75f,
            TonemapMode = Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
            SsaoEnabled = true,
            SsaoRadius = 0.8f,
            SsaoIntensity = 1.6f,
            GlowEnabled = false,
            FogEnabled = false,
            AdjustmentEnabled = true,
            AdjustmentSaturation = 1.08f,
            AdjustmentContrast = 1.04f,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        _sun = new DirectionalLight3D
        {
            LightColor = new Color(1f, 0.93f, 0.8f),
            LightEnergy = 1.35f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 220,
            RotationDegrees = new Vector3(-38, -32, 0),
        };
        AddChild(_sun);
        // A soft fill from the front so the cut face of the soil is readable.
        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(0.75f, 0.82f, 1f),
            LightEnergy = 0.25f,
            RotationDegrees = new Vector3(-10, 160, 0),
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        });
    }

    public override void _Process(double delta)
    {
        bool running = _started && !Hud.ModalOpen && Sim.GameOver == null;
        _accumulator += running ? delta * SpeedScale[_speed] : 0;
        int steps = 0;
        while (_accumulator >= SimConfig.TickSeconds && steps < 8)
        {
            _accumulator -= SimConfig.TickSeconds;
            StepOnce();
            steps++;
        }
        if (steps == 8) _accumulator = 0;
        if (Sim.Founding != _lastFounding) { OnFoundingChanged(_lastFounding, Sim.Founding); _lastFounding = Sim.Founding; }
        if (_camEase > 0)
        {
            _camEase -= (float)delta;
            Rig.Target = Rig.Target.Lerp(_camGoal, 0.05f);
            Rig.Distance = Mathf.Lerp(Rig.Distance, _camGoalDist, 0.05f);
            Rig.Apply();
        }
        _dust.Update(delta);
        _ants.Draw(running && _speed > 0 ? (float)(_accumulator / SimConfig.TickSeconds) : 1f);
        Weather.Update(delta);
        _surface.ShowSeason(Sim);
        Hud.Show(Sim, _tool, _speed, _brush);
        Hud.SetHintVisible(Settings.Tips && !_shotMode);
        if (!_shotMode)
        {
            _sfx.Update(Sim, delta);
            _music.Update(Sim, delta, _started);
        }
        if (_painting && running) PaintAt(GetViewport().GetMousePosition());
        _inspector.Update(running);

        if (Sim.NewMilestones.Count > 0)
        {
            if (!_shotMode && _started)
            {
                Hud.Toast("Journal: " + string.Join(", ", Sim.NewMilestones.Select(m => m.Title)));
                _sfx.Milestone();
            }
            Sim.NewMilestones.Clear();
        }
        if (_shotMode || !_started) return;
        UpdateTutorial();
        if (Sim.Season != _lastSeason)
        {
            _lastSeason = Sim.Season;
            if (Settings.Autosave && Sim.GameOver == null && Sim.Report == null) { SaveNow(quiet: true); Hud.Toast("Autosaved"); }
        }
        if (Sim.Report != null && !_reportShown && !Hud.ModalOpen)
        {
            _reportShown = true;
            Lineage.Update(Sim.LineageId, Sim);
            SaveNow(quiet: true);
            Menus.Report(Sim.Report);
        }
        if (Sim.GameOver != null && !_gameOverShown) OnGameOver();
    }

    private void UpdateTutorial()
    {
        if (_tutorial == null || !_tutorial.Active || Sim.GameOver != null) { Hud.HideGuide(); return; }
        if (!Hud.ModalOpen) _tutorial.Update();
        var step = _tutorial.Current;
        if (step == null) { Hud.HideGuide(); return; }
        if (Hud.ModalOpen) { Hud.HideGuide(); return; }
        Hud.ShowGuide($"Tutorial · step {_tutorial.Index + 1} of {_tutorial.Steps.Count}", step.Title, step.Text,
            next: step.Done == null,
            onNext: () => _tutorial.Advance(),
            onSkip: () => { _tutorial.Finish(); Hud.Toast("Tutorial skipped. The garden is yours."); });
    }

    /// <summary>One simulation tick plus the view updates that follow it.</summary>
    public void StepOnce()
    {
        Sim.Step();
        _ants.Tick();
        _dust.Spawn(Sim);
        RefreshViews();
    }

    public void RefreshViews()
    {
        _soil.Refresh();
        _overlay.Refresh();
        _surface.Refresh();
    }

    /// <summary>Run the simulation quickly with no drawing (for scripted scenes).</summary>
    public void FastForward(float seconds)
    {
        int ticks = (int)(seconds / SimConfig.TickSeconds);
        for (int t = 0; t < ticks; t++) Sim.Step();
        _ants.Tick();
        _ants.Tick();
        RefreshViews();
        _ants.Draw(1f);
        _surface.ShowSeason(Sim);
        Weather.Snap();
    }

    /// <summary>Run a little longer with the view following every tick (for flights in progress).</summary>
    public void StepFor(float seconds)
    {
        int ticks = (int)(seconds / SimConfig.TickSeconds);
        for (int t = 0; t < ticks; t++) StepOnce();
        _ants.Tick();
        _ants.Draw(1f);
    }

    public void SetScentVisible(bool on) => _overlay.ShowScent = on;

    /// <summary>Where the founding queen is drawn (scripted scenes).</summary>
    public Vector3 FounderPosition() => _ants.AntPosition(Sim.FounderId) ?? Layout.AntSpot(Sim.World, Sim.QueenCell);

    public void Pause() => _speed = 0;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            if (_inspector.Picked) _inspector.Clear();
            else OpenMenu();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_started || Hud.ModalOpen) return;
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (_tool == Tool.Look)
            {
                if (mb.Pressed) _inspector.PickAt(mb.Position);
                return;
            }
            _painting = mb.Pressed;
            _erasing = mb.ShiftPressed;
            if (mb.Pressed) PaintAt(mb.Position);
        }
        else if (e is InputEventKey { Pressed: true } key)
        {
            switch (key.Keycode)
            {
                case Key.Key1: _tool = Tool.Dig; break;
                case Key.Key2: _tool = Tool.Nursery; break;
                case Key.Key3: _tool = Tool.Store; break;
                case Key.Key4: _tool = Tool.Trail; break;
                case Key.Key5: _tool = Tool.Avoid; break;
                case Key.Key6: _tool = Tool.Cancel; break;
                case Key.Key7: _tool = Tool.Look; break;
                case Key.R: if (!Sim.Raining) Sim.StartRain(30); break;
                case Key.T: _overlay.ShowScent = !_overlay.ShowScent; break;
                case Key.F: _inspector.ToggleFollow(); break;
                case Key.J: OpenJournal(); break;
                case Key.Q: _inspector.PickQueen(); break;
                case Key.Space: _speed = _speed == 0 ? 1 : 0; break;
                case Key.Equal or Key.KpAdd: _speed = Mathf.Min(3, _speed + 1); break;
                case Key.Minus or Key.KpSubtract: _speed = Mathf.Max(0, _speed - 1); break;
                case Key.Bracketleft: _brush = Mathf.Max(0, _brush - 1); break;
                case Key.Bracketright: _brush = Mathf.Min(4, _brush + 1); break;
                case Key.F5: SaveNow(); break;
                case Key.F9: if (SaveSlot.Exists) ContinueSaved(); break;
            }
        }
    }

    private void PaintAt(Vector2 screen)
    {
        var p = Rig.PointOnSlab(screen);
        if (p == null) return;
        int sx = Mathf.FloorToInt(p.Value.X + Layout.HalfWidth);
        // Above the ground line: the surface tools (trail and avoid) and cancel work on the lane.
        if (p.Value.Y > -0.1f)
        {
            if (sx < 0 || sx >= SimConfig.Width) return;
            if (_erasing || _tool == Tool.Cancel) Sim.ClearSurface(sx, _brush);
            else if (_tool == Tool.Trail) Sim.PaintTrail(sx, _brush);
            else if (_tool == Tool.Avoid) Sim.PaintAvoid(sx, 0, true);
            return;
        }
        if (!Layout.PointToCell(p.Value, out int x, out int y)) return;
        if (_erasing) { Sim.Cancel(x, y, _brush); return; }
        switch (_tool)
        {
            case Tool.Dig: Sim.PaintDig(x, y, _brush, true); break;
            case Tool.Nursery: Sim.PaintRoom(x, y, _brush, Room.Nursery); break;
            case Tool.Store: Sim.PaintRoom(x, y, _brush, Room.Store); break;
            case Tool.Cancel: Sim.Cancel(x, y, _brush); break;
        }
    }
}
