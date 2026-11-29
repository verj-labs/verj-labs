using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Undermound.Core;

namespace Undermound.Tests;

/// <summary>
/// Plays full years with no drawing and prints how the colony fares, season by season, for a
/// few player profiles and seeds. Run with tools/balance.sh [years] [seeds].
/// </summary>
public static class Balance
{
    public sealed record Row(string Profile, int Seed, string Label, int Ants, int Brood, int Food, int Cap,
                             int Starved, int Flown, string Over);

    private static readonly (string Name, Action<Sim> Setup)[] Profiles =
    {
        ("idle", _ => { }),
        ("good", Plans.GoodNest),
    };

    public static int Run(string[] args)
    {
        if (args.Length > 1 && args[1] == "trace") return Trace(args[2], int.Parse(args[3]), float.Parse(args[4]));
        int years = args.Length > 1 ? int.Parse(args[1]) : 1;
        int seeds = args.Length > 2 ? int.Parse(args[2]) : 4;
        var jobs = from p in Profiles from s in Enumerable.Range(1, seeds) select (p, s);
        var results = new Dictionary<(string, int), List<Row>>();
        Parallel.ForEach(jobs, job =>
        {
            var rows = Play(job.p.Name, job.p.Setup, job.s, years);
            lock (results) results[(job.p.Name, job.s)] = rows;
        });
        foreach (var p in Profiles)
        {
            Console.WriteLine($"\n== {p.Name} ==");
            Console.WriteLine($"{"seed",-5}{"when",-14}{"ants",6}{"brood",7}{"food",10}{"starved",9}{"flown",7}");
            for (int s = 1; s <= seeds; s++)
                foreach (var r in results[(p.Name, s)])
                    Console.WriteLine($"{r.Seed,-5}{r.Label,-14}{r.Ants,6}{r.Brood,7}{r.Food + "/" + r.Cap,10}{r.Starved,9}{r.Flown,7}  {r.Over}");
        }
        return 0;
    }

    /// <summary>Print the colony every 30 seconds: what the ants are doing and why food runs short.</summary>
    private static int Trace(string profile, int seed, float minutes)
    {
        var sim = Sim.CreateDefault(seed);
        Profiles.First(p => p.Name == profile).Setup(sim);
        int logged = 0;
        while (sim.Time < minutes * 60 && sim.GameOver == null)
        {
            sim.Step();
            if ((int)(sim.Time * 10) % 300 != 0) continue;
            var jobs = sim.Ants.GroupBy(a => a.Job).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}");
            float water = sim.World.Water.Sum();
            Console.WriteLine($"{sim.Time / 60,5:0.0}m {sim.Season,-6} ants {sim.Ants.Count,3} brood {sim.Brood.Count,2} food {sim.Food,5:0}/{sim.FoodCapacity:0} " +
                $"srcs {sim.World.Food.Count} water {water,5:0} rain {(sim.Raining ? "Y" : "n")} spider {(sim.SpiderAbout ? "Y" : "n")} | {string.Join(" ", jobs)}");
            for (; logged < sim.Log.Count; logged++) Console.WriteLine($"          {sim.Log[logged].Text}");
            logged = sim.Log.Count;
        }
        return 0;
    }

    public static List<Row> Play(string profile, Action<Sim> setup, int seed, int years)
    {
        var sim = Sim.CreateDefault(seed);
        setup(sim);
        var rows = new List<Row>();
        string[] names = { "spring", "summer", "autumn", "winter" };
        int quarters = years * 4 * 2 + 1;   // mid and end of every season, plus early next spring
        for (int q = 1; q <= quarters; q++)
        {
            float until = q * sim.SeasonLength / 2f;
            while (sim.Time < until && sim.GameOver == null) sim.Step();
            int season = (q - 1) / 2 % 4;
            int year = (q - 1) / 8 + 1;
            string label = $"y{year} {names[season]} {(q % 2 == 1 ? "mid" : "end")}";
            rows.Add(new Row(profile, seed, label, sim.Ants.Count, sim.Brood.Count, (int)sim.Food,
                (int)sim.FoodCapacity, sim.Starved, sim.QueensFlown, sim.GameOver ?? ""));
            if (sim.GameOver != null) break;
        }
        return rows;
    }
}
