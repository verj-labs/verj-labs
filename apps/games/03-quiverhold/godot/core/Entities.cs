using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

public static class Config
{
    public const float Tick = 0.1f;               // simulation step, seconds
    public const int MapSize = 72;
    public const float DayLength = 240f;          // a full day and night
    public const float NightStart = 160f;         // dusk: the wave sets out
    public const float CarrierSpeed = 2.2f;       // tiles per second
    public const float RoadSpeed = 1.5f;          // multiplier on roads
    public const float ForestSpeed = 0.7f;
    public const float CarrierHp = 20;
    public const float DangerRadius = 3f;         // a carrier this close to an enemy runs
    public const float ShelterClearRadius = 6f;
    public const float RefillThreshold = 0.6f;    // towers ask for ammo below this
    public const float CriticalAmmo = 0.25f;      // and urgently below this
    public const int StartSettlers = 8;
    public const int HallHousing = 10, HouseHousing = 5;
    public const float GrowthInterval = 22f;      // a new settler this often while there is food and room
    public const int GrowthFood = 4;
    public const float FoodPerSettlerPerMinute = 1f;
    public const float BuilderRate = 1f;          // build seconds per second of one builder
    public const int MaxBuilders = 2;
    public const float RepairRate = 25f;          // hp per second
    public const float LogisticsInterval = 0.5f;
}

/// <summary>A building or a construction site on the grid.</summary>
public sealed class Building
{
    public int Id;
    public Kind Kind;
    public BuildingDef Def = null!;
    public int X, Y;                       // top-left tile
    public bool Built;
    public float Progress;                 // build seconds done
    public readonly int[] Delivered = new int[Goods.Count];  // construction materials on site
    public readonly int[] Stock = new int[Goods.Count];
    public readonly int[] Incoming = new int[Goods.Count];   // reserved by carriers on the way
    public readonly int[] Outgoing = new int[Goods.Count];   // promised to carriers on the way
    public float Hp;
    public int Workers;
    public Priority Priority = Priority.Normal;
    public bool Paused;
    public bool Dead;
    public int Builders;                   // carriers working on it now

    // Production.
    public float Cycle;
    public bool HasBatch;
    public string Status = "";
    public float IdleFor;                  // seconds without work for a missing input

    // Combat.
    public float Cooldown;
    public float CombatTimer;              // > 0 while it has fired recently
    public float Aim;                      // facing of the weapon, radians
    public float LastShot = -100;
    public float DamagedAt = -100;

    public int Size => Def.Size;
    public float CX => X + Size / 2f;
    public float CY => Y + Size / 2f;
    public bool InCombat => CombatTimer > 0;
    public int Ammo => Def.Ammo is { } g ? Stock[(int)g] : 0;
    public float AmmoFraction => Def.Ammo == null ? 1 : Def.Magazine == 0 ? 0 : Stock[(int)Def.Ammo] / (float)Def.Magazine;
    public bool Crewed => Kind == Kind.TownHall || Workers >= Def.Workers;
    public bool Damaged => Built && Hp < Def.Hp - 0.5f;

    public float DistanceTo(float x, float y)
    {
        // Distance from a point to the footprint (0 inside).
        float dx = MathF.Max(MathF.Max(X - x, 0), x - (X + Size));
        float dy = MathF.Max(MathF.Max(Y - y, 0), y - (Y + Size));
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public bool Covers(int x, int y) => x >= X && y >= Y && x < X + Size && y < Y + Size;

    /// <summary>Room left for a good, counting what is already on its way.</summary>
    public int Space(Good g)
    {
        int i = (int)g;
        int cap = Capacity(g);
        return Math.Max(0, cap - Stock[i] - Incoming[i]);
    }

    public int Capacity(Good g)
    {
        int i = (int)g;
        if (!Built) return Def.Cost(g);
        if (Def.StoreCap != null) return Def.StoreCap[i];
        if (Def.Ammo == g) return Def.Magazine;
        if (Def.Input == g || Def.Input2 == g) return Def.InputCap;
        if (Def.Output == g) return Def.OutputCap;
        return 0;
    }

    public int Available(Good g) => Stock[(int)g] - Outgoing[(int)g];
}

public sealed class Job
{
    public JobKind Kind;
    public Building? Source;
    public Building Dest = null!;
    public Good Good;
    public int Amount;
    public int Priority;
}

/// <summary>A settler who is not working in a building: carries goods and builds.</summary>
public sealed class Carrier
{
    public int Id;
    public float X, Y, PrevX, PrevY;
    public float Facing;
    public float Hp = Config.CarrierHp;
    public CarrierState State = CarrierState.Idle;
    public Job? Job;
    public Good Carrying;
    public int Amount;
    public readonly List<int> Path = new();
    public int PathIndex;
    public float IdleTime;
    public float Timer;
    public Building? Shelter;
    public Building? Goal;                // where the current walk ends
    public bool Dead;
    public float Walk;                    // walk-cycle phase for the view

    public bool Visible => State != CarrierState.Sheltered;
    public bool Moving => PathIndex < Path.Count;
}

public sealed class Enemy
{
    public int Id;
    public EnemyKind Kind;
    public EnemyDef Def = null!;
    public float X, Y, PrevX, PrevY;
    public float Facing;
    public float Hp;
    public float AttackCd;
    public float OffX, OffY;              // a fixed offset so a crowd spreads out
    public float HitFlash;
    public float SpawnCd;
    public bool Dead;
    public bool Attacking;
    public float Anim;
    public float Age;
}

public enum ShotKind { Arrow, Stone, Bolt }

public enum EffectKind { Hit, Splash, EnemyDied, CarrierDied, BuildingLost, Built, Burned, Spawned }

/// <summary>Something the view may want to show once (a puff, a flash). The view drains the list.</summary>
public struct Effect
{
    public EffectKind Kind;
    public float X, Y;
    public int Size;
}

/// <summary>Something in flight: an arrow, a catapult stone or a ballista bolt.</summary>
public sealed class Projectile
{
    public ShotKind Kind;
    public float X, Y, Z, PrevX, PrevY, PrevZ;
    public float FromX, FromY, ToX, ToY;
    public float T, Duration;             // progress for arcs
    public int TargetId = -1;
    public float Damage;
    public float Splash;
    public bool Pierce;
    public float Travelled, MaxTravel;
    public float DirX, DirY;
    public HashSet<int>? Hit;
    public bool Done;
}
