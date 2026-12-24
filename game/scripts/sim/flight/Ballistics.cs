using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Free flight of bombs, shells and missiles.</summary>
public static class Ballistics
{
    private const float G = Atmosphere.Gravity;

    /// <summary>The rack pushes a bomb away from the aircraft with this speed.</summary>
    public static readonly Vector3 Push = new(0, -2.5f, 0);

    /// <summary>One step of free fall with air drag (drag · speed², in 1/m).</summary>
    public static void Fall(ref Vector3 pos, ref Vector3 speed, float drag, float dt)
    {
        speed -= speed * (drag * speed.Length() * dt);
        speed.Y -= G * dt;
        pos += speed * dt;
    }

    /// <summary>
    /// One step of a bomb with wings. The lift carries its weight and bends its path towards the goal,
    /// and every bit of lift costs speed: at its best speed it loses one metre of height for "glide" metres of way.
    /// </summary>
    public static void Glide(ref Vector3 pos, ref Vector3 speed, WeaponDef d, Vector3 goal, float dt)
    {
        float v = MathF.Max(speed.Length(), 1);
        Vector3 dir = speed / v,
            want = Vector3.Normalize(goal - pos),
            weight = new(0, -G, 0),
            lift = (want - dir * Vector3.Dot(want, dir)) * (v * 2.2f) - (weight - dir * Vector3.Dot(weight, dir));
        float most = MathF.Min(d.Turn * G, v * v * 0.0045f),
            size = lift.Length();
        if (size > most)
        {
            lift *= most / size;
            size = most;
        }
        float best = size / (2 * d.Glide),
            drag = d.Drag * v * v + best * best / (d.Drag * v * v);
        speed += (weight + lift - dir * drag) * dt;
        pos += speed * dt;
    }

    /// <summary>Where something released now will come down, and after how many seconds.</summary>
    public static (Vector3 Point, float Seconds) Impact(Vector3 pos, Vector3 speed, float drag, float ground)
    {
        float t = 0;
        while (pos.Y > ground && t < 90)
        {
            Fall(ref pos, ref speed, drag, World.Dt);
            t += World.Dt;
        }
        // back to the moment when it touched the ground
        float late = speed.Y < -0.1f ? Math.Clamp((pos.Y - ground) / speed.Y, 0, World.Dt) : 0;
        return (pos - speed * late, t - late);
    }

    /// <summary>
    /// Muzzle velocity for a shot that leaves at the given elevation and comes down exactly at the target.
    /// The crew chooses the charge; when the target lies too high for the elevation, the barrel goes up.
    /// </summary>
    public static (Vector3 Speed, float Seconds) Throw(Vector3 from, Vector3 to, float elevation)
    {
        Vector3 flat = new(to.X - from.X, 0, to.Z - from.Z);
        float dist = MathF.Max(flat.Length(), 1),
            up = to.Y - from.Y;
        elevation = Math.Clamp(MathF.Max(elevation, MathF.Atan(up / dist) + 0.09f), 0.02f, 1.45f);
        float cos = MathF.Cos(elevation),
            v = MathF.Sqrt(G * dist * dist / (2 * cos * cos * MathF.Max(dist * MathF.Tan(elevation) - up, 0.05f)));
        return (flat / dist * (v * cos) + new Vector3(0, v * MathF.Sin(elevation), 0), dist / (v * cos));
    }

    /// <summary>Place on the parabola of a shot after some seconds.</summary>
    public static Vector3 Arc(Vector3 from, Vector3 speed, float t) => from + speed * t - new Vector3(0, G / 2 * t * t, 0);

    /// <summary>Turns one direction towards another, by no more than the given angle.</summary>
    public static Vector3 Turn(Vector3 now, Vector3 want, float most)
    {
        float along = Math.Clamp(Vector3.Dot(now, want), -1, 1);
        if (MathF.Acos(along) <= most)
            return want;
        Vector3 side = want - now * along;
        side = side.LengthSquared() < 1e-6f ? Vector3.Normalize(Vector3.Cross(now, new Vector3(0.3f, 0.2f, 0.9f))) : Vector3.Normalize(side);
        return now * MathF.Cos(most) + side * MathF.Sin(most);
    }

    /// <summary>Closest distance between two points that both move in a straight line during one step, and when (0..1).</summary>
    public static (float Distance, float When) Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
    {
        Vector3 gap = a0 - b0,
            move = a1 - a0 - (b1 - b0);
        float t = move.LengthSquared() < 1e-6f ? 0 : Math.Clamp(-Vector3.Dot(gap, move) / move.LengthSquared(), 0, 1);
        return ((gap + move * t).Length(), t);
    }
}
