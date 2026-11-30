namespace Undermound.Core;

public enum Season : byte { Spring, Summer, Autumn, Winter }

public enum Caste : byte { Worker, Soldier, Alate }

/// <summary>How the player wants workers split between jobs. Values are relative weights, 0..1.</summary>
public sealed class Priorities
{
    public float Dig = 0.45f;
    public float Forage = 0.4f;
    public float Nurse = 0.15f;
    /// <summary>Share of new brood raised as soldiers, 0..0.4.</summary>
    public float Soldiers = 0.1f;
}

/// <summary>What the colony achieved in a year, shown when the next spring begins.</summary>
public sealed class YearReport
{
    public int Year;
    public int QueensFlown;
    public int PeakColony;
    public int CellsDug;
    public int FoodGathered;
    public int AntsLost;
    public int BroodLost;
    public int SpidersDrivenOff;
}

/// <summary>How far a new colony is through its founding: the queen alone, before her first workers.</summary>
public enum FoundingStage : byte { None, Landing, Digging, Sealed }

public enum SpiderState : byte { Hunting, Eating, Leaving }

/// <summary>A wolf spider: hunts ants on the surface, never enters the tunnels.</summary>
public sealed class Spider
{
    public float X;
    public int Dir = 1;
    public float Hp = SimConfig.SpiderHp;
    public SpiderState State = SpiderState.Hunting;
    public float Timer;        // time in the current state
    public float Age;          // time since it arrived
    public int Kills;
    public int PreyId = -1;    // the ant it is holding or chasing
    public bool Gone;
    public bool Fighting;      // soldiers are biting it
}

/// <summary>
/// Traits a daughter queen inherits from the colony that raised her (the lineage). A colony
/// carries up to three: its founding queen's newest trait and the ones her mother passed on.
/// </summary>
[System.Flags]
public enum Trait : uint
{
    None = 0,
    WellFed = 1,     // raised in a well-fed colony: lays faster
    Hardy = 2,       // raised through a hard winter: eats less and resists the cold
    Fierce = 4,      // raised under spider pressure: tougher soldiers that bite harder
    Swift = 8,       // raised by great foragers: faster on the surface
    Diggers = 16,    // raised in a big nest: digs faster and moves faster in tunnels
    Swimmers = 32,   // raised through floods: brood and ants last longer under water
}
