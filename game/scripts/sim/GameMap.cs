using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

public enum Ground : byte
{
    Land,
    Road,
    Urban,
    Beach,
    Shallow,
    Water,
    Cliff,
    Bridge,
}

public enum ZoneKind
{
    City,
    Strait,
    Canal,
    Port,
    Pass,
    Pipeline,
    Bridge,
}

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
    public IEnumerable<Vector2> Posts => [Landmark + new Vector2(11.5f, -11.5f), Landmark - new Vector2(11.5f, -11.5f)];

    /// <summary>Whoever stands inside this circle holds the place.</summary>
    public float Radius;

    /// <summary>Size of the built-up area around it.</summary>
    public float Extent;

    /// <summary>Its landmark lies in ruins: the place earns only half until somebody rebuilds it.</summary>
    public bool Ruined;
    public int LandmarkId;
    public int Owner = -1;

    /// <summary>0..1 progress of <see cref="Claimant"/>.</summary>
    public float Progress;
    public int Claimant = -1;
    public bool Contested;
    public int Population,
        StartPopulation;
    public bool IsCity => Kind == ZoneKind.City;
    public bool IsRoute => Kind != ZoneKind.City;
}

public sealed class ResourceField
{
    public int Id;
    public Vector2 Pos;
    public float Amount,
        StartAmount;
    public int Workers;
}

/// <summary>One piece of a bridge between two piers. It can be blown up and rebuilt by itself.</summary>
public sealed class BridgeSection
{
    public Vector2 Pos,
        Dir;
    public float Length;
    public readonly List<int> Cells = [];
    public bool Broken;
    public int EntityId;
}

/// <summary>Scenery that only matters to the eye.</summary>
public readonly record struct Prop(byte Kind, Vector2 Pos, float Angle, float Scale);

public enum PropKind : byte
{
    Tree,
    Bush,
    Rock,
    Lamp,
    Car,
    Bench,
    Boat,
}

/// <summary>Terrain grid. One cell is 8 x 8 metres; the height of the ground is known every 4 metres.</summary>
public sealed class GameMap
{
    public const float Cell = 8f;

    /// <summary>Height points along one side of a cell.</summary>
    public const int Fine = 2;

    /// <summary>What is wrong with this map, or empty; and how many had to be drawn until one was right.</summary>
    public string Flaw = "";
    public int Attempts;

    /// <summary>Metres between two height points.</summary>
    public const float Step = Cell / Fine;
    public const float SeaLevel = 0f;

    /// <summary>Height of all bridges. Where warships sail they are high enough to pass below.</summary>
    public float DeckHeight = 4.6f;

    /// <summary>Cells along one side of a block. Blocks are the unit in which changes of the ground are tracked.</summary>
    public const int Block = 8;

    public readonly int W,
        H;

    /// <summary>Height points in one row and in one column; <see cref="Heights"/> is stored row by row.</summary>
    public readonly int Row,
        Rows;
    public readonly float[] Heights;
    public readonly Ground[] Kind;
    public readonly int[] Occupant;

    /// <summary>Deep water below a high bridge, clear of its piers.</summary>
    public readonly bool[] Fairway;

    /// <summary>Goes up whenever something blocks or frees a cell, so stored routes can be refreshed.</summary>
    public int Version { get; private set; }
    public readonly int BlocksX,
        BlocksY;

    /// <summary>For every block the <see cref="Version"/> of its latest change.</summary>
    public readonly int[] BlockStamp;

    public readonly List<Vector2> Starts = [];
    public readonly List<ResourceField> Fields = [];
    public readonly List<Zone> Zones = [];
    public readonly List<Vector2> OilWells = [];
    public readonly List<(string Def, Vector2 Pos, float Angle)> CityBuildings = [];

    /// <summary>Cells of the lawns between the houses of a town.</summary>
    public readonly HashSet<int> Parks = [];
    public readonly List<Prop> Props = [];
    public readonly List<(Vector2 A, Vector2 B, float Width)> Roads = [];
    public readonly List<BridgeSection> Bridges = [];

    /// <summary>Anchorages beside the bases, on maps with a sea.</summary>
    public readonly List<Vector2> Harbours = [];
    public bool HasSea;
    public string Layout = "";

    public float SizeX => W * Cell;
    public float SizeY => H * Cell;

    public GameMap(int w, int h)
    {
        W = w;
        H = h;
        Row = w * Fine + 1;
        Rows = h * Fine + 1;
        Heights = new float[Row * Rows];
        Kind = new Ground[w * h];
        Occupant = new int[w * h];
        Fairway = new bool[w * h];
        BlocksX = (w + Block - 1) / Block;
        BlocksY = (h + Block - 1) / Block;
        BlockStamp = new int[BlocksX * BlocksY];
    }

    /// <summary>Must be called after passable cells changed, so that stored routes are checked again.</summary>
    public void Touch(int x0, int y0, int w, int h)
    {
        Version++;
        for (int y = Math.Max(0, y0 / Block); y <= Math.Min(BlocksY - 1, (y0 + h - 1) / Block); y++)
        for (int x = Math.Max(0, x0 / Block); x <= Math.Min(BlocksX - 1, (x0 + w - 1) / Block); x++)
            BlockStamp[y * BlocksX + x] = Version;
    }

    public int Index(int x, int y) => y * W + x;

    public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;

    /// <summary>Direction in which a headquarters at this place looks: towards the middle of the map, but along the grid.</summary>
    public Vector2 Front(Vector2 start) => Geo.Dir(MathF.Round(Geo.Angle(new Vector2(SizeX, SizeY) / 2 - start) / (MathF.PI / 2)) * (MathF.PI / 2));

    public bool Inside(Vector2 p) => p.X >= 0 && p.Y >= 0 && p.X < SizeX && p.Y < SizeY;

    public (int X, int Y) CellOf(Vector2 p) => (Math.Clamp((int)(p.X / Cell), 0, W - 1), Math.Clamp((int)(p.Y / Cell), 0, H - 1));

    public int IndexOf(Vector2 p)
    {
        var (x, y) = CellOf(p);
        return y * W + x;
    }

    public Vector2 Center(int x, int y) => new((x + 0.5f) * Cell, (y + 0.5f) * Cell);

    public Vector2 Center(int index) => Center(index % W, index / W);

    public Vector2 Clamp(Vector2 p, float margin = 2) => new(Math.Clamp(p.X, margin, SizeX - margin), Math.Clamp(p.Y, margin, SizeY - margin));

    public float HeightAt(Vector2 p)
    {
        float fx = Math.Clamp(p.X / Step, 0, Row - 1.001f),
            fy = Math.Clamp(p.Y / Step, 0, Rows - 1.001f);
        int x = (int)fx,
            y = (int)fy;
        float tx = fx - x,
            ty = fy - y;
        int i = y * Row + x;
        float a = Heights[i] + (Heights[i + 1] - Heights[i]) * tx;
        float b = Heights[i + Row] + (Heights[i + Row + 1] - Heights[i + Row]) * tx;
        return a + (b - a) * ty;
    }

    /// <summary>Height a unit stands on: water surface for ships and bridges, ground otherwise.</summary>
    public float SurfaceAt(Vector2 p)
    {
        float h = HeightAt(p);
        return Kind[IndexOf(p)] == Ground.Bridge ? MathF.Max(h, DeckHeight) : MathF.Max(h, SeaLevel - 0.6f);
    }

    /// <summary>Difference between the highest and the lowest point of a cell.</summary>
    public float Slope(int x, int y)
    {
        float low = float.MaxValue,
            high = float.MinValue;
        for (int j = 0; j <= Fine; j++)
        for (int k = 0; k <= Fine; k++)
        {
            float h = Heights[(y * Fine + j) * Row + x * Fine + k];
            low = MathF.Min(low, h);
            high = MathF.Max(high, h);
        }
        return high - low;
    }

    /// <summary>From this slope on a cell counts as a cliff that no vehicle can climb.</summary>
    public const float CliffSlope = 8.4f;

    public static bool GroundAllows(Ground g, MoveClass m) =>
        m switch
        {
            MoveClass.Ship => g is Ground.Water,
            MoveClass.Hover or MoveClass.Jet or MoveClass.Wing => true,
            MoveClass.None => false,
            _ => g is not (Ground.Water or Ground.Cliff),
        };

    public bool Passable(int index, MoveClass m) =>
        m is MoveClass.Hover or MoveClass.Jet or MoveClass.Wing
        || (Occupant[index] == 0 && (GroundAllows(Kind[index], m) || (m == MoveClass.Ship && Fairway[index] && Kind[index] == Ground.Bridge)));

    public bool Passable(Vector2 p, MoveClass m) => Inside(p) && Passable(IndexOf(p), m);

    /// <summary>Relative time needed to cross a cell (1 = open ground).</summary>
    public float CostOf(int index, MoveClass m) =>
        Kind[index] switch
        {
            Ground.Road or Ground.Bridge => m == MoveClass.Wheeled ? 0.7f : 0.85f,
            Ground.Urban => 0.95f,
            Ground.Beach => m == MoveClass.Wheeled ? 1.4f : 1.15f,
            Ground.Shallow => m == MoveClass.Tracked ? 1.6f : 2f,
            _ => m == MoveClass.Wheeled ? 1.1f : 1f,
        };

    public void Occupy(int x0, int y0, int w, int h, int id)
    {
        for (int y = y0; y < y0 + h; y++)
        for (int x = x0; x < x0 + w; x++)
            if (Inside(x, y))
                Occupant[Index(x, y)] = id;
        Touch(x0, y0, w, h);
    }

    /// <summary>Levels the ground under a building, as construction crews do.</summary>
    public void Level(int x0, int y0, int w, int h)
    {
        if (!Inside(x0, y0) || !Inside(x0 + w - 1, y0 + h - 1))
            return;
        float sum = 0;
        for (int y = y0 * Fine; y <= (y0 + h) * Fine; y++)
        for (int x = x0 * Fine; x <= (x0 + w) * Fine; x++)
            sum += Heights[y * Row + x];
        float level = MathF.Max(sum / ((w * Fine + 1) * (h * Fine + 1)), 0.4f);
        for (int y = y0 * Fine; y <= (y0 + h) * Fine; y++)
        for (int x = x0 * Fine; x <= (x0 + w) * Fine; x++)
            Heights[y * Row + x] = level;
    }

    /// <summary>Clears the ground under a building that is gone.</summary>
    public void Free(int id, int x0, int y0, int w, int h)
    {
        for (int y = y0; y < y0 + h; y++)
        for (int x = x0; x < x0 + w; x++)
            if (Inside(x, y) && Occupant[Index(x, y)] == id)
                Occupant[Index(x, y)] = 0;
        Touch(x0, y0, w, h);
    }

    /// <summary>What a cell is without anything built over it.</summary>
    public Ground NaturalKind(int index)
    {
        float h = HeightAt(Center(index));
        return h < -2.4f ? Ground.Water
            : h < -0.15f ? Ground.Shallow
            : Slope(index % W, index / W) > CliffSlope ? Ground.Cliff
            : h < 1.9f ? Ground.Beach
            : Ground.Land;
    }

    /// <summary>Drops a piece of a bridge into the water, or puts it back.</summary>
    public void SetBridge(BridgeSection s, bool whole)
    {
        s.Broken = !whole;
        int x0 = W,
            y0 = H,
            x1 = 0,
            y1 = 0;
        foreach (int i in s.Cells)
        {
            Kind[i] = whole ? Ground.Bridge : NaturalKind(i);
            x0 = Math.Min(x0, i % W);
            x1 = Math.Max(x1, i % W);
            y0 = Math.Min(y0, i / W);
            y1 = Math.Max(y1, i / W);
        }
        if (s.Cells.Count > 0)
            Touch(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    /// <summary>Digs a crater. Dry land stays dry, and buildings keep their level ground.</summary>
    public bool Crater(Vector2 at, float radius, float depth)
    {
        bool changed = false;
        int x0 = Math.Max(Fine, (int)((at.X - radius) / Step)),
            y0 = Math.Max(Fine, (int)((at.Y - radius) / Step)),
            x1 = Math.Min(Row - 1 - Fine, (int)((at.X + radius) / Step) + 1),
            y1 = Math.Min(Rows - 1 - Fine, (int)((at.Y + radius) / Step) + 1);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float t = Vector2.Distance(new Vector2(x, y) * Step, at) / radius;
            if (t >= 1 || Built(x, y))
                continue;
            ref float h = ref Heights[y * Row + x];
            if (h < 0.7f)
                continue;
            // a bowl with a low rim of thrown-out earth
            float shape = t < 0.72f ? 1 - (t / 0.72f) * (t / 0.72f) : -0.22f * MathF.Sin((t - 0.72f) / 0.28f * MathF.PI);
            h = MathF.Max(h - depth * shape, 0.6f);
            changed = true;
        }
        return changed;
    }

    /// <summary>Does this height point touch a cell with a building on it?</summary>
    private bool Built(int x, int y)
    {
        for (int cy = (y - 1) / Fine; cy <= y / Fine; cy++)
        for (int cx = (x - 1) / Fine; cx <= x / Fine; cx++)
            if (Inside(cx, cy) && Occupant[Index(cx, cy)] != 0)
                return true;
        return false;
    }

    /// <summary>Closest cell the given kind of unit can stand on, or -1.</summary>
    public int NearestPassable(Vector2 p, MoveClass m, int maxRadius = 40)
    {
        var (cx, cy) = CellOf(p);
        if (Passable(Index(cx, cy), m))
            return Index(cx, cy);
        for (int r = 1; r <= maxRadius; r++)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x += (y == cy - r || y == cy + r) ? 1 : 2 * r)
            {
                if (!Inside(x, y) || !Passable(Index(x, y), m))
                    continue;
                float d = Vector2.DistanceSquared(Center(x, y), p);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = Index(x, y);
                }
            }
            if (best >= 0)
                return best;
        }
        return -1;
    }

    /// <summary>True when a straight walk between two points never crosses a blocked cell.</summary>
    public bool ClearLine(Vector2 a, Vector2 b, MoveClass m, float margin = 1.2f)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 0.01f)
            return true;
        Vector2 step = d / len,
            side = new Vector2(-step.Y, step.X) * margin;
        for (float t = 0; t <= len; t += Cell * 0.45f)
        {
            Vector2 p = a + step * t;
            if (!Passable(p, m) || !Passable(p + side, m) || !Passable(p - side, m))
                return false;
        }
        return true;
    }
}
