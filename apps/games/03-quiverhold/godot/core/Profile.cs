using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Quiverhold.Core;

/// <summary>
/// The player's progress between maps: maps opened and beaten, buildings and doctrines
/// unlocked by map rewards, achievements earned and best scores. Plain data saved as JSON by
/// the engine layer; the rules for unlocking come from the content pack.
/// </summary>
public sealed class Profile
{
    public HashSet<string> MapsOpen = new();
    public HashSet<string> MapsWon = new();
    public HashSet<string> Unlocked = new();       // buildings and doctrines
    public HashSet<string> Achievements = new();
    public Dictionary<string, int> BestScores = new();
    public Dictionary<string, int> BestDays = new();
    public string[] LastDoctrines = Array.Empty<string>();

    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };

    /// <summary>A new profile: the maps not marked locked are open.</summary>
    public static Profile New(Content c)
    {
        var p = new Profile();
        foreach (var m in c.Maps) if (!m.Locked) p.MapsOpen.Add(m.Id);
        return p;
    }

    public static Profile Load(Content c, string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return New(c);
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(json, Json) ?? New(c);
            foreach (var m in c.Maps) if (!m.Locked) p.MapsOpen.Add(m.Id);
            return p;
        }
        catch (JsonException)
        {
            return New(c);
        }
    }

    public string Save() => JsonSerializer.Serialize(this, Json);

    public bool IsOpen(MapDef m) => !m.Locked || MapsOpen.Contains(m.Id);

    public IEnumerable<DoctrineDef> AvailableDoctrines(Content c) => c.Doctrines.Where(d => !d.Locked || Unlocked.Contains(d.Id));

    /// <summary>Options for a new game with what this profile has unlocked.</summary>
    public SimOptions Options(Content c, string map, string difficulty, IEnumerable<string> doctrines)
    {
        var unlocked = new HashSet<string>(Unlocked);
        foreach (var b in c.Buildings) if (b.Unlock == null) unlocked.Add(b.Id);
        return new SimOptions
        {
            Map = map, Difficulty = difficulty, ChooseLanding = true, Unlocked = unlocked,
            Doctrines = doctrines.Take(c.Pack.MaxDoctrines).ToArray(),
        };
    }

    /// <summary>Record a finished map: rewards, opened maps, achievements and scores.
    /// Returns what was newly gained, for the end screen.</summary>
    public List<string> Record(Sim sim)
    {
        var gained = new List<string>();
        var c = sim.C;
        string id = sim.Def.Id;
        int score = sim.Score;
        if (!BestScores.TryGetValue(id, out int best) || score > best) BestScores[id] = score;
        int days = (int)sim.StatOf("daysSurvived");
        if (!BestDays.TryGetValue(id, out int bd) || days > bd) BestDays[id] = days;
        if (sim.Outcome == Outcome.Victory && MapsWon.Add(id))
        {
            foreach (var m in sim.Def.Unlocks)
                if (MapsOpen.Add(m)) gained.Add("Map opened: " + c.Map(m).Name);
            foreach (var r in sim.Def.Rewards)
            {
                if (!Unlocked.Add(r)) continue;
                gained.Add(c.HasBuilding(r) ? "New building: " + c.Building(r).Name : "New doctrine: " + c.Doctrines.First(d => d.Id == r).Name);
            }
        }
        foreach (var a in Earned(sim, ended: true))
            if (Achievements.Add(a.Id)) gained.Add("Achievement: " + a.Name);
        return gained;
    }

    /// <summary>Achievements whose conditions this game meets now.</summary>
    public static IEnumerable<AchievementDef> Earned(Sim sim, bool ended)
    {
        foreach (var a in sim.C.Achievements)
        {
            if (a.When == "victory" && sim.Outcome != Outcome.Victory) continue;
            if (a.When == "end" && !ended) continue;
            if (a.Map != null && a.Map != sim.Def.Id) continue;
            if (a.Difficulty != null && a.Difficulty != sim.Options.Difficulty) continue;
            if (a.All.All(cond => cond.Test(sim.StatOf(cond.Stat)))) yield return a;
        }
    }
}
