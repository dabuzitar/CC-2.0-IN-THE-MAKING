using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

public enum Ground : byte { Land, Road, Urban, Beach, Shallow, Water, Cliff, Bridge }

public enum ZoneKind { City, Strait, Canal, Port, Pass, Pipeline, Bridge }

/// <summary>A place that can be held by one side: a city or a trade chokepoint.</summary>
public sealed class Zone
{
    public int Id;
    public ZoneKind Kind;
    public string Name = "";
    public Vector2 Pos;
    /// <summary>Where its landmark stands: close to the middle, but never in the way of the road.</summary>
    public Vector2 Landmark;
    /// <summary>The landmark spans the road, and only its two posts are solid.</summary>
    public bool Gate;
    /// <summary>Places of the two posts.</summary>
    public IEnumerable<Vector2> Posts => [Landmark + new Vector2(5.2f, -5.2f), Landmark - new Vector2(5.2f, -5.2f)];
    public float Radius;
    public int Owner = -1;
    /// <summary>0..1 progress of <see cref="Claimant"/>.</summary>
    public float Progress;
    public int Claimant = -1;
    public bool Contested;
    public int Population, StartPopulation;
    public bool IsCity => Kind == ZoneKind.City;
    public bool IsRoute => Kind != ZoneKind.City;
}

public sealed class ResourceField
{
    public int Id;
    public Vector2 Pos;
    public float Amount, StartAmount;
    public int Workers;
}

/// <summary>Scenery that only matters to the eye.</summary>
public readonly record struct Prop(byte Kind, Vector2 Pos, float Angle, float Scale);

public enum PropKind : byte { Tree, Bush, Rock, Lamp, Car, Bench, Boat }

/// <summary>Terrain grid. One cell is 4 x 4 metres.</summary>
public sealed class GameMap
{
    public const float Cell = 4f;
    public const float SeaLevel = 0f;
    public const float DeckHeight = 2.2f;

    public readonly int W, H;
    public readonly float[] Heights;
    public readonly Ground[] Kind;
    public readonly int[] Occupant;
    /// <summary>Goes up whenever something blocks or frees a cell, so stored routes can be refreshed.</summary>
    public int Version { get; private set; }

    public readonly List<Vector2> Starts = [];
    public readonly List<ResourceField> Fields = [];
    public readonly List<Zone> Zones = [];
    public readonly List<Vector2> OilWells = [];
    public readonly List<(string Def, Vector2 Pos, float Angle)> CityBuildings = [];
    public readonly List<Prop> Props = [];
    public readonly List<(Vector2 A, Vector2 B, float Width)> Roads = [];
    public bool HasSea;
    public string Layout = "";

    public float SizeX => W * Cell;
    public float SizeY => H * Cell;

    public GameMap(int w, int h)
    {
        W = w; H = h;
        Heights = new float[(w + 1) * (h + 1)];
        Kind = new Ground[w * h];
        Occupant = new int[w * h];
    }

    public int Index(int x, int y) => y * W + x;
    public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    public bool Inside(Vector2 p) => p.X >= 0 && p.Y >= 0 && p.X < SizeX && p.Y < SizeY;
    public (int X, int Y) CellOf(Vector2 p) => (Math.Clamp((int)(p.X / Cell), 0, W - 1), Math.Clamp((int)(p.Y / Cell), 0, H - 1));
    public int IndexOf(Vector2 p) { var (x, y) = CellOf(p); return y * W + x; }
    public Vector2 Center(int x, int y) => new((x + 0.5f) * Cell, (y + 0.5f) * Cell);
    public Vector2 Center(int index) => Center(index % W, index / W);
    public Vector2 Clamp(Vector2 p, float margin = 2) => new(Math.Clamp(p.X, margin, SizeX - margin), Math.Clamp(p.Y, margin, SizeY - margin));

    public float HeightAt(Vector2 p)
    {
        float fx = Math.Clamp(p.X / Cell, 0, W - 0.001f), fy = Math.Clamp(p.Y / Cell, 0, H - 0.001f);
        int x = (int)fx, y = (int)fy;
        float tx = fx - x, ty = fy - y;
        int i = y * (W + 1) + x;
        float a = Heights[i] + (Heights[i + 1] - Heights[i]) * tx;
        float b = Heights[i + W + 1] + (Heights[i + W + 2] - Heights[i + W + 1]) * tx;
        return a + (b - a) * ty;
    }

    /// <summary>Height a unit stands on: water surface for ships and bridges, ground otherwise.</summary>
    public float SurfaceAt(Vector2 p)
    {
        float h = HeightAt(p);
        return Kind[IndexOf(p)] == Ground.Bridge ? MathF.Max(h, DeckHeight) : MathF.Max(h, SeaLevel - 0.6f);
    }

    public float Slope(int x, int y)
    {
        int i = y * (W + 1) + x;
        float a = Heights[i], b = Heights[i + 1], c = Heights[i + W + 1], d = Heights[i + W + 2];
        return MathF.Max(MathF.Max(a, b), MathF.Max(c, d)) - MathF.Min(MathF.Min(a, b), MathF.Min(c, d));
    }

    public static bool GroundAllows(Ground g, MoveClass m) => m switch
    {
        MoveClass.Ship => g is Ground.Water,
        MoveClass.Hover or MoveClass.Jet => true,
        MoveClass.None => false,
        _ => g is not (Ground.Water or Ground.Cliff)
    };

    public bool Passable(int index, MoveClass m) =>
        m is MoveClass.Hover or MoveClass.Jet || (Occupant[index] == 0 && GroundAllows(Kind[index], m));

    public bool Passable(Vector2 p, MoveClass m) => Inside(p) && Passable(IndexOf(p), m);

    /// <summary>Relative time needed to cross a cell (1 = open ground).</summary>
    public float CostOf(int index, MoveClass m) => Kind[index] switch
    {
        Ground.Road or Ground.Bridge => m == MoveClass.Wheeled ? 0.7f : 0.85f,
        Ground.Urban => 0.95f,
        Ground.Beach => m == MoveClass.Wheeled ? 1.4f : 1.15f,
        Ground.Shallow => m == MoveClass.Tracked ? 1.6f : 2f,
        _ => m == MoveClass.Wheeled ? 1.1f : 1f
    };

    public void Occupy(int x0, int y0, int w, int h, int id)
    {
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
                if (Inside(x, y)) Occupant[Index(x, y)] = id;
        Version++;
    }

    /// <summary>Levels the ground under a building, as construction crews do.</summary>
    public void Level(int x0, int y0, int w, int h)
    {
        if (!Inside(x0, y0) || !Inside(x0 + w - 1, y0 + h - 1)) return;
        float sum = 0;
        for (int y = y0; y <= y0 + h; y++) for (int x = x0; x <= x0 + w; x++) sum += Heights[y * (W + 1) + x];
        float level = MathF.Max(sum / ((w + 1) * (h + 1)), 0.3f);
        for (int y = y0; y <= y0 + h; y++) for (int x = x0; x <= x0 + w; x++) Heights[y * (W + 1) + x] = level;
    }

    public void Free(int id)
    {
        for (int i = 0; i < Occupant.Length; i++)
            if (Occupant[i] == id) Occupant[i] = 0;
        Version++;
    }

    /// <summary>Closest cell the given kind of unit can stand on, or -1.</summary>
    public int NearestPassable(Vector2 p, MoveClass m, int maxRadius = 40)
    {
        var (cx, cy) = CellOf(p);
        if (Passable(Index(cx, cy), m)) return Index(cx, cy);
        for (int r = 1; r <= maxRadius; r++)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x += (y == cy - r || y == cy + r) ? 1 : 2 * r)
                {
                    if (!Inside(x, y) || !Passable(Index(x, y), m)) continue;
                    float d = Vector2.DistanceSquared(Center(x, y), p);
                    if (d < bestDist) { bestDist = d; best = Index(x, y); }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    /// <summary>True when a straight walk between two points never crosses a blocked cell.</summary>
    public bool ClearLine(Vector2 a, Vector2 b, MoveClass m, float margin = 1.2f)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.01f) return true;
        Vector2 step = d / len, side = new Vector2(-step.Y, step.X) * margin;
        for (float t = 0; t <= len; t += Cell * 0.45f)
        {
            Vector2 p = a + step * t;
            if (!Passable(p, m) || !Passable(p + side, m) || !Passable(p - side, m)) return false;
        }
        return true;
    }
}
