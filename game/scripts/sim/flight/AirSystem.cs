using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// The life of an aircraft that needs a runway: stand, taxiway, take-off run, mission, landing pattern, roll-out, rearming.
/// In the air every movement goes through <see cref="FlightModel"/>.
/// </summary>
public sealed class AirSystem
{
    private const float TaxiSpeed = 19,
        PatrolSeconds = 150,
        Glide = 0.087f; // slope of the approach, 5 degrees

    private readonly World w;
    public readonly Airfields Fields;
    public readonly Autopilot Pilot;
    public readonly Skyline Roofs;
    private readonly AttackRuns _runs;

    public AirSystem(World world)
    {
        w = world;
        Fields = new Airfields(world);
        Roofs = new Skyline(world);
        Pilot = new Autopilot(world, Roofs);
        _runs = new AttackRuns(world, Pilot);
    }

    // ----- orders ---------------------------------------------------------

    private static bool Flies(OrderKind k) =>
        k is OrderKind.Move or OrderKind.AttackMove or OrderKind.Attack or OrderKind.AttackGround or OrderKind.Strike or OrderKind.Guard;

    /// <summary>Parked, repaired enough and fully armed.</summary>
    public static bool Ready(Entity e) =>
        e.Air is { Phase: AirPhase.Parked, Rearm: <= 0 } && e.HealthShare > 0.35f && e.Weapons.All(s => s.Mount.Ammo == 0 || s.Ammo == s.Mount.Ammo);

    public void OnOrder(Entity e, Order o)
    {
        var a = e.Air!;
        a.Leg = Leg.None;
        a.Path = null;
        a.Home = Homeward.Inbound;
        a.Timer = 0;
        a.DropsLeft = 0;
        a.Dodges = 0;
        if (o.Kind != OrderKind.Strike && a.Phase == AirPhase.Parked)
            Unload(e, a);
        if (o.Kind is OrderKind.Idle or OrderKind.Hold or OrderKind.ReturnToBase && e.Flying)
            e.Order = new Order(OrderKind.ReturnToBase);
    }

    /// <summary>Takes the load of a strike off the aircraft. Rounds that come back are paid back.</summary>
    private void Unload(Entity e, AirPart a)
    {
        if (a.StrikeWeapon is { Ammo: > 0 } left && w.Data.Strikes.TryGetValue(a.Loadout, out var s))
            w.Players[e.Owner].Money += s.Cost * left.Ammo;
        a.StrikeWeapon = null;
        a.Loadout = "";
    }

    private static void GoHome(Entity e)
    {
        e.Order = new Order(OrderKind.ReturnToBase);
        e.Target = 0;
        e.Air!.Path = null;
        e.Air.Leg = Leg.None;
    }

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        Roofs.Update();
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Air == null)
                continue;
            var a = e.Air;
            if (w.Tick < e.DisabledUntil)
            {
                Powerless(e);
                continue;
            }
            w.Combat.Cool(e);
            var b = w.Get(a.BaseId);
            switch (a.Phase)
            {
                case AirPhase.Parked:
                    Stand(e, a, b);
                    break;
                case AirPhase.Taxi:
                    Taxi(e, a, b);
                    break;
                case AirPhase.TakeOff:
                    TakeOff(e, a, b);
                    break;
                case AirPhase.Flying:
                    a.Airtime += World.Dt;
                    a.Hurry -= World.Dt;
                    if (!Dodge(e, a))
                        Mission(e, a, b);
                    break;
                case AirPhase.Approach:
                    a.Airtime += World.Dt;
                    Approach(e, a, b);
                    break;
                case AirPhase.Landing:
                    Land(e, a, b);
                    break;
                case AirPhase.TaxiIn:
                    TaxiIn(e, a, b);
                    break;
            }
            e.Turret = e.Facing;
            if (e.Flying)
                Airborne(e);
        }
    }

    /// <summary>Checks the ground and the sound barrier.</summary>
    private void Airborne(Entity e)
    {
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), 0),
            mach = e.Speed / Atmosphere.Sound(e.Alt);
        if (e.Air!.Phase is AirPhase.Flying or AirPhase.Approach && e.Alt < ground + 4)
            e.Alt = ground + 4;
        var f = e.Flight!;
        if (!f.Supersonic && mach >= 1)
        {
            f.Supersonic = true;
            w.Events.Add(new SimEvent(SimEventKind.SonicBoom, e.Owner, e.Id, e.Center, new Vector3(e.Forward.X, f.Climb, e.Forward.Y), e.Def.Id, mach));
        }
        else if (f.Supersonic && mach < 0.97f)
            f.Supersonic = false;
    }

    /// <summary>Engines and controls are dead: a glide without thrust, and the ground is not far away.</summary>
    private void Powerless(Entity e)
    {
        if (!e.Flying)
            return;
        var f = e.Flight!;
        f.Rockets = 0;
        FlightModel.Step(e, e.Def.Flight!, new Stick(0, -3, 40), World.Dt);
        if (e.Alt < MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), 0) + 2)
            w.Kill(e);
    }

    // ----- on the ground --------------------------------------------------

    private void Stand(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        e.Flying = false;
        e.Pos += (Airfields.StandOf(e, b) - e.Pos) * 0.15f;
        e.Facing = Geo.TurnTowards(e.Facing, b.Facing - MathF.PI / 2, 1.3f * World.Dt);
        e.Alt = Airfields.Of(b).Alt;
        e.Speed = 0;
        if (a.Rearm > 0)
            a.Rearm -= World.Dt * (w.Players[e.Owner].LowPower ? 0.5f : 1);
        else
            foreach (var s in e.Weapons)
                s.Ammo = s.Mount.Ammo;
        if (e.HealthShare < 1)
            e.Health = MathF.Min(e.MaxHealth, e.Health + e.MaxHealth * 0.03f * World.Dt);

        if (!Flies(e.Order.Kind) || a.Rearm > 0 || w.Tick < b.TaxiFreeAt || w.Tick < b.DisabledUntil)
            return;
        b.TaxiFreeAt = w.Tick + 24;
        LoadWeapons(e, a);
        a.Phase = AirPhase.Taxi;
        a.Corner = 0;
    }

    /// <summary>Weapons make an aircraft heavier; what hangs outside also slows it down.</summary>
    private static void LoadWeapons(Entity e, AirPart a)
    {
        var f = e.Flight!;
        float mass = 0,
            area = 0;
        foreach (var s in a.StrikeWeapon != null ? [a.StrikeWeapon] : e.Weapons)
            if (s.Mount.Ammo > 0 && s.Def.Mass > 0)
            {
                mass += s.Ammo * s.Def.Mass;
                area += s.Ammo * 0.05f * MathF.Pow(s.Def.Mass / 230, 0.67f);
            }
        f.Mass = e.Def.Flight!.Mass + MathF.Min(mass, e.Def.Flight.Payload);
        f.Stores = e.Def.Stealth || e.Def.Stands > 1 ? 0 : MathF.Min(area, 0.4f); // stealth jets and bombers carry everything inside
    }

    /// <summary>Rolls to a point like a vehicle. True when it is there.</summary>
    private bool Roll(Entity e, Vector2 to, float speed, float close)
    {
        Vector2 d = to - e.Pos;
        float left = d.Length(),
            off = Geo.Wrap(Geo.Angle(d) - e.Facing);
        if (left < close)
            return true;
        e.Facing = Geo.Wrap(e.Facing + Math.Clamp(off * 3, -1.15f, 1.15f) * World.Dt);
        speed *= MathF.Max(0.22f, MathF.Cos(MathF.Min(MathF.Abs(off), 1.5f)));
        speed = MathF.Min(speed, 5 + left * 0.8f);
        if (Blocked(e))
            speed = 0;
        e.Speed = Geo.Approach(e.Speed, speed, 9 * World.Dt);
        // the last metres lead exactly onto the spot
        Vector2 way = left < close + 9 ? Vector2.Normalize(Vector2.Lerp(e.Forward, d / left, 0.5f)) : e.Forward;
        e.Pos += way * MathF.Min(e.Speed * World.Dt, left);
        return false;
    }

    /// <summary>Another aircraft is rolling directly in front.</summary>
    private bool Blocked(Entity e)
    {
        if (w.Get(e.Air!.BaseId) is not { Slots: { } slots })
            return false;
        foreach (int id in slots)
        {
            if (id == e.Id || w.Get(id) is not { Air: { Phase: AirPhase.Taxi or AirPhase.TaxiIn } a } o)
                continue;
            Vector2 gap = o.Pos - e.Pos;
            float ahead = Vector2.Dot(gap, e.Forward);
            if (ahead < 0 || ahead > e.Def.Radius + o.Def.Radius + 10 || MathF.Abs(gap.X * e.Forward.Y - gap.Y * e.Forward.X) > 9)
                continue;
            if (Vector2.Dot(o.Forward, e.Forward) > -0.3f)
                return true;
        }
        return false;
    }

    private void Taxi(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        if (!Flies(e.Order.Kind))
        {
            a.Phase = AirPhase.TaxiIn;
            a.Corner = 2;
            return;
        }
        var p = Airfields.Of(b);
        e.Alt = p.Alt;
        if (p.Ship)
        {
            if (Roll(e, p.Start + p.Forward * 6, TaxiSpeed * 0.7f, 3) && Fields.ClearToEnter(b, e))
                LineUp(e, a, b, p);
            return;
        }
        float along = Vector2.Dot(e.Pos - p.Pos, p.Forward);
        switch (a.Corner)
        {
            case 0: // off the stand onto the taxiway
                if (Roll(e, p.Point(along - 6, p.Taxiway), TaxiSpeed * 0.7f, 9))
                    a.Corner = 1;
                break;
            case 1: // along the taxiway to its end
                if (Roll(e, p.Point(-p.Half + 9, p.Taxiway), TaxiSpeed, 8))
                    a.Corner = 2;
                break;
            case 2: // waits for the runway
                if (Fields.ClearToEnter(b, e))
                {
                    Fields.Enter(b);
                    a.Corner = 3;
                }
                else
                    e.Speed = Geo.Approach(e.Speed, 0, 9 * World.Dt);
                break;
            default:
                float across =
                    e.Def.Stands > 1 ? 0
                    : b.RunwayPair ? -9
                    : 9;
                if (Roll(e, p.Point(-p.Half + 7, p.Runway + across * (a.Corner == 3 ? 1 : 0)), TaxiSpeed * 0.7f, 6))
                    LineUp(e, a, b, p);
                break;
        }
    }

    /// <summary>Ready at the end of the runway. Whatever the engines cannot do in time, rockets or the catapult of the ship have to do.</summary>
    private void LineUp(Entity e, AirPart a, Entity b, in Airfields.Plan p)
    {
        if (p.Ship)
            Fields.Enter(b);
        a.Phase = AirPhase.TakeOff;
        a.Path = null;
        a.Airtime = 0;
        var d = e.Def.Flight!;
        var f = e.Flight!;
        f.Gear = f.Flaps = true;
        f.Climb = f.Bank = 0;
        f.Load = 1;
        float off = FlightModel.StallSpeed(d, f.Mass, true) * 1.1f,
            length = (p.Ship ? p.Half * 1.5f : p.Half * 2) - (p.Ship ? 8 : 40),
            need = off * off / (2 * length),
            pressure = 0.5f * 1.225f * off * off * 0.36f * d.Wing,
            have = (FlightModel.ThrustAt(d, off * 0.7f, true) - pressure * (d.Drag + 0.06f)) / f.Mass - 0.25f;
        f.Rockets = have < need ? (need - have) * 1.06f * f.Mass : 0;
    }

    private void TakeOff(Entity e, AirPart a, Entity? b)
    {
        var d = e.Def.Flight!;
        var f = e.Flight!;
        float off = FlightModel.StallSpeed(d, f.Mass, true) * 1.1f;
        if (!e.Flying)
        {
            if (b == null)
            {
                w.Kill(e, quiet: true);
                return;
            }
            var p = Airfields.Of(b);
            e.Facing = Geo.TurnTowards(e.Facing, b.Facing, 0.9f * World.Dt);
            if (MathF.Abs(Geo.Wrap(e.Facing - b.Facing)) > 0.03f && e.Speed < 12)
            {
                e.Pos += e.Forward * (6 * World.Dt);
                return;
            }
            // the run: thrust against drag and rolling friction, which fades as the wing begins to carry
            float pressure = 0.5f * Atmosphere.Density(e.Alt) * e.Speed * e.Speed * d.Wing,
                carried = pressure * 0.4f,
                push =
                    FlightModel.ThrustAt(d, e.Speed, true)
                    + f.Rockets
                    - pressure * (d.Drag + 0.06f)
                    - 0.03f * MathF.Max(0, f.Mass * Atmosphere.Gravity - carried);
            e.Speed += push / f.Mass * World.Dt;
            e.Pos += b.Forward * (e.Speed * World.Dt);
            e.Alt = p.Alt;
            f.Burner = d.Burner > 0;
            f.Throttle = 1;
            f.Nose = Geo.Approach(f.Nose, e.Speed > off * 0.93f ? 0.2f : 0, 0.35f * World.Dt);
            // the end of the runway is the end: with a damaged engine it has to try
            if (e.Speed >= off || Vector2.Dot(e.Pos - p.Pos, p.Forward) > p.Half * (p.Ship ? 1.1f : 1.02f))
            {
                e.Flying = true;
                e.Speed = MathF.Max(e.Speed, off);
                f.Climb = 0.03f;
            }
            return;
        }
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), 0),
            high = e.Alt - ground;
        f.Gear = high < 12;
        if (high > 8)
            f.Rockets = 0;
        if (e.Speed > off * 1.3f)
            f.Flaps = false;
        float climb = d.MaxG > 4 ? 0.2f : 0.09f;
        // builds up speed first; a slow aircraft cannot climb
        climb *= Math.Clamp((e.Speed / off - 0.98f) * 6, 0.35f, 1);
        FlightModel.Step(e, d, new Stick(0, e.Speed * 1.4f * (climb - f.Climb), e.Def.Speed, true, 3), World.Dt);
        if (high > e.Def.Altitude * 0.4f && e.Speed > off * 1.25f)
        {
            a.Phase = AirPhase.Flying;
            f.Flaps = f.Gear = false;
            f.Rockets = 0;
        }
    }

    // ----- in the air -----------------------------------------------------

    /// <summary>Breaks hard when a missile comes close, but never in the middle of an attack run.</summary>
    private bool Dodge(Entity e, AirPart a)
    {
        if (a.Dodge > 0)
        {
            a.Dodge -= World.Dt;
            _runs.Evade(e, a);
            if (a.Dodge <= 0 && a.Leg == Leg.Transit)
                a.Leg = Leg.None;
            return true;
        }
        if ((w.Tick + e.Id) % 5 == 0 && Flash(e) is { } flash)
        {
            // nobody flies into the fireball of a nuclear weapon: turns away until it is over
            Vector2 to = flash - e.Pos;
            a.DodgeSide = e.Forward.X * to.Y - e.Forward.Y * to.X > 0 ? -1 : 1;
            a.Dodge = 0.5f;
            a.DropsLeft = 0;
            if (a.Leg == Leg.RunIn)
                a.Leg = Leg.Transit;
            return false;
        }
        if (w.Tick - e.ThreatTick > 3 || a.Leg == Leg.RunIn || e.Def.Flight!.MaxG < 4)
            return false;
        // whoever turns away from every missile never arrives: after two of them the pilot presses on
        if (a.Leg == Leg.Transit && a.Dodges++ >= 2)
            return false;
        // turns so that the missile has to come from the side
        Vector2 threat = e.ThreatFrom - e.Pos;
        a.DodgeSide = e.Forward.X * threat.Y - e.Forward.Y * threat.X > 0 ? -1 : 1;
        a.Dodge = 1.7f;
        e.ThreatTick = -9999;
        return false;
    }

    /// <summary>The place in front of an aircraft where a nuclear weapon is about to go off.</summary>
    private Vector2? Flash(Entity e)
    {
        foreach (var p in w.Projectiles)
        {
            if (p.Def.Damage != DamageType.Nuclear || !p.Alive || (p.Def.Projectile != ProjectileKind.Bomb && w.Hostile(p.Owner, e.Owner)))
                continue;
            Vector2 to = p.Aim - e.Pos;
            float reach = p.Def.Splash * 1.3f + e.Speed * 5;
            if (to.LengthSquared() < reach * reach && Vector2.Dot(to, e.Forward) > 0)
                return p.Aim;
        }
        return null;
    }

    private void Mission(Entity e, AirPart a, Entity? b)
    {
        if (b == null && w.Tick % 20 == 0)
        {
            if (Fields.BaseWithRoom(e.Owner, e.Pos, e.Def) is { } other)
                Fields.Assign(e, other);
            else if ((e.Health -= e.MaxHealth * 0.025f) <= 0)
            {
                w.Kill(e, quiet: true);
                return;
            }
        }
        switch (e.Order.Kind)
        {
            case OrderKind.Attack:
                if (w.Get(e.Order.Target) is { Contained: false } t && (t.Def.IsBuilding || w.Vision.CanSee(e.Owner, t)))
                {
                    if (!Fight(e, a, t))
                        Done(e);
                }
                else if (a.Leg == Leg.Break)
                    Coast(e, a);
                else
                    Done(e);
                break;
            case OrderKind.AttackGround:
                if (!_runs.Attack(e, a, null, e.Order.Pos))
                    Done(e);
                break;
            case OrderKind.Strike:
                Strike(e, a);
                break;
            case OrderKind.Move or OrderKind.AttackMove or OrderKind.Guard:
                Patrol(e, a);
                break;
            default:
                if (b == null)
                    Pilot.Circle(e, w.Players[e.Owner].Home, 900, e.Flight!.Turn, e.Def.Altitude, e.Def.Speed * 0.7f);
                else
                {
                    a.Phase = AirPhase.Approach;
                    a.Path = null;
                    a.Home = Homeward.Inbound;
                    Approach(e, a, b);
                }
                break;
        }
    }

    private bool Fight(Entity e, AirPart a, Entity t) => t.IsAirborne && a.Leg != Leg.Break ? _runs.Duel(e, a, t) : _runs.Attack(e, a, t, t.Pos);

    /// <summary>The target is gone while the aircraft is still on its way out.</summary>
    private void Coast(Entity e, AirPart a)
    {
        if (!_runs.Attack(e, a, null, a.Aim))
            Done(e);
    }

    private void Done(Entity e)
    {
        if (e.Queue.Count > 0)
            w.Orders.Next(e);
        else
            GoHome(e);
    }

    private void Strike(Entity e, AirPart a)
    {
        if (a.StrikeWeapon == null)
        {
            GoHome(e);
            return;
        }
        if (w.Data.Strikes[a.Loadout == "" ? e.Order.Id : a.Loadout].Pattern == StrikePattern.Line)
        {
            if (!_runs.Attack(e, a, null, e.Order.Pos, e.Order.Pos2))
                Done(e);
            return;
        }
        var t = w.Get(e.Order.Target);
        if (t == null && e.Order.Target != 0 && a.Leg != Leg.Break && a.DropsLeft == 0)
        {
            // others were quicker: takes something else close by, or brings its bombs home
            t = a.StrikeWeapon.HasAmmo ? _runs.Another(e, a.StrikeWeapon.Def, e.Order.Pos, MathF.Max(a.Spread, 140)) : null;
            if (t == null)
            {
                Done(e);
                return;
            }
            e.Order = e.Order with { Target = t.Id, Pos = t.Pos };
            a.Leg = Leg.None;
        }
        if (!_runs.Attack(e, a, t, t?.Pos ?? e.Order.Pos))
            Done(e);
    }

    /// <summary>Radius of the circles that an aircraft flies on patrol.</summary>
    public static float PatrolRadius(EntityDef d) => d.Flight!.MaxG > 4 ? 780 : 1300;

    /// <summary>Wide circles around a place. Whatever hostile comes near is attacked.</summary>
    private void Patrol(Entity e, AirPart a)
    {
        a.Timer += a.Leg == Leg.Break ? 0 : World.Dt;
        if (a.Leg != Leg.Break && a.Timer > PatrolSeconds)
        {
            Done(e);
            return;
        }
        if (w.Get(e.Target) is { } t && w.Vision.CanSee(e.Owner, t) && Vector2.Distance(t.Pos, e.Order.Pos) < 2600 && _runs.HasRounds(e, a, t))
        {
            if (Fight(e, a, t))
                return;
        }
        else if (a.Leg == Leg.Break && _runs.Attack(e, a, null, a.Aim))
            return;
        if (a.Leg != Leg.None)
            a.Leg = Leg.None;
        e.Target = 0;
        float near = Vector2.Distance(e.Pos, e.Order.Pos),
            speed = near > 1500 ? e.Def.Speed : MathF.Max(FlightModel.StallSpeed(e.Def.Flight!, e.Flight!.Mass) * 1.9f, 0);
        // aircraft on the same patrol keep to different heights
        Vector2 centre = e.Order.Pos2 != default ? e.Order.Pos2 : e.Order.Pos;
        Pilot.Circle(e, centre, PatrolRadius(e.Def), e.Flight!.Turn, e.Def.Altitude + e.Id % 4 * 11, speed);

        if ((w.Tick + e.Id) % 8 != 0)
            return;
        if (!e.Weapons.Any(s => s.Mount.Ammo > 0 && s.HasAmmo))
        {
            Done(e);
            return;
        }
        bool groundToo = e.Order.Kind != OrderKind.Move;
        float best = 2400;
        foreach (var o in w.Entities)
        {
            if (!o.Alive || o.Contained || !w.Hostile(e, o) || (!o.IsAirborne && !groundToo) || !w.Vision.CanSee(e.Owner, o))
                continue;
            float d =
                Vector2.Distance(o.Pos, e.Pos)
                - (
                    o.IsAirborne ? 900
                    : o.Armed ? 250
                    : 0
                );
            if (d < best && Vector2.Distance(o.Pos, e.Order.Pos) < 2200 && _runs.HasRounds(e, a, o))
            {
                best = d;
                e.Target = o.Id;
            }
        }
    }

    // ----- coming home ----------------------------------------------------

    /// <summary>Length of the straight line before the runway.</summary>
    private static float Final(Entity e) => e.Def.Flight!.MaxG > 4 ? 950 : 1500;

    private static float PatternSpeed(Entity e) => FlightModel.StallSpeed(e.Def.Flight!, e.Flight!.Mass, true) * 1.55f;

    /// <summary>Plans the landing pattern: a turn, a straight leg, and a last turn onto the line of the runway.</summary>
    private void PlanPattern(Entity e, AirPart a, in Airfields.Plan p)
    {
        var d = e.Def.Flight!;
        float pattern = PatternSpeed(e),
            final = Final(e),
            wide = FlightModel.TurnRadius(MathF.Max(pattern, e.Speed), Math.Clamp(MathF.Pow(e.Speed / pattern, 2) * 1.8f, 1.6f, d.MaxG > 4 ? 5 : 1.8f)),
            tight = FlightModel.TurnRadius(pattern, d.MaxG > 4 ? 1.9f : 1.6f);
        a.Path = FlightPath.Between(e.Pos, e.Facing, wide, p.Touch - p.Forward * final, Geo.Angle(p.Forward), tight, final);
    }

    /// <summary>
    /// Fighters come home fast, straight over the field, and lose their speed in a hard turn above it.
    /// Heavy aircraft slow down on the way. Then follow the downwind leg, the last turn and the landing.
    /// </summary>
    private void Approach(Entity e, AirPart a, Entity? b)
    {
        if (Flies(e.Order.Kind) || b == null)
        {
            a.Phase = AirPhase.Flying;
            a.Path = null;
            return;
        }
        var p = Airfields.Of(b);
        var d = e.Def.Flight!;
        var f = e.Flight!;
        bool agile = d.MaxG > 4;
        float pattern = PatternSpeed(e),
            away = Vector2.Distance(e.Pos, p.Pos),
            height = e.Def.Altitude + 10;
        switch (a.Home)
        {
            case Homeward.Inbound:
                float brake = FlightModel.BrakeWay(d, f.Mass, e.Speed, pattern * 1.2f);
                bool near = agile ? away < e.Speed * 0.9f + 120 : away < brake + Final(e) * 0.6f;
                if (!near)
                {
                    Pilot.Head(e, p.Pos, height, a.Hurry > 0 || away > 2500 ? AttackRuns.Escape(e) : e.Def.Speed, a.Hurry > 0 || away > 2500);
                    return;
                }
                a.Home = agile && e.Speed > pattern * 1.45f ? Homeward.Break : Homeward.Pattern;
                // turns to the side from which the way to the downwind leg is about half a circle
                float back = Geo.Wrap(Geo.Angle(p.Forward) + MathF.PI - e.Facing);
                a.BreakSide =
                    MathF.Abs(back) > 2.7f ? f.Turn
                    : back > 0 == MathF.Abs(back) > 1 ? 1
                    : -1;
                a.Timer = 0;
                if (a.Home == Homeward.Break)
                    goto case Homeward.Break;
                break;

            case Homeward.Break:
                a.Timer += World.Dt;
                Pilot.Turn(e, a.BreakSide, MathF.Min(7.5f, d.MaxG), height, pattern);
                if (e.Speed < pattern * 1.3f || a.Timer > 16)
                    a.Home = Homeward.Pattern;
                return;

            case Homeward.Hold:
                if ((w.Tick + e.Id) % 10 == 0)
                    a.Home = Homeward.Pattern;
                break;
        }
        if (a.Home == Homeward.Pattern && a.Path == null)
        {
            PlanPattern(e, a, p);
            if (!Fields.ClearToApproach(b, e, a.Path!.Left, pattern))
            {
                a.Path = null;
                a.Home = Homeward.Hold;
            }
        }
        if (a.Home == Homeward.Hold)
        {
            // stacked circles beside the field until there is room
            float wait = pattern * 1.12f;
            f.Flaps = e.Speed < pattern * 1.25f;
            Pilot.Circle(e, p.Pos - p.Forward * 300, FlightModel.TurnRadius(wait, 1.55f), f.Turn, height + 30 + a.Slot * 16, wait);
            return;
        }
        // a ship sails on while the aircraft comes down
        if (p.Ship && a.Path.Left > Final(e) + 150 && (w.Tick + e.Id) % 40 == 0 || Vector2.Distance(a.Path.At(a.Path.Flown).Pos, e.Pos) > 160)
            PlanPattern(e, a, p);
        float left = a.Path!.Left,
            turn = MathF.Max(0, a.Path.LastTurn - a.Path.Flown),
            speed = MathF.Min(e.Def.Speed, pattern * MathF.Exp(turn * FlightModel.BrakeRate(d, f.Mass) * 0.9f));
        if (left < Final(e))
            speed = FlightModel.StallSpeed(d, f.Mass, true) * 1.35f;
        f.Flaps = e.Speed < pattern * 1.25f;
        f.Gear = f.Flaps && left < Final(e) + 500;
        Pilot.Follow(e, a.Path, MathF.Min(height, MathF.Max(40, (left - Final(e) * 0.12f) * Glide)), speed);
        if (left > Final(e) * 0.9f)
            return;
        if (MathF.Abs(Vector2.Dot(e.Pos - p.Touch, p.Side)) < 40 && MathF.Abs(Geo.Wrap(e.Facing - Geo.Angle(p.Forward))) < 0.2f)
        {
            a.Phase = AirPhase.Landing;
            a.Path = null;
        }
        else if (left < Final(e) * 0.45f)
            GoRound(e, a); // not lined up
    }

    /// <summary>Full power and once more round.</summary>
    private static void GoRound(Entity e, AirPart a)
    {
        a.Phase = AirPhase.Approach;
        a.Home = Homeward.Hold;
        a.Path = null;
        e.Flight!.Gear = false;
    }

    private void Land(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            a.Phase = e.Flying ? AirPhase.Flying : AirPhase.Parked;
            return;
        }
        var d = e.Def.Flight!;
        var f = e.Flight!;
        var p = Airfields.Of(b);
        float along = Vector2.Dot(e.Pos - p.Touch, p.Forward),
            across = Vector2.Dot(e.Pos - p.Touch, p.Side),
            end = p.Half - Vector2.Dot(p.Touch - p.Pos, p.Forward);
        if (!e.Flying)
        {
            RollOut(e, a, b, p, end - along, across);
            return;
        }
        f.Gear = f.Flaps = true;
        float stall = FlightModel.StallSpeed(d, f.Mass, true),
            high = e.Alt - p.Alt;
        // follows the centre line and the glide path like a radio beam; the slower an aircraft rolls, the further ahead it has to look
        float ahead = e.Speed * (0.8f + 65 / d.Roll),
            line = Geo.Angle(p.Forward) + MathF.Atan2(-across, ahead),
            side = 2 * e.Speed * e.Speed / ahead * MathF.Sin(Math.Clamp(Geo.Wrap(line - e.Facing), -1, 1));
        // the beam meets the ground a little before the touchdown point, because the flare carries the aircraft on
        float beam = MathF.Max(0, -(along + e.Speed + 60)) * Glide,
            climb = Math.Clamp((beam - high) / e.Speed, -0.15f, 0.03f);
        if (high < 5) // flare: the last metres gently
            climb = MathF.Max(climb, -(1.1f + high * 0.75f) / e.Speed);
        FlightModel.Step(e, d, new Stick(side, e.Speed * 1.8f * (climb - f.Climb), stall * (high < 5 ? 1.12f : 1.25f), false, 2.2f), World.Dt);
        if (high < 25)
            e.Pos -= p.Side * Math.Clamp(across * 0.05f, -0.12f, 0.12f);
        if (e.Alt <= p.Alt + 0.3f && along > -45)
        {
            e.Flying = false;
            e.Alt = p.Alt;
            f.Climb = f.Bank = 0;
            f.Load = 1;
            f.Chute = !p.Ship && e.Speed > 45;
            w.Events.Add(new SimEvent(SimEventKind.Touchdown, e.Owner, e.Id, new Vector3(e.Pos.X, e.Alt, e.Pos.Y), default, e.Def.Id, e.Speed));
        }
        else if (along > end * 0.6f || (along > -350 && MathF.Abs(across) > 25))
            GoRound(e, a);
    }

    /// <summary>Brakes and parachute, or the arresting wires of a ship, stop it before the runway ends.</summary>
    private void RollOut(Entity e, AirPart a, Entity b, in Airfields.Plan p, float left, float across)
    {
        var f = e.Flight!;
        float slow = Math.Clamp(e.Speed * e.Speed / (2 * MathF.Max(left - (p.Ship ? 14 : 45), 8)), p.Ship ? 16 : 3.5f, p.Ship ? 45 : 13);
        e.Speed = MathF.Max(e.Speed - slow * World.Dt, 0);
        e.Facing = Geo.TurnTowards(e.Facing, b.Facing, 0.5f * World.Dt);
        e.Pos += b.Forward * (e.Speed * World.Dt) - p.Side * (across * 0.03f);
        e.Alt = p.Alt;
        f.Nose = Geo.Approach(f.Nose, 0, 0.14f * World.Dt);
        f.Burner = false;
        f.Throttle = 0.05f;
        f.Bank = 0;
        f.Chute &= e.Speed > 24;
        if (e.Speed > 15)
            return;
        a.Phase = AirPhase.TaxiIn;
        a.Corner = 0;
        f.Flaps = f.Chute = false;
    }

    private void TaxiIn(Entity e, AirPart a, Entity? b)
    {
        if (b == null)
        {
            w.Kill(e, quiet: true);
            return;
        }
        var p = Airfields.Of(b);
        e.Alt = p.Alt;
        e.Flight!.Nose = 0;
        Vector2 stand = Airfields.StandOf(e, b);
        float along = Vector2.Dot(e.Pos - p.Pos, p.Forward),
            place = Vector2.Dot(stand - p.Pos, p.Forward);
        if (!p.Ship && a.Corner < 3)
        {
            // along the runway to the next link, over it to the taxiway, and back to the stand
            if (a.Corner == 0)
                a.Link = Airfields.NextLink(along);
            bool there = a.Corner switch
            {
                0 => Roll(e, p.Point(a.Link - 9, p.Runway), TaxiSpeed, 6) || along > a.Link - 12,
                1 => Roll(e, p.Point(a.Link, p.Taxiway - 7), TaxiSpeed * 0.8f, 9),
                _ => Roll(e, p.Point(place, p.Taxiway), TaxiSpeed, 9),
            };
            if (there)
                a.Corner++;
            return;
        }
        if (!Roll(e, stand, TaxiSpeed * 0.6f, 1.4f))
            return;
        a.Phase = AirPhase.Parked;
        a.Airtime = 0;
        bool used = a.StrikeWeapon != null || e.Weapons.Any(s => s.Ammo < s.Mount.Ammo);
        a.Rearm = used ? e.Def.RearmSeconds * w.Players[e.Owner].Bonus(e.Def, "rearm") : 0;
        Unload(e, a);
        if (e.Order.Kind == OrderKind.ReturnToBase)
            e.Order = Order.Idle;
        if (e.Queue.Count > 0)
            w.Orders.Next(e);
    }
}
