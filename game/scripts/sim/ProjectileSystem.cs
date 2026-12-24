using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Everything that flies from a barrel, rail or bomb bay until it hits something.
///
///   bullets            arrive at once
///   shells, artillery  fly the parabola of a real shot; the crew chooses the charge for the distance
///   rockets            the same parabola, but they need a moment to get up to speed
///   bombs              keep the speed of the aircraft, fall with gravity and air drag; guided ones correct their fall
///   missiles           engine, then coasting with drag; they can only turn as sharply as their fins allow
///   ballistic missiles rise slowly, leave the picture and come down steeply at four times the speed of sound
/// </summary>
public sealed class ProjectileSystem(World w)
{
    private const float G = Atmosphere.Gravity,
        EntryHeight = 4200, // where a ballistic warhead enters the last part of its way
        GliderHeight = 420,
        GliderSpeed = 1700;

    private int _nextId = 1;

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector3 Wide(Vector2 v, float up = 0) => new(v.X, up, v.Y);

    private float GroundAt(Vector2 p) => MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(p)), 0);

    private Vector3 OnGround(Vector2 p, float up = 0) => new(p.X, GroundAt(p) + up, p.Y);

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
                end += new Vector3(w.Rng.Range(-3.5f, 3.5f), w.Rng.Range(-0.5f, 2f), w.Rng.Range(-3.5f, 3.5f));
            w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, end, d.Id, hit ? 1 : 0));
            if (!hit)
                return;
            if (t != null)
                w.Damage(t, damage, d.Damage, e.Owner, e.Id);
            if (d.Splash > 0 || t == null)
                w.Blast(Flat(end), end.Y, MathF.Max(d.Splash, 1.5f), damage * 0.6f, d.Damage, e.Owner, e.Id, t?.Id ?? 0, false);
            return;
        }

        var p = Launch(d, e.Owner, e.Id, origin, t, aim, damage, e.RangeMul, accuracy, SpeedOf(e));
        w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y), d.Id, p.Speed));
    }

    /// <summary>What a round takes over from its carrier.</summary>
    private static Vector3 SpeedOf(Entity e) =>
        !e.IsAirborne || e.Flight is not { } f ? Vector3.Zero
        : e.Def.Move == MoveClass.Hover ? Wide(f.Velocity)
        : Wide(e.Forward * (e.Speed * MathF.Cos(f.Climb)), e.Speed * MathF.Sin(f.Climb));

    /// <summary>A bomb leaves the aircraft with its full speed and falls.</summary>
    /// <param name="late">Seconds since the moment of release, for bombs that follow each other very quickly.</param>
    public Projectile Drop(Entity e, WeaponDef d, Entity? t, Vector2 aim, Vector3 speed, float late = 0)
    {
        Vector3 back = speed * late;
        // the air behind the wing shakes it a little
        float shake = d.Turn > 0 ? 0.2f : 1.1f / MathF.Max(0.5f, w.Weather.Accuracy);
        speed += Ballistics.Push + new Vector3(w.Rng.Range(-shake, shake), 0, w.Rng.Range(-shake, shake));
        var origin = new Vector3(e.Pos.X, e.Alt - 1.5f, e.Pos.Y) - back;
        var p = Launch(d, e.Owner, e.Id, origin, t, aim, d.Power * e.DamageMul * w.Players[e.Owner].Morale, 1, 1, speed);
        w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, new Vector3(p.Aim.X, p.AimHeight, p.Aim.Y), d.Id, speed.Length()));
        return p;
    }

    /// <summary>Creates a projectile without needing a unit, so strikes and operations can use it too.</summary>
    /// <param name="carried">Speed of the aircraft that it comes from.</param>
    public Projectile Launch(
        WeaponDef d,
        int owner,
        int source,
        Vector3 origin,
        Entity? t,
        Vector2 aim,
        float damage,
        float rangeMul = 1,
        float accuracy = 1,
        Vector3 carried = default
    )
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

        bool thrown = d.Projectile is ProjectileKind.Shell or ProjectileKind.Artillery or ProjectileKind.Rocket;
        // aim ahead of moving targets
        if (t != null && !t.Def.IsBuilding && thrown)
        {
            float time = d.Projectile == ProjectileKind.Shell || d.Elevation <= 0 && d.Projectile == ProjectileKind.Rocket ? dist / speed : FlightTime(d, dist);
            aim = t.Pos + t.Forward * MathF.Min(t.Speed * time, 60);
        }
        float error = d.Spread * Math.Clamp(dist / (d.Range * rangeMul), 0.25f, 1.2f) / MathF.Max(0.4f, accuracy);
        if (error > 0 && d.Projectile != ProjectileKind.Bomb)
            aim += w.Rng.InCircle(error);
        p.Aim = w.Map.Clamp(aim);
        p.AimHeight = t?.Center.Y ?? GroundAt(p.Aim);
        Vector3 end = Wide(p.Aim, p.AimHeight),
            along = Wide(Geo.Normalize(p.Aim - from));

        switch (d.Projectile)
        {
            case ProjectileKind.Shell:
                Shoot(p, end, MathF.Max(0.05f, Vector3.Distance(origin, end) / speed));
                break;
            case ProjectileKind.Artillery:
                Lob(p, end, d.Elevation > 0 ? d.Elevation : 17);
                break;
            case ProjectileKind.Rocket:
                if (d.Elevation > 0)
                    Lob(p, end, d.Elevation);
                else
                    Shoot(p, end, MathF.Max(0.1f, Vector3.Distance(origin, end) / speed));
                p.Boost = MathF.Min(0.9f, p.Life * 0.35f);
                p.Life += p.Boost / 2;
                break;
            case ProjectileKind.Bomb:
                if (carried == default)
                    carried = along * 60;
                p.Velocity = carried;
                if (d.Turn <= 0)
                {
                    var (hit, _) = Ballistics.Impact(origin, carried, d.Drag, p.AimHeight);
                    p.Aim = w.Map.Clamp(Flat(hit));
                    p.AimHeight = GroundAt(p.Aim);
                }
                p.Life = 60;
                break;
            case ProjectileKind.Ballistic:
                p.Boost = 7;
                p.Life = p.Boost + 3.5f + dist / 1000 + Projectile.DiveSeconds;
                break;
            case ProjectileKind.Glider:
                p.Boost = 3.4f;
                p.Life = p.Boost + 1.2f + dist / GliderSpeed;
                break;
            case ProjectileKind.Rod:
                p.Life = 1.1f;
                break;
            default: // guided
                bool air = t is { IsAirborne: true };
                float dodge =
                    d.Projectile == ProjectileKind.Cruise || t == null ? 0 : MathF.Min(0.7f, t.Def.Evasion * w.Players[t.Owner].Bonus(t.Def, "evasion"));
                if (w.Combat.Jammed(p.Aim, owner))
                    dodge += 0.3f;
                p.Missed = w.Rng.Chance(dodge / MathF.Max(0.5f, accuracy));
                p.Life = dist / speed * 2.6f + 5;
                if (carried != default)
                {
                    // falls free of the aircraft for a moment before the engine starts
                    p.Velocity = carried + new Vector3(0, -3, 0);
                    p.Speed = MathF.Max(30, p.Velocity.Length());
                    p.Boost = 0.25f;
                    break;
                }
                float lift = d.Projectile switch
                {
                    ProjectileKind.Torpedo => 0,
                    ProjectileKind.Cruise => 0.6f,
                    _ => d.Elevation > 0 ? d.Elevation * MathF.PI / 180
                    : air ? 0.85f
                    : 0.1f,
                };
                if (air)
                    lift = MathF.Max(lift, MathF.Atan2(end.Y - origin.Y, dist) + 0.1f);
                p.Speed = d.Projectile == ProjectileKind.Torpedo ? speed : MathF.Min(speed, 45);
                p.Velocity = (along * MathF.Cos(lift) + new Vector3(0, MathF.Sin(lift), 0)) * p.Speed;
                break;
        }
        if (t != null)
            t.IncomingDamage += Expected(d, t, damage);
        w.Projectiles.Add(p);
        return p;
    }

    /// <summary>What a hit will take from its target, so that others can choose a different one in the meantime.</summary>
    private float Expected(WeaponDef d, Entity t, float damage) => d.Ends(t.Def) ? t.MaxHealth : damage * w.DamageFactor(d.Damage, t.Def.Armor);

    /// <summary>A flat shot that arrives after the given time.</summary>
    private static void Shoot(Projectile p, Vector3 end, float seconds)
    {
        p.Life = seconds;
        p.Throw = (end - p.Start) / seconds + new Vector3(0, G / 2 * seconds, 0);
        p.Velocity = p.Throw;
    }

    /// <summary>A shot over hills: the barrel goes up until the shell clears everything on its way.</summary>
    private void Lob(Projectile p, Vector3 end, float degrees)
    {
        for (int i = 0; i < 5; i++)
        {
            (p.Throw, p.Life) = Ballistics.Throw(p.Start, end, MathF.Min(degrees, 62) * MathF.PI / 180);
            bool clear = true;
            for (int k = 1; k < 9 && clear; k++)
            {
                Vector3 at = Ballistics.Arc(p.Start, p.Throw, p.Life * k / 9f);
                clear = at.Y > GroundAt(Flat(at)) + 1;
            }
            if (clear)
                break;
            degrees *= 1.45f;
        }
        p.Velocity = p.Throw;
    }

    private static float FlightTime(WeaponDef d, float dist) =>
        Ballistics.Throw(Vector3.Zero, new Vector3(dist, 0, 0), (d.Elevation > 0 ? d.Elevation : 17) * MathF.PI / 180).Seconds;

    /// <summary>Fires at a missile or bomb in flight. Guns decide at once, missiles have to get there first.</summary>
    public void FireInterceptor(Entity e, WeaponDef d, Projectile target)
    {
        var origin = new Vector3(e.Pos.X, e.Alt + e.Def.Height * 0.8f, e.Pos.Y);
        w.Events.Add(new SimEvent(SimEventKind.Shot, e.Owner, e.Id, origin, target.Pos, d.Id, d.Speed));
        if (d.Projectile == ProjectileKind.Bullet)
        {
            target.Hunters--;
            Meet(d, e.Owner, e.Id, origin, target, target.Pos);
            return;
        }
        // big launchers fire straight up, the others lift their boxes towards the target
        Vector3 to = target.Pos - origin;
        float lift = d.Projectile == ProjectileKind.Interceptor ? 1.5f : Math.Clamp(MathF.Atan2(to.Y, Flat(to).Length()) + 0.2f, 0.65f, 1.4f);
        Vector3 way = Wide(Geo.Normalize(Flat(to)) * MathF.Cos(lift), MathF.Sin(lift));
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
                Speed = 60,
                Life = 14,
                Velocity = way * 60,
                Aim = Flat(target.Pos),
            }
        );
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
            if (p.Buried)
            {
                if (p.Age >= p.Life)
                    Explode(p);
                continue;
            }
            if (p.TargetProjectile != 0)
            {
                Hunt(p);
                continue;
            }
            switch (p.Def.Projectile)
            {
                case ProjectileKind.Shell or ProjectileKind.Artillery or ProjectileKind.Rocket:
                    Arc(p);
                    break;
                case ProjectileKind.Ballistic or ProjectileKind.Glider or ProjectileKind.Rod:
                    p.Pos = Future(p, 0);
                    p.Velocity = (p.Pos - p.Prev) / World.Dt;
                    if (p.Age >= p.Life)
                        Impact(p);
                    break;
                case ProjectileKind.Bomb:
                    Fall(p);
                    break;
                case ProjectileKind.Cruise:
                    Cruise(p);
                    break;
                case ProjectileKind.Torpedo:
                    Swim(p);
                    break;
                default:
                    Home(p);
                    break;
            }
        }
        StepHazards();
    }

    /// <summary>Along the parabola. Rockets need a moment until their engine has done its work.</summary>
    private void Arc(Projectile p)
    {
        float t =
            p.Boost <= 0 ? p.Age
            : p.Age < p.Boost ? p.Age * p.Age / (2 * p.Boost)
            : p.Age - p.Boost / 2;
        p.Pos = Ballistics.Arc(p.Start, p.Throw, t);
        p.Velocity = p.Throw - new Vector3(0, G * t, 0);
        if (p.Age < p.Life)
            return;
        p.Pos = Wide(p.Aim, p.AimHeight);
        Impact(p);
    }

    /// <summary>Where a missile on a fixed course will be after some more seconds.</summary>
    public static Vector3 Future(Projectile p, float seconds)
    {
        float t = MathF.Min(p.Age + seconds, p.Life);
        Vector3 end = Wide(p.Aim, p.AimHeight),
            dir = Wide(Geo.Normalize(p.Aim - Flat(p.Start)));
        switch (p.Def.Projectile)
        {
            case ProjectileKind.Rod:
                return Vector3.Lerp(p.Start, end, t / p.Life);
            case ProjectileKind.Ballistic:
            {
                if (t <= p.Boost)
                    return Rise(p.Start, dir, t);
                Vector3 entry = end - dir * (EntryHeight * 0.4f) + new Vector3(0, EntryHeight, 0),
                    dive = (end - entry) / Projectile.DiveSeconds;
                float rest = p.Life - t;
                if (rest <= Projectile.DiveSeconds)
                    return end - dive * rest;
                float middle = p.Life - Projectile.DiveSeconds - p.Boost;
                return Curve(Rise(p.Start, dir, p.Boost), RiseSpeed(dir, p.Boost), entry, dive, middle, (t - p.Boost) / middle);
            }
            case ProjectileKind.Glider:
            {
                if (t <= p.Boost)
                    return Rise(p.Start, dir, t);
                float dist = Vector2.Distance(p.Aim, Flat(p.Start)),
                    level = MathF.Min(2600, dist * 0.45f),
                    high = p.AimHeight + GliderHeight;
                Vector3 joined = Wide(Flat(p.Start), high) + dir * level,
                    leave = end - dir * GliderHeight + new Vector3(0, GliderHeight, 0);
                float dive = GliderHeight * 1.41f / GliderSpeed,
                    glide = MathF.Max(0.01f, Vector3.Distance(joined, leave) / GliderSpeed),
                    first = p.Life - p.Boost - dive - glide,
                    rest = p.Life - t;
                if (rest <= dive)
                    return Vector3.Lerp(end, leave, rest / dive);
                if (rest <= dive + glide)
                    return Vector3.Lerp(leave, joined, (rest - dive) / glide);
                return Curve(Rise(p.Start, dir, p.Boost), RiseSpeed(dir, p.Boost), joined, dir * GliderSpeed, first, (t - p.Boost) / first);
            }
            default:
                return p.Pos + p.Velocity * seconds;
        }
    }

    /// <summary>A heavy rocket leaves slowly and becomes faster and faster while its tanks empty; after two seconds it tips over.</summary>
    private static Vector3 Rise(Vector3 from, Vector3 dir, float t)
    {
        float tip = MathF.Max(0, t - 2);
        return from + new Vector3(0, 7 * t * t + 1.5f * t * t * t, 0) + dir * (2 * tip * tip * tip);
    }

    private static Vector3 RiseSpeed(Vector3 dir, float t)
    {
        float tip = MathF.Max(0, t - 2);
        return new Vector3(0, 14 * t + 4.5f * t * t, 0) + dir * (6 * tip * tip);
    }

    /// <summary>Smooth curve between two places with the given speeds at both ends.</summary>
    private static Vector3 Curve(Vector3 a, Vector3 va, Vector3 b, Vector3 vb, float seconds, float s)
    {
        float s2 = s * s,
            s3 = s2 * s;
        return a * (2 * s3 - 3 * s2 + 1) + va * ((s3 - 2 * s2 + s) * seconds) + b * (3 * s2 - 2 * s3) + vb * ((s3 - s2) * seconds);
    }

    // ----- bombs ----------------------------------------------------------

    private void Fall(Projectile p)
    {
        var d = p.Def;
        var t = w.Get(p.Target);
        if (t != null)
        {
            p.Aim = t.Pos;
            p.AimHeight = t.Alt + (t.Def.IsBuilding ? t.Def.Height * (d.Glide > 0 ? 0.45f : 0.8f) : 0);
        }
        if (d.Glide > 0)
            Ballistics.Glide(ref p.Pos, ref p.Velocity, d, OverHills(p), World.Dt);
        else
        {
            Ballistics.Fall(ref p.Pos, ref p.Velocity, d.Drag, World.Dt);
            if (d.Turn > 0)
                Steer(p, d);
        }
        if (p.Age > p.Life)
        {
            p.Alive = false;
            return;
        }
        // the walls of a building stop it as well as the ground
        for (int k = 1; k <= 3; k++)
        {
            Vector3 at = Vector3.Lerp(p.Prev, p.Pos, k / 3f);
            Vector2 flat = Flat(at);
            float floor = GroundAt(flat);
            if (at.Y > floor + 110)
                continue;
            int on = w.Map.Inside(flat) ? w.Map.Occupant[w.Map.IndexOf(flat)] : 0;
            if (at.Y <= floor || (w.Get(on) is { } wall && at.Y < wall.Alt + wall.Def.Height * 0.9f))
            {
                p.Pos = at with { Y = MathF.Max(at.Y, floor) };
                Impact(p);
                return;
            }
        }
    }

    /// <summary>The goal of a bomb with wings or of a missile against the ground, raised while a hill is still in the way.</summary>
    private Vector3 OverHills(Projectile p)
    {
        Vector3 goal = Wide(p.Aim, p.AimHeight),
            way = goal - p.Pos;
        Vector2 dir = Geo.Normalize(Flat(way));
        float far = Flat(way).Length(),
            slope = way.Y / MathF.Max(far, 1),
            v = p.Velocity.Length(),
            room = Math.Clamp(p.Pos.Y - GroundAt(Flat(p.Pos)), 3, 14);
        for (int k = 1; k <= 4; k++)
        {
            float x = v * 0.45f * k;
            if (x < far - 60)
                slope = MathF.Max(slope, (GroundAt(Flat(p.Pos) + dir * x) + room - p.Pos.Y) / x);
        }
        return slope * far > way.Y + 1 ? p.Pos + Wide(dir * 100, slope * 100) : goal;
    }

    /// <summary>Fins push the computed point of impact towards the target.</summary>
    private void Steer(Projectile p, WeaponDef d)
    {
        float left = p.Pos.Y - p.AimHeight;
        if (left < 2)
            return;
        var (hit, seconds) = Ballistics.Impact(p.Pos, p.Velocity, d.Drag, p.AimHeight);
        Vector3 miss = Wide(p.Aim, p.AimHeight) - hit;
        float most = d.Turn * G;
        Vector3 push = miss * (2.6f / MathF.Max(0.12f, seconds * seconds));
        push.Y = 0;
        float size = push.Length();
        if (size > most)
            push *= most / size;
        p.Velocity += push * World.Dt;
    }

    // ----- guided missiles ------------------------------------------------

    private void Home(Projectile p)
    {
        var d = p.Def;
        var t = w.Get(p.Target);
        Vector3 goal = Wide(p.Aim, p.AimHeight),
            before = goal,
            drift = default;
        if (t != null)
        {
            goal = t.Center;
            before = new Vector3(t.PrevPos.X, t.PrevAlt + t.Def.Height * 0.5f, t.PrevPos.Y);
            drift = (goal - before) * World.TicksPerSecond;
            p.Aim = t.Pos;
            p.AimHeight = goal.Y;
        }
        bool air = t is { IsAirborne: true };
        float left = Vector3.Distance(goal, p.Pos);

        if (air && t!.Flight != null)
        {
            if (left < 1100)
            {
                t.ThreatTick = w.Tick;
                t.ThreatFrom = Flat(p.Pos);
            }
            if (left < 700 && !p.Flared && t.Def.Kind != EntityKind.Drone)
            {
                p.Flared = true;
                w.Events.Add(new SimEvent(SimEventKind.Flares, t.Owner, t.Id, t.Center, p.Pos, d.Id, 1));
            }
        }
        if (p.Missed && left < (air ? 420 : 60))
        {
            // follows a flare, or loses its target in the smoke
            p.Missed = false;
            p.Target = 0;
            p.Aim = Flat(goal) + w.Rng.InCircle(air ? 25 : 12);
            p.AimHeight = air ? goal.Y - 12 : GroundAt(p.Aim);
            if (t != null)
                t.IncomingDamage = MathF.Max(0, t.IncomingDamage - Expected(d, t, p.Damage));
            return;
        }

        // engine, then coasting
        float top = d.Speed + (p.Boost > 0 ? 60 : 0),
            push = d.Thrust > 0 ? d.Thrust : d.Speed / 1.1f;
        if (p.Age < p.Boost)
            p.Speed -= 2 * World.Dt;
        else if (!p.BurntOut)
        {
            p.Speed += push * World.Dt;
            p.BurntOut = p.Speed >= top;
        }
        else
            p.Speed -= (d.Drag > 0 ? d.Drag : 6e-5f) * p.Speed * p.Speed * World.Dt;

        // steers to the point where both will meet, as sharply as the fins allow
        Vector3 now = Vector3.Normalize(p.Velocity);
        if (p.Age > MathF.Max(p.Boost, 0.12f))
        {
            float time = left / MathF.Max(60, p.Speed - Vector3.Dot(drift, now)),
                turn =
                    (
                        d.Turn > 0 ? d.Turn
                        : air ? 42
                        : 20
                    )
                    * G
                    / MathF.Max(p.Speed, 40);
            Vector3 meet = goal + drift * MathF.Min(time, 3);
            if (!air && left > 150 && OverHills(p) is var over && over != Wide(p.Aim, p.AimHeight))
                meet = over;
            now = Ballistics.Turn(now, Vector3.Normalize(meet - p.Pos), turn * World.Dt);
        }
        p.Velocity = now * p.Speed;
        Vector3 next = p.Pos + p.Velocity * World.Dt;

        var (gap, when) = Ballistics.Closest(p.Pos, next, before, goal);
        float fuse =
            d.Fuse > 0 ? d.Fuse
            : air ? 5 + t!.Def.Radius * 0.6f
            : 1.5f + (t?.Def.IsBuilding == true ? 2 : 0);
        if (!air && t != null && gap <= 14 && Protects(t))
        {
            // a small charge meets the missile a few metres in front of the armour
            t.IncomingDamage = MathF.Max(0, t.IncomingDamage - Expected(d, t, p.Damage));
            p.Alive = false;
            w.Events.Add(new SimEvent(SimEventKind.Intercept, t.Owner, t.Id, t.Center, Vector3.Lerp(p.Pos, next, 0.5f), d.Id, 1));
            return;
        }
        if (gap <= fuse)
        {
            p.Pos = air ? Vector3.Lerp(p.Pos, next, when) : goal;
            Impact(p);
            return;
        }
        p.Pos = next;
        float ground = GroundAt(Flat(next));
        if (next.Y <= ground)
        {
            p.Pos.Y = ground;
            Impact(p);
        }
        else if (p.Age >= p.Life || (p.BurntOut && p.Speed < 70))
            Impact(p); // destroys itself
    }

    /// <summary>Active protection of a tank: stops one missile, then needs some seconds.</summary>
    private bool Protects(Entity t)
    {
        float seconds =
            t.Def.Protection > 0 ? t.Def.Protection
            : w.Players[t.Owner].Bonus(t.Def, "protection") > 1 ? 16
            : 0;
        if (seconds <= 0 || w.Tick < t.ShieldReadyAt || w.Tick < t.DisabledUntil)
            return false;
        t.ShieldReadyAt = w.Tick + (int)(seconds * World.TicksPerSecond);
        return true;
    }

    /// <summary>A small jet aeroplane without a pilot: hugs the ground, looks ahead, and dives at the end.</summary>
    private void Cruise(Projectile p)
    {
        var d = p.Def;
        var t = w.Get(p.Target);
        if (t != null)
        {
            p.Aim = t.Pos;
            p.AimHeight = t.Center.Y;
        }
        Vector3 goal = Wide(p.Aim, p.AimHeight);
        Vector2 at = Flat(p.Pos);
        float flat = Vector2.Distance(at, p.Aim);
        p.Speed = Geo.Approach(p.Speed, d.Speed, (p.Age < 3 ? 95 : 30) * World.Dt);
        Vector3 now = Vector3.Normalize(p.Velocity),
            want;
        if (flat > 300)
        {
            Vector2 way = Geo.Normalize(p.Aim - at);
            float reach = MathF.Max(p.Speed * 1.6f, 80),
                height = 0;
            for (int k = 0; k < 5; k++)
            {
                Vector2 there = at + way * (k * reach * 0.3f);
                height = MathF.Max(height, MathF.Max(GroundAt(there) + d.Height, w.Air.Roofs.At(there) + 12));
            }
            float climb = Math.Clamp((height - p.Pos.Y) / reach, -0.45f, 0.5f);
            // out of its box it climbs first and then levels out
            want = Vector3.Normalize(Wide(way, p.Age < 1.4f ? 0.7f : climb));
        }
        else
            want = Vector3.Normalize(goal - p.Pos);
        now = Ballistics.Turn(now, want, (d.Turn > 0 ? d.Turn : 9) * G / MathF.Max(p.Speed, 60) * World.Dt);
        p.Velocity = now * p.Speed;
        Vector3 next = p.Pos + p.Velocity * World.Dt;
        if (Ballistics.Closest(p.Pos, next, goal, goal).Distance < 5 || p.Age > p.Life)
        {
            p.Pos = goal;
            Impact(p);
            return;
        }
        p.Pos = next;
        float floor = GroundAt(Flat(next));
        if (next.Y > floor)
            return;
        if (flat < 60)
            Impact(p);
        else
            p.Pos.Y = floor + 2;
    }

    private void Swim(Projectile p)
    {
        if (w.Get(p.Target) is { } t)
            p.Aim = t.Pos;
        Vector2 at = Flat(p.Pos),
            way = p.Aim - at;
        float left = way.Length(),
            size = w.Get(p.Target)?.Def.Radius * 0.5f ?? 1;
        if (left <= p.Speed * World.Dt + size || p.Age > p.Life)
        {
            Impact(p);
            return;
        }
        Vector2 now = Geo.Normalize(Vector2.Lerp(Geo.Normalize(Flat(p.Velocity)), way / left, 0.12f));
        at += now * p.Speed * World.Dt;
        p.Velocity = Wide(now * p.Speed);
        p.Pos = Wide(at, Geo.Approach(p.Pos.Y, -1.6f, 6 * World.Dt));
    }

    /// <summary>An interceptor: out of its box, over in a curve while it is still slow, then onto the point where the two will meet.</summary>
    private void Hunt(Projectile p)
    {
        var d = p.Def;
        Projectile? prey = null;
        foreach (var o in w.Projectiles)
            if (o.Id == p.TargetProjectile && o.Alive)
            {
                prey = o;
                break;
            }
        if (prey == null || p.Age > p.Life)
        {
            GiveUp(p, prey);
            return;
        }
        p.Speed = MathF.Min(d.Speed, p.Speed + (d.Thrust > 0 ? d.Thrust : 420) * World.Dt);
        // looks for the moment at which it can be where the target will be
        float time = 0;
        Vector3 meet = prey.Pos;
        for (int i = 0; i < 4; i++)
        {
            float mean = (p.Speed + MathF.Min(d.Speed, p.Speed + 420 * time)) / 2;
            time = MathF.Min(9, Vector3.Distance(meet, p.Pos) / MathF.Max(mean, 60));
            meet = Future(prey, time);
        }
        Vector3 now = Vector3.Normalize(p.Velocity);
        if (p.Age > (d.Projectile == ProjectileKind.Interceptor ? 0.35f : 0.15f))
            now = Ballistics.Turn(now, Vector3.Normalize(meet - p.Pos), 75 * G / MathF.Max(p.Speed, 120) * World.Dt);
        p.Velocity = now * p.Speed;
        Vector3 next = p.Pos + p.Velocity * World.Dt;
        var (gap, when) = Ballistics.Closest(p.Pos, next, prey.Prev, prey.Pos);
        p.Closest = MathF.Min(p.Closest, gap);
        if (gap > 34)
        {
            p.Pos = next;
            // flown past: the two are moving apart again
            if (p.Closest < 400 && gap > p.Closest + 500)
                GiveUp(p, prey);
            return;
        }
        p.Alive = false;
        prey.Hunters--;
        Meet(d, p.Owner, p.Source, p.Start, prey, Vector3.Lerp(prey.Prev, prey.Pos, when));
    }

    /// <summary>The moment in which an interceptor reaches its target: destroyed or missed.</summary>
    private void Meet(WeaponDef d, int owner, int source, Vector3 from, Projectile prey, Vector3 at)
    {
        bool stopped = w.Rng.Chance(d.InterceptChance * (1 - prey.Def.Evasion));
        w.Events.Add(new SimEvent(SimEventKind.Intercept, owner, source, from, at, prey.Def.Id, stopped ? 1 : 0));
        if (!stopped)
            return;
        prey.Alive = false;
        if (w.Get(prey.Target) is { } t)
            t.IncomingDamage = MathF.Max(0, t.IncomingDamage - prey.Damage);
        w.Players[owner].Stats.MissilesStopped++;
        if (prey.Def.Projectile == ProjectileKind.Ballistic)
        {
            w.Notice(owner, "missile_stopped", Flat(prey.Pos), $"{prey.Def.Name}, {Vector2.Distance(Flat(prey.Pos), prey.Aim):0} m before its target");
            w.Notice(prey.Owner, "missile_lost", Flat(prey.Pos), prey.Def.Name);
        }
    }

    private void GiveUp(Projectile p, Projectile? prey)
    {
        p.Alive = false;
        if (prey != null)
            prey.Hunters--;
        w.Events.Add(new SimEvent(SimEventKind.Explosion, p.Owner, 0, p.Pos, p.Pos, "airburst", 1.5f));
    }

    // ----- impact ---------------------------------------------------------

    private void Impact(Projectile p)
    {
        if (p.Def.Delay > 0)
        {
            // drills through the roof or into the ground first
            p.Buried = true;
            p.Age = 0;
            p.Life = p.Def.Delay;
            w.Events.Add(new SimEvent(SimEventKind.Explosion, p.Owner, 0, p.Pos, p.Velocity, "dig", 3));
            return;
        }
        Explode(p);
    }

    private void Explode(Projectile p)
    {
        p.Alive = false;
        var t = w.Get(p.Target);
        if (t != null)
            t.IncomingDamage = MathF.Max(0, t.IncomingDamage - Expected(p.Def, t, p.Damage));
        Vector2 at = Flat(p.Pos);
        bool direct = t != null && t.GapTo(at) < 2.5f + p.Def.Fuse && (!t.IsAirborne || MathF.Abs(p.Pos.Y - t.Center.Y) < 9 + t.Def.Radius);
        if (!direct)
            t = p.Pos.Y - GroundAt(at) > 60 ? null : Struck(p.Def, at);
        Detonate(p.Def, at, p.Pos.Y, p.Owner, p.Source, t, p.Damage);
    }

    /// <summary>Whatever stands exactly where an unguided round came down.</summary>
    private Entity? Struck(WeaponDef d, Vector2 at)
    {
        Entity? best = null;
        float near = 1.2f;
        foreach (var e in w.Grid.Near(at, 8))
        {
            if (!e.Alive || e.Contained || !CombatSystem.CanHit(d, e))
                continue;
            float gap = e.GapTo(at);
            if (gap < near)
            {
                near = gap;
                best = e;
            }
        }
        return best;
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
            w.Damage(
                direct,
                d.Ends(direct.Def) ? MathF.Max(damage, direct.MaxHealth * 2 / w.DamageFactor(d.Damage, direct.Def.Armor)) : damage,
                d.Damage,
                owner,
                source
            );
        // whoever fires far beyond the horizon sees where it lands
        if (d.Splash >= 9 && !w.Players[owner].IsNeutral)
            w.Vision.RevealArea(owner, at, 70 + d.Splash * 2.5f, 6);
        if (d.Splash > 0)
            w.Blast(at, height, d.Splash, damage, d.Damage, owner, source, direct?.Id ?? 0, d.Splash >= 9);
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
        if (d.Crater > 0 && direct is not { IsAirborne: true } && height - w.Map.SurfaceAt(w.Map.Clamp(at)) < 14)
        {
            float wide = MathF.Max(5, MathF.Min(d.Crater * 3.6f, d.Splash));
            if (w.Map.Crater(at, wide, d.Crater))
                w.Events.Add(new SimEvent(SimEventKind.Crater, owner, 0, new Vector3(at.X, 0, at.Y), default, d.Effect, wide));
        }
        // raw materials burn and scatter too
        if (damage >= 200)
            foreach (var f in w.Map.Fields)
                if (f.Amount > 0 && Vector2.Distance(f.Pos, at) < d.Splash + 12)
                    f.Amount = MathF.Max(0, f.Amount - damage * (nuclear ? 6 : 3));
        if (nuclear)
            w.Politics.OnNuclear(owner, at, MathF.Min(1.4f, d.Splash / 146));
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
