using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>Towers that fire what the settlement makes, projectiles, and the horde.</summary>
public sealed partial class Sim
{
    public int ArrowsFired, StonesFired, BoltsFired, HallShots;
    public int DryShots;                       // a tower had a target and no ammo

    private void StepTowers(float dt)
    {
        foreach (var b in Buildings)
        {
            if (b.Dead || !b.Built || !b.Def.IsTower) continue;
            b.CombatTimer -= dt;
            b.Cooldown -= dt;
            if (!b.Crewed) { b.Status = "No crew: needs a free settler"; continue; }
            if (b.Def.Ammo != null && b.Status.StartsWith("No crew")) b.Status = "";
            if (b.Cooldown > 0) continue;
            var target = FindTarget(b);
            if (target == null)
            {
                if (b.Def.Ammo != null) b.Status = b.Ammo == 0 ? "Out of ammo" : "Watching";
                continue;
            }
            b.CombatTimer = 5;
            b.Aim = MathF.Atan2(target.Y - b.CY, target.X - b.CX);
            if (b.Def.Ammo is { } ammo)
            {
                if (b.Stock[(int)ammo] <= 0)
                {
                    b.Status = "Out of ammo!";
                    DryShots++;
                    b.Cooldown = 0.5f;
                    AddAlert("dry" + b.Id, $"{b.Def.Name} is out of {Goods.Name(ammo).ToLower()}!", b.CX, b.CY, Severity.Danger);
                    continue;
                }
                b.Stock[(int)ammo]--;
                Score.AmmoFired++;
                if (b.AmmoFraction <= Config.CriticalAmmo)
                    AddAlert("low" + b.Id, $"{b.Def.Name} low on {Goods.Name(ammo).ToLower()}", b.CX, b.CY, Severity.Warning);
                b.Status = "Firing";
            }
            Fire(b, target);
            b.Cooldown = b.Def.Interval;
            b.LastShot = Time;
        }
    }

    private Enemy? FindTarget(Building b)
    {
        Enemy? best = null;
        float bd = float.MaxValue;
        var d = b.Def;
        foreach (var e in Enemies)
        {
            if (e.Dead) continue;
            if (e.Def.Flying && !d.HitsAir) continue;
            float dist = Paths.Dist(e.X, e.Y, b.CX, b.CY);
            if (dist > d.Range || dist < d.MinRange) continue;
            // The ballista and catapult prefer the toughest target in reach; bows the nearest.
            float score = d.Pierce || d.Splash > 0 ? dist - e.Hp * 0.02f : dist;
            if (score < bd) { bd = score; best = e; }
        }
        return best;
    }

    private void Fire(Building b, Enemy t)
    {
        float height = b.Kind == Kind.TownHall ? 2.4f : b.Kind == Kind.ArcherTower ? 3.2f : 1.4f;
        var p = new Projectile
        {
            FromX = b.CX, FromY = b.CY, X = b.CX, Y = b.CY, Z = height, PrevX = b.CX, PrevY = b.CY, PrevZ = height,
            Damage = b.Def.Damage, TargetId = t.Id, ToX = t.X, ToY = t.Y,
        };
        float dist = Paths.Dist(b.CX, b.CY, t.X, t.Y);
        switch (b.Def.Ammo)
        {
            case Good.Shot:
                p.Kind = ShotKind.Stone;
                p.Splash = b.Def.Splash;
                // Lead the target a little along its way.
                p.ToX = t.X + (t.X - t.PrevX) * 8;
                p.ToY = t.Y + (t.Y - t.PrevY) * 8;
                p.Duration = 0.7f + dist / 11f;
                StonesFired++;
                break;
            case Good.Bolts:
                p.Kind = ShotKind.Bolt;
                p.Pierce = true;
                p.DirX = (t.X - b.CX) / MathF.Max(dist, 0.01f);
                p.DirY = (t.Y - b.CY) / MathF.Max(dist, 0.01f);
                p.MaxTravel = b.Def.Range + 1.5f;
                p.Hit = new HashSet<int>();
                BoltsFired++;
                break;
            default:
                p.Kind = ShotKind.Arrow;
                p.Duration = 0.15f + dist / 17f;
                if (b.Kind == Kind.TownHall) HallShots++;
                else ArrowsFired++;
                break;
        }
        Projectiles.Add(p);
    }

    private void StepProjectiles(float dt)
    {
        foreach (var p in Projectiles)
        {
            p.PrevX = p.X;
            p.PrevY = p.Y;
            p.PrevZ = p.Z;
            if (p.Kind == ShotKind.Bolt) { StepBolt(p, dt); continue; }
            var t = p.Kind == ShotKind.Arrow ? EnemyById(p.TargetId) : null;
            if (t != null) { p.ToX = t.X; p.ToY = t.Y; }
            p.T = MathF.Min(1, p.T + dt / p.Duration);
            float startZ = p.Kind == ShotKind.Stone ? 1.4f : 3f;
            float arc = Paths.Dist(p.FromX, p.FromY, p.ToX, p.ToY) * (p.Kind == ShotKind.Stone ? 0.4f : 0.08f);
            p.X = p.FromX + (p.ToX - p.FromX) * p.T;
            p.Y = p.FromY + (p.ToY - p.FromY) * p.T;
            p.Z = startZ * (1 - p.T) + 4 * arc * p.T * (1 - p.T) + 0.5f * p.T;
            if (p.T < 1) continue;
            p.Done = true;
            if (p.Kind == ShotKind.Stone)
            {
                AddEffect(EffectKind.Splash, p.ToX, p.ToY);
                foreach (var e in Enemies)
                {
                    if (e.Dead || e.Def.Flying) continue;
                    float d = Paths.Dist(e.X, e.Y, p.ToX, p.ToY);
                    if (d <= p.Splash + e.Def.Radius) Damage(e, p.Damage * (d < 0.6f ? 1f : 0.7f), e.Def.Armor * 0.5f);
                }
            }
            else if (t != null)
            {
                Damage(t, p.Damage, t.Def.Armor);
                AddEffect(EffectKind.Hit, t.X, t.Y);
            }
        }
    }

    private void StepBolt(Projectile p, float dt)
    {
        float step = 26f * dt;
        float x0 = p.X, y0 = p.Y;
        p.X += p.DirX * step;
        p.Y += p.DirY * step;
        p.Z = 1.4f;
        p.Travelled += step;
        foreach (var e in Enemies)
        {
            if (e.Dead || e.Def.Flying || p.Hit!.Contains(e.Id)) continue;
            if (SegmentDistance(e.X, e.Y, x0, y0, p.X, p.Y) > 0.45f + e.Def.Radius) continue;
            p.Hit.Add(e.Id);
            Damage(e, p.Damage, 0);
            AddEffect(EffectKind.Hit, e.X, e.Y);
        }
        int tx = (int)p.X, ty = (int)p.Y;
        if (p.Travelled >= p.MaxTravel || !Map.In(tx, ty) || Map.Solid(Map.Index(tx, ty))) p.Done = true;
    }

    private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay;
        float len2 = vx * vx + vy * vy;
        float t = len2 < 1e-6f ? 0 : Math.Clamp(((px - ax) * vx + (py - ay) * vy) / len2, 0, 1);
        return Paths.Dist(px, py, ax + vx * t, ay + vy * t);
    }

    public Enemy? EnemyById(int id)
    {
        foreach (var e in Enemies) if (e.Id == id && !e.Dead) return e;
        return null;
    }

    /// <summary>Armour takes a flat amount off each hit, never below 1.</summary>
    public void Damage(Enemy e, float amount, float armor)
    {
        if (e.Dead) return;
        e.Hp -= MathF.Max(1, amount - armor);
        e.HitFlash = 1;
        if (e.Hp > 0) return;
        e.Dead = true;
        Score.Kills++;
        AddEffect(EffectKind.EnemyDied, e.X, e.Y, (int)MathF.Ceiling(e.Def.Radius * 2));
    }

    // ---------- the horde ----------

    public Enemy SpawnEnemy(EnemyKind k, float x, float y)
    {
        var d = Defs.Of(k);
        float hpScale = Difficulty == Difficulty.Hard ? 1.15f : Difficulty == Difficulty.Easy ? 0.85f : 1f;
        var e = new Enemy
        {
            Id = _nextId++, Kind = k, Def = d, X = x, Y = y, PrevX = x, PrevY = y, Hp = d.Hp * hpScale,
            OffX = Rng.Range(-0.28f, 0.28f), OffY = Rng.Range(-0.28f, 0.28f), SpawnCd = 4, Anim = Rng.Range(0f, 6f),
        };
        Enemies.Add(e);
        return e;
    }

    private void StepEnemies(float dt)
    {
        for (int k = 0; k < Enemies.Count; k++)
        {
            var e = Enemies[k];
            if (e.Dead) continue;
            e.PrevX = e.X;
            e.PrevY = e.Y;
            e.Age += dt;
            e.AttackCd -= dt;
            e.HitFlash = MathF.Max(0, e.HitFlash - dt * 5);
            e.Attacking = false;
            if (e.Kind == EnemyKind.Heart) HeartSpawns(e, dt);
            if (e.Def.Flying) StepFlyer(e, dt);
            else StepWalker(e, dt);
        }
    }

    private void HeartSpawns(Enemy e, float dt)
    {
        e.SpawnCd -= dt;
        if (e.SpawnCd > 0) return;
        e.SpawnCd = 6;
        for (int n = 0; n < 2; n++)
        {
            float a = Rng.Range(0f, MathF.Tau);
            SpawnEnemy(EnemyKind.Husk, e.X + MathF.Cos(a) * 1.3f, e.Y + MathF.Sin(a) * 1.3f);
        }
        AddEffect(EffectKind.Spawned, e.X, e.Y, 2);
    }

    private void StepFlyer(Enemy e, float dt)
    {
        // Crows hunt carriers in the open, then archer crews.
        Carrier? prey = NearestCarrier(e, 12, ignoreWalls: true);
        if (prey != null)
        {
            if (Paths.Dist(e.X, e.Y, prey.X, prey.Y) < 0.5f) { HitCarrier(e, prey); return; }
            MoveToward(e, prey.X, prey.Y, dt, free: true);
            return;
        }
        Building? target = null;
        float bd = float.MaxValue;
        foreach (var b in Buildings)
        {
            if (b.Dead || b.Def.IsWall) continue;
            float d = b.DistanceTo(e.X, e.Y) - (b.Def.IsTower ? 6 : 0);
            if (d < bd) { bd = d; target = b; }
        }
        if (target == null) return;
        if (target.DistanceTo(e.X, e.Y) < 0.4f) { HitBuilding(e, target); return; }
        MoveToward(e, target.CX, target.CY, dt, free: true);
    }

    private void StepWalker(Enemy e, float dt)
    {
        float reach = e.Def.HuntsCarriers ? 7 : 1.5f;
        var prey = NearestCarrier(e, reach, ignoreWalls: false);
        if (prey != null)
        {
            if (Paths.Dist(e.X, e.Y, prey.X, prey.Y) < 0.55f + e.Def.Radius) { HitCarrier(e, prey); return; }
            if (MoveToward(e, prey.X, prey.Y, dt, free: false)) return;
        }
        int tile = Map.Index(Math.Clamp((int)e.X, 0, Map.W - 1), Math.Clamp((int)e.Y, 0, Map.H - 1));
        var on = BuildingOn(tile);
        if (on != null) { HitBuilding(e, on); return; }          // built over it: break out
        int next = Paths.Downhill(tile);
        if (next < 0 && Map.Solid(tile))
        {
            // Spawned or pushed onto water or rock: wade out toward the hall.
            float dx = Hall.CX - e.X, dy = Hall.CY - e.Y, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy));
            e.X += dx / d * e.Def.Speed * dt;
            e.Y += dy / d * e.Def.Speed * dt;
            return;
        }
        if (next < 0)
        {
            var adj = AdjacentBuilding(tile);
            if (adj != null) { HitBuilding(e, adj); return; }
            MoveToward(e, Hall.CX, Hall.CY, dt, free: false);
            return;
        }
        var blocker = BuildingOn(next);
        if (blocker != null) { HitBuilding(e, blocker); return; }
        float tx = Map.X(next) + 0.5f + e.OffX, ty = Map.Y(next) + 0.5f + e.OffY;
        MoveToward(e, tx, ty, dt, free: false);
    }

    private Building? AdjacentBuilding(int tile)
    {
        int x = Map.X(tile), y = Map.Y(tile);
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var b = BuildingAt(x + dx, y + dy);
            if (b != null) return b;
        }
        return null;
    }

    /// <summary>Move toward a point; walkers do not step into buildings or rock. False if blocked.</summary>
    private bool MoveToward(Enemy e, float x, float y, float dt, bool free)
    {
        float dx = x - e.X, dy = y - e.Y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 1e-3f) return true;
        int here = Map.Index(Math.Clamp((int)e.X, 0, Map.W - 1), Math.Clamp((int)e.Y, 0, Map.H - 1));
        float speed = e.Def.Speed * (!free && Map.Terrain[here] == Terrain.Forest ? 0.75f : 1f);
        float step = MathF.Min(d, speed * dt);
        float nx = e.X + dx / d * step, ny = e.Y + dy / d * step;
        if (!free)
        {
            int tx = (int)nx, ty = (int)ny;
            if (!Map.In(tx, ty)) return false;
            int ti = Map.Index(tx, ty);
            if (Map.Solid(ti) || Map.BuildingAt[ti] >= 0) return false;
        }
        e.Facing = MathF.Atan2(dy, dx);
        e.X = nx;
        e.Y = ny;
        e.Anim += step * 2.2f;
        return true;
    }

    private Carrier? NearestCarrier(Enemy e, float reach, bool ignoreWalls)
    {
        Carrier? best = null;
        float bd = reach;
        foreach (var c in Carriers)
        {
            if (c.Dead || !c.Visible) continue;
            float d = Paths.Dist(e.X, e.Y, c.X, c.Y);
            if (d >= bd) continue;
            if (!ignoreWalls && Paths.WallBetween(e.X, e.Y, c.X, c.Y)) continue;
            bd = d;
            best = c;
        }
        return best;
    }

    private void HitCarrier(Enemy e, Carrier c)
    {
        e.Attacking = true;
        e.Facing = MathF.Atan2(c.Y - e.Y, c.X - e.X);
        if (e.AttackCd > 0) return;
        e.AttackCd = e.Def.Interval;
        c.Hp -= e.Def.Damage;
        if (c.Hp > 0) return;
        c.Dead = true;
        if (c.State == CarrierState.Returning && c.Goal != null && c.Amount > 0)
            c.Goal.Incoming[(int)c.Carrying] = Math.Max(0, c.Goal.Incoming[(int)c.Carrying] - c.Amount);
        c.Amount = 0;
        if (c.Job != null) CancelJob(c);
        Settlers--;
        Score.SettlersLost++;
        AddEffect(EffectKind.CarrierDied, c.X, c.Y);
        AddAlert("killed", $"A carrier was killed by a {e.Def.Name.ToLower()}", c.X, c.Y, Severity.Danger);
    }

    private void HitBuilding(Enemy e, Building b)
    {
        e.Attacking = true;
        e.Facing = MathF.Atan2(b.CY - e.Y, b.CX - e.X);
        if (e.AttackCd > 0) return;
        e.AttackCd = e.Def.Interval;
        float dmg = e.Def.Damage * (b.Def.IsWall ? e.Def.WallMultiplier : 1);
        b.Hp -= dmg;
        b.DamagedAt = Time;
        if (!b.Def.IsWall) AddAlert("attack" + b.Id, $"{b.Def.Name} is under attack", b.CX, b.CY, Severity.Warning);
        if (b.Hp <= 0) Destroyed(b);
    }
}
