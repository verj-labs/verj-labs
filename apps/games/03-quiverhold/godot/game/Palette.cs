using Godot;

namespace Quiverhold.Game;

/// <summary>Warm wood, stone and firelight for the settlement; cold purples and greens for the Blight.</summary>
public static class Palette
{
    public static readonly Color Grass = new(0.42f, 0.56f, 0.26f);
    public static readonly Color GrassDark = new(0.34f, 0.47f, 0.22f);
    public static readonly Color Fertile = new(0.55f, 0.47f, 0.27f);
    public static readonly Color Crop = new(0.78f, 0.68f, 0.30f);
    public static readonly Color ForestFloor = new(0.27f, 0.38f, 0.18f);
    public static readonly Color Dirt = new(0.56f, 0.45f, 0.31f);
    public static readonly Color Road = new(0.66f, 0.55f, 0.38f);
    public static readonly Color RockFloor = new(0.5f, 0.5f, 0.46f);
    public static readonly Color Water = new(0.2f, 0.42f, 0.55f);
    public static readonly Color Blight = new(0.24f, 0.16f, 0.29f);
    public static readonly Color BlightGlow = new(0.55f, 0.85f, 0.35f);

    public static readonly Color Wood = new(0.55f, 0.37f, 0.2f);
    public static readonly Color WoodDark = new(0.38f, 0.25f, 0.14f);
    public static readonly Color WoodLight = new(0.72f, 0.54f, 0.32f);
    public static readonly Color Plaster = new(0.9f, 0.84f, 0.7f);
    public static readonly Color Thatch = new(0.8f, 0.64f, 0.3f);
    public static readonly Color RoofRed = new(0.68f, 0.28f, 0.2f);
    public static readonly Color RoofBlue = new(0.3f, 0.4f, 0.55f);
    public static readonly Color Stone = new(0.62f, 0.6f, 0.56f);
    public static readonly Color StoneDark = new(0.44f, 0.43f, 0.41f);
    public static readonly Color Iron = new(0.3f, 0.3f, 0.33f);
    public static readonly Color Rust = new(0.62f, 0.33f, 0.18f);
    public static readonly Color Banner = new(0.82f, 0.22f, 0.18f);
    public static readonly Color BannerGold = new(0.95f, 0.75f, 0.25f);
    public static readonly Color Fire = new(1f, 0.6f, 0.2f);

    public static readonly Color Skin = new(0.86f, 0.68f, 0.52f);
    public static readonly Color Tunic = new(0.33f, 0.45f, 0.62f);
    public static readonly Color TunicRed = new(0.66f, 0.3f, 0.24f);

    public static readonly Color Husk = new(0.4f, 0.36f, 0.45f);
    public static readonly Color Runner = new(0.48f, 0.4f, 0.36f);
    public static readonly Color Brute = new(0.3f, 0.28f, 0.34f);
    public static readonly Color Plate = new(0.36f, 0.38f, 0.42f);
    public static readonly Color Crow = new(0.12f, 0.1f, 0.15f);
    public static readonly Color Heart = new(0.36f, 0.16f, 0.32f);
    public static readonly Color Eye = new(0.7f, 1f, 0.4f, 0.2f);  // alpha < 0.5 glows

    public static readonly Color Good = new(0.45f, 0.85f, 0.4f);
    public static readonly Color Warn = new(1f, 0.72f, 0.2f);
    public static readonly Color Bad = new(0.95f, 0.3f, 0.25f);

    public static Color AmmoColor(float f) => f <= 0.001f ? Bad : f <= 0.25f ? Warn : Good;

    public static Color GoodColor(Core.Good g) => g switch
    {
        Core.Good.Log => Wood,
        Core.Good.Stone => Stone,
        Core.Good.Ore => Rust,
        Core.Good.Food => Crop,
        Core.Good.Arrows => new Color(0.95f, 0.85f, 0.5f),
        Core.Good.Shot => new Color(0.75f, 0.75f, 0.72f),
        _ => new Color(0.55f, 0.6f, 0.7f),
    };
}
