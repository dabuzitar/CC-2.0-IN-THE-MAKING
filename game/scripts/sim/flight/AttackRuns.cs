using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// How aircraft attack. Every attack on the ground is a run: a turn onto the course, a straight line, the release at the
/// computed point, straight on over the target and away. Air combat is a chase with missiles and guns.
/// </summary>
public sealed class AttackRuns(World w, Autopilot pilot)
{
    /// <summary>Metres that the planned path goes on behind the target.</summary>
    private const float Beyond = 900;

    private static bool Agile(Entity e) => e.Def.Flight!.MaxG > 4;

    private static bool IsGun(WeaponDef d) => d.Projectile is ProjectileKind.Bullet or ProjectileKind.Rocket;

    private static bool IsBomb(WeaponDef d) => d.Projectile == ProjectileKind.Bomb;

    // ----- choosing the weapon --------------------------------------------

    /// <summary>Is anything loaded that could hurt this target?</summary>
    public bool HasRounds(Entity e, AirPart a, Entity? t) => a.DropsLeft > 0 || Choose(e, a, t) != null;

    private WeaponState? Choose(Entity e, AirPart a, Entity? t)
    {
        if (a.StrikeWeapon != null)
            return a.StrikeWeapon.HasAmmo ? a.StrikeWeapon : null;
        WeaponState? best = null;
        float most = 0;
        foreach (var s in e.Weapons)
        {
            if (s.Mount.Ammo == 0 || !s.HasAmmo)
                continue;
            if (t == null ? !s.Def.HitsGround || s.Def.Projectile == ProjectileKind.Bullet : !CombatSystem.CanHit(s.Def, t) || !Worthwhile(s.Def, t))
                continue;
            float worth = s.Def.Power * s.Def.Burst * (t == null ? 1 : w.DamageFactor(s.Def.Damage, t.Def.Armor));
            if (worth > most)
            {
                most = worth;
                best = s;
            }
        }
        return best;
    }

    /// <summary>Nobody flies circles above air-defence guns to scratch a building with a cannon.</summary>
    private bool Worthwhile(WeaponDef d, Entity t) => t.IsAirborne || w.DamageFactor(d.Damage, t.Def.Armor) >= 0.3f || t.HealthShare < 0.08f;

    // ----- planning -------------------------------------------------------

    private float SpeedFor(Entity e, WeaponDef d) =>
        IsGun(d) ? MathF.Min(e.Def.Speed, 190)
        : IsBomb(d) && Agile(e) ? MathF.Min(e.Def.Speed * 1.1f, e.Def.Flight!.Limit * 0.94f)
        : e.Def.Speed;

    private float HeightFor(Entity e, WeaponDef d) => IsGun(d) ? 190 : e.Def.Altitude;

    private static bool IsMissile(WeaponDef d) => !IsGun(d) && !IsBomb(d);

    /// <summary>Metres before the target at which the weapon leaves the aircraft.</summary>
    private float ReleaseAt(Entity e, WeaponDef d, float speed, Vector2 aim)
    {
        if (IsGun(d))
            return w.Combat.RangeOf(e, d) * 0.88f;
        // a missile finds its way from anywhere, the aircraft only has to point at the target
        if (IsMissile(d))
            return MathF.Min(w.Combat.RangeOf(e, d) * 0.88f, MathF.Max(500, Vector2.Distance(e.Pos, aim) * 0.4f));
        float thrown = Ballistics.Impact(new Vector3(0, HeightFor(e, d), 0), new Vector3(speed, 0, 0) + Ballistics.Push, d.Drag, 0).Point.X;
        return d.Glide > 0 ? MathF.Max(thrown, MathF.Min(d.Range * 0.85f, Vector2.Distance(e.Pos, aim) * 0.5f)) : thrown;
    }

    private static readonly float[] Paces = [1, 0.82f, 0.68f, 0.56f];

    /// <summary>Finds the quickest way onto a straight line towards the target.</summary>
    /// <param name="to">Set for a row of bombs: the run then follows this line, in one direction or the other.</param>
    private void Plan(Entity e, AirPart a, Vector2 aim, Vector2? to)
    {
        var d = a.Attack!.Def;
        var frame = e.Def.Flight!;
        float full = SpeedFor(e, d) * pilot.Haste(e),
            slowest = FlightModel.StallSpeed(frame, e.Flight!.Mass) * 1.5f,
            load = Agile(e) ? 5.2f : frame.MaxG * 0.82f,
            best = float.MaxValue,
            direct = Geo.Angle(aim - e.Pos);
        a.Path = null;
        a.RowLength = to is { } far ? Vector2.Distance(aim, far) : 0;
        int ways = to != null ? 2 : 9;
        foreach (float pace in Paces)
        {
            float speed = full * pace;
            if (pace < 1 && speed < slowest)
                break;
            float run =
                    ReleaseAt(e, d, speed, aim)
                    + speed
                        * (
                            IsMissile(d) ? 1
                            : Agile(e) ? 2.4f
                            : 6
                        ),
                first = FlightModel.TurnRadius(MathF.Max(MathF.Min(speed, e.Speed * 1.2f), FlightModel.CornerSpeed(frame, e.Flight.Mass) * 0.8f), load),
                last = FlightModel.TurnRadius(speed, load);
            for (int k = 0; k < ways; k++)
            {
                Vector2 start = aim;
                float course;
                if (to is { } end)
                {
                    course = Geo.Angle(end - aim) + k * MathF.PI;
                    start = k == 0 ? aim : end;
                }
                else
                    course = direct + (k + 1) / 2 * (k % 2 == 0 ? -0.38f : 0.38f);
                var path = FlightPath.Between(e.Pos, e.Facing, first, start - Geo.Dir(course) * run, course, last, run + Beyond);
                // straight in and fast is best; a way round costs time and shows the aircraft to more guns
                float cost = (path.Length + k * 40) / speed + (1 - pace) * 14;
                if (cost >= best)
                    continue;
                best = cost;
                a.Path = path;
                a.Pace = pace;
                a.Course = Geo.Wrap(course);
                a.Aim = start;
            }
        }
        a.Leg = Leg.Transit;
    }

    // ----- the run --------------------------------------------------------

    /// <summary>One step of an attack on the ground.</summary>
    /// <returns>False when nothing is left to attack with.</returns>
    public bool Attack(Entity e, AirPart a, Entity? t, Vector2 point, Vector2? to = null)
    {
        if (a.Leg == Leg.Break)
        {
            if (Leave(e, a))
                return true;
            a.Leg = Leg.None;
        }
        if (a.Leg == Leg.None)
        {
            a.Attack = Choose(e, a, t);
            if (a.Attack == null)
                return false;
            a.DropsLeft = 0;
            Plan(e, a, Ahead(e, t, point, 3), to);
        }

        var d = a.Attack!.Def;
        float speed = SpeedFor(e, d) * a.Pace;
        if (a.Leg == Leg.Transit)
        {
            float left = a.Path!.Left - Beyond,
                run = ReleaseAt(e, d, e.Speed, a.Aim) + e.Speed * 2;
            // a target that has moved on, or a missile that forced a turn, needs a new plan
            bool moved = to == null && Vector2.Distance(Ahead(e, t, point, 3), a.Aim) > 70,
                off = Vector2.Distance(a.Path.At(a.Path.Flown).Pos, e.Pos) > 260;
            if ((moved || off) && (w.Tick + e.Id) % 12 == 0)
            {
                a.Leg = Leg.None;
                left = float.MaxValue;
            }
            pilot.Follow(e, a.Path, HeightFor(e, d), speed, Agile(e));
            if (left < run && MathF.Abs(Geo.Wrap(a.Course - e.Facing)) < 0.3f || IsMissile(d) && InSight(e, d, a.Aim))
                a.Leg = Leg.RunIn;
            else if (left < 0)
                a.Leg = Leg.None;
            return true;
        }

        Vector2 aim = to == null ? point : a.Aim;
        if (IsGun(d))
            Strafe(e, a, t, point, speed);
        else if (IsBomb(d))
            Bomb(e, a, t, aim, to, speed);
        else
            Launch(e, a, t, point, speed);
        return true;
    }

    /// <summary>Within reach of a missile and in front of the aircraft.</summary>
    private bool InSight(Entity e, WeaponDef d, Vector2 aim) =>
        Vector2.Distance(e.Pos, aim) < w.Combat.RangeOf(e, d) * 0.88f && MathF.Abs(Geo.Wrap(Geo.Angle(aim - e.Pos) - e.Facing)) < 0.35f;

    /// <summary>Where a moving target will be after some seconds.</summary>
    private static Vector2 Ahead(Entity e, Entity? t, Vector2 point, float most)
    {
        if (t == null || t.Def.IsBuilding || t.Speed < 0.5f)
            return t?.Pos ?? point;
        float time = MathF.Min(most, Vector2.Distance(t.Pos, e.Pos) / MathF.Max(e.Speed, 60));
        return t.Pos + t.Forward * (t.Speed * time);
    }

    private static Vector3 Velocity(Entity e)
    {
        float c = MathF.Cos(e.Flight!.Climb) * e.Speed;
        return new Vector3(e.Forward.X * c, MathF.Sin(e.Flight.Climb) * e.Speed, e.Forward.Y * c);
    }

    /// <summary>Level run. The bombs fall when the computed point of impact reaches the target.</summary>
    private void Bomb(Entity e, AirPart a, Entity? t, Vector2 point, Vector2? to, float speed)
    {
        var s = a.Attack!;
        var from = new Vector3(e.Pos.X, e.Alt - 1.5f, e.Pos.Y);
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(point)), 0);
        var (hit, seconds) = Ballistics.Impact(from, Velocity(e) + Ballistics.Push, s.Def.Drag, ground);
        Vector2 aim = t is { Def.IsBuilding: false } ? t.Pos + t.Forward * (t.Speed * seconds) : point,
            miss = aim - new Vector2(hit.X, hit.Z);
        float along = Vector2.Dot(miss, e.Forward),
            across = MathF.Abs(miss.X * e.Forward.Y - miss.Y * e.Forward.X);
        // a bomb with wings may be released much earlier: it glides the rest of the way
        float early = s.Def.Glide > 0 ? MathF.Max(40, s.Def.Range * 0.85f - Vector2.Distance(e.Pos, new Vector2(hit.X, hit.Z)))
            : s.Def.Turn > 0 ? 40
            : 0,
            over = s.Def.Glide > 0 ? 0 : seconds + 1.4f;

        bool row = to != null;
        float gap = row ? 1 : DropGap(e, s.Def);
        if (row && a.DropsLeft == 0)
            gap = a.RowLength / MathF.Max(1, s.Mount.Ammo - 1) / e.Speed;
        int rounds = row ? s.Ammo : Math.Min(s.Ammo, Salvo(a, s, t));
        // the middle of the stick should lie on the target
        float half = row || s.Def.Turn > 0 ? 0 : (rounds - 1) * 0.5f * gap * e.Speed;

        pilot.Steady(
            e,
            a.DropsLeft > 0 || row ? e.Pos + Geo.Dir(a.Course) * 900 + Across(e, a, point) : aim,
            a.DropsLeft > 0 ? e.Alt : ground + HeightFor(e, s.Def),
            speed,
            Agile(e),
            row ? 2 : 0
        );
        if (a.DropsLeft > 0)
        {
            a.DropTimer -= World.Dt;
            while (a.DropsLeft > 0 && a.DropTimer <= 0)
                Release(e, a, s, t, aim);
            if (a.DropsLeft == 0)
                Finish(a, over, Agile(e) ? 5 : 9);
            return;
        }
        if (along > half + early)
            return;
        if (
            across
                > (
                    s.Def.Glide > 0 ? 400
                    : s.Def.Turn > 0 ? 160
                    : MathF.Max(45, s.Def.Splash * 0.4f)
                )
            || along < -150
        )
        {
            Finish(a, 1.5f, 4); // not lined up: go round again
            return;
        }
        a.DropsLeft = a.Salvo = rounds;
        a.RowGap = gap;
        a.DropTimer = 0;
        Release(e, a, s, t, aim);
        if (a.DropsLeft == 0)
            Finish(a, over, Agile(e) ? 5 : 9);
    }

    /// <summary>Correction that brings the aircraft back onto the line of its run.</summary>
    private static Vector2 Across(Entity e, AirPart a, Vector2 point)
    {
        Vector2 dir = Geo.Dir(a.Course),
            side = new(-dir.Y, dir.X);
        return side * Vector2.Dot(point - e.Pos, side);
    }

    /// <summary>Seconds between two bombs of one salvo.</summary>
    private static float DropGap(Entity e, WeaponDef d) => d.Turn > 0 ? 0.3f : 0.16f;

    /// <summary>A strike drops its whole load in one run; other bombs only as many as the target needs.</summary>
    private int Salvo(AirPart a, WeaponState s, Entity? t)
    {
        if (a.StrikeWeapon != null || t == null)
            return s.Ammo;
        float need = t.Health / MathF.Max(1, s.Def.Power * w.DamageFactor(s.Def.Damage, t.Def.Armor));
        return Math.Clamp((int)MathF.Ceiling(need), 1, 4);
    }

    private void Release(Entity e, AirPart a, WeaponState s, Entity? t, Vector2 aim)
    {
        float late = -a.DropTimer; // several bombs can fall within one step
        a.DropsLeft--;
        a.DropTimer += a.RowGap;
        s.Ammo--;
        e.Flight!.Mass = MathF.Max(e.Def.Flight!.Mass, e.Flight.Mass - s.Def.Mass);
        e.Flight.Stores *= 0.6f;
        if (e.Def.Stealth)
            e.Exposure += 270f / Math.Max(1, a.Salvo); // the bomb bay is open for a moment
        // when the bombs before it are enough, the next one takes something else close by
        if (s.Def.Turn > 0 && (t == null || t.IncomingDamage > t.Health * 1.1f) && Another(e, s.Def, aim, MathF.Max(a.Spread, 60)) is { } other)
        {
            t = other;
            aim = other.Pos;
        }
        w.Shots.Drop(e, s.Def, s.Def.Turn > 0 ? t : null, aim, Velocity(e), late);
    }

    /// <summary>The nearest known enemy around a point that the bombs in the air will not destroy yet.</summary>
    public Entity? Another(Entity e, WeaponDef d, Vector2 at, float reach)
    {
        Entity? best = null;
        float dist = float.MaxValue;
        var known = w.Players[e.Owner].Known;
        foreach (var o in w.Grid.Near(at, reach))
        {
            if (!o.Alive || o.IsAirborne || !w.Hostile(e, o) || !CombatSystem.CanHit(d, o) || o.IncomingDamage > o.Health)
                continue;
            if (!o.Def.IsBuilding && (o.Speed > 4 || o.Def.Kind == EntityKind.Infantry) || !known.ContainsKey(o.Id) && !w.Vision.CanSee(e.Owner, o))
                continue;
            float gap = Vector2.Distance(o.Pos, at) + (o.Def.IsBuilding ? 0 : 40);
            if (gap < dist)
            {
                dist = gap;
                best = o;
            }
        }
        return best;
    }

    /// <summary>Guided missiles: one after the other as soon as they reach.</summary>
    private void Launch(Entity e, AirPart a, Entity? t, Vector2 point, float speed)
    {
        var s = a.Attack!;
        Vector2 aim = t?.Pos ?? point;
        pilot.Head(e, aim, HeightFor(e, s.Def), speed);
        float dist = Vector2.Distance(e.Pos, aim),
            off = MathF.Abs(Geo.Wrap(Geo.Angle(aim - e.Pos) - e.Facing));
        if (a.DropsLeft > 0)
        {
            if ((a.DropTimer -= World.Dt) > 0)
                return;
        }
        else
        {
            if (dist > w.Combat.RangeOf(e, s.Def) * 0.9f || off > 0.35f)
            {
                if (dist < 160)
                    Finish(a, 0.5f, 4);
                return;
            }
            a.DropsLeft = a.Salvo = a.StrikeWeapon != null ? s.Ammo : Math.Min(s.Ammo, 2);
        }
        a.DropsLeft--;
        a.DropTimer = 0.45f;
        s.Ammo--;
        e.Flight!.Mass = MathF.Max(e.Def.Flight!.Mass, e.Flight.Mass - s.Def.Mass);
        e.Flight.Stores *= 0.6f;
        if (e.Def.Stealth)
            e.Exposure += 270f / Math.Max(1, a.Salvo);
        // a target that is already as good as gone: the next missile takes something close by
        if (a.StrikeWeapon != null && t != null && t.IncomingDamage > t.Health * 1.1f && Another(e, s.Def, aim, MathF.Max(a.Spread, 60)) is { } other)
        {
            t = other;
            aim = other.Pos;
        }
        w.Shots.Fire(e, s.Def, t, aim, e.Pos, e.Facing);
        if (a.DropsLeft == 0)
            Finish(a, 0, Agile(e) ? 5 : 10);
    }

    /// <summary>A shallow dive with guns or rockets, then a hard pull upwards before the ground comes.</summary>
    private void Strafe(Entity e, AirPart a, Entity? t, Vector2 point, float speed)
    {
        var s = a.Attack!;
        Vector2 aim = Ahead(e, t, point, 1.2f);
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(aim)), 0),
            dist = Vector2.Distance(e.Pos, aim),
            range = w.Combat.RangeOf(e, s.Def),
            off = MathF.Abs(Geo.Wrap(Geo.Angle(aim - e.Pos) - e.Facing));
        if (dist > range * 1.7f)
            pilot.Head(e, aim, HeightFor(e, s.Def), speed);
        else
            pilot.Aim(e, new Vector3(aim.X, ground + 1, aim.Y), speed, false);
        if (dist < range && off < 0.09f && (s.BurstLeft > 0 || s.HasAmmo))
        {
            // the hits walk through the target along the direction of flight
            float walk = s.Def.Burst > 1 ? (0.5f - s.BurstLeft / (float)s.Def.Burst) * 34 : 0;
            Vector2 spot = aim + e.Forward * walk;
            bool on = t == null || t.GapTo(spot) < 2.5f;
            w.Combat.TryFire(e, s, on ? t : null, w.Map.Clamp(on ? aim : spot), e.Pos);
        }
        if (dist < 230 || e.Alt < ground + 42 || (dist < range && off > 0.5f))
        {
            s.BurstLeft = 0;
            Finish(a, 0.6f, 5);
        }
    }

    private static void Finish(AirPart a, float straightOn, float away)
    {
        a.Leg = Leg.Break;
        a.DropsLeft = 0;
        a.StraightOn = straightOn;
        a.Timer = away;
        a.Hurry = straightOn + 16;
    }

    /// <summary>Straight on over the target, then a hard turn for home with everything the engines give.</summary>
    private bool Leave(Entity e, AirPart a)
    {
        if ((a.StraightOn -= World.Dt) > 0)
        {
            pilot.Head(e, e.Pos + Geo.Dir(a.Course) * 900, e.Def.Altitude, Escape(e), true, 3);
            return true;
        }
        if ((a.Timer -= World.Dt) <= 0)
            return false;
        Vector2 home = w.Get(a.BaseId)?.Pos ?? w.Players[e.Owner].Home;
        pilot.Head(e, home, e.Def.Altitude, Escape(e), true, Agile(e) ? 7.8f : 0);
        return MathF.Abs(Geo.Wrap(Geo.Angle(home - e.Pos) - e.Facing)) > 0.25f;
    }

    /// <summary>Speed for getting away: beyond the speed of sound if the engines have an afterburner.</summary>
    public static float Escape(Entity e) => e.Def.Flight!.Burner > 0 ? e.Def.Flight.Limit * 0.96f : MathF.Min(e.Def.Speed * 1.15f, e.Def.Flight.Limit);

    // ----- air combat -----------------------------------------------------

    /// <summary>Chases another aircraft. Returns false without missiles or shells for it.</summary>
    public bool Duel(Entity e, AirPart a, Entity t)
    {
        var d = e.Def.Flight!;
        Vector3 there = t.Center,
            here = new(e.Pos.X, e.Alt, e.Pos.Y);
        Vector3 speed = t.Flight != null && t.Def.Move != MoveClass.Hover ? Velocity(t) : new Vector3(t.Flight?.Velocity.X ?? 0, 0, t.Flight?.Velocity.Y ?? 0);
        float dist = Vector3.Distance(there, here),
            time = MathF.Min(4, dist / MathF.Max(e.Speed, 100));
        Vector3 meet = there + speed * time;
        float off = MathF.Abs(Geo.Wrap(Geo.Angle(new Vector2(there.X, there.Z) - e.Pos) - e.Facing));
        bool armed = false;
        foreach (var s in e.Weapons)
        {
            if (!CombatSystem.CanHit(s.Def, t) || (!s.HasAmmo && s.BurstLeft == 0))
                continue;
            armed = true;
            bool gun = s.Def.Projectile == ProjectileKind.Bullet;
            if (dist > w.Combat.RangeOf(e, s.Def) || off > (gun ? 0.1f : 0.6f) || (!gun && (dist < 180 || t.IncomingDamage > t.Health * 1.2f)))
                continue;
            w.Combat.TryFire(e, s, t, t.Pos, e.Pos);
        }
        if (!armed)
            return false;
        float corner = FlightModel.CornerSpeed(d, e.Flight!.Mass);
        float want =
            off > 0.7f ? corner * 1.1f
            : dist > 1400 ? Escape(e)
            : MathF.Max(corner * 1.15f, t.Speed + 25);
        // too close and nose to nose: straight past, then round again
        if (dist < 260 && Vector2.Dot(e.Forward, t.Forward) < 0)
            pilot.Head(e, e.Pos + e.Forward * 900, e.Def.Altitude, want, true);
        else
            pilot.Aim(e, meet with { Y = MathF.Max(meet.Y, w.Map.SurfaceAt(w.Map.Clamp(new Vector2(meet.X, meet.Z))) + 45) }, want, true, 1.7f);
        return true;
    }

    /// <summary>Hard turn across the path of a missile.</summary>
    public void Evade(Entity e, AirPart a) =>
        pilot.Head(
            e,
            e.Pos + Geo.Rotate(e.Forward, a.DodgeSide * 1.5f) * 900,
            e.Def.Altitude * 0.8f,
            FlightModel.CornerSpeed(e.Def.Flight!, e.Flight!.Mass) * 1.25f,
            true
        );
}
