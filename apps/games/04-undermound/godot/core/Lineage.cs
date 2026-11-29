using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Undermound.Core;

/// <summary>One colony in the family: where it came from, what it did and how it ended.</summary>
public sealed class ColonyRecord
{
    public int Id { get; set; }
    public int ParentId { get; set; } = -1;
    public string Name { get; set; } = "";
    public int Generation { get; set; } = 1;
    public Trait Traits { get; set; }
    public int Seed { get; set; }
    /// <summary>The year the colony reached.</summary>
    public int Years { get; set; }
    public int QueensFlown { get; set; }
    public int PeakColony { get; set; }
    /// <summary>Empty while the colony lives; otherwise how its story ended.</summary>
    public string Fate { get; set; } = "";
}

/// <summary>A daughter queen the player can follow into a new garden.</summary>
public sealed record Daughter(string Name, Trait NewTrait, Trait Traits);

/// <summary>
/// The lineage: every colony the player has founded, as a family tree. Each winged queen that
/// flies is a possible next colony; the player follows one into a new garden and she carries a
/// trait earned by the colony that raised her, plus up to two of her mother's.
/// </summary>
public sealed class Lineage
{
    public const int MaxTraits = 3;

    public List<ColonyRecord> Colonies { get; set; } = new();
    /// <summary>The newest trait first, so the oldest falls away when a fourth is inherited.</summary>
    public Dictionary<int, List<Trait>> TraitOrder { get; set; } = new();

    private static readonly string[] Names =
    {
        "Bramble", "Clover", "Thistle", "Hazel", "Burdock", "Yarrow", "Sorrel", "Tansy", "Bracken",
        "Nettle", "Mallow", "Teasel", "Rowan", "Sedge", "Campion", "Vetch", "Speedwell", "Foxglove",
        "Woodruff", "Plantain", "Hawthorn", "Betony", "Chicory", "Dock", "Elder", "Fennel", "Gorse",
    };

    public ColonyRecord? Find(int id) => Colonies.FirstOrDefault(c => c.Id == id);

    /// <summary>Start a record for a new colony and return its id.</summary>
    public ColonyRecord Found(Sim sim, int parentId = -1, List<Trait>? order = null)
    {
        var rec = new ColonyRecord
        {
            Id = Colonies.Count == 0 ? 1 : Colonies.Max(c => c.Id) + 1,
            ParentId = parentId,
            Name = sim.ColonyName,
            Generation = sim.Generation,
            Traits = sim.Traits,
            Seed = sim.Seed,
        };
        Colonies.Add(rec);
        TraitOrder[rec.Id] = order ?? new List<Trait>();
        sim.LineageId = rec.Id;
        return rec;
    }

    /// <summary>Bring a colony's record up to date from the game.</summary>
    public void Update(int id, Sim sim, string? fate = null)
    {
        var rec = Find(id);
        if (rec == null) return;
        rec.Years = sim.Year;   // the year the colony has reached
        rec.QueensFlown = sim.QueensFlown;
        rec.PeakColony = Math.Max(rec.PeakColony, sim.PeakColony);
        if (fate != null) rec.Fate = fate;
    }

    /// <summary>
    /// The traits a year earns. Each is tied to how the colony lived, so the player shapes the
    /// lineage by how they play.
    /// </summary>
    public static List<Trait> Earned(YearReport r)
    {
        var list = new List<Trait>();
        if (r.FoodGathered >= 2500) list.Add(Trait.Swift);
        if (r.FoodGathered >= 1200) list.Add(Trait.WellFed);
        if (r.CellsDug >= 250) list.Add(Trait.Diggers);
        if (r.SpidersDrivenOff >= 3) list.Add(Trait.Fierce);
        if (r.PeakColony > 0 && r.AntsLost <= r.PeakColony / 10) list.Add(Trait.Hardy);
        if (r.BroodLost <= 2) list.Add(Trait.Swimmers);
        return list;
    }

    /// <summary>
    /// How close this year is to earning each trait, for the journal: a line of text, a 0..1
    /// progress value, and whether it is earned so far.
    /// </summary>
    public static List<(Trait Trait, string Text, float Progress, bool Earned)> Progress(YearReport y)
    {
        float lostShare = y.PeakColony > 0 ? y.AntsLost / (float)y.PeakColony : 0;
        return new()
        {
            (Trait.Swift, $"{y.FoodGathered}/2500 food gathered", Math.Min(1f, y.FoodGathered / 2500f), y.FoodGathered >= 2500),
            (Trait.WellFed, $"{y.FoodGathered}/1200 food gathered", Math.Min(1f, y.FoodGathered / 1200f), y.FoodGathered >= 1200),
            (Trait.Diggers, $"{y.CellsDug}/250 cells dug", Math.Min(1f, y.CellsDug / 250f), y.CellsDug >= 250),
            (Trait.Fierce, $"{y.SpidersDrivenOff}/3 spiders driven off", Math.Min(1f, y.SpidersDrivenOff / 3f), y.SpidersDrivenOff >= 3),
            (Trait.Hardy, $"{y.AntsLost} ants lost (at most {Math.Max(0, y.PeakColony / 10)})", Math.Max(0f, 1f - lostShare * 10f), y.PeakColony > 0 && y.AntsLost <= y.PeakColony / 10),
            (Trait.Swimmers, $"{y.BroodLost} brood drowned (at most 2)", y.BroodLost <= 2 ? 1f - y.BroodLost / 3f : 0f, y.BroodLost <= 2),
        };
    }

    /// <summary>
    /// Up to three daughters to choose from. Each carries one trait the year earned (not one her
    /// mother already has) and inherits the mother's traits, newest first, up to three in all.
    /// </summary>
    public List<Daughter> Daughters(int motherId, YearReport year, int seed)
    {
        var rng = new Rng((ulong)seed * 0x9E3779B97F4A7C15UL + 77);
        var motherOrder = TraitOrder.TryGetValue(motherId, out var o) ? o : new List<Trait>();
        var mother = motherOrder.Aggregate(Trait.None, (a, t) => a | t);
        var fresh = Earned(year).Where(t => (mother & t) == 0).ToList();
        var used = new HashSet<string>(Colonies.Select(c => c.Name));
        var result = new List<Daughter>();
        int offers = Math.Min(3, Math.Max(1, fresh.Count));
        for (int k = 0; k < offers; k++)
        {
            Trait t = k < fresh.Count ? fresh[k] : Trait.None;
            string name = PickName(rng, used);
            used.Add(name);
            result.Add(new Daughter(name, t, Inherit(motherOrder, t).Aggregate(Trait.None, (a, x) => a | x)));
        }
        return result;
    }

    /// <summary>The daughter's traits, newest first: her own, then her mother's, at most three.</summary>
    public static List<Trait> Inherit(List<Trait> motherOrder, Trait newTrait)
    {
        var list = new List<Trait>();
        if (newTrait != Trait.None) list.Add(newTrait);
        foreach (var t in motherOrder)
            if (!list.Contains(t) && list.Count < MaxTraits) list.Add(t);
        return list;
    }

    /// <summary>A name not yet used in the family, for a colony founded from scratch.</summary>
    public string NewName(int seed)
    {
        var rng = new Rng((ulong)seed * 0x2545F4914F6CDD1DUL + 5);
        return PickName(rng, new HashSet<string>(Colonies.Select(c => c.Name))) + " colony";
    }

    private static string PickName(Rng rng, HashSet<string> used)
    {
        for (int tries = 0; tries < 50; tries++)
        {
            string n = Names[rng.Range(0, Names.Length)];
            if (!used.Contains(n)) return n;
        }
        return $"{Names[rng.Range(0, Names.Length)]} {used.Count + 1}";
    }

    /// <summary>Follow a daughter: record the mother's fate and start the daughter's colony in a new garden.</summary>
    public (Sim Sim, int Id) Follow(int motherId, Daughter d, int seed, float seasonLength = SimConfig.SeasonSeconds)
    {
        var mother = Find(motherId);
        var order = Inherit(TraitOrder.TryGetValue(motherId, out var o) ? o : new List<Trait>(), d.NewTrait);
        // She lands in a new garden and founds her colony, as her mother once did.
        var sim = Sim.CreateFounding(seed, seasonLength);
        sim.Generation = (mother?.Generation ?? 0) + 1;
        sim.ColonyName = d.Name;
        sim.Traits = d.Traits;
        if (mother != null && mother.Fate.Length == 0) mother.Fate = $"Lives on; her daughter founded {d.Name}";
        var rec = Found(sim, motherId, order);
        sim.LineageId = rec.Id;
        return (sim, rec.Id);
    }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static Lineage FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<Lineage>(json) ?? new Lineage(); }
        catch (JsonException) { return new Lineage(); }
    }

    /// <summary>The family as indented lines, roots first, for the lineage screen.</summary>
    public IEnumerable<(ColonyRecord Colony, int Depth)> Tree()
    {
        foreach (var root in Colonies.Where(c => c.ParentId < 0 || Find(c.ParentId) == null))
            foreach (var item in Walk(root, 0)) yield return item;
    }

    private IEnumerable<(ColonyRecord, int)> Walk(ColonyRecord c, int depth)
    {
        yield return (c, depth);
        foreach (var child in Colonies.Where(x => x.ParentId == c.Id))
            foreach (var item in Walk(child, depth + 1)) yield return item;
    }
}
