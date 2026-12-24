using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// A way that an aeroplane can really fly: a turn, a straight line and another turn.
/// It is the shortest way from one place and direction to another place and direction (a Dubins path);
/// the first and the last turn may have different radii, because the speed is different.
/// </summary>
public sealed class FlightPath
{
    /// <summary>Curve is 1 / radius: positive towards growing headings, 0 for a straight line.</summary>
    private readonly record struct Piece(Vector2 From, float Heading, float Length, float Curve);

    private readonly List<Piece> _pieces = [];

    public float Length { get; private set; }

    /// <summary>Metres already flown.</summary>
    public float Flown;

    /// <summary>Metres from the beginning to the last turn.</summary>
    public float LastTurn { get; private set; }

    public float Left => Length - Flown;
    public Vector2 End { get; private set; }
    public float EndHeading { get; private set; }

    private void Add(Vector2 from, float heading, float length, float curve)
    {
        if (length < 0.5f)
            return;
        _pieces.Add(new Piece(from, heading, length, curve));
        Length += length;
        (End, EndHeading) = Along(_pieces[^1], length);
    }

    private static (Vector2 Pos, float Heading) Along(in Piece p, float s)
    {
        if (p.Curve == 0)
            return (p.From + Geo.Dir(p.Heading) * s, p.Heading);
        float h = p.Heading + p.Curve * s;
        return (p.From + new Vector2(MathF.Sin(h) - MathF.Sin(p.Heading), MathF.Cos(p.Heading) - MathF.Cos(h)) / p.Curve, Geo.Wrap(h));
    }

    /// <summary>Place and direction after so many metres. Beyond the end it goes straight on.</summary>
    public (Vector2 Pos, float Heading) At(float s)
    {
        if (_pieces.Count == 0)
            return (End, EndHeading);
        foreach (var p in _pieces)
        {
            if (s <= p.Length)
                return Along(p, s);
            s -= p.Length;
        }
        return (End + Geo.Dir(EndHeading) * s, EndHeading);
    }

    /// <summary>Notes how far the aircraft has come.</summary>
    public void Advance(Vector2 pos)
    {
        float best = Vector2.DistanceSquared(At(Flown).Pos, pos);
        for (int i = 0; i < 40 && Flown < Length; i++)
        {
            float next = Vector2.DistanceSquared(At(Flown + 6).Pos, pos);
            if (next >= best)
                return;
            best = next;
            Flown += 6;
        }
    }

    /// <param name="first">Radius of the turn at the beginning.</param>
    /// <param name="last">Radius of the turn at the end.</param>
    /// <param name="straight">Metres that follow straight on after arriving.</param>
    public static FlightPath Between(Vector2 from, float heading, float first, Vector2 to, float arrive, float last, float straight = 0)
    {
        FlightPath? best = null;
        for (int a = -1; a <= 1; a += 2)
        for (int b = -1; b <= 1; b += 2)
            if (Turns(from, heading, a * first, to, arrive, b * last) is { } path && (best == null || path.Length < best.Length))
                best = path;
        // two circles of different size, one inside the other: fly on until there is room
        best ??= Between(from + Geo.Dir(heading) * first, heading, first, to, arrive, first);
        best.Add(best.End, arrive, straight, 0);
        return best;
    }

    /// <summary>A turn, a straight line, a turn. Radii are positive towards growing headings and negative the other way round.</summary>
    private static FlightPath? Turns(Vector2 from, float heading, float r1, Vector2 to, float arrive, float r2)
    {
        Vector2 gap = to + Side(arrive) * r2 - (from + Side(heading) * r1);
        float dist = gap.Length(),
            between = r2 - r1;
        if (dist < MathF.Abs(between))
            return null;
        float course = dist < 0.01f ? arrive : Geo.Angle(gap) - MathF.Asin(between / dist);
        var path = new FlightPath { End = from, EndHeading = heading };
        path.Add(path.End, heading, Sweep(heading, course, MathF.Sign(r1)) * MathF.Abs(r1), 1 / r1);
        path.Add(path.End, course, MathF.Sqrt(dist * dist - between * between), 0);
        path.LastTurn = path.Length;
        path.Add(path.End, course, Sweep(course, arrive, MathF.Sign(r2)) * MathF.Abs(r2), 1 / r2);
        return path;
    }

    private static Vector2 Side(float heading) => new(-MathF.Sin(heading), MathF.Cos(heading));

    /// <summary>Angle between two headings when turning in the given direction only.</summary>
    private static float Sweep(float from, float to, int direction)
    {
        float s = (to - from) * direction % MathF.Tau;
        if (s < 0)
            s += MathF.Tau;
        return s > MathF.Tau - 0.02f ? 0 : s;
    }
}
