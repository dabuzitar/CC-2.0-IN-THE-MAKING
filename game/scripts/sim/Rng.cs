using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Small seeded random generator, so the same seed always gives the same match.</summary>
public sealed class Rng
{
    private ulong _state;

    public Rng(int seed) => _state = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0xD1B54A32D192ED03UL;

    public uint NextUInt()
    {
        _state += 0x9E3779B97F4A7C15UL;
        ulong z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return (uint)((z ^ (z >> 31)) >> 32);
    }

    public float Next() => NextUInt() / 4294967296f;

    public float Range(float min, float max) => min + (max - min) * Next();

    public int Range(int min, int maxExclusive) => maxExclusive <= min ? min : min + (int)(NextUInt() % (uint)(maxExclusive - min));

    public bool Chance(float probability) => Next() < probability;

    public T Pick<T>(IReadOnlyList<T> list) => list[Range(0, list.Count)];

    public Vector2 InCircle(float radius)
    {
        float a = Range(0f, MathF.Tau),
            r = radius * MathF.Sqrt(Next());
        return new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
    }

    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}

/// <summary>Angles are radians; 0 points along +X and grows towards +Y.</summary>
public static class Geo
{
    public static Vector2 Dir(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    public static float Angle(Vector2 v) => MathF.Atan2(v.Y, v.X);

    public static float Wrap(float a)
    {
        while (a > MathF.PI)
            a -= MathF.Tau;
        while (a < -MathF.PI)
            a += MathF.Tau;
        return a;
    }

    public static float TurnTowards(float from, float to, float maxStep)
    {
        float d = Wrap(to - from);
        return MathF.Abs(d) <= maxStep ? to : Wrap(from + MathF.Sign(d) * maxStep);
    }

    public static float Approach(float value, float target, float step) => value < target ? MathF.Min(value + step, target) : MathF.Max(value - step, target);

    public static Vector2 Rotate(Vector2 v, float angle)
    {
        float c = MathF.Cos(angle),
            s = MathF.Sin(angle);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    public static Vector2 Normalize(Vector2 v)
    {
        float l = v.Length();
        return l > 1e-5f ? v / l : Vector2.Zero;
    }

    public static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-4f), 0, 1);
        return Vector2.Distance(p, a + ab * t);
    }
}
