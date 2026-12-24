using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

public enum OrderKind
{
    Idle,
    Move,
    AttackMove,
    Attack,
    AttackGround,
    Hold,
    Harvest,
    Build,
    Repair,
    Capture,
    Enter,
    Strike,
    ReturnToBase,
    Guard,

    /// <summary>Holds a post in a secured area.</summary>
    Secure,
}

/// <param name="Pace">Greatest speed on the way, so that a group stays together. 0 = as fast as possible.</param>
public readonly record struct Order(OrderKind Kind, Vector2 Pos = default, int Target = 0, string Id = "", Vector2 Pos2 = default, float Pace = 0)
{
    public static readonly Order Idle = new(OrderKind.Idle);
}

public sealed class WeaponState(WeaponDef def, MountDef mount)
{
    public readonly WeaponDef Def = def;
    public readonly MountDef Mount = mount;
    public float Cooldown;
    public int BurstLeft;
    public float BurstTimer;
    public int Ammo = mount.Ammo;
    public float RegainTimer;

    /// <summary>Own target when the main target is something this weapon cannot hit.</summary>
    public int SideTarget;
    public bool HasAmmo => Mount.Ammo == 0 || Ammo > 0;
}

public enum AirPhase
{
    Parked,
    Taxi,
    TakeOff,
    Flying,
    Approach,
    Landing,
    TaxiIn,
}

/// <summary>Attitude of everything that flies. Angles are radians; the "Prev" values let the picture glide between two rule steps.</summary>
public sealed class FlightPart
{
    /// <summary>Angle of the path above the horizon.</summary>
    public float Climb,
        PrevClimb;

    /// <summary>Lean to the side, positive towards growing headings.</summary>
    public float Bank,
        PrevBank;

    /// <summary>Nose above the path: the angle of attack of a wing, or the tilt of a helicopter (negative = nose down).</summary>
    public float Nose,
        PrevNose;

    /// <summary>Lift in multiples of the weight.</summary>
    public float Load = 1;

    /// <summary>Kilograms at the moment, with weapons.</summary>
    public float Mass = 1000;

    /// <summary>Drag area of weapons that hang outside, in square metres.</summary>
    public float Stores;

    /// <summary>1 = full thrust without afterburner.</summary>
    public float Throttle;
    public float Brake;

    /// <summary>Newtons of the rockets that help a heavy aircraft off a short runway.</summary>
    public float Rockets;
    public bool Burner,
        Gear,
        Flaps,
        Chute;

    /// <summary>Movement over the ground; helicopters can drift sideways.</summary>
    public Vector2 Velocity;

    /// <summary>Faster than sound at the moment.</summary>
    public bool Supersonic;

    /// <summary>Which way round it circles: 1 or -1.</summary>
    public int Turn = 1;

    public void Remember()
    {
        PrevClimb = Climb;
        PrevBank = Bank;
        PrevNose = Nose;
    }
}

/// <summary>What a pilot is doing on a mission.</summary>
public enum Leg
{
    /// <summary>Needs a new plan.</summary>
    None,
    Transit,

    /// <summary>On the straight line towards the target.</summary>
    RunIn,

    /// <summary>Hard turn away after an attack or from a missile.</summary>
    Break,
}

public enum Homeward
{
    Inbound,
    Break,

    /// <summary>Waits in a circle until the runway is free.</summary>
    Hold,
    Pattern,
}

/// <summary>Extra state for aircraft that need a runway.</summary>
public sealed class AirPart
{
    public AirPhase Phase = AirPhase.Parked;
    public int BaseId;
    public int Slot = -1;
    public float Timer;
    public float Rearm;

    /// <summary>Strike type whose weapon is loaded at the moment ("" = standard weapon).</summary>
    public string Loadout = "";
    public WeaponState? StrikeWeapon;

    /// <summary>Planned way of the current leg.</summary>
    public FlightPath? Path;
    public Leg Leg;

    /// <summary>Weapon of this attack run, the place it is meant for and the direction of the run.</summary>
    public WeaponState? Attack;
    public Vector2 Aim;
    public float Course;

    /// <summary>Metres that a row of bombs should cover.</summary>
    public float RowLength;

    /// <summary>Share of the usual speed on this run: a tight space needs a slower and therefore tighter turn.</summary>
    public float Pace = 1;

    /// <summary>Rounds still to be released in this run, and seconds until the next one.</summary>
    public int DropsLeft;

    /// <summary>Bombs of the whole salvo, and how far from the first target the others may look for their own.</summary>
    public int Salvo;
    public float Spread;
    public float DropTimer,
        RowGap;

    /// <summary>Seconds that it flies straight on over the target before it turns away.</summary>
    public float StraightOn;

    /// <summary>Seconds in the air since take-off, and seconds left in which it hurries away from the enemy.</summary>
    public float Airtime,
        Hurry;

    /// <summary>Hard turn away from a missile: seconds left and direction. On the way to the target a pilot only does it a few times.</summary>
    public float Dodge;
    public int Dodges;
    public int DodgeSide = 1;

    /// <summary>Corner of the way between stand and runway, and where the paved link lies that it takes off the runway.</summary>
    public int Corner;
    public float Link;

    /// <summary>Way home: fast inbound, a hard turn above the field that burns off speed, then the landing pattern.</summary>
    public Homeward Home;
    public int BreakSide = 1;
}

public enum HarvestPhase
{
    FindField,
    ToField,
    Loading,
    ToDepot,
    Unloading,
}

public sealed class HarvestPart
{
    public HarvestPhase Phase;
    public int FieldId,
        DepotId;
    public float Load,
        Timer;
}

public sealed class QueueItem(EntityDef def, int paid)
{
    public readonly EntityDef Def = def;
    public readonly int Paid = paid;
    public float Progress;
}

public sealed class FactoryPart
{
    public readonly List<QueueItem> Queue = [];
    public Vector2? Rally;
    public bool Primary;
    public bool Blocked;
}

/// <summary>State of a building while it is being constructed.</summary>
public sealed class SitePart
{
    public float Progress;
    public int Paid;
    public int LastWorkTick;
}

public enum ConvoyPhase
{
    Out,
    Trading,
    Back,
}

/// <summary>A trade truck on its way to the crossing and back.</summary>
public sealed class ConvoyPart
{
    public ConvoyPhase Phase;
    public float Value,
        Timer;
}

public sealed class SuperPart
{
    /// <summary>Missiles in stock: every launch takes a share of it, and it fills up again by itself.</summary>
    public float Charge;
    public bool Ready => Charge >= 1;

    /// <summary>The lids stand open until this step: they open before a launch and close after it.</summary>
    public int OpenUntil;

    /// <summary>The shaft stays empty until this step, then the next missile stands in it.</summary>
    public int EmptyUntil;

    /// <summary>Enough in stock for this strike.</summary>
    public bool Can(StrikeDef s) => Charge >= s.Charge - 0.001f;
}

public sealed class Entity
{
    public int Id;
    public EntityDef Def = null!;
    public int Owner;

    // position; "Prev" values let the picture glide between two rule steps
    public Vector2 Pos,
        PrevPos;
    public float Alt,
        PrevAlt;
    public float Facing,
        PrevFacing;
    public float Turret,
        PrevTurret;
    public float Speed;

    public float Health,
        MaxHealth;
    public bool Alive = true;
    public int Rank;
    public float Experience;

    // figures after country bonuses and research
    public float DamageMul = 1,
        ReloadMul = 1,
        RangeMul = 1,
        SpeedMul = 1,
        VisionMul = 1;

    public WeaponState[] Weapons = [];
    public int Target;
    public Order Order = Order.Idle;
    public readonly Queue<Order> Queue = new();
    public Vector2 Anchor;

    // route
    public Vector2 Goal;
    public bool HasGoal;
    public float StopAt = 1.5f;
    public List<Vector2>? Path;
    public int PathStep;
    public FlowField? Field;
    public bool WaitingForPath;
    public int MapVersion;
    public int StuckTicks;
    public Vector2 LastCheckPos;

    /// <summary>The least distance to the goal so far, and when that was.</summary>
    public float Closest;
    public int ClosestTick;

    // driving
    /// <summary>The point on a shared route that it steers for, and the tick when it looks for the next one.</summary>
    public Vector2 Aim;
    public int AimTick;

    /// <summary>How quickly it turns at the moment, rad/s.</summary>
    public float Yaw;

    /// <summary>Angle by which it steers around somebody, and the speed that whoever drives in front allows.</summary>
    public float Sidestep,
        Headway = float.MaxValue;
    public bool Reverse;

    /// <summary>When it was last asked to step aside.</summary>
    public int AskedTick = -9999;

    /// <summary>The secured area that it protects, or 0.</summary>
    public int AreaId;

    /// <summary>On a long march, away from any enemy.</summary>
    public bool Marching;

    /// <summary>Soldiers who sit in a lorry for a long way.</summary>
    public bool Riding;

    // parts that only some entities have
    public FlightPart? Flight;
    public AirPart? Air;
    public HarvestPart? Harvest;
    public FactoryPart? Factory;
    public SitePart? Site;
    public SuperPart? Super;
    public ConvoyPart? Convoy;
    public BridgeSection? Span;
    public List<int>? Cargo;
    public int ContainerId;
    public int[]? Slots;
    public int RunwayFreeAt;

    /// <summary>The first aircraft of a pair is already on the runway.</summary>
    public bool RunwayPair;

    /// <summary>The next aircraft may leave its stand from this tick on.</summary>
    public int TaxiFreeAt;

    // conditions
    public int DisabledUntil,
        RevealedUntil,
        LastHitTick = -9999,
        LastHitBy,
        RepairTick,
        FortifiedUntil,
        BoostUntil,
        SmokeUntil;

    /// <summary>When and from where a missile last came close to this aircraft.</summary>
    public int ThreatTick = -9999;
    public Vector2 ThreatFrom;
    public float CaptureProgress;
    public int CapturingBy = -1;

    /// <summary>Bit per player: can that player see this entity well enough to aim at it, and is it in the picture at all?</summary>
    public uint SeenBy,
        ShownTo;

    /// <summary>For every player the tick until which this entity stays in the picture after it was seen or has attacked.</summary>
    public int[] SpottedUntil = [];

    /// <summary>Active protection: from this tick on it can stop the next missile.</summary>
    public int ShieldReadyAt;

    /// <summary>How many shots are already on their way, to avoid wasting ammunition.</summary>
    public float IncomingDamage;
    public int CellX,
        CellY;
    public string Label = "";

    /// <summary>Seconds a stealth aircraft has spent close to enemy eyes.</summary>
    public float Exposure;

    /// <summary>An oil well burns until this tick.</summary>
    public int BurningUntil;

    public bool Contained => ContainerId != 0;
    public bool UnderConstruction => Site != null;

    /// <summary>Wheels off the ground.</summary>
    public bool Flying;
    public bool IsAirborne => Flying;
    public Vector2 Forward => Geo.Dir(Facing);
    public float HealthShare => Health / MaxHealth;

    public bool Is(Role r) => Def.Role == r;

    public bool Armed => Weapons.Length > 0;

    /// <summary>Destroyed, but its remains can be rebuilt.</summary>
    public bool Ruined => Site != null && Def.Rebuildable;

    /// <summary>Half the length and width of the outline of a building, along the map axes. Buildings only stand in quarter turns.</summary>
    public Vector2 HalfSize
    {
        get
        {
            if (Def.SizeX <= 0)
                return new Vector2(Def.Radius);
            var (w, h) = World.Footprint(Def, Facing);
            return new Vector2(w, h) * (GameMap.Cell / 2);
        }
    }

    /// <summary>Distance from a point to the outline: the walls of a building, the circle around a unit.</summary>
    public float GapTo(Vector2 p)
    {
        if (!Def.IsBuilding || Def.SizeX <= 0 || Def.Open)
            return MathF.Max(0, Vector2.Distance(Pos, p) - Def.Radius);
        Vector2 half = HalfSize,
            over = Vector2.Max(Vector2.Abs(p - Pos) - half, Vector2.Zero);
        return over.Length();
    }

    /// <summary>Distance from the middle of this entity to the outline of another one.</summary>
    public float GapTo(Entity o) => o.GapTo(Pos);

    /// <summary>The spot of this entity's outline that is closest to a point.</summary>
    public Vector2 Nearest(Vector2 p)
    {
        if (!Def.IsBuilding || Def.SizeX <= 0 || Def.Open)
            return Pos;
        Vector2 half = HalfSize;
        return Vector2.Clamp(p, Pos - half, Pos + half);
    }

    /// <summary>Marks buildings that a search of the <see cref="SpatialGrid"/> has already looked at.</summary>
    internal int Asked;

    public Vector3 Center => new(Pos.X, Alt + Def.Height * 0.5f, Pos.Y);

    /// <summary>What a gunner at the given place aims at: the wall in front of him, or the middle of a unit.</summary>
    public Vector3 HitPoint(Vector2 from)
    {
        if (!Def.IsBuilding || Def.Open)
            return Center;
        Vector2 wall = Nearest(from);
        wall += Geo.Normalize(Pos - wall) * 1.2f;
        return new Vector3(wall.X, Alt + MathF.Min(Def.Height * 0.4f, 6), wall.Y);
    }
}

public sealed class Projectile
{
    public int Id;
    public WeaponDef Def = null!;
    public int Owner,
        Source,
        Target,
        TargetProjectile;
    public Vector3 Pos,
        Prev,
        Start;
    public Vector2 Aim;
    public float AimHeight;
    public float Age,
        Life,
        Speed;
    public float Damage;

    /// <summary>Metres per second.</summary>
    public Vector3 Velocity;

    /// <summary>Muzzle velocity of a shot that flies a parabola.</summary>
    public Vector3 Throw;

    /// <summary>Seconds of the first phase: rising of a big missile, start of a rocket engine, falling free of an aircraft.</summary>
    public float Boost;
    public float Closest = 1e6f;
    public bool Alive = true;

    /// <summary>It will be led astray by flares or jamming.</summary>
    public bool Missed;
    public bool BurntOut,
        Flared;

    /// <summary>Has drilled in and explodes when its delay is over.</summary>
    public bool Buried;

    /// <summary>Defenders already shooting at it.</summary>
    public int Hunters;

    /// <summary>The rocket engine is running.</summary>
    public bool Burning =>
        Def.Projectile switch
        {
            ProjectileKind.Bomb or ProjectileKind.Shell or ProjectileKind.Artillery or ProjectileKind.Torpedo => false,
            ProjectileKind.Ballistic => Age < Boost + 2.5f,
            ProjectileKind.Glider => Age < Boost + 1.2f,
            ProjectileKind.Rocket => Age < Boost,
            ProjectileKind.Rod or ProjectileKind.Cruise => true,
            _ => !BurntOut && (TargetProjectile != 0 || Age >= Boost),
        };

    /// <summary>Seconds that a warhead from space needs through the lower air.</summary>
    public const float DiveSeconds = 3.2f;

    /// <summary>So fast that the air in front of it glows.</summary>
    public bool Glowing =>
        Def.Projectile == ProjectileKind.Glider
            ? Age > Boost
            : Def.Projectile == ProjectileKind.Rod || Def.Projectile == ProjectileKind.Ballistic && Life - Age < DiveSeconds;

    /// <summary>A big missile that climbs away or comes down from space can be seen from everywhere.</summary>
    public bool Conspicuous => Def.Projectile is ProjectileKind.Ballistic or ProjectileKind.Glider or ProjectileKind.Rod && (Age < Boost + 3 || Glowing);
}

/// <summary>Burning, irradiated or smoke-covered ground.</summary>
public sealed class Hazard
{
    public Vector2 Pos;
    public float Radius,
        DamagePerSecond,
        Remaining,
        Total;
    public DamageType Type;
    public int Owner;
}

public struct Civilian
{
    public Vector2 Pos,
        Prev,
        Goal;
    public float Facing,
        Speed;
    public short Zone;
    public bool Car,
        Alive;
    public int PanicUntil;
    public byte Look;
}

public enum SimEventKind
{
    Shot,
    Explosion,
    Death,
    Created,
    BuildingFinished,
    Launch,
    Intercept,
    Nuclear,
    Collapse,
    Notice,
    Broadcast,
    BroadcastReply,
    Operation,
    ZoneTaken,
    CivilianHit,
    Sold,
    Captured,
    MatchOver,

    /// <summary>The ground was dug up; Size is the radius.</summary>
    Crater,
    WellFire,
    ConvoyHome,
    Converted,

    /// <summary>An aircraft becomes faster than sound; Size is the Mach number, To its direction.</summary>
    SonicBoom,

    /// <summary>Wheels touch the runway.</summary>
    Touchdown,

    /// <summary>An aircraft throws out burning decoys because a missile is near.</summary>
    Flares,
}

/// <summary>Something the picture, sound or interface may want to react to.</summary>
public readonly record struct SimEvent(SimEventKind Kind, int Player, int Entity, Vector3 From, Vector3 To, string Id, float Size, string Text = "");
