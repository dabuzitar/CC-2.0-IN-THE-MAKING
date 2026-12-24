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
}

public readonly record struct Order(OrderKind Kind, Vector2 Pos = default, int Target = 0, string Id = "", Vector2 Pos2 = default)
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
    public bool PassDone;
    public float Bank;
    public int DropsLeft;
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
    public float Charge;
    public bool Ready => Charge >= 1;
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

    /// <summary>On a long march, away from any enemy.</summary>
    public bool Marching;

    // parts that only some entities have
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

    // conditions
    public int DisabledUntil,
        RevealedUntil,
        LastHitTick = -9999,
        LastHitBy,
        RepairTick,
        FortifiedUntil,
        BoostUntil,
        SmokeUntil;
    public float CaptureProgress;
    public int CapturingBy = -1;

    /// <summary>Bit per player: can that player see this entity right now?</summary>
    public uint SeenBy;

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
    public bool IsAirborne => Def.IsAir && Alt > 3;
    public Vector2 Forward => Geo.Dir(Facing);
    public float HealthShare => Health / MaxHealth;

    public bool Is(Role r) => Def.Role == r;

    public bool Armed => Weapons.Length > 0;

    /// <summary>Destroyed, but its remains can be rebuilt.</summary>
    public bool Ruined => Site != null && Def.Rebuildable;

    /// <summary>Gap between two outlines, never below zero.</summary>
    public float GapTo(Entity o) => MathF.Max(0, Vector2.Distance(Pos, o.Pos) - o.Def.Radius);

    public Vector3 Center => new(Pos.X, Alt + Def.Height * 0.5f, Pos.Y);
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
    public Vector3 Velocity;
    public bool Alive = true;
    public bool Missed;

    /// <summary>Defenders already shooting at it.</summary>
    public int Hunters;

    /// <summary>0..1 along a planned arc (artillery and ballistic missiles).</summary>
    public float Travel => Life > 0 ? Math.Clamp(Age / Life, 0, 1) : 1;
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
}

/// <summary>Something the picture, sound or interface may want to react to.</summary>
public readonly record struct SimEvent(SimEventKind Kind, int Player, int Entity, Vector3 From, Vector3 To, string Id, float Size, string Text = "");
