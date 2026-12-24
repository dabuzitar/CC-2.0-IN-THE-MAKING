using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Everything that flies from a barrel, rail or bomb bay until it hits something.</summary>
public sealed class ProjectileSystem(World w)
{
    private int _nextId = 1;

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private Vector3 OnGround(Vector2 p, float up = 0) => new(p.X, MathF.Max(w.Map.SurfaceAt(p), 0) + up, p.Y);

    // ----- launching ------------------------------------------------------

    public void Fire(Entity e, WeaponDef d, Entity? t, Vector2 aim, Vector2 from, float angle)
    {
        float damage = d.Power * e.DamageMul * w.Players[e.Owner].Morale;
        Vector2 muzzle = from + Geo.Dir(angle) * (e.Def.Radius * 0.9f);
        var origin = new Vector3(muzzle.X, (e.Contained ? w.Map.SurfaceAt(from) + 4 : e.Alt) + e.Def.Height * 0.65f, muzzle.Y);
        float accuracy = w.Weather.Accuracy * (1 + e.Rank * 0.1f);
        if (t != null && w.Tick < t.SmokeUntil)
            accuracy *= 0.6f;

        if (d.Projectile == ProjectileKind.Bullet)
        {
            Vector3 end = t?.Center ?? OnGround(aim);
            bool hit = w.Rng.Chance((t is { IsAirborne: true } ? 0.42f : 0.92f) * MathF.Min(1, accuracy + 0.1f));
            if (!hit)
                end += new Vector3(w.Rng.Range(-2.5f, 2.5f), w.Rng.Range(-0.5f, 1.5f), w.Rng.Range(-2.5f, 2.5f));
            w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, end, d.Id, hit ? 1 : 0));
            if (!hit)
                return;
            if (t != null)
                w.Damage(t, damage, d.Damage, e.Owner, e.Id);
            if (d.Splash > 0 || t == null)
                w.Blast(Flat(end), end.Y, MathF.Max(d.Splash, 1.5f), damage * 0.6f, d.Damage, e.Owner, e.Id, t?.Id ?? 0, false);
            return;
        }

        var p = Launch(d, e.Owner, e.Id, origin, t, aim, damage, e.RangeMul, accuracy);
        w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y), d.Id, p.Speed));
    }

    /// <summary>Creates a projectile without needing a unit, so strikes and operations can use it too.</summary>
    public Projectile Launch(WeaponDef d, int owner, int source, Vector3 origin, Entity? t, Vector2 aim, float damage, float rangeMul = 1, float accuracy = 1)
    {
        Vector2 from = Flat(origin);
        float dist = MathF.Max(1, Vector2.Distance(from, aim)),
            speed = MathF.Max(10, d.Speed);
        var p = new Projectile
        {
            Id = _nextId++,
            Def = d,
            Owner = owner,
            Source = source,
            Target = t?.Id ?? 0,
            Pos = origin,
            Prev = origin,
            Start = origin,
            Speed = speed,
            Damage = damage,
        };

        // aim ahead of moving targets
        if (t != null && !t.Def.IsBuilding && d.Projectile is ProjectileKind.Shell or ProjectileKind.Artillery or ProjectileKind.Rocket)
            aim = t.Pos + t.Forward * MathF.Min(t.Speed * dist / speed, 14);
        float error = d.Spread * Math.Clamp(dist / (d.Range * rangeMul), 0.25f, 1.2f) / MathF.Max(0.4f, accuracy);
        if (error > 0)
            aim += w.Rng.InCircle(error);
        p.Aim = w.Map.Clamp(aim);
        p.AimHeight = t?.Center.Y ?? MathF.Max(w.Map.SurfaceAt(p.Aim), 0);

        switch (d.Projectile)
        {
            case ProjectileKind.Shell:
                p.Life = Vector2.Distance(from, p.Aim) / speed;
                break;
            case ProjectileKind.Artillery or ProjectileKind.Rocket:
                p.Life = MathF.Max(0.7f, dist / speed);
                break;
            case ProjectileKind.Bomb:
                p.Life = MathF.Max(0.5f, MathF.Sqrt(MathF.Max(origin.Y - p.AimHeight, 1) / 16f));
                break;
            case ProjectileKind.Ballistic:
                p.Life = 7f + dist / 95f;
                break;
            case ProjectileKind.Glider:
                p.Life = 2.5f + dist / 260f;
                break;
            case ProjectileKind.Rod:
                p.Life = 1.5f;
                break;
            default: // guided
                p.Life = dist / speed * 2.4f + 2;
                float dodge =
                    d.Projectile == ProjectileKind.Cruise || t == null ? 0 : MathF.Min(0.7f, t.Def.Evasion * w.Players[t.Owner].Bonus(t.Def, "evasion"));
                if (w.Combat.Jammed(p.Aim, owner))
                    dodge += 0.3f;
                p.Missed = w.Rng.Chance(dodge / MathF.Max(0.5f, accuracy));
                p.Velocity = Vector3.Normalize(
                    new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y) - origin + new Vector3(0, dist * (d.Projectile == ProjectileKind.Torpedo ? 0 : 0.18f), 0)
                );
                break;
        }
        if (t != null)
            t.IncomingDamage += damage * w.DamageFactor(d.Damage, t.Def.Armor);
        w.Projectiles.Add(p);
        return p;
    }

    public void FireInterceptor(Entity e, WeaponDef d, Projectile target)
    {
        var origin = new Vector3(e.Pos.X, e.Alt + e.Def.Height * 0.8f, e.Pos.Y);
        w.Projectiles.Add(
            new Projectile
            {
                Id = _nextId++,
                Def = d,
                Owner = e.Owner,
                Source = e.Id,
                TargetProjectile = target.Id,
                Pos = origin,
                Prev = origin,
                Start = origin,
                Speed = MathF.Max(150, d.Speed),
                Life = 9,
                Velocity = Vector3.UnitY,
                Aim = Flat(target.Pos),
            }
        );
        w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, target.Pos, d.Id, d.Speed));
    }

    // ----- flight ---------------------------------------------------------

    public void Step()
    {
        for (int i = 0; i < w.Projectiles.Count; i++)
        {
            var p = w.Projectiles[i];
            if (!p.Alive)
                continue;
            p.Prev = p.Pos;
            p.Age += World.Dt;
            switch (p.Def.Projectile)
            {
                case ProjectileKind.Shell:
                    Along(p, 0.02f);
                    break;
                case ProjectileKind.Artillery:
                    Along(p, 0.3f);
                    break;
                case ProjectileKind.Rocket:
                    Along(p, 0.2f);
                    break;
                case ProjectileKind.Ballistic:
                    Along(p, 0.2f, 70, 1.4f);
                    break;
                case ProjectileKind.Glider:
                    Glide(p);
                    break;
                case ProjectileKind.Rod:
                    Along(p, 0);
                    break;
                case ProjectileKind.Bomb:
                    Drop(p);
                    break;
                case ProjectileKind.Interceptor when p.TargetProjectile != 0:
                    Hunt(p);
                    break;
                default:
                    Home(p);
                    break;
            }
        }
        StepHazards();
    }

    /// <param name="climb">Above 1 it rises straight up first and tips over later, like a missile out of a silo.</param>
    private void Along(Projectile p, float arc, float extra = 0, float climb = 1)
    {
        float t = p.Travel,
            share = climb > 1 ? MathF.Pow(t, climb) : t;
        var end = new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y);
        float height = Vector2.Distance(Flat(p.Start), p.Aim) * arc + extra;
        p.Pos = Vector3.Lerp(p.Start, end, share) + new Vector3(0, height * 4 * t * (1 - t), 0);
        if (t >= 1)
            Impact(p);
    }

    /// <summary>Up in a steep climb, then level and extremely fast, then down onto the target.</summary>
    private void Glide(Projectile p)
    {
        float t = p.Travel,
            high = 105,
            share = t * t * (1.6f - 0.6f * t);
        float height =
            t < 0.22f ? high * MathF.Sin(t / 0.22f * MathF.PI / 2)
            : t > 0.86f ? high * (1 - (t - 0.86f) / 0.14f * ((t - 0.86f) / 0.14f))
            : high;
        p.Pos = new Vector3(float.Lerp(p.Start.X, p.Aim.X, share), float.Lerp(p.Start.Y, p.AimHeight, share) + height, float.Lerp(p.Start.Z, p.Aim.Y, share));
        if (t >= 1)
        {
            p.Pos = new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y);
            Impact(p);
        }
    }

    private void Drop(Projectile p)
    {
        float t = p.Travel;
        p.Pos = new Vector3(float.Lerp(p.Start.X, p.Aim.X, t), float.Lerp(p.Start.Y, p.AimHeight, t * t), float.Lerp(p.Start.Z, p.Aim.Y, t));
        if (t >= 1)
            Impact(p);
    }

    private void Home(Projectile p)
    {
        var t = w.Get(p.Target);
        Vector3 goal = t != null ? t.Center : new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y);
        if (t != null)
        {
            p.Aim = t.Pos;
            p.AimHeight = goal.Y;
        }
        Vector3 to = goal - p.Pos;
        float left = to.Length(),
            flat = Vector2.Distance(Flat(p.Pos), p.Aim);
        bool cruise = p.Def.Projectile == ProjectileKind.Cruise;
        float speed = p.Speed * (cruise ? 1 : MathF.Min(1, 0.45f + p.Age * 1.5f));

        if (p.Missed && left < 9)
        {
            p.Target = 0;
            p.Aim += w.Rng.InCircle(7);
            p.AimHeight = t is { IsAirborne: true } ? goal.Y + 6 : MathF.Max(w.Map.SurfaceAt(p.Aim), 0);
            p.Missed = false;
            if (t != null)
                t.IncomingDamage = MathF.Max(0, t.IncomingDamage - p.Damage);
            return;
        }
        if (left <= speed * World.Dt + 1.2f || p.Age >= p.Life)
        {
            p.Pos = left < 4 ? goal : p.Pos;
            Impact(p);
            return;
        }

        if (cruise && flat > 34)
        {
            // hugs the ground, but looks ahead so that it climbs over ridges in time
            Vector2 at = Flat(p.Pos),
                way = Geo.Normalize(p.Aim - at);
            float ground = 0;
            for (int k = 0; k < 3; k++)
                ground = MathF.Max(ground, w.Map.SurfaceAt(w.Map.Clamp(at + way * (k * 26))));
            to.Y = (ground + 13 - p.Pos.Y) * 3;
        }
        else if (p.Def.Projectile == ProjectileKind.Torpedo)
            to.Y = -0.8f - p.Pos.Y;
        Vector3 want = Vector3.Normalize(to);
        p.Velocity = Vector3.Normalize(Vector3.Lerp(p.Velocity, want, Math.Clamp(0.1f + p.Age * 0.5f, 0, 1)));
        p.Pos += p.Velocity * speed * World.Dt;
    }

    /// <summary>An interceptor: straight up out of its box, over in a wide curve, then onto the point where the two will meet.</summary>
    private void Hunt(Projectile p)
    {
        Projectile? prey = null;
        foreach (var o in w.Projectiles)
            if (o.Id == p.TargetProjectile && o.Alive)
            {
                prey = o;
                break;
            }
        if (prey == null || p.Age > p.Life)
        {
            p.Alive = false;
            w.Events.Add(new SimEvent(SimEventKind.Explosion, p.Owner, 0, p.Pos, p.Pos, "airburst", 1.5f));
            return;
        }
        float speed = p.Speed * MathF.Min(1, 0.3f + p.Age),
            step = speed * World.Dt,
            left = Vector3.Distance(prey.Pos, p.Pos);
        if (left <= step + Vector3.Distance(prey.Pos, prey.Prev) + 2)
        {
            p.Alive = false;
            prey.Hunters--;
            bool stopped = w.Rng.Chance(p.Def.InterceptChance * (1 - prey.Def.Evasion));
            w.Events.Add(new SimEvent(SimEventKind.Intercept, p.Owner, p.Source, p.Start, prey.Pos, prey.Def.Id, stopped ? 1 : 0));
            if (!stopped)
                return;
            prey.Alive = false;
            if (w.Get(prey.Target) is { } t)
                t.IncomingDamage = MathF.Max(0, t.IncomingDamage - prey.Damage);
            w.Players[p.Owner].Stats.MissilesStopped++;
            if (prey.Def.Projectile == ProjectileKind.Ballistic)
            {
                w.Notice(p.Owner, "missile_stopped", Flat(prey.Pos), $"{prey.Def.Name}, {Vector2.Distance(Flat(prey.Pos), prey.Aim):0} m before its target");
                w.Notice(prey.Owner, "missile_lost", Flat(prey.Pos), prey.Def.Name);
            }
            return;
        }
        Vector3 meet = prey.Pos + (prey.Pos - prey.Prev) * World.TicksPerSecond * MathF.Min(1.2f, left / (speed + 60));
        float bend =
            p.Age < 0.2f ? 0
            : left < 70 ? 12
            : 2.8f + p.Age * 2.5f;
        p.Velocity = Turn(p.Velocity, Vector3.Normalize(meet - p.Pos), bend * World.Dt);
        p.Pos += p.Velocity * step;
    }

    /// <summary>Turns one direction towards another, by no more than the given angle.</summary>
    private static Vector3 Turn(Vector3 now, Vector3 want, float most)
    {
        float along = Math.Clamp(Vector3.Dot(now, want), -1, 1);
        if (MathF.Acos(along) <= most)
            return want;
        Vector3 side = want - now * along;
        side = side.LengthSquared() < 1e-6f ? Vector3.Normalize(Vector3.Cross(now, new Vector3(0.3f, 0.2f, 0.9f))) : Vector3.Normalize(side);
        return now * MathF.Cos(most) + side * MathF.Sin(most);
    }

    // ----- impact ---------------------------------------------------------

    private void Impact(Projectile p)
    {
        p.Alive = false;
        var t = w.Get(p.Target);
        if (t != null)
            t.IncomingDamage = MathF.Max(0, t.IncomingDamage - p.Damage * w.DamageFactor(p.Def.Damage, t.Def.Armor));
        Vector2 at = Flat(p.Pos);
        bool direct = t != null && t.GapTo(at) < 2.2f && (!t.IsAirborne || MathF.Abs(p.Pos.Y - t.Center.Y) < 7);
        Detonate(p.Def, at, p.Pos.Y, p.Owner, p.Source, direct ? t : null, p.Damage);
    }

    public void Detonate(WeaponDef d, Vector2 at, float height, int owner, int source, Entity? direct, float damage)
    {
        bool nuclear = d.Damage == DamageType.Nuclear;
        w.Events.Add(
            new SimEvent(
                nuclear ? SimEventKind.Nuclear : SimEventKind.Explosion,
                owner,
                direct?.Id ?? 0,
                new Vector3(at.X, height, at.Y),
                default,
                d.Effect,
                d.Splash
            )
        );
        if (direct != null)
            w.Damage(direct, damage, d.Damage, owner, source);
        if (d.Splash > 0)
            w.Blast(at, height, d.Splash, damage, d.Damage, owner, source, direct?.Id ?? 0, d.Splash >= 6);
        if (d.Disable > 0)
            foreach (var e in w.Grid.Near(at, d.Splash + 10))
                if (e.Alive && e.Def.Kind != EntityKind.Infantry && e.GapTo(at) <= d.Splash && !w.Players[e.Owner].IsNeutral)
                    e.DisabledUntil = Math.Max(e.DisabledUntil, w.Tick + (int)(d.Disable * World.TicksPerSecond));
        if (d.HazardSeconds > 0)
            w.Hazards.Add(
                new Hazard
                {
                    Pos = at,
                    Radius = d.Splash * (nuclear ? 0.75f : 0.8f),
                    DamagePerSecond = d.HazardDamage,
                    Remaining = d.HazardSeconds,
                    Total = d.HazardSeconds,
                    Type = nuclear ? DamageType.Radiation : DamageType.Fire,
                    Owner = owner,
                }
            );
        if (d.Crater > 0 && direct is not { IsAirborne: true } && height - w.Map.SurfaceAt(at) < 9)
        {
            float wide = MathF.Max(4.5f, MathF.Min(d.Crater * 3.4f, d.Splash));
            if (w.Map.Crater(at, wide, d.Crater))
                w.Events.Add(new SimEvent(SimEventKind.Crater, owner, 0, new Vector3(at.X, 0, at.Y), default, d.Effect, wide));
        }
        // raw materials burn and scatter too
        if (damage >= 200)
            foreach (var f in w.Map.Fields)
                if (f.Amount > 0 && Vector2.Distance(f.Pos, at) < d.Splash + 6)
                    f.Amount = MathF.Max(0, f.Amount - damage * (nuclear ? 6 : 3));
        if (nuclear)
            w.Politics.OnNuclear(owner, at, MathF.Min(1.4f, d.Splash / 52));
    }

    private void StepHazards()
    {
        foreach (var h in w.Hazards)
        {
            h.Remaining -= World.Dt;
            if (w.Tick % 10 != 0 || h.DamagePerSecond <= 0)
                continue;
            foreach (var e in w.Grid.Near(h.Pos, h.Radius + 10))
                if (e.Alive && !e.Contained && !e.IsAirborne && !e.Def.IsBuilding && e.GapTo(h.Pos) < h.Radius)
                    w.Damage(e, h.DamagePerSecond * 0.5f, h.Type, h.Owner, 0);
            w.City.OnBlast(h.Pos, h.Radius * 0.8f, 6, h.Owner);
        }
    }
}
