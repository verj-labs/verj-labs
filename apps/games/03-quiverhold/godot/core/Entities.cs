using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

public enum Priority { Low, Normal, High }
public enum Outcome { Playing, Victory, Defeat }
public enum Phase { Landing, Playing, Ended }
public enum CarrierState { Idle, ToSource, ToDest, Building, Fleeing, Sheltered, Returning }
public enum JobKind { Haul, Build, Repair }
public enum Severity { Info, Warning, Danger }
public enum EffectKind { Hit, Splash, EnemyDied, CarrierDied, BuildingLost, Built, Burned, Spawned, Trade, Upgraded, Burning }

/// <summary>Engine-wide constants that are not part of a theme. Theme numbers live in content.</summary>
public static class Config
{
    public const float Tick = 0.1f;
    public const float DayLength = 240f;
    public const float NightStart = 160f;
    public const float CarrierSpeed = 2.2f;
    public const float CartSpeed = 2.6f;
    public const int CartCapacity = 4;          // times a carrier's load
    public const float CarrierHp = 20;
    public const float DangerRadius = 3f;
    public const float ShelterClearRadius = 6f;
    public const float RefillThreshold = 0.6f;
    public const float CriticalAmmo = 0.25f;
    public const float GrowthInterval = 22f;
    public const int GrowthFood = 4;
    public const float FoodPerSettlerPerMinute = 1f;
    public const int MaxBuilders = 2;
    public const float RepairRate = 25f;
    public const float LogisticsInterval = 0.5f;
    public const float BurnTime = 4f;
}

/// <summary>A building, a construction site, or a building being upgraded.</summary>
public sealed class Building
{
    public int Id;
    public BuildingDef Def = null!;
    public int X, Y;
    public bool Built;
    public float Hp;
    public int Level;                      // upgrades done
    public int[] Stock = null!, Incoming = null!, Outgoing = null!;
    public float[] Frac = null!;           // fractional output carried between batches (modifiers)
    public int Workers;
    public Priority Priority = Priority.Normal;
    public bool Paused;
    public bool Dead;
    public int Builders;

    // A work order: construction (not built) or an upgrade (built). Its goods arrive separately.
    public bool HasOrder;
    public bool Upgrading;
    public int[] OrderCost = null!, OrderDelivered = null!, OrderIncoming = null!;
    public float OrderTime, Progress;

    // Production.
    public int Recipe;                     // the selected recipe of a producer
    public float Cycle;
    public bool HasBatch;
    public string Status = "";
    public float IdleFor;

    // Combat.
    public float Cooldown, CombatTimer, Aim, LastShot = -100, DamagedAt = -100;
    public int LastAmmo = -1;

    // Trade (a market): sell when the settlement has more than SellAbove, buy below BuyBelow (-1 = off).
    public int[] SellAbove = null!, BuyBelow = null!;
    public float TradeTimer;

    public int Size => Def.Size;
    public float CX => X + Size / 2f;
    public float CY => Y + Size / 2f;
    public bool InCombat => CombatTimer > 0;
    public bool Damaged => Built && Hp < MaxHp - 0.5f;
    public float MaxHp => Def.Hp + UpgradeSum(u => u.Hp);
    public UpgradeDef? NextUpgrade => Level < Def.Upgrades.Length ? Def.Upgrades[Level] : null;

    public float UpgradeSum(Func<UpgradeDef, float> f)
    {
        float s = 0;
        for (int k = 0; k < Level && k < Def.Upgrades.Length; k++) s += f(Def.Upgrades[k]);
        return s;
    }

    public void Init(int goods)
    {
        Stock = new int[goods]; Incoming = new int[goods]; Outgoing = new int[goods]; Frac = new float[goods];
        OrderCost = new int[goods]; OrderDelivered = new int[goods]; OrderIncoming = new int[goods];
        SellAbove = new int[goods]; BuyBelow = new int[goods];
        Array.Fill(SellAbove, -1);
        Array.Fill(BuyBelow, -1);
    }

    public float DistanceTo(float x, float y)
    {
        float dx = MathF.Max(MathF.Max(X - x, 0), x - (X + Size));
        float dy = MathF.Max(MathF.Max(Y - y, 0), y - (Y + Size));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public bool Covers(int x, int y) => x >= X && y >= Y && x < X + Size && y < Y + Size;
    public int Available(int g) => Stock[g] - Outgoing[g];
}

public sealed class Job
{
    public JobKind Kind;
    public Building? Source;
    public Building Dest = null!;
    public int Good;
    public int Amount;
    public int Priority;
    public bool ToOrder;                   // delivering to the destination's work order
}

/// <summary>A free settler who carries and builds; with IsCart, a cart from a stable that runs on roads.</summary>
public sealed class Carrier
{
    public int Id;
    public float X, Y, PrevX, PrevY, Facing;
    public float Hp = Config.CarrierHp;
    public CarrierState State = CarrierState.Idle;
    public Job? Job;
    public int Carrying = -1;
    public int Amount;
    public readonly List<int> Path = new();
    public int PathIndex;
    public float IdleTime, Timer;
    public Building? Shelter, Goal;
    public bool Dead;
    public float Walk;
    public bool IsCart;
    public int Stable = -1;                // the stable a cart belongs to

    public bool Visible => State != CarrierState.Sheltered;
    public bool Moving => PathIndex < Path.Count;
}

public sealed class Enemy
{
    public int Id;
    public EnemyDef Def = null!;
    public float X, Y, PrevX, PrevY, Facing;
    public float Hp, MaxHp;
    public float AttackCd, HitFlash, SpawnCd, Anim, Age;
    public float OffX, OffY;
    public float Burn, BurnTime;           // damage per second while burning
    public bool Dead, Attacking;
}

/// <summary>Something in flight. Shot is the archetype (arrow, arc, bolt, pour) the view draws.</summary>
public sealed class Projectile
{
    public string Shot = "arrow";
    public int Ammo = -1;                  // the good fired, for the view's colour
    public float X, Y, Z, PrevX, PrevY, PrevZ;
    public float FromX, FromY, ToX, ToY, FromZ;
    public float T, Duration;
    public int TargetId = -1;
    public float Damage, Burn, Splash;
    public bool Pierce, Air;
    public float Travelled, MaxTravel, DirX, DirY;
    public HashSet<int>? Hit;
    public bool Done;
}

public struct Effect
{
    public EffectKind Kind;
    public float X, Y;
    public int Size;
}

public sealed class Alert
{
    public string Key = "";
    public string Text = "";
    public float X, Y, Time;
    public Severity Severity;
}
