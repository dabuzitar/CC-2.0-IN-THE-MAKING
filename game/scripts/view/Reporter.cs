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
        // an interceptor of the player: the picture follows the missile it is after
        if (p.TargetProjectile != 0)
            return p.Owner == _s.Me && _s.World.Projectiles.Find(o => o.Id == p.TargetProjectile && o.Alive) is { } prey && Big(prey)
                ? Follow(prey, "AIR DEFENCE", 4)
                : null;
        if (!Big(p) || (p.Def.Projectile == ProjectileKind.Cruise ? Left(p) > 2.6f : p.Travel < 0.6f))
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

    private Report Follow(Projectile p, string title, int weight)
    {
        bool nuclear = p.Def.Damage == DamageType.Nuclear;
        return new Report
        {
            Key = p.Id,
            Title = title,
            Weight = weight + (nuclear ? 3 : 0),
            Wide = nuclear ? 330 : 70 + p.Def.Splash * 2.5f,
            Stay = nuclear ? 11 : 4.5f,
            Status = () =>
                p.Alive ? $"{p.Def.Name}: impact in {MathF.Ceiling(Left(p))} s"
                : p.Travel < 1 && p.Def.Projectile != ProjectileKind.Cruise ? "Missile stopped"
                : "Impact",
            Where = () =>
            {
                if (!p.Alive)
                    return null;
                Vector3 at = p.Prev.To3().Lerp(p.Pos.To3(), _s.Alpha),
                    target = new(p.Aim.X, p.AimHeight, p.Aim.Y);
                float near = 1 - Mathf.SmoothStep(1.0f, 2.8f, Left(p));
                return new Framing(at.Lerp(target, near), p.Pos.To3() - p.Prev.To3(), near);
            },
        };
    }

    // ----- aircraft -------------------------------------------------------------------

    private Report? Strike(Entity e, AirPart a)
    {
        var o = e.Order;
        var t = _s.World.Get(o.Target);
        if (o.Kind != OrderKind.Strike && !(o.Kind == OrderKind.Attack && t is { Def.IsBuilding: true }))
            return null;
        bool line = o.Pos2 != default;
        V2 aim = line ? (o.Pos + o.Pos2) / 2 : t?.Pos ?? o.Pos;
        float dist = V2.Distance(e.Pos, aim);
        if (a.PassDone && !line || dist is > 230 or < 40 || V2.Dot(e.Forward, Geo.Normalize(aim - e.Pos)) < 0.85f)
            return null;
        bool nuclear = a.StrikeWeapon?.Def.Damage == DamageType.Nuclear;
        double begin = _s.Clock;
        string goal = t?.Def.Name ?? "Target area";
        var at = aim.To3(_s.World.Map.SurfaceAt(aim));
        return new Report
        {
            Key = -1 - (t?.Id ?? _s.World.Map.IndexOf(aim)),
            Title = "AIR STRIKE",
            Weight = nuclear ? 6 : 2,
            Close = 95,
            Wide =
                nuclear ? 330
                : line ? 80 + V2.Distance(o.Pos, o.Pos2) * 0.7f
                : 95,
            Stay = nuclear ? 11 : 8,
            Status = () => t is { Alive: false } ? $"{goal}: destroyed" : $"{e.Def.Name} on {goal}",
            Where = () => e.Alive && _s.Clock - begin < 8 && e.Order.Kind == o.Kind && (line || !a.PassDone) ? new Framing(at, e.Forward.To3(), 1) : null,
        };
    }

    // ----- everything that simply happens somewhere -----------------------------------

    private void OnEvent(SimEvent e)
    {
        if (e.Kind == SimEventKind.Nuclear)
            Place(e.From.To3(), "NUCLEAR EXPLOSION", e.Id, 5, 330, 10);
        else if (
            e.Kind == SimEventKind.Operation
            && e.Player == _s.Me
            && _s.World.Data.Operations.TryGetValue(e.Id, out var op)
            && op.Target != OperationTarget.None
            && e.From != default
        )
            Place(e.From.To3(), "OPERATION", op.Name, 3, 130, 8);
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
