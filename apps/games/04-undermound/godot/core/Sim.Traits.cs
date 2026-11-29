namespace Undermound.Core;

/// <summary>
/// How the lineage's inherited traits change the colony. Each is a modest edge (15–50%), so a
/// long lineage is stronger without making the weather and the spider stop mattering.
/// </summary>
public sealed partial class Sim
{
    public bool Has(Trait t) => (Traits & t) != 0;

    public float LaySeconds => SimConfig.EggLaySeconds * (Has(Trait.WellFed) ? 0.8f : 1f);
    public float WinterRate => SimConfig.WinterAppetite * (Has(Trait.Hardy) ? 0.75f : 1f);
    public float ChillDeathSeconds => SimConfig.ChillDeathSeconds * (Has(Trait.Hardy) ? 1.5f : 1f);
    public float SoldierHp => SimConfig.SoldierHp * (Has(Trait.Fierce) ? 1.3f : 1f);
    public float SoldierBite => SimConfig.SoldierBitePerSecond * (Has(Trait.Fierce) ? 1.25f : 1f);
    public float SurfaceSpeed => SimConfig.SurfaceSpeed * (Has(Trait.Swift) ? 1.15f : 1f);
    public float DigSeconds => SimConfig.BaseDigSeconds / (Has(Trait.Diggers) ? 1.4f : 1f);
    public float TunnelSpeed => SimConfig.TunnelSpeed * (Has(Trait.Diggers) ? 1.15f : 1f);
    public float WaterHold => Has(Trait.Swimmers) ? 1.5f : 1f;

    public static string Describe(Trait t) => t switch
    {
        Trait.WellFed => "Well-fed: the queen lays 25% faster",
        Trait.Hardy => "Hardy: eats a quarter less in winter and resists the cold",
        Trait.Fierce => "Fierce: soldiers are 30% tougher and bite harder",
        Trait.Swift => "Swift: foragers run 15% faster on the surface",
        Trait.Diggers => "Diggers: dig 40% faster and move 15% faster in tunnels",
        Trait.Swimmers => "Swimmers: ants and brood last half as long again under water",
        _ => "No inherited trait",
    };

    public static string Name(Trait t) => t switch
    {
        Trait.WellFed => "Well-fed",
        Trait.Hardy => "Hardy",
        Trait.Fierce => "Fierce",
        Trait.Swift => "Swift",
        Trait.Diggers => "Diggers",
        Trait.Swimmers => "Swimmers",
        _ => "",
    };
}
