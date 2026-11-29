using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Screenshot mode: the generic bot plays the pack's default map, and at each moment worth
/// seeing the camera is framed and the frame saved as a PNG; then the game quits.
/// Started with: -- --shots=DIR [--pack=neon]
/// </summary>
public partial class ShotDirector : Node
{
    private readonly Main _main;
    private readonly string _dir;
    private readonly List<(string Name, Action Setup)> _steps = new();
    private Bot _bot = null!;
    private int _index = -1, _wait;
    private const int FramesPerShot = 14;

    public ShotDirector(Main main, string dir)
    {
        _main = main;
        _dir = dir;
    }

    private Sim Sim => _main.Sim;
    private CameraRig Rig => _main.Rig;
    private Content C => Sim.C;
    private string P => C.Pack.Id;

    public override void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(_dir);
        _bot = new Bot(Sim);
        if (Sim.Phase == Phase.Landing) Landing();
        else if (P == "medieval") Medieval();
        else Theme();
    }

    private void Medieval()
    {
        Shot("01-main-menu", () =>
        {
            Run(3);
            _main.Hud.ShowMainMenu();
            Frame(Sim.Hall.CX - 2, Sim.Hall.CY - 4, 46, yaw: 20, pitch: -40);
        });
        Shot("02-map-setup", () => _main.Hud.ShowSetup(C.Map("ashen_vale"), () => { }));
        Shot("03-placing", () =>
        {
            _main.Hud.CloseModal();
            Run(70);
            _main.SetToolForShot(C.Building("archer_tower"), new Vector2I(41, 29));
            Frame(Sim.Hall.CX + 1, Sim.Hall.CY - 3, 30, yaw: 0);
        });
        Shot("04-supply-lines", () =>
        {
            _main.SetToolForShot(null, default);
            Run(UntilDayTime(1, 130));
            var f = Sim.Buildings.FirstOrDefault(b => b.Def.Id == "fletcher") ?? Sim.Hall;
            Frame(f.CX + 1.5f, f.CY - 3.5f, 13, yaw: -25, pitch: -32);
        });
        Shot("05-first-night", () =>
        {
            Run(UntilDayTime(1, Config.NightStart + 24));
            var t = Sim.Buildings.FirstOrDefault(b => b.Def.Id == "archer_tower") ?? Sim.Hall;
            var (x, y) = Hotspot();
            Frame((x + t.CX) / 2, (y + t.CY) / 2, 14, yaw: 200, pitch: -30);
        });
        Shot("06-supply-view", () =>
        {
            Run(UntilDayTime(3, Config.NightStart + 28));
            _main.SetSupply(true);
            Frame(Sim.Hall.CX + 2, Sim.Hall.CY - 4, 38, yaw: 0, pitch: -62);
        });
        Shot("07-market", () =>
        {
            _main.SetSupply(false);
            Run(UntilDayTime(4, 50));
            // Like a player: put down a market if there is none, let carriers build it, set orders.
            if (!Sim.Buildings.Any(b => b.Def.Market != null))
            {
                var d = C.Buildings.First(b => b.Market != null);
                for (int k = 0; k < 20 && !Sim.CanAfford(d); k++)
                    foreach (var g in new[] { "stone", "log" }) Sim.Hall.Stock[C.Good(g).Index] = Math.Min(120, Sim.Hall.Stock[C.Good(g).Index] + 5);
                var at = Bot.FindSpot(Sim, d, (int)Sim.Hall.CX + 5, (int)Sim.Hall.CY + 4, 9) ?? AnySpot(d);
                if (at != null) Sim.Place(d, at.Value.X, at.Value.Y);
            }
            // A site still waiting for stone gets it (the bot's stone goes to walls first).
            if (Sim.Buildings.Any(b => b.Def.Market != null && !b.Built))
                Sim.Hall.Stock[C.Good("stone").Index] = Math.Min(120, Sim.Hall.Stock[C.Good("stone").Index] + 15);
            Run(50);
            var m = Sim.Buildings.FirstOrDefault(b => b.Def.Market != null && b.Built);
            if (m != null)
            {
                Sim.SetTrade(m, C.Good("pitch").Index, 30, -1);
                Sim.SetTrade(m, C.Good("iron").Index, -1, 10);
                Run(1);
            }
            if (m != null) { _main.Select(m); Frame(m.CX + 3, m.CY, 18, yaw: -20, pitch: -40); }
            else Frame(Sim.Hall.CX, Sim.Hall.CY, 30, yaw: -20);
        });
        Shot("08-upgrade", () =>
        {
            var t = Sim.Buildings.Where(b => b.Def.Tower != null && !b.Def.Hall && b.Built).OrderByDescending(b => b.Level).ThenBy(b => b.Id).FirstOrDefault();
            if (t != null) { _main.Select(t); Frame(t.CX + 2, t.CY + 1, 16, yaw: 30, pitch: -34); }
        });
        Shot("09-day-overview", () =>
        {
            _main.Select(null);
            Run(UntilDayTime(6, 95));
            Frame(Sim.Hall.CX + 1, Sim.Hall.CY + 1, 46, yaw: -30, pitch: -48);
        });
        Shot("10-night-raid", () =>
        {
            Run(UntilDayTime(6, Config.NightStart + 40));
            var (x, y) = Hotspot();
            Frame(x, y, 20, yaw: 135, pitch: -36);
        });
        Shot("11-final-siege", () =>
        {
            Run(UntilDayTime(Sim.Days, Config.NightStart + 38));
            var boss = Sim.Enemies.FirstOrDefault(e => e.Def.Boss);
            var (hx, hy) = Hotspot();
            var (x, y) = boss != null ? ((boss.X + hx) / 2, (boss.Y + hy) / 2) : (hx, hy);
            Frame(x, y, 34, yaw: 165, pitch: -44);
        });
        Shot("12-end", () =>
        {
            while (Sim.Outcome == Outcome.Playing && Sim.Time < Config.DayLength * (Sim.Days + 1)) Run(5);
            _main.Hud.ShowEnd(Sim, Profile.New(C).Record(Sim));
            Frame(Sim.Hall.CX, Sim.Hall.CY, 40, yaw: 30, pitch: -45);
        });
    }

    /// <summary>Landing, fog of war and objectives, on a map started the way a player starts it.</summary>
    private void Landing()
    {
        var at = new Vector2I(Sim.Def.HallX + 1, Sim.Def.HallY + 1);
        Shot("13-landing", () =>
        {
            _main.SetToolForShot(C.Hall, at);
            Frame(Sim.Def.HallX + 1.5f, Sim.Def.HallY - 2, 52, yaw: 0, pitch: -58);
        });
        Shot("14-fog-and-objectives", () =>
        {
            _main.SetToolForShot(null, default);
            _bot.Update(1);
            _main.SetToolForShot(null, default);
            Run(60);
            Frame(Sim.Hall.CX, Sim.Hall.CY - 2, 44, yaw: 0, pitch: -56);
        });
    }

    /// <summary>A short tour for another theme pack: same engine, different data.</summary>
    private void Theme()
    {
        Shot($"{P}-01-menu", () =>
        {
            Run(3);
            _main.Hud.ShowMainMenu();
            Frame(Sim.Hall.CX - 2, Sim.Hall.CY - 4, 40, yaw: 20, pitch: -40);
        });
        Shot($"{P}-02-day", () =>
        {
            _main.Hud.CloseModal();
            Run(UntilDayTime(3, 120));
            Frame(Sim.Hall.CX + 1, Sim.Hall.CY + 1, 38, yaw: -30, pitch: -48);
        });
        Shot($"{P}-03-night", () =>
        {
            Run(UntilDayTime(3, Config.NightStart + 30));
            var (x, y) = Hotspot();
            Frame(x, y, 22, yaw: 160, pitch: -36);
        });
    }

    /// <summary>The valid spot nearest the hall, lane or not (a crowded town has no lanes left).</summary>
    private (int X, int Y)? AnySpot(BuildingDef d)
    {
        (int, int)? best = null;
        float bd = float.MaxValue;
        for (int y = 0; y < Sim.Map.H; y++)
        for (int x = 0; x < Sim.Map.W; x++)
        {
            if (Sim.CanPlace(d, x, y, checkCost: false) != PlaceError.None) continue;
            float dist = Map.Dist(x, y, Sim.Hall.CX, Sim.Hall.CY);
            if (dist < bd) { bd = dist; best = (x, y); }
        }
        return best;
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
            int n = Sim.Enemies.Count(o => Map.Dist(o.X, o.Y, e.X, e.Y) < 5) + (e.Attacking ? 6 : 0);
            if (Map.Dist(e.X, e.Y, Sim.Hall.CX, Sim.Hall.CY) < 22) n += 5;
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
            GD.Print($"Done: day {Sim.Day}, {Sim.Outcome}, settlers {Sim.Settlers}, kills {Sim.StatOf("kills")}, score {Sim.Score}");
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
