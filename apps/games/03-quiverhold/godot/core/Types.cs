namespace Quiverhold.Core;

public enum Terrain : byte { Grass, Fertile, Forest, Rock, Iron, Water }

/// <summary>The goods of the settlement. Ammunition is the last three.</summary>
public enum Good { Log, Stone, Ore, Food, Arrows, Shot, Bolts }

public enum Kind
{
    TownHall, House, LumberCamp, Quarry, Mine, Farm, Fletcher, Stonecutter, Forge,
    Stockpile, Depot, ArcherTower, Catapult, Ballista, Outpost, Palisade, StoneWall, Gate, Road,
}

public enum Category { Gather, Make, Store, Defend, Walls, Homes }

public enum Priority { Low, Normal, High }

public enum EnemyKind { Husk, Runner, Brute, Crow, Wallbreaker, Heart }

public enum Difficulty { Easy, Normal, Hard }

public enum Outcome { Playing, Victory, Defeat }

public enum CarrierState { Idle, ToSource, ToDest, Building, Fleeing, Sheltered, Returning }

public enum JobKind { Haul, Build, Repair }

public enum Severity { Info, Warning, Danger }

public static class Goods
{
    public const int Count = 7;

    public static readonly string[] Names = { "Logs", "Stone", "Ore", "Food", "Arrows", "Shot", "Bolts" };

    /// <summary>How many of each good one carrier takes per trip.</summary>
    public static readonly int[] CarryCapacity = { 2, 2, 2, 5, 20, 8, 6 };

    public static bool IsAmmo(Good g) => g >= Good.Arrows;

    public static string Name(Good g) => Names[(int)g];
}

/// <summary>A message for the alert list, with a place to jump to.</summary>
public sealed class Alert
{
    public string Key = "";
    public string Text = "";
    public float X, Y;
    public float Time;
    public Severity Severity;
}

/// <summary>The end-of-map score.</summary>
public sealed class Score
{
    public int DaysSurvived;
    public int Kills;
    public int SettlersLost;
    public int BuildingsLost;
    public int AmmoFired;
    public int AmmoLeft;
    public int PeakSettlers;

    public int Total => DaysSurvived * 1000 + Kills * 5 + AmmoLeft / 4 + PeakSettlers * 20
                        - SettlersLost * 50 - BuildingsLost * 40;
}
