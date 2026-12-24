using System;
using Godot;

namespace Meridian.View;

/// <summary>The rules count ground positions as (x, y); the engine uses (x, height, z).</summary>
public static class Convert
{
    public static Vector3 To3(this System.Numerics.Vector2 v, float height = 0) => new(v.X, height, v.Y);

    public static Vector3 To3(this System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    public static System.Numerics.Vector2 ToSim(this Vector3 v) => new(v.X, v.Z);

    public static Vector2 ToGodot(this System.Numerics.Vector2 v) => new(v.X, v.Y);

    /// <summary>Turns a direction of the rules (0 = +x) into a rotation about the vertical axis.</summary>
    public static Basis Facing(float angle)
    {
        float c = MathF.Cos(angle),
            s = MathF.Sin(angle);
        return new Basis(new Vector3(c, 0, s), Vector3.Up, new Vector3(-s, 0, c));
    }

    public static float LerpAngle(float a, float b, float t) => a + Meridian.Sim.Geo.Wrap(b - a) * t;
}
