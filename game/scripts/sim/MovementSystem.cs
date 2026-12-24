using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Moves everything that is not a jet: soldiers, vehicles, ships, helicopters and drones.</summary>
public sealed class MovementSystem(World w)
{
    private const int PathsPerStep = 8,
        WorkPerStep = 22000;

    /// <summary>Units with a long way ahead and no enemy near march faster.</summary>
    private const float MarchFrom = 110;
    private readonly Queue<int> _waiting = new();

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
        if (e.Def.Move == MoveClass.Hover)
        {
            e.Path = null;
            e.Field = null;
            return;
        }
        if (groupCentre is { } centre && w.Paths.GetField(centre, e.Def.Move, w.Tick, e.Pos) is { } field)
        {
            e.Field = field;
            e.Path = null;
            return;
        }
        RequestPath(e);
    }

    private void RequestPath(Entity e)
    {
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

    private void Arrive(Entity e)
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
                if (e.Def.Move == MoveClass.Hover)
                    e.Alt = MathF.Max(w.Map.SurfaceAt(e.Pos), e.Alt - 4 * World.Dt);
                continue;
            }
            if (e.Def.Move == MoveClass.Hover)
                Fly(e);
            else
                Drive(e);
        }
        foreach (var e in w.Entities)
            if (e.Alive && !e.Def.IsBuilding && !e.Contained && e.Air == null)
                KeepApart(e);
    }

    // ----- ground and sea -------------------------------------------------

    private void Drive(Entity e)
    {
        Vector2 dir = Vector2.Zero;
        float left = 0;
        if (e.HasGoal)
        {
            left = Vector2.Distance(e.Pos, e.Goal);
            if (left <= MathF.Max(e.StopAt, 0.6f))
                Arrive(e);
            else
                dir = Heading(e, left);
            CheckStuck(e, left);
        }

        var d = e.Def;
        float top = 0;
        if (dir != Vector2.Zero)
        {
            float ground = 1f / w.Map.CostOf(w.Map.IndexOf(e.Pos), d.Move);
            top = d.Speed * e.SpeedMul * w.Weather.GroundSpeed * Math.Clamp(ground, 0.45f, 1.3f);
            if (w.Tick < e.BoostUntil)
                top *= 1.35f;
            if (left > MarchFrom * 0.5f && Marching(e, left))
                top *=
                    d.Kind == EntityKind.Infantry ? 1.55f
                    : d.IsNaval ? 1.35f
                    : 1.28f;
            float want = Geo.Angle(dir),
                off = MathF.Abs(Geo.Wrap(want - e.Facing));
            float turn = d.TurnRate * (MathF.PI / 180) * World.Dt * (d.Move == MoveClass.Foot ? 4 : 1);
            e.Facing = Geo.TurnTowards(e.Facing, want, turn);
            if (d.Move != MoveClass.Foot)
                top *= off > 1.2f ? (d.Move == MoveClass.Tracked ? 0f : 0.25f) : MathF.Cos(off);
            top = MathF.Min(top, MathF.Sqrt(2 * d.Acceleration * MathF.Max(left - e.StopAt * 0.9f, 0.05f)) + 0.6f);
        }
        e.Speed = Geo.Approach(e.Speed, top, d.Acceleration * (top < e.Speed ? 2.2f : 1) * World.Dt);
        if (e.Speed > 0.02f)
        {
            Vector2 step = Geo.Dir(e.Facing) * (e.Speed * World.Dt),
                next = e.Pos + step;
            if (w.Map.Passable(next, d.Move) || !w.Map.Passable(e.Pos, d.Move))
                e.Pos = w.Map.Clamp(next);
            else if (w.Map.Passable(new Vector2(next.X, e.Pos.Y), d.Move))
            {
                e.Pos.X = next.X;
                e.Speed *= 0.8f;
            }
            else if (w.Map.Passable(new Vector2(e.Pos.X, next.Y), d.Move))
            {
                e.Pos.Y = next.Y;
                e.Speed *= 0.8f;
            }
            else
                e.Speed = 0;
        }
        float surface = d.IsNaval ? (d.Kind == EntityKind.Submarine ? -1.4f : 0) : w.Map.SurfaceAt(e.Pos);
        e.Alt += (surface - e.Alt) * 0.5f;
        if (e.Target == 0)
            e.Turret = Geo.TurnTowards(e.Turret, e.Facing, 2.2f * World.Dt);
    }

    /// <summary>Column of march: far from the goal, not fighting and not under fire.</summary>
    private bool Marching(Entity e, float left)
    {
        if (e.Harvest != null)
            return false;
        bool calm = e.Target == 0 && w.Tick - e.LastHitTick > 120;
        e.Marching = calm && (left > MarchFrom || e.Marching);
        return e.Marching;
    }

    private Vector2 Heading(Entity e, float left)
    {
        if (e.Field != null)
        {
            if (left < 34 && w.Map.ClearLine(e.Pos, e.Goal, e.Def.Move))
            {
                e.Field = null;
                e.Path = [e.Goal];
                e.PathStep = 0;
                e.MapVersion = w.Map.Version;
            }
            else
            {
                if (w.Tick % 10 == 0 && e.Field.Stale(w.Map))
                    e.Field = w.Paths.GetField(w.Map.Center(e.Field.Target), e.Def.Move, w.Tick, e.Pos) ?? e.Field;
                Vector2 f = w.Paths.Follow(e.Field, e.Pos);
                if (f != Vector2.Zero)
                    return f;
                e.Field = null;
                RequestPath(e);
                return Vector2.Zero;
            }
        }
        if (e.Path == null)
        {
            RequestPath(e);
            return Vector2.Zero;
        }
        if (e.MapVersion != w.Map.Version && (w.Tick + e.Id) % 15 == 0)
        {
            e.MapVersion = w.Map.Version;
            // look a few corners ahead: a blown bridge should not be a surprise on its bank
            Vector2 at = e.Pos;
            for (int k = e.PathStep; k < Math.Min(e.Path.Count, e.PathStep + 12); at = e.Path[k++])
                if (!w.Map.ClearLine(at, e.Path[k], e.Def.Move, 0.5f))
                {
                    RequestPath(e);
                    break;
                }
        }
        while (e.PathStep < e.Path.Count)
        {
            Vector2 to = e.Path[e.PathStep] - e.Pos;
            bool last = e.PathStep == e.Path.Count - 1;
            if (to.LengthSquared() > (last ? 0.5f : 6f))
                return Geo.Normalize(to);
            e.PathStep++;
        }
        Arrive(e);
        return Vector2.Zero;
    }

    private void CheckStuck(Entity e, float left)
    {
        if ((w.Tick + e.Id) % 20 != 0 || !e.HasGoal)
            return;
        if (Vector2.DistanceSquared(e.Pos, e.LastCheckPos) < 1.2f)
        {
            e.StuckTicks += 20;
            if (e.StuckTicks >= 40 && left < 10 + e.Def.Radius * 2)
                Arrive(e);
            else if (e.StuckTicks >= 240)
                Arrive(e);
            else if (e.StuckTicks % 60 == 0)
            {
                e.Field = null;
                e.Pos = w.Map.Passable(e.Pos, e.Def.Move) ? e.Pos : w.Map.Center(Math.Max(0, w.Map.NearestPassable(e.Pos, e.Def.Move)));
                RequestPath(e);
            }
        }
        else
            e.StuckTicks = Math.Max(0, e.StuckTicks - 40);
        e.LastCheckPos = e.Pos;
    }

    // ----- helicopters and drones -----------------------------------------

    private void Fly(Entity e)
    {
        var d = e.Def;
        Vector2 to = e.Goal - e.Pos;
        float left = to.Length(),
            top = 0;
        if (e.HasGoal)
        {
            if (left <= MathF.Max(e.StopAt, 1))
                Arrive(e);
            else
            {
                float want = Geo.Angle(to),
                    off = MathF.Abs(Geo.Wrap(want - e.Facing));
                e.Facing = Geo.TurnTowards(e.Facing, want, d.TurnRate * (MathF.PI / 180) * World.Dt);
                top = d.Speed * e.SpeedMul * w.Weather.AirSpeed * MathF.Max(0.15f, MathF.Cos(MathF.Min(off, 1.5f)));
                top = MathF.Min(top, MathF.Sqrt(2 * d.Acceleration * MathF.Max(left - e.StopAt, 0.1f)) + 0.5f);
            }
        }
        e.Speed = Geo.Approach(e.Speed, top, d.Acceleration * World.Dt);
        e.Pos = w.Map.Clamp(e.Pos + Geo.Dir(e.Facing) * (e.Speed * World.Dt), 1);
        float hover = MathF.Max(w.Map.SurfaceAt(e.Pos), 0) + d.Altitude;
        if (d.Expendable && w.Get(e.Target) is { } t && left < 26)
            hover = MathF.Max(t.Alt + t.Def.Height * 0.4f, hover * left / 26);
        e.Alt = Geo.Approach(e.Alt, hover, (d.Expendable ? 22 : 9) * World.Dt);
        if (e.Target == 0)
            e.Turret = Geo.TurnTowards(e.Turret, e.Facing, 3 * World.Dt);
    }

    // ----- spacing --------------------------------------------------------

    private void KeepApart(Entity e)
    {
        bool air = e.Def.Move == MoveClass.Hover;
        foreach (var o in w.Grid.Near(e.Pos, e.Def.Radius * 1.4f + (e.Def.IsNaval ? 24 : 7)))
        {
            if (o.Id <= e.Id || !o.Alive || o.Def.IsBuilding || o.Contained || o.Air != null || (o.Def.Move == MoveClass.Hover) != air)
                continue;
            Vector2 gap = o.Pos - e.Pos;
            float dist = gap.Length();
            if (dist >= (e.Def.Radius + o.Def.Radius) * 1.45f || dist >= (Reach(e, gap, dist) + Reach(o, gap, dist)) * 0.94f)
                continue;
            float min = (Reach(e, gap, dist) + Reach(o, gap, dist)) * 0.94f;
            if (!air && TryCrush(e, o, dist))
                continue;
            if (!e.Alive)
                return;
            Vector2 push = (dist > 0.01f ? gap / dist : Geo.Dir(e.Id)) * (min - dist);
            float weightE = Weight(e),
                weightO = Weight(o),
                sum = weightE + weightO;
            Nudge(e, -push * (weightO / sum) * 0.55f);
            Nudge(o, push * (weightE / sum) * 0.55f);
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
            : e.Order.Kind == OrderKind.Hold ? 4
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
        if (m is MoveClass.Hover or MoveClass.Jet)
            return w.Map.Clamp(p);
        for (int ring = 0; ring < 12; ring++)
        {
            float r = minDistance + ring * 3.2f;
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
