using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Finds targets, turns turrets and pulls triggers.</summary>
public sealed class CombatSystem(World w)
{
    private readonly List<Entity> _jammers = [];

    // ----- questions other systems ask ------------------------------------

    public static bool CanHit(WeaponDef d, Entity t)
    {
        if (t.IsAirborne)
            return d.HitsAir;
        if (t.Def.Kind == EntityKind.Submarine)
            return d.HitsUnderwater;
        if (t.Def.IsNaval)
            return d.HitsSea;
        return d.HitsGround;
    }

    public float RangeOf(Entity e, WeaponDef d) => d.Range * e.RangeMul * (d.NeedsRadar && !w.Vision.RadarWorks(e.Owner) ? w.Data.Rules.RangeWithoutRadar : 1);

    /// <summary>Big missiles wait for a direct order; everything else may fire at will.</summary>
    public static bool Usable(Entity e, WeaponState s) =>
        !s.Mount.StrikeOnly
        || (e.Order.Kind == OrderKind.AttackGround && e.Order.Id == s.Def.Id)
        || (e.Weapons.Length == 1 && e.Order.Kind is OrderKind.Attack or OrderKind.AttackGround);

    /// <summary>Longest range of any loaded weapon that can hurt this target, 0 if none can.</summary>
    public float RangeAgainst(Entity e, Entity t)
    {
        float best = 0;
        foreach (var s in e.Weapons)
            if (s.HasAmmo && s.Def.Power > 0 && Usable(e, s) && CanHit(s.Def, t))
                best = MathF.Max(best, RangeOf(e, s.Def));
        return best;
    }

    public float LongestRange(Entity e)
    {
        float best = 0;
        foreach (var s in e.Weapons)
            if (Usable(e, s))
                best = MathF.Max(best, RangeOf(e, s.Def));
        return best;
    }

    public float MinRangeOf(Entity e)
    {
        float min = float.MaxValue;
        foreach (var s in e.Weapons)
            min = MathF.Min(min, s.Def.MinRange);
        return e.Weapons.Length == 0 ? 0 : min;
    }

    /// <summary>True when a jammer of the target's side protects this spot.</summary>
    public bool Jammed(Vector2 pos, int againstPlayer)
    {
        foreach (var j in _jammers)
            if (j.Alive && w.Hostile(j.Owner, againstPlayer) && Vector2.Distance(j.Pos, pos) < j.Def.JamRange)
                return true;
        return false;
    }

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        if (w.Tick % 10 == 0)
        {
            _jammers.Clear();
            foreach (var e in w.Entities)
                if (e.Alive && e.Def.JamRange > 0 && e.Site == null && w.Tick >= e.DisabledUntil)
                    _jammers.Add(e);
        }

        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Weapons.Length == 0 || e.Site != null || e.Air != null)
                continue;
            if (e.Contained && (w.Get(e.ContainerId) is not { } box || !box.Def.SeatsShoot))
                continue;
            if (w.Tick < e.DisabledUntil)
                continue;
            if (e.Def.Kind == EntityKind.Defence && e.Def.Power < 0 && w.Players[e.Owner].Blackout)
            {
                Cool(e);
                continue;
            }

            Cool(e);
            if (e.Def.Expendable)
            {
                SelfDestruct(e);
                continue;
            }
            if ((w.Tick + e.Id) % 7 == 0)
                PickTarget(e);
            Engage(e);
            Intercept(e);
        }
    }

    public void Cool(Entity e)
    {
        if (e.Air?.StrikeWeapon is { Cooldown: > 0 } load)
            load.Cooldown -= World.Dt;
        foreach (var s in e.Weapons)
        {
            if (s.Cooldown > 0)
                s.Cooldown -= World.Dt;
            if (s.Mount.Ammo > 0 && s.Mount.Regain > 0 && s.Ammo < s.Mount.Ammo && (s.RegainTimer += World.Dt) >= s.Mount.Regain)
            {
                s.RegainTimer = 0;
                s.Ammo++;
            }
        }
    }

    private Vector2 FirePos(Entity e) => e.Contained && w.Get(e.ContainerId) is { } box ? box.Pos : e.Pos;

    private void PickTarget(Entity e)
    {
        var current = w.Get(e.Target);
        if (e.Order.Kind is OrderKind.Attack or OrderKind.AttackGround)
            return;
        if (e.Order.Kind is OrderKind.Capture or OrderKind.Enter or OrderKind.Repair or OrderKind.Build)
        {
            e.Target = 0;
            return;
        }

        float reach = 0;
        foreach (var s in e.Weapons)
            if (s.HasAmmo && s.Def.Power > 0 && Usable(e, s))
                reach = MathF.Max(reach, RangeOf(e, s.Def));
        if (reach <= 0)
        {
            e.Target = 0;
            return;
        }
        float look = e.Order.Kind switch
        {
            OrderKind.AttackMove or OrderKind.Guard or OrderKind.Secure => MathF.Max(reach, MathF.Min(e.Def.Vision * 0.6f, 150)),
            OrderKind.Idle when !e.Def.IsBuilding && !e.Contained => reach + 25,
            _ => reach,
        };
        if (current != null && (!w.Hostile(e, current) || current.Contained || !w.Vision.CanSee(e.Owner, current) || current.GapTo(e.Pos) > look * 1.15f))
            current = null;

        Vector2 from = FirePos(e);
        Entity? best = null;
        float bestScore = float.MinValue;
        // weapons that only reach into the air need not look at everything on the ground
        bool airOnly = e.Weapons.All(s => s.Def is { HitsAir: true, HitsGround: false, HitsSea: false });
        foreach (var t in airOnly ? w.Grid.Flying : w.Grid.Near(from, look + 6))
        {
            if (!t.Alive || !w.Hostile(e, t) || t.Contained)
                continue;
            float gap = t.GapTo(from);
            if (gap > look || !w.Vision.CanSee(e.Owner, t))
                continue;
            float effect = 0;
            foreach (var s in e.Weapons)
                if (s.HasAmmo && s.Def.Power > 0 && Usable(e, s) && CanHit(s.Def, t) && gap >= s.Def.MinRange)
                    effect = MathF.Max(effect, w.DamageFactor(s.Def.Damage, t.Def.Armor));
            if (effect <= 0.03f)
                continue;
            float score = effect * 11 - gap / reach * 7;
            if (t.Armed)
                score += 7;
            else if (t.Def.IsBuilding)
                score -= 6;
            if (t.Id == e.LastHitBy && w.Tick - e.LastHitTick < 80)
                score += 5;
            if (t.IncomingDamage > t.Health)
                score -= 14; // others have already dealt with it
            if (t.Id == e.Target)
                score += 2.5f;
            if (score > bestScore)
            {
                bestScore = score;
                best = t;
            }
        }
        e.Target = best?.Id ?? current?.Id ?? (e.Order.Kind == OrderKind.Secure ? w.Guards.Assign(e) : 0);
    }

    private void Engage(Entity e)
    {
        var t = w.Get(e.Target);
        if (t != null && (t.Contained || (w.Hostile(e, t) && !w.Vision.CanSee(e.Owner, t))))
        {
            if (e.Order.Kind != OrderKind.Attack)
                e.Target = 0;
            t = null;
        }
        bool ground = e.Order.Kind == OrderKind.AttackGround;
        if (t == null && !ground)
        {
            foreach (var s in e.Weapons)
                s.BurstLeft = 0;
            return;
        }

        Vector2 from = FirePos(e),
            aim = ground ? e.Order.Pos : t!.Nearest(from);
        float want = Geo.Angle(aim - from);
        bool turret = e.Weapons.Any(s => s.Mount.Turret);
        if (turret)
            e.Turret = Geo.TurnTowards(e.Turret, want, 3.4f * World.Dt);
        if (!e.HasGoal && !e.Def.IsBuilding && (!turret || e.Def.Move == MoveClass.Hover))
        {
            e.Facing = Geo.TurnTowards(e.Facing, want, e.Def.TurnRate * (MathF.PI / 180) * World.Dt * (e.Def.Kind == EntityKind.Infantry ? 4 : 1));
            if (!turret)
                e.Turret = e.Facing;
        }
        float dist = ground ? Vector2.Distance(from, aim) : t!.GapTo(from);

        foreach (var s in e.Weapons)
        {
            if (s.Def.Power <= 0 || !s.HasAmmo || !Usable(e, s))
                continue;
            if (ground && e.Order.Id != "" && e.Order.Id != s.Def.Id)
                continue;
            if (t != null && !ground && !CanHit(s.Def, t))
                continue;
            if (ground && !s.Def.HitsGround)
                continue;
            if (dist > RangeOf(e, s.Def) || dist < s.Def.MinRange)
            {
                s.BurstLeft = 0;
                continue;
            }
            if (!s.Def.FireOnMove && e.Speed > 0.4f)
                continue;
            float off = MathF.Abs(Geo.Wrap(want - (s.Mount.Turret ? e.Turret : e.Facing)));
            if (off > 0.16f && !e.Contained)
                continue;
            TryFire(e, s, t, aim, from);
        }
    }

    /// <summary>Handles reload and bursts. Returns true when a shot left the barrel.</summary>
    public bool TryFire(Entity e, WeaponState s, Entity? t, Vector2 aim, Vector2 from)
    {
        if (s.BurstLeft > 0)
        {
            if ((s.BurstTimer -= World.Dt) > 0)
                return false;
            s.BurstLeft--;
            s.BurstTimer = s.Def.BurstDelay;
        }
        else
        {
            if (s.Cooldown > 0)
                return false;
            s.Cooldown = s.Def.Reload * e.ReloadMul * (w.Tick < e.BoostUntil ? 0.75f : 1);
            s.BurstLeft = s.Def.Burst - 1;
            s.BurstTimer = s.Def.BurstDelay;
            if (s.Mount.Ammo > 0)
                s.Ammo--;
        }
        if (e.Air != null)
            e.Exposure += e.Def.Stealth ? 90 : 0; // the bomb bay is open for a moment
        else if (e.Def.Stealth || e.Def.Kind == EntityKind.Submarine)
            e.RevealedUntil = w.Tick + 120;
        if (t != null && w.Hostile(e, t))
            w.Vision.GiveAway(e, t.Owner);
        w.Shots.Fire(e, s.Def, t, aim, from, s.Mount.Turret ? e.Turret : e.Facing);
        return true;
    }

    /// <summary>Flying bombs explode when they reach their target.</summary>
    private void SelfDestruct(Entity e)
    {
        if (e.Order.Kind is not (OrderKind.Attack or OrderKind.AttackGround or OrderKind.AttackMove))
        {
            if ((w.Tick + e.Id) % 10 == 0)
                PickTarget(e);
            return;
        }
        if (e.Order.Kind == OrderKind.AttackMove && (w.Tick + e.Id) % 7 == 0)
            PickTarget(e);
        var t = w.Get(e.Target);
        Vector2 aim = t?.Pos ?? e.Order.Pos;
        if (e.Order.Kind == OrderKind.AttackMove && t == null)
            return;
        if (t != null && e.Order.Kind == OrderKind.AttackMove)
            w.Movement.GoTo(e, t.Pos, 0);
        if ((t != null ? t.GapTo(e.Pos) : Vector2.Distance(e.Pos, aim)) > 3)
            return;
        var def = e.Weapons[0].Def;
        w.Shots.Detonate(def, e.Pos, t?.IsAirborne == true ? t.Alt : w.Map.SurfaceAt(w.Map.Clamp(e.Pos)) + 1, e.Owner, e.Id, t, def.Power * e.DamageMul);
        w.Kill(e, quiet: true);
    }

    // ----- shooting down rockets and missiles -----------------------------

    private void Intercept(Entity e)
    {
        foreach (var s in e.Weapons)
        {
            if (s.Def.Intercepts.Length == 0 || s.Cooldown > 0 || !s.HasAmmo)
                continue;
            Projectile? best = null;
            float reach = RangeOf(e, s.Def),
                bestDist = reach,
                early = w.Players[e.Owner].Bonus("intercept.sight");
            foreach (var p in w.Projectiles)
            {
                if (!p.Alive || !w.Hostile(e.Owner, p.Owner) || Array.IndexOf(s.Def.Intercepts, p.Def.Projectile) < 0)
                    continue;
                if (p.Hunters >= (p.Def.Damage == DamageType.Nuclear ? 3 : 1))
                    continue;
                var at = new Vector2(p.Pos.X, p.Pos.Z);
                float d = Vector2.Distance(at, e.Pos);
                if (d > bestDist)
                    continue;
                bool ok = p.Def.Projectile switch
                {
                    // small or low targets are found late; early-warning radar finds them much sooner
                    ProjectileKind.Cruise => d < 1500 * early,
                    ProjectileKind.Bomb => d < 700 * early,
                    // rockets on their way up are out of reach, and those that fall somewhere else are left alone
                    ProjectileKind.Ballistic => p.Age >= p.Boost && Vector2.Distance(p.Aim, e.Pos) < reach * 1.2f + 150,
                    _ => Vector2.Distance(p.Aim, e.Pos) < reach * 1.2f + 150,
                };
                if (!ok)
                    continue;
                bestDist = d;
                best = p;
            }
            if (best == null)
                continue;
            s.Cooldown = s.Def.Reload * e.ReloadMul;
            if (s.Mount.Ammo > 0)
                s.Ammo--;
            best.Hunters++;
            e.Turret = Geo.Angle(new Vector2(best.Pos.X, best.Pos.Z) - e.Pos);
            w.Shots.FireInterceptor(e, s.Def, best);
        }
    }
}
