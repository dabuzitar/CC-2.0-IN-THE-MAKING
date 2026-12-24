using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Everything that moves on wheels, tracks, legs or a keel. It steers for a point some metres ahead on its route, turns only as
/// sharply as its speed allows, brakes before corners and for whoever is in front of it, and gets out of the way of others.
/// </summary>
public sealed class Driving(World w)
{
    /// <summary>Units with a long way ahead and no enemy near march faster.</summary>
    private const float MarchFrom = 300;

    /// <summary>Soldiers with a longer way than this ride in a lorry, m/s.</summary>
    private const float RideFrom = 260,
        LorrySpeed = 19;

    /// <summary>Sideways acceleration that tyres and tracks can hold, m/s².</summary>
    private const float Grip = 5;

    public void Step(Entity e)
    {
        var d = e.Def;
        float left = 0;
        if (e.HasGoal)
        {
            left = Vector2.Distance(e.Pos, e.Goal);
            if (left <= MathF.Max(e.StopAt, 0.6f))
                w.Movement.Arrive(e);
        }
        Ride(e, e.HasGoal ? left : 0);
        float top = 0;
        if (e.HasGoal)
        {
            top = TopSpeed(e, left);
            Vector2 way = Route(e, left, ref top);
            if (way == Vector2.Zero)
                top = 0;
            else
            {
                if ((w.Tick + e.Id) % 4 == 0)
                    LookOut(e, way);
                top = MathF.Min(top, e.Headway);
                Steer(e, way, ref top);
            }
            CheckStuck(e, left);
        }
        else if (e.Yaw != 0)
        {
            e.Yaw = Geo.Approach(e.Yaw, 0, 5 * World.Dt);
            e.Facing = Geo.Wrap(e.Facing + e.Yaw * World.Dt);
        }
        float gain = e.Riding ? 3.4f : d.Acceleration;
        e.Speed = Geo.Approach(e.Speed, top, gain * (top < e.Speed ? 1.7f : 1) * World.Dt);
        Roll(e);

        float surface = d.IsNaval ? (d.Kind == EntityKind.Submarine ? -2.6f : 0) : w.Map.SurfaceAt(e.Pos);
        e.Alt += (surface - e.Alt) * 0.5f;
        if (e.Target == 0)
            e.Turret = Geo.TurnTowards(e.Turret, e.Facing, 2.2f * World.Dt);
    }

    /// <summary>Moves along the direction it faces. At a wall it slides along.</summary>
    private void Roll(Entity e)
    {
        if (e.Speed <= 0.02f)
            return;
        var move = e.Def.Move;
        Vector2 next = e.Pos + e.Forward * (e.Speed * World.Dt * (e.Reverse ? -1 : 1));
        if (w.Map.Passable(next, move) || !w.Map.Passable(e.Pos, move))
            e.Pos = w.Map.Clamp(next);
        else if (w.Map.Passable(new Vector2(next.X, e.Pos.Y), move))
        {
            e.Pos.X = next.X;
            e.Speed *= 0.8f;
        }
        else if (w.Map.Passable(new Vector2(e.Pos.X, next.Y), move))
        {
            e.Pos.Y = next.Y;
            e.Speed *= 0.8f;
        }
        else
            e.Speed = 0;
    }

    // ----- speed ----------------------------------------------------------

    private float TopSpeed(Entity e, float left)
    {
        var d = e.Def;
        float ground = 1f / w.Map.CostOf(w.Map.IndexOf(e.Pos), d.Move),
            top = (e.Riding ? LorrySpeed : d.Speed) * e.SpeedMul * w.Weather.GroundSpeed * Math.Clamp(ground, 0.45f, 1.3f);
        if (w.Tick < e.BoostUntil)
            top *= 1.35f;
        if (e.Order.Pace > 0)
            top = MathF.Min(top, e.Order.Pace);
        if (left > MarchFrom * 0.5f && Marching(e, left))
            top *=
                d.Kind == EntityKind.Infantry ? 1.2f
                : d.IsNaval ? 1.35f
                : 1.28f;
        return MathF.Min(top, MathF.Sqrt(2 * d.Acceleration * MathF.Max(left - e.StopAt * 0.9f, 0.05f)) + 0.6f);
    }

    /// <summary>Soldiers do not walk for kilometres: with a long way ahead and no enemy near they climb into a lorry.</summary>
    private void Ride(Entity e, float left)
    {
        if (e.Def.Kind != EntityKind.Infantry)
            return;
        bool calm = e.Target == 0 && w.Tick - e.LastHitTick > 100 && w.Map.Kind[w.Map.IndexOf(e.Pos)] is not (Ground.Cliff or Ground.Shallow);
        e.Riding = calm && (left > RideFrom || (e.Riding && left > 45));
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

    // ----- the way --------------------------------------------------------

    private static float GripOf(Entity e) => e.Def.IsNaval ? 8 / MathF.Sqrt(e.Def.Radius) : Grip;

    private static float Margin(Entity e) => e.Def.Move == MoveClass.Foot ? 0.8f : 2f;

    /// <summary>From here to the point it steers for. The speed drops when a corner is close.</summary>
    private Vector2 Route(Entity e, float left, ref float top)
    {
        var d = e.Def;
        float ahead = 3 + d.Radius + e.Speed * 0.9f,
            brake = d.Acceleration * 1.3f;
        if (e.Field != null)
        {
            if (left < 80)
            {
                // the last bit everyone drives to his own place
                if (w.Map.ClearLine(e.Pos, e.Goal, d.Move))
                    w.Movement.Straight(e);
                else
                    w.Movement.RequestPath(e);
            }
            else
            {
                if (w.Tick % 10 == 0 && e.Field.Stale(w.Map))
                {
                    e.Field = w.Paths.GetField(w.Map.Center(e.Field.Target), d.Move, w.Tick, e.Pos) ?? e.Field;
                    e.AimTick = 0;
                }
                if (w.Tick >= e.AimTick)
                {
                    if (!w.Paths.Ahead(e.Field, e.Pos, out Vector2 aim, out float worst))
                    {
                        w.Movement.RequestPath(e);
                        return Vector2.Zero;
                    }
                    e.Aim = Beside(e, aim, worst);
                    e.AimTick = w.Tick + (Vector2.Distance(e.Pos, e.Aim) < ahead * 1.5f ? 2 : 7 + e.Id % 4);
                }
                Vector2 way = e.Aim - e.Pos;
                top = MathF.Min(top, MathF.Sqrt(25 + 2 * brake * way.Length()));
                return way;
            }
        }
        if (e.Path == null)
        {
            w.Movement.RequestPath(e);
            return Vector2.Zero;
        }
        LookAtMap(e);
        while (e.PathStep < e.Path.Count)
        {
            Vector2 corner = e.Path[e.PathStep],
                to = corner - e.Pos;
            float len = to.Length();
            if (e.PathStep == e.Path.Count - 1)
            {
                if (len > 0.77f)
                    return to;
                break;
            }
            Vector2 next = e.Path[e.PathStep + 1],
                on = next - corner;
            float leg = on.Length();
            if (len < 2 + d.Radius * 0.5f || leg < 0.1f || Vector2.Dot(to, on) < 0 && len < ahead && w.Map.ClearLine(e.Pos, next, d.Move, Margin(e)))
            {
                e.PathStep++;
                continue;
            }
            top = MathF.Min(top, MathF.Sqrt(MathF.Pow(CornerSpeed(e, to / len, on / leg), 2) + 2 * brake * MathF.Max(0, len - 2)));
            if (len < ahead)
            {
                // already looks around the corner
                Vector2 aim = corner + on * MathF.Min(1, (ahead - len) / leg);
                if (w.Map.ClearLine(e.Pos, aim, d.Move, Margin(e)))
                    return aim - e.Pos;
            }
            return to;
        }
        w.Movement.Arrive(e);
        return Vector2.Zero;
    }

    /// <summary>Something was built or blown up: looks a few corners ahead whether the way is still free.</summary>
    private void LookAtMap(Entity e)
    {
        if (e.MapVersion == w.Map.Version || (w.Tick + e.Id) % 15 != 0)
            return;
        e.MapVersion = w.Map.Version;
        Vector2 at = e.Pos;
        for (int k = e.PathStep; k < Math.Min(e.Path!.Count, e.PathStep + 12); at = e.Path[k++])
            if (!w.Map.ClearLine(at, e.Path[k], e.Def.Move, 0.5f))
            {
                w.Movement.RequestPath(e);
                return;
            }
    }

    /// <summary>Everybody in a group drives beside the common route, in the place that he has in the formation.</summary>
    private Vector2 Beside(Entity e, Vector2 aim, float worst)
    {
        Vector2 slot = e.Goal - w.Map.Center(e.Field!.Target);
        if (slot.LengthSquared() > 160 * 160)
            return aim;
        // only where it really leads onwards: a place beside the road can be a dead end
        for (float share = 1; share > 0.3f; share -= 0.4f)
        {
            Vector2 p = aim + slot * share;
            if (w.Map.Inside(p) && w.Paths.Onwards(e.Field, e.Pos, p) && w.Paths.Even(e.Pos, p, e.Def.Move, worst + 0.2f))
                return p;
        }
        return aim;
    }

    /// <summary>The speed at which a corner can be taken without missing it by more than about two metres.</summary>
    private static float CornerSpeed(Entity e, Vector2 to, Vector2 on)
    {
        float half = MathF.Sqrt(MathF.Max(0.02f, (1 + Vector2.Dot(to, on)) / 2)), // cosine of half the angle
            miss = e.Def.IsNaval ? e.Def.Radius * 0.6f : 1.8f;
        return MathF.Sqrt(GripOf(e) * miss * half / MathF.Max(0.002f, 1 - half));
    }

    // ----- steering -------------------------------------------------------

    private static void Steer(Entity e, Vector2 way, ref float top)
    {
        var d = e.Def;
        float far = MathF.Max(way.Length(), 0.5f),
            off = Geo.Wrap(Geo.Angle(way) + e.Sidestep - e.Facing);
        if (d.Move == MoveClass.Foot && !e.Riding)
        {
            e.Facing = Geo.TurnTowards(e.Facing, e.Facing + off, 9 * World.Dt);
            if (MathF.Abs(off) > 1.3f)
                top *= 0.4f;
            e.Yaw = 0;
            return;
        }
        // a short way back is driven in reverse gear
        bool back = !d.IsNaval && !e.Riding && e.Path is { Count: 1 } && far < 14 + d.Radius * 3 && MathF.Abs(off) > (e.Reverse ? 1.6f : 2.2f);
        if (back != e.Reverse)
        {
            if (e.Speed < 0.4f)
                e.Reverse = back;
            else
                top = 0;
        }
        if (e.Reverse)
        {
            off = Geo.Wrap(off + MathF.PI);
            top = MathF.Min(top, 5);
        }
        bool tracks = d.Move == MoveClass.Tracked && !e.Riding;
        float sharp = MathF.Abs(off),
            grip = GripOf(e),
            circle = d.IsNaval ? d.Radius * 1.5f
            : e.Riding ? 6
            : d.Radius * 1.7f,
            creep = d.IsNaval ? 3 : 2.2f,
            // radius of the curve that leads to the point
            need = far / (2 * MathF.Max(0.04f, MathF.Sin(MathF.Min(sharp, MathF.PI / 2))));
        top = MathF.Min(top, MathF.Sqrt(grip * need));
        if (tracks)
        {
            if (sharp > 1.1f)
                top = 0; // turns on the spot
        }
        else
        {
            if (sharp > 1.2f)
                top = MathF.Min(top, MathF.Sqrt(grip * circle));
            if (need < circle)
                top = MathF.Min(top, MathF.Max(0.4f, creep * need / (circle - need)));
        }
        float most = MathF.Min((e.Riding ? 100 : d.TurnRate) * (MathF.PI / 180) * (tracks ? 0.6f : 1), grip / MathF.Max(e.Speed, 0.5f));
        if (!tracks)
            most = MathF.Min(most, (e.Speed + creep) / circle);
        float twist = d.IsNaval ? 4 / MathF.Pow(d.Radius, 0.8f) : 5; // how quickly the turn begins and ends, rad/s²
        float turn = MathF.Sign(off) * MathF.Min(most, MathF.Min(MathF.Sqrt(2 * twist * sharp) * 0.8f, sharp * 4));
        e.Yaw = Geo.Approach(e.Yaw, turn, twist * World.Dt);
        e.Facing = Geo.Wrap(e.Facing + e.Yaw * World.Dt);
    }

    /// <summary>Drives around whoever stands in the way or comes towards it, and keeps its distance from whoever goes the same way.</summary>
    private void LookOut(Entity e, Vector2 way)
    {
        var d = e.Def;
        float far = MathF.Max(way.Length(), 0.1f),
            reach = MathF.Min(far + d.Radius, d.Radius * 2 + 4 + e.Speed * (d.IsNaval ? 4 : 1.5f)),
            nearest = float.MaxValue,
            aside = 0;
        Vector2 dir = way / far;
        e.Headway = float.MaxValue;
        foreach (var o in w.Grid.Near(e.Pos + dir * (reach * 0.5f), reach * 0.5f + 4))
        {
            if (o == e || !o.Alive || o.Def.IsBuilding || o.Def.IsAir || o.Def.IsNaval != d.IsNaval)
                continue;
            Vector2 gap = o.Pos - e.Pos;
            float along = Vector2.Dot(gap, dir),
                across = dir.X * gap.Y - dir.Y * gap.X,
                room = (d.Radius + o.Def.Radius) * 0.85f + 0.6f;
            if (along <= 0 || MathF.Abs(across) >= room)
                continue;
            if (d.Move == MoveClass.Tracked && o.Def.Kind == EntityKind.Infantry && w.Hostile(e, o))
                continue; // does not stop for them
            float pace = Vector2.Dot(o.Forward, dir) * o.Speed * (o.Reverse ? -1 : 1),
                free = along - d.Radius - o.Def.Radius;
            if (pace > 1.5f)
            {
                if (d.Move != MoveClass.Foot || e.Riding)
                    e.Headway = MathF.Min(e.Headway, MathF.Max(1.5f, pace + (free - 2.5f) * 0.6f));
                continue;
            }
            if (pace > -0.5f && free < 8)
                AskAside(o, e, dir, across, room);
            if (along > nearest)
                continue;
            nearest = along;
            // those who meet head-on both keep to their right; otherwise the shorter way around
            float side =
                pace < -1 && MathF.Abs(across) < room * 0.4f ? 1
                : across > 0 ? -1
                : 1;
            if (!Free(across + side * room, along) && Free(across - side * room, along))
                side = -side;
            aside = MathF.Atan2(across + side * room, MathF.Max(along, 2));
        }
        aside = Math.Clamp(aside, -1, 1);
        if (aside != 0 && !Free(MathF.Tan(aside) * MathF.Min(nearest, reach), MathF.Min(nearest, reach)))
        {
            aside = 0;
            e.Headway = MathF.Min(e.Headway, 3);
        }
        e.Sidestep += (aside - e.Sidestep) * 0.6f;
        if (MathF.Abs(e.Sidestep) < 0.01f)
            e.Sidestep = 0;

        bool Free(float across, float along) => w.Map.Passable(e.Pos + dir * along + new Vector2(-dir.Y, dir.X) * across, d.Move);
    }

    /// <summary>A friend who has nothing to do steps aside for traffic.</summary>
    private void AskAside(Entity o, Entity e, Vector2 dir, float across, float room)
    {
        if (
            o.HasGoal
            || o.Order.Kind != OrderKind.Idle
            || o.Target != 0
            || o.Def.Speed <= 0
            || o.Harvest != null
            || w.Players[o.Owner].Team != w.Players[e.Owner].Team
            || w.Tick - o.AskedTick < 60
        )
            return;
        o.AskedTick = w.Tick;
        Vector2 side = new Vector2(-dir.Y, dir.X) * (across >= 0 ? 1 : -1);
        float need = room - MathF.Abs(across) + 1.5f,
            slant = Vector2.Dot(o.Forward, side);
        // vehicles rather roll a few metres forwards or back than turn around for it
        Vector2 spot = o.Def.Kind != EntityKind.Infantry && MathF.Abs(slant) > 0.45f ? o.Pos + o.Forward * (need / slant) : o.Pos + side * need;
        if (w.Map.Passable(spot, o.Def.Move))
            w.Movement.GoTo(o, spot, 0.7f);
    }

    private void CheckStuck(Entity e, float left)
    {
        if ((w.Tick + e.Id) % 20 != 0 || !e.HasGoal)
            return;
        if (Vector2.DistanceSquared(e.Pos, e.LastCheckPos) < 1.2f && MathF.Abs(e.Yaw) < 0.12f)
        {
            e.StuckTicks += 20;
            if (e.StuckTicks >= 40 && left < 18 + e.Def.Radius * 2 || e.StuckTicks >= 240)
                w.Movement.Arrive(e);
            else if (e.StuckTicks % 60 == 0)
            {
                e.Field = null;
                e.Sidestep = 0;
                e.Pos = w.Map.Passable(e.Pos, e.Def.Move) ? e.Pos : w.Map.Center(Math.Max(0, w.Map.NearestPassable(e.Pos, e.Def.Move)));
                w.Movement.RequestPath(e);
            }
        }
        else
            e.StuckTicks = Math.Max(0, e.StuckTicks - 40);
        e.LastCheckPos = e.Pos;

        // somebody else already stands there: as close as possible is good enough
        if (left < e.Closest - 0.5f)
        {
            e.Closest = left;
            e.ClosestTick = w.Tick;
        }
        else if (left < 30 + e.Def.Radius * 3 && w.Tick - e.ClosestTick > 60 && e.Path != null && e.PathStep >= e.Path.Count - 1)
            w.Movement.Arrive(e);
    }
}
