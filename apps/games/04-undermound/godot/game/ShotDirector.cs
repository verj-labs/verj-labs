using System;
using System.Collections.Generic;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Screenshot mode: plays a scripted year (a player who digs a granary, a deep nursery with a
/// sump and keeps some soldiers), frames a shot at each moment worth seeing, saves each as a
/// PNG and quits. Started with: -- --shots=DIR
/// </summary>
public partial class ShotDirector : Node
{
    private readonly Main _main;
    private readonly string _dir;
    private readonly List<(string Name, Action Setup)> _steps = new();
    private int _index = -1;
    private int _wait;

    private const int FramesPerShot = 10;

    /// <summary>Stop after this many shots (--shots-limit=N), for a quick look at a change.</summary>
    private static int Limit
    {
        get
        {
            foreach (string a in OS.GetCmdlineUserArgs())
                if (a.StartsWith("--shots-limit=") && int.TryParse(a.Substring(14), out int n)) return n;
            return int.MaxValue;
        }
    }

    public ShotDirector(Main main, string dir)
    {
        _main = main;
        _dir = dir;
    }

    private Sim Sim => _main.Sim;
    private CameraRig Rig => _main.Rig;
    private World W => _main.Sim.World;
    private static int Ex => SimConfig.Width / 2;

    public override void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(_dir);
        _main.Pause();
        if (Sim.Founding != FoundingStage.None) { FoundingScript(); return; }
        Sim.Priorities.Soldiers = 0.15f;
        Sim.NextRainIn = 700;   // give the scripted player time to dig the sump before the first rain
        Plans.GoodNest(Sim);
        _main.Lineage.Found(Sim);   // in memory only: screenshot mode never saves

        Shot("01-title", () =>
        {
            _main.Menus.Title();
            Frame(new Vector3(0, -14, 0), 92, -3, bar: false);
        });
        Shot("02-digging", () =>
        {
            _main.Hud.CloseModal();
            _main.FastForward(150);
            int f = FrontierCell();
            Frame(Layout.CellCentre(W.X(f), W.Y(f)) + new Vector3(-1.5f, 0.6f, 0), 14, -3, bar: false);
        });
        Shot("03-spring", () =>
        {
            _main.FastForward(SeasonTime(Season.Spring, 0.75f) - Sim.Time);
            _main.SetScentVisible(true);
            Frame(new Vector3(0, -19, 0), 108, -3, bar: true);
        });
        Shot("04-nest", () =>
        {
            var q = Layout.AntSpot(W, Sim.QueenCell);
            int dir = W.X(Sim.QueenCell) < Ex ? 1 : -1;
            Frame(q + new Vector3(dir * 3f, 1.5f, 0), 13, -4, bar: false);
        });
        Shot("05-spider", () =>
        {
            Sim.SpawnSpider(Ex - 16);
            _main.StepFor(6);
            float s = Sim.Spiders.Count > 0 ? Sim.Spiders[0].X : Ex - 10;
            Frame(new Vector3(s - Ex + 2, 1.6f, 0), 13, -12, dof: true, bar: false);
        });
        Shot("06-winged-queens", () =>
        {
            _main.FastForward(SeasonTime(Season.Summer, 0.55f) - Sim.Time);
            if (Sim.Alates < 4)
            {
                GD.Print($"Only {Sim.Alates} winged queens by mid-summer; adding some for the shot.");
                for (int k = Sim.Alates; k < 6; k++) Sim.SpawnAnt(Sim.QueenCell, Caste.Alate).Job = AntJob.AlateWaiting;
                _main.FastForward(3);
            }
            var q = Layout.AntSpot(W, Sim.QueenCell);
            Frame(q + new Vector3(0, 1.5f, 0), 15, -4, bar: false);
        });
        Shot("07-flight", () =>
        {
            Sim.StartFlight();
            _main.StepFor(5.5f);
            Frame(new Vector3(0, 5f, -3), 24, -6, bar: false);
        });
        Shot("08-trail", () =>
        {
            _main.FastForward(40);
            float food = FarFood();
            int from = (int)food, to = Ex;
            for (int x = Math.Min(from, to); x <= Math.Max(from, to); x++) Sim.PaintTrail(x, 0);
            int beyond = from < to ? from - 6 : from + 6;
            Sim.PaintAvoid(Math.Clamp(beyond, 0, SimConfig.Width - 1), 1, true);
            _main.FastForward(50);
            _main.SetScentVisible(true);
            Frame(new Vector3(from - Ex + (from < to ? 10 : -10), 1.8f, 0), 26, -9, bar: true);
        });
        Shot("09-autumn", () =>
        {
            _main.FastForward(SeasonTime(Season.Autumn, 0.5f) - Sim.Time);
            Frame(new Vector3(-8, -3, -4), 60, -22, bar: false);
        });
        Shot("10-winter", () =>
        {
            _main.FastForward(SeasonTime(Season.Winter, 0.25f) - Sim.Time);
            Sim.StartRain(80);
            _main.FastForward(60);
            Frame(new Vector3(0, -10, -2), 75, -14, bar: false);
        });
        Shot("11-winter-nest", () =>
        {
            Frame(new Vector3(0, -22, 0), 60, -3, bar: true);
        });
        Shot("12-melt", () =>
        {
            _main.FastForward(Sim.YearLength + 25 - Sim.Time);
            Frame(new Vector3(0, -18, 0), 70, -3, bar: true);
        });
        Shot("13-year-report", () =>
        {
            if (Sim.Report != null) _main.Menus.Report(Sim.Report);
            Frame(new Vector3(0, -14, 0), 92, -3, bar: false);
        });
        Shot("14-daughters", () =>
        {
            if (Sim.Report != null) _main.Menus.Daughters(Sim.Report, () => { });
        });
        Shot("15-lineage", () =>
        {
            var lin = _main.Lineage;
            var ds = lin.Daughters(Sim.LineageId, Sim.Report ?? new YearReport(), 5);
            lin.Update(Sim.LineageId, Sim);
            var (child, childId) = lin.Follow(Sim.LineageId, ds[0], 77);
            child.QueensFlown = 9; child.PeakColony = 180;
            lin.Update(childId, child);
            var gc = lin.Daughters(childId, new YearReport { FoodGathered = 2600, CellsDug = 300, SpidersDrivenOff = 3, PeakColony = 200, AntsLost = 12 }, 9);
            var (grand, grandId) = lin.Follow(childId, gc[Math.Min(1, gc.Count - 1)], 78);
            lin.Update(grandId, grand);
            Sim.LineageId = 1;
            _main.Menus.LineageScreen(() => { });
        });
        Shot("16-pause", () => _main.Menus.Pause());
        Shot("17-settings", () => _main.Menus.SettingsScreen(() => { }));
        Shot("18-inspector", () =>
        {
            _main.Hud.CloseModal();
            _main.FastForward(SeasonTime(Season.Spring, 0.35f) + Sim.YearLength - Sim.Time);
            Ant? pick = null;
            foreach (var a in Sim.Ants)
                if (a.Carrying == Carry.Food && W.Y(a.Cell) > 3) { pick = a; break; }
            pick ??= Sim.Ants.Count > 0 ? Sim.Ants[0] : null;
            if (pick != null)
            {
                _main.Inspector.Pick(pick.Id, follow: false);
                var at = Layout.AntSpot(W, pick.Cell);
                Frame(at + new Vector3(0, 1.2f, 0), 16, -4, bar: true);
            }
        });
        Shot("19-tutorial", () =>
        {
            _main.Inspector.Clear();
            var tut = new Tutorial(Sim);
            var step = tut.Steps[3];
            _main.Hud.ShowGuide($"Tutorial · step 4 of {tut.Steps.Count}", step.Title, step.Text, false, () => { }, () => { });
            Frame(new Vector3(0, -12, 0), 62, -3, bar: true);
        });
    }

    /// <summary>The opening of a new game: the founding queen, then the first weeks of her colony.</summary>
    private void FoundingScript()
    {
        _main.Lineage.Found(Sim);
        bool planned = false;
        void Until(Func<bool> done, float maxSeconds)
        {
            int guard = (int)(maxSeconds / SimConfig.TickSeconds);
            while (!done() && guard-- > 0)
            {
                Sim.Step();
                if (!planned && Sim.Founding == FoundingStage.None) { planned = true; Plans.AfterFounding(Sim); }
            }
            _main.FastForward(0);
        }
        Vector3 Queen() => _main.Inspector.Picked ? _main.FounderPosition() : Layout.AntSpot(W, Sim.QueenCell);
        Shot("f01-landing", () =>
        {
            _main.Inspector.Pick(Sim.FounderId, follow: false);
            _main.StepFor(2.5f);
            Frame(_main.FounderPosition() + new Vector3(0, -1.5f, 0), 11, -8, bar: false);
        });
        Shot("f02-wings", () =>
        {
            Until(() => Sim.Founding == FoundingStage.Digging, 10);
            _main.StepFor(1.5f);
            Frame(_main.FounderPosition() + new Vector3(0.4f, 0.6f, 0), 7, -14, dof: true, bar: false);
        });
        Shot("f03-digging", () =>
        {
            Until(() => Sim.CellsDug >= 6, 120);
            _main.StepFor(1);
            var tut = new Tutorial(Sim);
            var step = tut.Steps[1];
            _main.Hud.ShowGuide($"Tutorial · step 2 of {tut.Steps.Count}", step.Title, step.Text, false, () => { }, () => { });
            Frame(Layout.CellCentre(Ex, 6) + new Vector3(0, 0, 0), 22, -4, bar: true);
        });
        Shot("f04-sealed", () =>
        {
            _main.Hud.HideGuide();
            Until(() => Sim.Founding == FoundingStage.Sealed && Sim.Brood.Count >= 6, 240);
            _main.StepFor(1);
            Frame(Queen() + new Vector3(0, 0.8f, 0), 9, -4, bar: false);
        });
        Shot("f05-born", () =>
        {
            Until(() => Sim.Founding == FoundingStage.None, 240);
            _main.Inspector.Clear();
            _main.StepFor(3);
            _main.Hud.Toast("Journal: The colony is born");
            Frame(new Vector3(0, -6, 0), 34, -4, bar: true);
        });
        Shot("f06-journal", () =>
        {
            Until(() => false, 420);
            _main.Menus.Journal(() => { });
        });
        Shot("f07-storm", () =>
        {
            _main.Hud.CloseModal();
            Until(() => Sim.StormComing && Sim.StormIn < 40, Sim.YearLength);
            Frame(new Vector3(0, -8, 0), 58, -4, bar: true);
        });
        Shot("f08-windfall", () =>
        {
            Until(() => Sim.WindfallNews, Sim.YearLength);
            _main.StepFor(2);
            float x = Sim.WindfallX - SimConfig.Width / 2f;
            Frame(new Vector3(x, 1.2f, 0), 16, -10, bar: true);
        });
    }

    private void Shot(string name, Action setup) => _steps.Add((name, setup));

    private float SeasonTime(Season s, float progress) => ((int)s + progress) * Sim.SeasonLength;

    private void Frame(Vector3 target, float distance, float pitch, bool dof = false, bool bar = true)
    {
        _main.Hud.SetBarVisible(bar);
        Rig.Target = target;
        Rig.Distance = distance;
        Rig.Pitch = pitch;
        Rig.AutoTilt = false;
        Rig.SetDepthOfField(dof, distance);
        Rig.Apply();
    }

    private int FrontierCell()
    {
        for (int i = 0; i < W.Cells.Length; i++)
            if (Sim.ToDig.Dist[i] == 0) return i;
        return W.Index(Ex, 10);
    }

    private float FarFood()
    {
        float best = Ex - 30;
        float bestD = 0;
        foreach (var f in W.Food)
        {
            float d = Math.Abs(f.X - Ex);
            if (d > bestD && d < 60) { bestD = d; best = f.X; }
        }
        return best;
    }

    public override void _Process(double delta)
    {
        if (_wait > 0)
        {
            _wait--;
            if (_wait == 0) Capture();
            return;
        }
        _index++;
        if (_index >= _steps.Count || _index >= Limit)
        {
            GD.Print($"Done: year {Sim.Year}, {Sim.Ants.Count} ants, {Sim.QueensFlown} queens flown, game over: {Sim.GameOver ?? "no"}");
            GetTree().Quit();
            return;
        }
        _steps[_index].Setup();
        _wait = FramesPerShot;
    }

    private void Capture()
    {
        string path = $"{_dir}/{_steps[_index].Name}.png";
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Saved {path}  ({Sim.Season} y{Sim.Year}, {Sim.Ants.Count} ants, food {Sim.Food:0}/{Sim.FoodCapacity:0}, alates {Sim.Alates}, flown {Sim.QueensFlown})");
    }
}
