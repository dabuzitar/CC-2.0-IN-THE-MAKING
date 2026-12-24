using System;
using System.Collections.Generic;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Decides what is worth a live picture: interceptions, big missiles and air strikes. It only reads the world.</summary>
public sealed class Reporter
{
    private readonly BattleScene _s;
    private readonly HashSet<long> _told = [];
    private double _next,
        _quietUntil;
    private Report? _event;

    public Reporter(BattleScene scene)
    {
        _s = scene;
        scene.Happened += OnEvent;
    }

    public void Told(Report r)
    {
        _told.Add(r.Key);
        _quietUntil = _s.Clock + 14;
    }

    /// <summary>The most important thing going on that has not been shown yet.</summary>
    public Report? Next()
    {
        if (_s.Clock < _next)
            return null;
        _next = _s.Clock + 0.15;
        var best = _event;
        _event = null;
        void Consider(Report? r)
        {
            if (r != null && !_told.Contains(r.Key) && (best == null || r.Weight > best.Weight))
                best = r;
        }
        foreach (var p in _s.World.Projectiles)
            if (p.Alive)
                Consider(Missile(p));
        if (_s.Clock > _quietUntil)
            foreach (var e in _s.World.Entities)
                if (e.Alive && e.Owner == _s.Me && e.Air is { Phase: AirPhase.Flying } a)
                    Consider(Strike(e, a));
        return best;
    }

    // ----- missiles -------------------------------------------------------------------

    private Report? Missile(Projectile p)
    {
        if (p.Owner == _s.Me && p.Age < 1.5f && Big(p) && _s.World.Get(p.Source) is { Super: not null })
            return Launch(p);
        // an interceptor of the player: the picture follows the missile it is after
        if (p.TargetProjectile != 0)
            return p.Owner == _s.Me && _s.World.Projectiles.Find(o => o.Id == p.TargetProjectile && o.Alive) is { } prey && Big(prey)
                ? Follow(prey, "AIR DEFENCE", 4)
                : null;
        if (!Big(p) || Left(p) > (p.Def.Projectile == ProjectileKind.Cruise ? 3.5f : Projectile.DiveSeconds))
            return null;
        if (p.Owner == _s.Me)
            return Follow(p, "MISSILE STRIKE", 3);
        if (!_s.World.Hostile(_s.Me, p.Owner))
            return null;
        foreach (var e in _s.World.Grid.Near(p.Aim, 70))
            if (e.Alive && e.Owner == _s.Me)
                return Follow(p, "INCOMING MISSILE", 3);
        return null;
    }

    private static bool Big(Projectile p) => p.Def.Projectile is ProjectileKind.Ballistic or ProjectileKind.Glider or ProjectileKind.Cruise;

    /// <summary>Seconds until it hits.</summary>
    private static float Left(Projectile p) =>
        p.Def.Projectile == ProjectileKind.Cruise ? V2.Distance(new V2(p.Pos.X, p.Pos.Z), p.Aim) / MathF.Max(1, p.Speed) : p.Life - p.Age;

    /// <summary>One of our missiles leaves its silo. The camera stands beside the base and looks after it.</summary>
    private Report Launch(Projectile p)
    {
        Vector3 pad = p.Start.To3(),
            way = (p.Aim - new V2(p.Start.X, p.Start.Z)).To3().Normalized(),
            stand = pad - way * 38 + way.Cross(Vector3.Up) * 82;
        stand.Y = _s.World.Map.SurfaceAt(_s.World.Map.Clamp(stand.ToSim())) + 7;
        double end = _s.Clock + 7;
        return new Report
        {
            Key = p.Id + (1L << 40),
            Title = "MISSILE LAUNCH",
            Weight = 3,
            Stay = 0.2f,
            Status = () => $"{p.Def.Name}: on its way",
            Ride = Rides.With(_s, p),
            Where = () => p.Alive && _s.Clock < end ? new Framing(p.Prev.To3().Lerp(p.Pos.To3(), _s.Alpha), p.Pos.To3() - p.Prev.To3(), 0, false, stand) : null,
        };
    }

    private Report Follow(Projectile p, string title, int weight)
    {
        bool nuclear = p.Def.Damage == DamageType.Nuclear;
        return new Report
        {
            Key = p.Id,
            Title = title,
            Weight = weight + (nuclear ? 3 : 0),
            Close = 75,
            Wide = nuclear ? 420 + p.Def.Splash * 2.2f : 90 + p.Def.Splash * 4,
            Stay = nuclear ? 11 : 4.5f,
            Ride = Rides.With(_s, p),
            Status = () =>
                p.Alive ? $"{p.Def.Name}: impact in {MathF.Ceiling(Left(p))} s"
                : V2.Distance(new V2(p.Pos.X, p.Pos.Z), p.Aim) > 60 ? "Missile stopped"
                : "Impact",
            Where = () =>
            {
                if (!p.Alive)
                    return null;
                Vector3 at = p.Prev.To3().Lerp(p.Pos.To3(), _s.Alpha),
                    target = new(p.Aim.X, p.AimHeight, p.Aim.Y);
                float near = 1 - Mathf.SmoothStep(0.6f, 2.2f, Left(p));
                return new Framing(at.Lerp(target, near), p.Pos.To3() - p.Prev.To3(), near);
            },
        };
    }

    // ----- aircraft -------------------------------------------------------------------

    /// <summary>First from behind the aircraft until the weapon falls, then the target.</summary>
    private Report? Strike(Entity e, AirPart a)
    {
        var o = e.Order;
        var t = _s.World.Get(o.Target);
        if (a.Leg != Leg.RunIn || a.Attack is not { } weapon || o.Kind != OrderKind.Strike && !(o.Kind == OrderKind.Attack && t is { Def.IsBuilding: true }))
            return null;
        V2 aim = a.Aim;
        float seconds = V2.Distance(e.Pos, aim) / MathF.Max(40, e.Speed);
        if (seconds is > 9 or < 1.5f)
            return null;
        bool nuclear = weapon.Def.Damage == DamageType.Nuclear;
        double begin = _s.Clock,
            released = 0;
        int before = weapon.Ammo;
        string goal = t?.Def.Name ?? "Target area";
        var at = aim.To3(_s.World.Map.SurfaceAt(_s.World.Map.Clamp(aim)));
        // how long the bomb needs to the ground
        float fall =
            weapon.Def.Projectile == ProjectileKind.Bomb
                ? MathF.Sqrt(2 * MathF.Max(20, e.Alt - at.Y) / Atmosphere.Gravity)
                : V2.Distance(e.Pos, aim) / MathF.Max(100, weapon.Def.Speed);
        return new Report
        {
            Key = -1 - (t?.Id ?? _s.World.Map.IndexOf(_s.World.Map.Clamp(aim))),
            Title = "AIR STRIKE",
            Weight = nuclear ? 6 : 2,
            Close = e.Def.Radius * 4.4f + 6,
            Wide = nuclear ? 420 + weapon.Def.Splash * 2.2f : 130 + a.RowLength * 0.6f + weapon.Def.Splash * 3,
            Stay = nuclear ? 12 : 8,
            Ride = Rides.With(_s, e),
            Status = () =>
                t is { Alive: false } ? $"{goal}: destroyed"
                : released == 0 ? $"{e.Def.Name}: {weapon.Def.Name} on {goal}"
                : goal,
            Where = () =>
            {
                if (released == 0 && (weapon.Ammo < before || a.Leg != Leg.RunIn || !e.Alive))
                    released = _s.Clock;
                if (released == 0 && _s.Clock - begin < 14)
                    return new Framing(e.PrevPos.To3(e.PrevAlt).Lerp(e.Pos.To3(e.Alt), _s.Alpha), e.Forward.To3(), 0, true);
                if (released == 0)
                    return null;
                // the bomb is still in the air: stay with the aircraft a moment, then cut to the target
                float since = (float)(_s.Clock - released);
                if (since < fall * 0.35f && e.Alive)
                    return new Framing(e.PrevPos.To3(e.PrevAlt).Lerp(e.Pos.To3(e.Alt), _s.Alpha), e.Forward.To3(), 0, true);
                return since < fall + 1 ? new Framing(at, Geo.Dir(a.Course).To3(), 1) : null;
            },
        };
    }

    // ----- everything that simply happens somewhere -----------------------------------

    private void OnEvent(SimEvent e)
    {
        if (e.Kind == SimEventKind.Nuclear)
            Place(e.From.To3(), "NUCLEAR EXPLOSION", e.Id, 5, 420 + e.Size * 2.2f, 11);
        else if (
            e.Kind == SimEventKind.Operation
            && e.Player == _s.Me
            && _s.World.Data.Operations.TryGetValue(e.Id, out var op)
            && op.Target != OperationTarget.None
            && e.From != default
        )
            Place(e.From.To3(), "OPERATION", op.Name, 3, 170 + op.Radius, op.Effect is OperationEffect.AirRaid or OperationEffect.Paradrop ? 14 : 8);
    }

    private void Place(Vector3 at, string title, string detail, int weight, float wide, float stay)
    {
        double end = _s.Clock + 0.3;
        if (_event != null && _event.Weight >= weight)
            return;
        _event = new Report
        {
            Key = -1_000_000_000 - (long)(_s.Clock * 100),
            Title = title,
            Weight = weight,
            Close = wide,
            Wide = wide,
            Stay = stay,
            Status = () => detail,
            Where = () => _s.Clock < end ? new Framing(at, Vector3.Forward, 1) : null,
        };
    }
}
