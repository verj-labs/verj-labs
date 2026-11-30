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

    private sealed record Profile(string Name, Func<int, Sim> Create, Action<Sim> Setup, Action<Sim>? OnBorn = null);

    private static readonly Profile[] Profiles =
    {
        new("idle", Sim.CreateDefault, _ => { }),
        new("good", Sim.CreateDefault, Plans.GoodNest),
        // A new game as players start it: the founding queen, then the nest grows once she has workers.
        new("founding", s => Sim.CreateFounding(s), _ => { }, Plans.AfterFounding),
    };

    public static int Run(string[] args)
    {
        if (args.Length > 1 && args[1] == "trace") return Trace(args[2], int.Parse(args[3]), float.Parse(args[4]));
        int years = args.Length > 1 ? int.Parse(args[1]) : 1;
        int seeds = args.Length > 2 ? int.Parse(args[2]) : 4;
        var jobs = from p in Profiles from s in Enumerable.Range(1, seeds) select (p, s);
        if (args.Length > 3) jobs = jobs.Where(j => j.p.Name == args[3]);
        var results = new Dictionary<(string, int), List<Row>>();
        Parallel.ForEach(jobs, job =>
        {
            var rows = Play(job.p, job.s, years);
            lock (results) results[(job.p.Name, job.s)] = rows;
        });
        foreach (var p in Profiles)
        {
            if (!results.ContainsKey((p.Name, 1))) continue;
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
        var p = Profiles.First(x => x.Name == profile);
        var sim = p.Create(seed);
        p.Setup(sim);
        bool born = false;
        int logged = 0;
        while (sim.Time < minutes * 60 && sim.GameOver == null)
        {
            sim.Step();
            if (!born && sim.Founding == FoundingStage.None) { born = true; p.OnBorn?.Invoke(sim); }
            if ((int)(sim.Time * 10) % 300 != 0) continue;
            var jobs = sim.Ants.GroupBy(a => a.Job).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}");
            float water = sim.World.Water.Sum();
            Console.WriteLine($"{sim.Time / 60,5:0.0}m {sim.Season,-6} ants {sim.Ants.Count,3} brood {sim.Brood.Count,2} food {sim.Food,5:0}/{sim.FoodCapacity:0} " +
                $"srcs {sim.World.Food.Count} water {water,5:0} rain {(sim.Raining ? "Y" : "n")} spider {(sim.SpiderAbout ? "Y" : "n")} " +
                $"queen y{sim.World.Y(sim.QueenCell)} {sim.TempAt(sim.QueenCell):0}C wet {sim.World.Water[sim.QueenCell]:0.0} nursery {sim.World.CountRoomCells(Room.Nursery)} reserve {sim.LayingReserve:0} | {string.Join(" ", jobs)}");
            for (; logged < sim.Log.Count; logged++) Console.WriteLine($"          {sim.Log[logged].Text}");
            logged = sim.Log.Count;
        }
        return 0;
    }

    private static List<Row> Play(Profile p, int seed, int years)
    {
        string profile = p.Name;
        var sim = p.Create(seed);
        p.Setup(sim);
        bool born = false;
        var rows = new List<Row>();
        string[] names = { "spring", "summer", "autumn", "winter" };
        int quarters = years * 4 * 2 + 1;   // mid and end of every season, plus early next spring
        for (int q = 1; q <= quarters; q++)
        {
            float until = q * sim.SeasonLength / 2f;
            while (sim.Time < until && sim.GameOver == null)
            {
                sim.Step();
                if (!born && sim.Founding == FoundingStage.None) { born = true; p.OnBorn?.Invoke(sim); }
            }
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
