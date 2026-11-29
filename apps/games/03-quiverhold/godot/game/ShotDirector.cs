using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Screenshot mode: the build-order bot plays Ashen Vale on Normal, and at each moment worth
/// seeing the camera is framed, the frame is saved as a PNG, and at the end the game quits.
/// Started with: -- --shots=DIR
/// </summary>
public partial class ShotDirector : Node
{
    private readonly Main _main;
    private readonly string _dir;
    private readonly List<(string Name, Action Setup)> _steps = new();
    private Bot _bot = null!;
    private int _index = -1;
    private int _wait;
    private const int FramesPerShot = 14;

    public ShotDirector(Main main, string dir)
    {
        _main = main;
        _dir = dir;
    }

    private Sim Sim => _main.Sim;
    private CameraRig Rig => _main.Rig;

    public override void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(_dir);
        _bot = new Bot(Sim);

        Shot("01-title", () =>
        {
            Run(4);
            _main.Hud.ShowTitle();
            Frame(Sim.Hall.CX - 2, Sim.Hall.CY - 4, 46, yaw: 20, pitch: -40);
        });
        Shot("02-placing", () =>
        {
            _main.Hud.CloseModal();
            Run(70);
            _main.SetToolForShot(Kind.ArcherTower, new Vector2I(41, 29));
            Frame(Sim.Hall.CX + 1, Sim.Hall.CY - 3, 30, yaw: 0);
        });
        Shot("03-supply-lines", () =>
        {
            _main.SetToolForShot(null, default);
            Run(UntilDayTime(1, 130));
            var f = Sim.Buildings.First(b => b.Kind == Kind.Fletcher);
            Frame(f.CX + 1.5f, f.CY - 3.5f, 13, yaw: -25, pitch: -32);
        });
        Shot("04-first-night", () =>
        {
            Run(UntilDayTime(1, Config.NightStart + 24));
            var t = Sim.Buildings.First(b => b.Kind == Kind.ArcherTower);
            var (x, y) = Hotspot();
            Frame((x + t.CX) / 2, (y + t.CY) / 2, 14, yaw: 200, pitch: -30);
        });
        Shot("05-supply-view", () =>
        {
            Run(UntilDayTime(3, Config.NightStart + 28));
            _main.SetSupply(true);
            Frame(Sim.Hall.CX + 2, Sim.Hall.CY - 4, 38, yaw: 0, pitch: -62);
        });
        Shot("06-catapults", () =>
        {
            _main.SetSupply(false);
            Run(UntilDayTime(4, Config.NightStart + 22));
            // Wait for a catapult stone in the air, then frame between the catapult and its target.
            for (int k = 0; k < 300 && !Sim.Projectiles.Any(p => p.Kind == ShotKind.Stone && p.T > 0.35f && p.T < 0.6f); k++) Run(0.1f);
            var stone = Sim.Projectiles.FirstOrDefault(p => p.Kind == ShotKind.Stone);
            var (x, y) = stone != null ? ((stone.FromX + stone.ToX) / 2, (stone.FromY + stone.ToY) / 2) : Hotspot();
            Frame(x, y, 22, yaw: 200, pitch: -36);
        });
        Shot("07-day-overview", () =>
        {
            Run(UntilDayTime(6, 95));
            var tower = Sim.Buildings.Where(b => b.Kind == Kind.Catapult && b.Built).OrderBy(b => b.Id).FirstOrDefault()
                        ?? Sim.Buildings.First(b => b.Kind == Kind.ArcherTower);
            _main.Select(tower);
            Frame(Sim.Hall.CX + 1, Sim.Hall.CY + 1, 44, yaw: -30, pitch: -48);
        });
        Shot("08-night-raid", () =>
        {
            _main.Select(null);
            Run(UntilDayTime(6, Config.NightStart + 45));
            var (x, y) = Hotspot();
            Frame(x, y, 20, yaw: 135, pitch: -36);
        });
        Shot("09-final-siege", () =>
        {
            Run(UntilDayTime(Sim.Days, Config.NightStart + 38));
            var heart = Sim.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.Heart);
            var (hx, hy) = Hotspot();
            var (x, y) = heart != null ? ((heart.X + hx) / 2, (heart.Y + hy) / 2) : (hx, hy);
            Frame(x, y, 34, yaw: 165, pitch: -44);
        });
        Shot("10-end", () =>
        {
            while (Sim.Outcome == Outcome.Playing && Sim.Time < Config.DayLength * (Sim.Days + 1)) Run(5);
            _main.Hud.ShowEnd(Sim);
            Frame(Sim.Hall.CX, Sim.Hall.CY, 40, yaw: 30, pitch: -45);
        });
    }

    private void Shot(string name, Action setup) => _steps.Add((name, setup));

    private float UntilDayTime(int day, float dayTime) => Math.Max(0, (day - 1) * Config.DayLength + dayTime - Sim.Time);

    /// <summary>Play on with the bot; only the last moments keep their effects for the picture.</summary>
    private void Run(float seconds)
    {
        int ticks = (int)(seconds / Config.Tick);
        for (int t = 0; t < ticks && Sim.Outcome == Outcome.Playing; t++)
        {
            _bot.Update(Config.Tick);
            Sim.Step();
            if (t < ticks - 8) Sim.Effects.Clear();
        }
    }

    /// <summary>Where the fighting is thickest.</summary>
    private (float, float) Hotspot()
    {
        if (Sim.Enemies.Count == 0) return (Sim.Hall.CX, Sim.Hall.CY - 6);
        Enemy? best = null;
        int bestN = -1;
        foreach (var e in Sim.Enemies)
        {
            int n = Sim.Enemies.Count(o => Paths.Dist(o.X, o.Y, e.X, e.Y) < 5) + (e.Attacking ? 6 : 0);
            float toHall = Paths.Dist(e.X, e.Y, Sim.Hall.CX, Sim.Hall.CY);
            if (toHall < 22) n += 5;
            if (n > bestN) { bestN = n; best = e; }
        }
        return (best!.X, best.Y);
    }

    private void Frame(float x, float y, float distance, float yaw = 0, float? pitch = null)
    {
        Rig.Target = new Vector3(x, 0, y);
        Rig.Distance = distance;
        Rig.Yaw = yaw;
        Rig.PitchOverride = pitch;
        Rig.EdgePan = false;
        Rig.Snap();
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
        if (_index >= _steps.Count)
        {
            GD.Print($"Done: day {Sim.Day}, {Sim.Outcome}, settlers {Sim.Settlers}, kills {Sim.Score.Kills}, score {Sim.Score.Total}");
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
        GD.Print($"Saved {path}  (day {Sim.Day} t={Sim.DayTime:0}, settlers {Sim.Settlers}, enemies {Sim.Enemies.Count}, buildings {Sim.Buildings.Count})");
    }
}
