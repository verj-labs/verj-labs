using System;
using System.Collections.Generic;

namespace Quiverhold.Core;

/// <summary>
/// Towers fire whatever ammunition goods their definition lists (best first), projectiles fly
/// by archetype, and the horde follows its behaviour flags: hunting carriers, flying, going
/// for stores and eating from them, breaking walls, spawning more.
/// </summary>
public sealed partial class Sim
{
    public readonly Dictionary<string, int> ShotsFired = new();   // by projectile archetype
    public int DryShots;

    // ---------- towers ----------

    public float Range(Building b) => (b.Def.Tower!.Range + b.UpgradeSum(u => u.Range)) * Mods.Get("tower.range", "tower.range." + b.Def.Id);

    private float DamageOf(Building b, float baseDamage) =>
        (baseDamage + b.UpgradeSum(u => u.Damage)) * Mods.Get("tower.damage", "tower.damage." + b.Def.Id);

    /// <summary>The ammo a tower will fire next: the first in its list that is loaded.</summary>
    public AmmoDef? LoadedAmmo(Building b)
    {
        foreach (var a in b.Def.Tower!.Ammo) if (b.Stock[a.GoodIndex] > 0) return a;
        return null;
    }

    public int Loaded(Building b)
    {
        int n = 0;
        if (b.Def.Tower != null) foreach (var a in b.Def.Tower.Ammo) n += b.Stock[a.GoodIndex];
        return n;
    }

    public float AmmoFraction(Building b)
    {
        if (b.Def.Tower == null || b.Def.Tower.Infinite) return 1;
        int mag = Magazine(b);
        return mag == 0 ? 0 : Loaded(b) / (float)mag;
    }

    public bool Crewed(Building b) => b.Def.Workers == 0 || b.Workers >= b.Def.Workers || b.Def.Tower?.NeedsCrew == false;

    private void StepTowers(float dt)
    {
        foreach (var b in Buildings)
        {
            if (b.Dead || !b.Built || b.Def.Tower is not { } t) continue;
            b.CombatTimer -= dt;
            b.Cooldown -= dt;
            if (!Crewed(b)) { b.Status = "No crew: needs a free settler"; continue; }
            if (b.Cooldown > 0) continue;
            var target = FindTarget(b);
            if (target == null)
            {
                if (!t.Infinite) b.Status = Loaded(b) == 0 ? "Out of ammo" : "Watching";
                continue;
            }
            b.CombatTimer = 5;
            b.Aim = MathF.Atan2(target.Y - b.CY, target.X - b.CX);
            float damage = t.Damage, burn = 0;
            int ammoGood = -1;
            if (!t.Infinite)
            {
                var a = LoadedAmmo(b);
                if (a == null)
                {
                    b.Status = "Out of ammo!";
                    DryShots++;
                    b.Cooldown = 0.5f;
                    AddAlert("dry" + b.Id, $"{b.Def.Name} is out of ammunition!", b.CX, b.CY, Severity.Danger);
                    continue;
                }
                b.Stock[a.GoodIndex]--;
                ammoGood = a.GoodIndex;
                damage = a.Damage;
                burn = a.Burn;
                Stat("ammoFired");
                if (AmmoFraction(b) <= Config.CriticalAmmo)
                    AddAlert("low" + b.Id, $"{b.Def.Name} low on ammunition", b.CX, b.CY, Severity.Warning);
                b.Status = "Firing";
            }
            b.LastAmmo = ammoGood;
            Fire(b, target, DamageOf(b, damage), burn, ammoGood);
            b.Cooldown = t.Interval * Mods.Get("tower.interval", "tower.interval." + b.Def.Id);
            b.LastShot = Time;
        }
    }

    private Enemy? FindTarget(Building b)
    {
        var t = b.Def.Tower!;
        float range = Range(b);
        Enemy? best = null;
        float bd = float.MaxValue;
        Grid.Near(b.CX, b.CY, range, e =>
        {
            if (e.Def.Flying && !t.Air) return;
            if (Fog && !Visible(e.X, e.Y)) return;
            float dist = Map.Dist(e.X, e.Y, b.CX, b.CY);
            if (dist > range || dist < t.MinRange) return;
            // Heavy weapons prefer the toughest target in reach; bows the nearest.
            float score = t.Pierce || t.Splash > 0 ? dist - e.Hp * 0.02f : dist;
            if (score < bd) { bd = score; best = e; }
        });
        return best;
    }

    private bool Visible(float x, float y)
    {
        int tx = (int)x, ty = (int)y;
        return !Map.In(tx, ty) || Map.Visible[Map.Index(tx, ty)];
    }

    private void Fire(Building b, Enemy t, float damage, float burn, int ammo)
    {
        var tw = b.Def.Tower!;
        float dist = Map.Dist(b.CX, b.CY, t.X, t.Y);
        var p = new Projectile
        {
            Shot = tw.Shot, Ammo = ammo, FromX = b.CX, FromY = b.CY, X = b.CX, Y = b.CY, Z = tw.Height, FromZ = tw.Height,
            PrevX = b.CX, PrevY = b.CY, PrevZ = tw.Height, Damage = damage, Burn = burn, TargetId = t.Id,
            ToX = t.X, ToY = t.Y, Splash = tw.Splash, Pierce = tw.Pierce, Air = tw.Air,
        };
        if (tw.Pierce)
        {
            p.DirX = (t.X - b.CX) / MathF.Max(dist, 0.01f);
            p.DirY = (t.Y - b.CY) / MathF.Max(dist, 0.01f);
            p.MaxTravel = Range(b) + 1.5f;
            p.Hit = new HashSet<int>();
        }
        else if (tw.Splash > 0)
        {
            p.ToX = t.X + (t.X - t.PrevX) * 8;   // lead the target a little
            p.ToY = t.Y + (t.Y - t.PrevY) * 8;
            p.Duration = tw.Shot == "pour" ? 0.5f : 0.7f + dist / 11f;
        }
        else p.Duration = 0.15f + dist / 17f;
        ShotsFired[tw.Shot] = (ShotsFired.TryGetValue(tw.Shot, out int n) ? n : 0) + 1;
        Projectiles.Add(p);
    }

    private void StepProjectiles(float dt)
    {
        foreach (var p in Projectiles)
        {
            p.PrevX = p.X; p.PrevY = p.Y; p.PrevZ = p.Z;
            if (p.Pierce) { StepPiercing(p, dt); continue; }
            bool homing = p.Splash <= 0;
            var t = homing ? EnemyById(p.TargetId) : null;
            if (t != null) { p.ToX = t.X; p.ToY = t.Y; }
            p.T = MathF.Min(1, p.T + dt / MathF.Max(0.05f, p.Duration));
            float arc = Map.Dist(p.FromX, p.FromY, p.ToX, p.ToY) * (homing ? 0.08f : 0.4f);
            p.X = p.FromX + (p.ToX - p.FromX) * p.T;
            p.Y = p.FromY + (p.ToY - p.FromY) * p.T;
            p.Z = p.FromZ * (1 - p.T) + 4 * arc * p.T * (1 - p.T) + 0.5f * p.T;
            if (p.T < 1) continue;
            p.Done = true;
            if (!homing)
            {
                AddEffect(EffectKind.Splash, p.ToX, p.ToY);
                Grid.Near(p.ToX, p.ToY, p.Splash + 1, e =>
                {
                    if (e.Def.Flying && !p.Air) return;
                    float d = Map.Dist(e.X, e.Y, p.ToX, p.ToY);
                    if (d <= p.Splash + e.Def.Radius) Hurt(e, p.Damage * (d < 0.6f ? 1f : 0.7f), e.Def.Armor * 0.5f, p.Burn);
                });
            }
            else if (t != null)
            {
                Hurt(t, p.Damage, t.Def.Armor, p.Burn);
                AddEffect(EffectKind.Hit, t.X, t.Y);
            }
        }
    }

    private void StepPiercing(Projectile p, float dt)
    {
        float step = 26f * dt;
        float x0 = p.X, y0 = p.Y;
        p.X += p.DirX * step;
        p.Y += p.DirY * step;
        p.Travelled += step;
        Grid.Near((x0 + p.X) / 2, (y0 + p.Y) / 2, step + 1, e =>
        {
            if ((e.Def.Flying && !p.Air) || p.Hit!.Contains(e.Id)) return;
            if (SegmentDistance(e.X, e.Y, x0, y0, p.X, p.Y) > 0.45f + e.Def.Radius) return;
            p.Hit.Add(e.Id);
            Hurt(e, p.Damage, 0, p.Burn);
            AddEffect(EffectKind.Hit, e.X, e.Y);
        });
        int tx = (int)p.X, ty = (int)p.Y;
        if (p.Travelled >= p.MaxTravel || !Map.In(tx, ty) || Map.Solid(Map.Index(tx, ty))) p.Done = true;
    }

    private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay;
        float len2 = vx * vx + vy * vy;
        float t = len2 < 1e-6f ? 0 : Math.Clamp(((px - ax) * vx + (py - ay) * vy) / len2, 0, 1);
        return Map.Dist(px, py, ax + vx * t, ay + vy * t);
    }

    public Enemy? EnemyById(int id)
    {
        foreach (var e in Enemies) if (e.Id == id && !e.Dead) return e;
        return null;
    }

    /// <summary>Armour takes a flat amount off each hit, never below 1; burning ignores it.</summary>
    public void Hurt(Enemy e, float amount, float armor, float burn = 0)
    {
        if (e.Dead) return;
        e.Hp -= MathF.Max(1, amount - armor);
        e.HitFlash = 1;
        if (burn > 0) { e.Burn = MathF.Max(e.Burn, burn); e.BurnTime = Config.BurnTime; }
        if (e.Hp <= 0) Kill(e);
    }

    private void Kill(Enemy e)
    {
        if (e.Dead) return;
        e.Dead = true;
        Stat("kills");
        Stat("kills." + e.Def.Id);
        if (e.Def.Bounty > 0)
        {
            float gold = e.Def.Bounty * Mods.Get("bounty");
            Treasury += gold;
            Stat("goldEarned", gold);
        }
        AddEffect(EffectKind.EnemyDied, e.X, e.Y, (int)MathF.Ceiling(e.Def.Radius * 2));
    }

    // ---------- the horde ----------

    public Enemy SpawnEnemy(EnemyDef d, float x, float y)
    {
        float hp = d.Hp * Mods.Get("enemy.hp", "enemy.hp." + d.Id);
        var e = new Enemy
        {
            Id = _nextId++, Def = d, X = x, Y = y, PrevX = x, PrevY = y, Hp = hp, MaxHp = hp,
            OffX = Rng.Range(-0.28f, 0.28f), OffY = Rng.Range(-0.28f, 0.28f), SpawnCd = d.Spawns?.Every ?? 0, Anim = Rng.Range(0f, 6f),
        };
        Enemies.Add(e);
        return e;
    }

    public Enemy SpawnEnemy(string id, float x, float y) => SpawnEnemy(C.Enemy(id), x, y);

    private float Speed(Enemy e) => e.Def.Speed * Mods.Get("enemy.speed", "enemy.speed." + e.Def.Id);
    private float Hit(Enemy e) => e.Def.Damage * Mods.Get("enemy.damage", "enemy.damage." + e.Def.Id);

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
            if (e.BurnTime > 0)
            {
                e.BurnTime -= dt;
                e.Hp -= e.Burn * dt;
                if (Ticks % 6 == 0) AddEffect(EffectKind.Burning, e.X, e.Y);
                if (e.Hp <= 0) { Kill(e); continue; }
            }
            if (e.Def.Spawns != null) Spawner(e, dt);
            if (e.Def.Flying) StepFlyer(e, dt);
            else StepWalker(e, dt);
        }
    }

    private void Spawner(Enemy e, float dt)
    {
        var s = e.Def.Spawns!;
        e.SpawnCd -= dt;
        if (e.SpawnCd > 0) return;
        e.SpawnCd = s.Every;
        var d = C.Enemy(s.Enemy);
        for (int n = 0; n < s.Count; n++)
        {
            float a = Rng.Range(0f, MathF.Tau);
            SpawnEnemy(d, e.X + MathF.Cos(a) * (e.Def.Radius + 0.3f), e.Y + MathF.Sin(a) * (e.Def.Radius + 0.3f));
        }
        AddEffect(EffectKind.Spawned, e.X, e.Y, 2);
    }

    private void StepFlyer(Enemy e, float dt)
    {
        var prey = e.Def.HuntsCarriers ? NearestCarrier(e, 12, ignoreWalls: true) : null;
        if (prey != null)
        {
            if (Map.Dist(e.X, e.Y, prey.X, prey.Y) < 0.5f) { HitCarrier(e, prey); return; }
            MoveToward(e, prey.X, prey.Y, dt, free: true);
            return;
        }
        Building? target = null;
        float bd = float.MaxValue;
        foreach (var b in Buildings)
        {
            if (b.Dead || b.Def.Wall || b.Def.Road) continue;
            float d = b.DistanceTo(e.X, e.Y) - (b.Def.Tower != null ? 6 : 0) - (e.Def.Targets == "storage" && b.Def.IsStorage ? 8 : 0);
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
            if (Map.Dist(e.X, e.Y, prey.X, prey.Y) < 0.55f + e.Def.Radius) { HitCarrier(e, prey); return; }
            if (MoveToward(e, prey.X, prey.Y, dt, free: false)) return;
        }
        int tile = Map.Index(Math.Clamp((int)e.X, 0, Map.W - 1), Math.Clamp((int)e.Y, 0, Map.H - 1));
        var on = BuildingOn(tile);
        if (on != null && !on.Def.Road) { HitBuilding(e, on); return; }
        string group = e.Def.Targets == "storage" ? "storage" : "any";
        int next = Paths.Downhill(tile, group);
        if (next < 0 && Map.Solid(tile))
        {
            // Spawned or pushed onto water or rock: wade out toward the hall.
            var h = HallOrNull;
            float tx = h?.CX ?? Map.W / 2f, ty = h?.CY ?? Map.H / 2f;
            float dx = tx - e.X, dy = ty - e.Y, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy));
            e.X += dx / d * Speed(e) * dt;
            e.Y += dy / d * Speed(e) * dt;
            return;
        }
        if (next < 0)
        {
            var adj = AdjacentBuilding(tile);
            if (adj != null) { HitBuilding(e, adj); return; }
            if (HallOrNull != null) MoveToward(e, Hall.CX, Hall.CY, dt, free: false);
            return;
        }
        var blocker = BuildingOn(next);
        if (blocker != null && !blocker.Def.Road) { HitBuilding(e, blocker); return; }
        MoveToward(e, Map.X(next) + 0.5f + e.OffX, Map.Y(next) + 0.5f + e.OffY, dt, free: false);
    }

    private Building? AdjacentBuilding(int tile)
    {
        int x = Map.X(tile), y = Map.Y(tile);
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var b = BuildingAt(x + dx, y + dy);
            if (b != null && !b.Def.Road) return b;
        }
        return null;
    }

    private bool MoveToward(Enemy e, float x, float y, float dt, bool free)
    {
        float dx = x - e.X, dy = y - e.Y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 1e-3f) return true;
        int here = Map.Index(Math.Clamp((int)e.X, 0, Map.W - 1), Math.Clamp((int)e.Y, 0, Map.H - 1));
        float speed = Speed(e) * (free ? 1f : MathF.Max(0.5f, MathF.Min(1, Map.ResAt(here)?.Speed ?? 1f)));
        float step = MathF.Min(d, speed * dt);
        float nx = e.X + dx / d * step, ny = e.Y + dy / d * step;
        if (!free)
        {
            int tx = (int)nx, ty = (int)ny;
            if (!Map.In(tx, ty)) return false;
            int ti = Map.Index(tx, ty);
            if (Map.Solid(ti)) return false;
            var b = BuildingOn(ti);
            if (b != null && !b.Def.Road) return false;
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
            float d = Map.Dist(e.X, e.Y, c.X, c.Y);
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
        c.Hp -= Hit(e);
        if (c.Hp > 0) return;
        c.Dead = true;
        if (c.State == CarrierState.Returning && c.Goal != null && c.Amount > 0)
            c.Goal.Incoming[c.Carrying] = Math.Max(0, c.Goal.Incoming[c.Carrying] - c.Amount);
        c.Amount = 0;
        if (c.Job != null) CancelJob(c);
        Settlers--;
        Stat("settlersLost");
        AddEffect(EffectKind.CarrierDied, c.X, c.Y);
        AddAlert("killed", $"A {(c.IsCart ? "cart" : "carrier")} was killed by a {e.Def.Name.ToLower()}", c.X, c.Y, Severity.Danger);
    }

    private void HitBuilding(Enemy e, Building b)
    {
        e.Attacking = true;
        e.Facing = MathF.Atan2(b.CY - e.Y, b.CX - e.X);
        if (e.AttackCd > 0) return;
        e.AttackCd = e.Def.Interval;
        b.Hp -= Hit(e) * (b.Def.Wall ? e.Def.WallMultiplier : 1);
        b.DamagedAt = Time;
        if (e.Def.Eats > 0 && b.Def.IsStorage) Eat(e, b);
        if (!b.Def.Wall) AddAlert("attack" + b.Id, $"{b.Def.Name} is under attack", b.CX, b.CY, Severity.Warning);
        if (b.Hp <= 0) Destroyed(b);
    }

    /// <summary>Gnawers take goods from the store they are chewing, most plentiful first.</summary>
    private void Eat(Enemy e, Building b)
    {
        int left = e.Def.Eats;
        while (left > 0)
        {
            int best = -1;
            for (int g = 0; g < GoodCount; g++)
                if (b.Available(g) > 0 && (best < 0 || b.Stock[g] > b.Stock[best])) best = g;
            if (best < 0) return;
            int take = Math.Min(left, b.Available(best));
            b.Stock[best] -= take;
            left -= take;
            Stat("eaten", take);
        }
        AddAlert("eat" + b.Id, $"{e.Def.Name}s are eating the {b.Def.Name.ToLower()}'s stores!", b.CX, b.CY, Severity.Danger);
    }
}
