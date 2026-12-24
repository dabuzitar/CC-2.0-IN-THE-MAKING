using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Moves everything that needs no runway. <see cref="Driving"/> does it for wheels, tracks, legs and keels; helicopters and drones follow here.</summary>
public sealed class MovementSystem(World w)
{
    private const int PathsPerStep = 8,
        WorkPerStep = 22000;
    private readonly Queue<int> _waiting = new();
    private readonly Driving _driving = new(w);

    /// <param name="groupCentre">Set when many units go to the same place; they then share one route map.</param>
    public void GoTo(Entity e, Vector2 goal, float stopAt, Vector2? groupCentre = null)
    {
        if (e.Def.Move == MoveClass.None || e.Def.Speed <= 0)
            return;
        bool similar = e.HasGoal && Vector2.DistanceSquared(e.Goal, goal) < 1 && (e.Path != null || e.Field != null || e.WaitingForPath);
        e.Goal = goal;
        e.StopAt = stopAt;
        e.HasGoal = true;
        if (similar)
            return;
        e.LastCheckPos = e.Pos;
        e.Closest = float.MaxValue;
        if (e.Def.Move is MoveClass.Hover or MoveClass.Wing)
        {
            e.Path = null;
            e.Field = null;
            return;
        }
        if (groupCentre is { } centre && w.Paths.GetField(centre, e.Def.Move, w.Tick, e.Pos) is { } field)
        {
            e.Field = field;
            e.Path = null;
            e.AimTick = 0;
            return;
        }
        RequestPath(e);
    }

    /// <summary>Asks for a route of its own; it arrives within the next steps.</summary>
    public void RequestPath(Entity e)
    {
        e.Field = null;
        if (e.WaitingForPath)
            return;
        e.WaitingForPath = true;
        _waiting.Enqueue(e.Id);
    }

    public void Halt(Entity e)
    {
        e.HasGoal = false;
        e.Path = null;
        e.Field = null;
        e.StuckTicks = 0;
    }

    /// <summary>Nothing stands between here and the goal.</summary>
    public void Straight(Entity e)
    {
        e.Field = null;
        e.Path = [e.Goal];
        e.PathStep = 0;
        e.MapVersion = w.Map.Version;
    }

    public void Arrive(Entity e)
    {
        e.HasGoal = false;
        e.Path = null;
        e.Field = null;
    }

    public void Step()
    {
        long before = w.Paths.Work;
        for (int i = 0; i < PathsPerStep && w.Paths.Work - before < WorkPerStep && _waiting.TryDequeue(out int id); )
        {
            if (w.Get(id) is not { } e)
                continue;
            e.WaitingForPath = false;
            if (!e.HasGoal || e.Field != null)
                continue;
            i++;
            e.Path = w.Paths.FindPath(e.Pos, e.Goal, e.Def.Move);
            e.PathStep = 0;
            e.MapVersion = w.Map.Version;
            if (e.Path == null || e.Path.Count == 0)
                Arrive(e);
        }

        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Def.IsBuilding || e.Contained || e.Air != null)
                continue;
            if (w.Tick < e.DisabledUntil)
            {
                e.Speed = 0;
                if (e.Def.IsAir)
                    Sink(e);
                continue;
            }
            if (e.Def.Move == MoveClass.Hover)
                Hover(e);
            else if (e.Def.Move == MoveClass.Wing)
                Soar(e);
            else
                _driving.Step(e);
        }
        foreach (var e in w.Entities)
            if (e.Alive && !e.Def.IsBuilding && !e.Contained && e.Air == null && e.Def.Move != MoveClass.Wing)
                KeepApart(e);
    }

    // ----- helicopters and drones -----------------------------------------

    /// <summary>
    /// A rotor pushes only where it leans: a helicopter lowers its nose to pick up speed, raises it to stop,
    /// leans into its turns and drifts on for a while. Its greatest acceleration follows from its greatest lean.
    /// </summary>
    private void Hover(Entity e)
    {
        var d = e.Def;
        var f = e.Flight!;
        Vector2 to = e.Goal - e.Pos,
            want = Vector2.Zero;
        float left = to.Length(),
            top = d.Speed * e.SpeedMul * w.Weather.AirSpeed * (w.Tick < e.BoostUntil ? 1.2f : 1),
            push = d.Acceleration;
        if (e.HasGoal)
        {
            if (left <= MathF.Max(e.StopAt, 3))
                Arrive(e);
            else
                want = to / left * MathF.Min(top, MathF.Sqrt(1.3f * push * MathF.Max(left - e.StopAt, 0.1f)));
        }
        Vector2 change = (want - f.Velocity) * 1.5f;
        if (change.Length() > push)
            change *= push / change.Length();
        f.Velocity += change * World.Dt;
        e.Speed = f.Velocity.Length();
        e.Pos = w.Map.Clamp(e.Pos + f.Velocity * World.Dt, 1);

        // the nose follows the way, or the enemy
        var t = w.Get(e.Target);
        float look =
            t != null && w.Combat.RangeAgainst(e, t) * 1.3f > Vector2.Distance(t.Pos, e.Pos) ? Geo.Angle(t.Pos - e.Pos)
            : e.Speed > 5 ? Geo.Angle(f.Velocity)
            : e.HasGoal ? Geo.Angle(to)
            : e.Facing;
        e.Facing = Geo.Wrap(e.Facing + Math.Clamp(Geo.Wrap(look - e.Facing) * 2.4f, -1, 1) * d.TurnRate * (MathF.PI / 180) * World.Dt);

        // the lean that this acceleration and the air drag at this speed need
        Vector2 lean = change + f.Velocity * (push * 0.55f / MathF.Max(top, 1)),
            across = new(-e.Forward.Y, e.Forward.X);
        f.Nose += (Math.Clamp(-MathF.Atan(Vector2.Dot(lean, e.Forward) / Atmosphere.Gravity), -0.5f, 0.45f) - f.Nose) * 0.13f;
        f.Bank += (Math.Clamp(MathF.Atan(Vector2.Dot(lean, across) / Atmosphere.Gravity), -0.6f, 0.6f) - f.Bank) * 0.13f;

        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), MathF.Max(0, w.Map.SurfaceAt(w.Map.Clamp(e.Pos + f.Velocity * 2.2f)))),
            roof = MathF.Max(w.Air.Roofs.At(e.Pos), MathF.Max(w.Air.Roofs.At(e.Pos + f.Velocity * 2.2f), w.Air.Roofs.At(e.Pos + f.Velocity * 4.5f))),
            hover = MathF.Max(ground + d.Altitude, roof + 12);
        if (d.Expendable && t != null && left < 90)
            hover = MathF.Max(t.Alt + MathF.Min(t.Def.Height, 12) * 0.4f, hover * left / 90);
        float climb = Math.Clamp((hover - e.Alt) * 0.9f, d.Expendable ? -30 : -9, d.Expendable ? 25 : 13);
        f.Climb = Geo.Approach(f.Climb, climb, 12 * World.Dt); // metres per second for a helicopter
        e.Alt += f.Climb * World.Dt;
        if (e.Target == 0)
            e.Turret = Geo.TurnTowards(e.Turret, e.Facing, 3 * World.Dt);
    }

    /// <summary>A drone with wings circles: around its goal, its target or the place it was sent to. It can never wait on the spot.</summary>
    private void Soar(Entity e)
    {
        var d = e.Def;
        var f = e.Flight!;
        var t = w.Get(e.Target);
        Vector2 centre =
            t != null ? t.Pos
            : e.HasGoal ? e.Goal
            : e.Anchor;
        float loiter = MathF.Max(FlightModel.StallSpeed(d.Flight!, f.Mass) * 1.45f, d.Speed * 0.75f),
            away = Vector2.Distance(e.Pos, centre),
            radius = FlightModel.TurnRadius(loiter, MathF.Min(1.55f, d.Flight!.MaxG * 0.7f));
        if (t != null && w.Combat.RangeAgainst(e, t) is > 0 and var range)
            radius = MathF.Min(radius, range * 0.6f);
        w.Air.Pilot.Circle(e, centre, radius, f.Turn, d.Altitude + e.Id % 3 * 9, away > radius * 2.5f ? d.Speed : loiter);
        if (e.HasGoal && t == null && away < radius * 1.35f)
        {
            Arrive(e);
            e.Anchor = centre;
        }
        if (e.Target == 0)
            e.Turret = Geo.TurnTowards(e.Turret, e.Facing, 3 * World.Dt);
    }

    /// <summary>Without power a helicopter sinks on its free-turning rotor; a drone glides down.</summary>
    private void Sink(Entity e)
    {
        var f = e.Flight!;
        float ground = MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(e.Pos)), 0);
        if (e.Def.Move == MoveClass.Wing)
        {
            e.Speed = MathF.Max(e.Speed, 30);
            FlightModel.Step(e, e.Def.Flight!, new Stick(0, -2, 20), World.Dt);
            if (e.Alt < ground + 2)
                w.Kill(e);
            return;
        }
        f.Velocity *= 0.97f;
        e.Pos = w.Map.Clamp(e.Pos + f.Velocity * World.Dt, 1);
        f.Climb = 0;
        e.Alt = MathF.Max(ground + 0.5f, e.Alt - 7 * World.Dt);
    }

    // ----- spacing --------------------------------------------------------

    /// <summary>
    /// Nobody stands inside somebody else. Whoever moves looks at everyone near; those that stand only look at each other now and then.
    /// </summary>
    private void KeepApart(Entity e)
    {
        bool air = e.Def.Move == MoveClass.Hover,
            moves = e.HasGoal || e.Speed > 0.05f;
        if (!moves && (w.Tick + e.Id) % 8 != 0)
            return;
        foreach (var o in w.Grid.Near(e.Pos, e.Def.Radius * 1.4f + (e.Def.IsNaval ? 56 : 9)))
        {
            if (o == e || !o.Alive || o.Def.IsBuilding || o.Air != null || o.Def.Move == MoveClass.Wing || (o.Def.Move == MoveClass.Hover) != air)
                continue;
            // every pair only once
            bool also = o.HasGoal || o.Speed > 0.05f;
            if (moves == also ? o.Id < e.Id : also)
                continue;
            // a ship under a bridge does not touch the traffic on it
            if (o.Def.IsNaval != e.Def.IsNaval)
                continue;
            Vector2 gap = o.Pos - e.Pos;
            float dist = gap.Length();
            if (dist >= (e.Def.Radius + o.Def.Radius) * 1.45f)
                continue;
            float min = (Reach(e, gap, dist) + Reach(o, gap, dist)) * 0.92f;
            if (dist >= min)
                continue;
            if (!air && TryCrush(e, o, dist))
                continue;
            if (!e.Alive)
                return;
            Vector2 push = (dist > 0.01f ? gap / dist : Geo.Dir(e.Id)) * MathF.Min(min - dist, 1.2f);
            float weightE = Weight(e),
                weightO = Weight(o),
                sum = weightE + weightO;
            Nudge(e, -push * (weightO / sum) * 0.35f);
            Nudge(o, push * (weightE / sum) * 0.35f);
        }
    }

    /// <summary>How far a unit reaches in this direction: vehicles and ships are longer than wide.</summary>
    private static float Reach(Entity e, Vector2 gap, float dist)
    {
        float r = e.Def.Radius;
        if (e.Def.Kind == EntityKind.Infantry || e.Def.Move == MoveClass.Hover || dist < 0.01f)
            return r;
        float along = MathF.Abs(Vector2.Dot(gap / dist, Geo.Dir(e.Facing))),
            across = MathF.Sqrt(MathF.Max(0, 1 - along * along));
        var (a, b) = e.Def.IsNaval ? (1.5f, 0.5f) : (1.24f, 0.74f);
        return r * MathF.Sqrt(a * a * along * along + b * b * across * across);
    }

    /// <summary>Heavier units are harder to push, and parked ones make way for moving ones.</summary>
    private static float Weight(Entity e) =>
        e.Def.Radius
        * e.Def.Radius
        * (
            e.HasGoal ? 1.6f
            : e.Order.Kind is OrderKind.Hold or OrderKind.Secure ? 4
            : 1
        );

    private void Nudge(Entity e, Vector2 by)
    {
        Vector2 p = e.Pos + by;
        if (e.Def.Move == MoveClass.Hover || w.Map.Passable(p, e.Def.Move))
            e.Pos = w.Map.Clamp(p);
    }

    private bool TryCrush(Entity a, Entity b, float dist)
    {
        if (!w.Hostile(a, b))
            return false;
        var (tank, man) = a.Def.Kind == EntityKind.Infantry ? (b, a) : (a, b);
        if (tank.Def.Move != MoveClass.Tracked || man.Def.Kind != EntityKind.Infantry || tank.Speed < 3 || dist > tank.Def.Radius * 0.85f)
            return false;
        w.Kill(man, tank.Owner, tank.Id);
        return true;
    }

    /// <summary>Nearest standing room that is not taken by another unit.</summary>
    public Vector2 FreeSpotNear(Vector2 p, MoveClass m, float minDistance)
    {
        if (m is MoveClass.Hover or MoveClass.Jet or MoveClass.Wing)
            return w.Map.Clamp(p);
        for (int ring = 0; ring < 12; ring++)
        {
            float r = minDistance + ring * 4.2f;
            int n = ring == 0 && minDistance < 1 ? 1 : 10;
            for (int i = 0; i < n; i++)
            {
                Vector2 q = p + Geo.Dir(i * MathF.Tau / n + ring) * r;
                if (!w.Map.Passable(q, m))
                    continue;
                bool free = true;
                foreach (var o in w.Grid.Near(q, 3))
                    if (!o.Def.IsBuilding && !o.Def.IsAir)
                    {
                        free = false;
                        break;
                    }
                if (free)
                    return q;
            }
        }
        int c = w.Map.NearestPassable(p, m);
        return c >= 0 ? w.Map.Center(c) : p;
    }
}
