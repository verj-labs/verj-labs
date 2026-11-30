using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Quiverhold.Core;

namespace Quiverhold.Tests;

/// <summary>A small test runner: `dotnet Quiverhold.Tests.dll [filter]`; exit code 0 when all pass.
/// Test methods live in the partial class files and are listed in <see cref="All"/>.</summary>
public static partial class T
{
    private sealed class AssertFailed : Exception
    {
        public AssertFailed(string m) : base(m) { }
    }

    public static int Main(string[] args)
    {
        string filter = args.Length > 0 ? args[0] : "";
        int passed = 0, failed = 0;
        var watch = Stopwatch.StartNew();
        foreach (var (name, body) in All().Where(t => t.Name.Contains(filter)))
        {
            var one = Stopwatch.StartNew();
            try
            {
                body();
                passed++;
                Console.WriteLine($"  ok    {name}  ({one.ElapsedMilliseconds} ms)");
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine($"  FAIL  {name}\n        {e.Message}");
                if (e is not AssertFailed) Console.WriteLine(e.StackTrace);
            }
        }
        Console.WriteLine($"{passed} passed, {failed} failed  ({watch.Elapsed.TotalSeconds:0.0} s)");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new AssertFailed(what);
    }

    // ---------- content ----------

    private static readonly Dictionary<string, Content> Packs = new();

    /// <summary>The folder of a content pack, found by walking up from the test binary.</summary>
    public static string PackDir(string pack)
    {
        var root = Environment.GetEnvironmentVariable("QH_ROOT");
        if (root != null) return Path.Combine(root, "godot", "content", pack);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string p = Path.Combine(dir.FullName, "godot", "content", pack);
            if (Directory.Exists(p)) return p;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException($"content pack '{pack}' not found");
    }

    public static Content Pack(string pack = "medieval")
    {
        if (Packs.TryGetValue(pack, out var c)) return c;
        string dir = PackDir(pack);
        return Packs[pack] = Content.Load(f => File.Exists(Path.Combine(dir, f)) ? File.ReadAllText(Path.Combine(dir, f)) : null);
    }

    /// <summary>A pack with one file replaced (to test validation).</summary>
    public static Content PackWith(string file, Func<string, string> edit, string pack = "medieval")
    {
        string dir = PackDir(pack);
        return Content.Load(f =>
        {
            string path = Path.Combine(dir, f);
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path);
            return f == file ? edit(text) : text;
        });
    }

    public static Sim New(string map = "ashen_vale", string difficulty = "normal", int? seed = null, string[]? doctrines = null,
        bool fog = false, string pack = "medieval", bool landing = false, HashSet<string>? unlocked = null)
    {
        return new Sim(Pack(pack), new SimOptions
        {
            Map = map, Difficulty = difficulty, Seed = seed, Doctrines = doctrines ?? Array.Empty<string>(),
            Fog = fog, ChooseLanding = landing, Unlocked = unlocked,
        });
    }

    /// <summary>Plenty of everything, so a test is not about the economy unless it says so.</summary>
    public static Sim Rich(string map = "ashen_vale")
    {
        var s = New(map);
        foreach (var g in s.C.Goods)
        {
            if (g.IsCurrency) s.Treasury = 500;
            else s.Hall.Stock[g.Index] = Math.Min(s.Hall.Def.StoreCap![g.Index], 120);
        }
        return s;
    }

    public static BuildingDef B(Sim s, string id) => s.C.Building(id);
    public static int G(Sim s, string id) => s.C.Good(id).Index;

    /// <summary>Run with the clock held in the day, so no wave interrupts a test.</summary>
    public static void RunDay(Sim s, float seconds)
    {
        for (int t = 0; t < seconds / Config.Tick; t++)
        {
            if (s.DayTime > Config.NightStart - 2) s.Time -= 60;
            s.Step();
        }
    }

    public static Building Build(Sim s, string id, int x, int y) => s.AddBuilding(s.C.Building(id), x, y, built: true);

    /// <summary>Build at the nearest valid spot to a wish (fails the test if there is none).</summary>
    public static Building BuildNear(Sim s, string id, int x, int y)
    {
        var p = Bot.FindSpot(s, id, x, y, 9);
        Check(p != null, $"no spot for {id} near {x},{y}");
        return Build(s, id, p!.Value.X, p.Value.Y);
    }

    public static (int X, int Y) Spot(Sim s, string id, int x, int y)
    {
        var p = Bot.FindSpot(s, id, x, y, 9);
        Check(p != null, $"no spot for {id} near {x},{y}");
        return p!.Value;
    }

    /// <summary>An open tile (no resource, no building) near a point, with open ground around it.</summary>
    public static (float X, float Y) Open(Sim s, int x, int y)
    {
        for (int r = 0; r < 12; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            int xx = x + dx, yy = y + dy;
            if (!s.Map.In(xx, yy)) continue;
            int i = s.Map.Index(xx, yy);
            if (s.Map.Res[i] < 0 && s.Map.BuildingAt[i] < 0) return (xx + 0.5f, yy + 0.5f);
        }
        throw new AssertFailed($"no open ground near {x},{y}");
    }

    /// <summary>Crew everything now (normally done every half second).</summary>
    public static Building Crewed(Sim s, string id, int x, int y, int ammo)
    {
        var t = BuildNear(s, id, x, y);
        foreach (var a in t.Def.Tower!.Ammo) s.Hall.Stock[a.GoodIndex] = 0;
        t.Stock[t.Def.Tower.Ammo[^1].GoodIndex] = ammo;
        s.AssignWorkers();
        return t;
    }
}
