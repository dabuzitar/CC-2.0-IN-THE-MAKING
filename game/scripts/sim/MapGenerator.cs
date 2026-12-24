using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Builds a battlefield from a country's climate and coastline. The half that belongs to one side is a
/// rotated copy of the other half, so nobody starts with better ground.
/// </summary>
public sealed class MapGenerator
{
    private readonly Rng _rng;
    private readonly BiomeDef _biome;
    private readonly CountryDef _country;
    private readonly int _players;
    private readonly GameMap _map;
    private readonly int _n;
    private readonly float[] _noiseSeed = new float[8];

    private MapGenerator(CountryDef country, BiomeDef biome, int cells, int players, int seed)
    {
        _rng = new Rng(seed);
        _biome = biome;
        _country = country;
        _players = players;
        _n = cells;
        _map = new GameMap(cells, cells);
        for (int i = 0; i < _noiseSeed.Length; i++)
            _noiseSeed[i] = _rng.Range(0f, 1000f);
    }

    public static readonly Dictionary<string, int> Sizes = new()
    {
        ["small"] = 288,
        ["medium"] = 384,
        ["large"] = 512,
    };

    public static GameMap Create(CountryDef country, BiomeDef biome, string size, int players, int seed)
    {
        for (int attempt = 0; ; attempt++)
        {
            var g = new MapGenerator(country, biome, Sizes.GetValueOrDefault(size, 168), players, seed + attempt * 7919);
            g.Build();
            if (g.IsFair() || attempt == 9)
                return g._map;
        }
    }

    // ----- symmetry -------------------------------------------------------

    private float Size => _n * GameMap.Cell;

    /// <summary>All mirrored copies of a point: 2 for a duel, 4 for bigger matches.</summary>
    private Vector2[] Copies(Vector2 p)
    {
        var half = new Vector2(Size / 2);
        Vector2 q = p - half;
        return _players <= 2 ? [p, half - q] : [p, half + new Vector2(-q.Y, q.X), half - q, half + new Vector2(q.Y, -q.X)];
    }

    private float Noise(float x, float y, int channel)
    {
        x += _noiseSeed[channel];
        y += _noiseSeed[(channel + 3) % 8];
        int xi = (int)MathF.Floor(x),
            yi = (int)MathF.Floor(y);
        float tx = x - xi,
            ty = y - yi;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        static float Hash(int a, int b)
        {
            uint h = (uint)(a * 374761393 + b * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
        }
        float a = Hash(xi, yi),
            b = Hash(xi + 1, yi),
            c = Hash(xi, yi + 1),
            d = Hash(xi + 1, yi + 1);
        return (a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty) * 2 - 1;
    }

    private float Fractal(Vector2 p, float scale, int channel, int octaves = 4)
    {
        float sum = 0,
            amp = 1,
            norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(p.X / scale, p.Y / scale, channel) * amp;
            norm += amp;
            amp *= 0.5f;
            scale *= 0.5f;
        }
        return sum / norm;
    }

    /// <summary>Same value at every mirrored copy.</summary>
    private float Fair(Vector2 p, float scale, int channel, int octaves = 4)
    {
        float s = 0;
        var copies = Copies(p);
        foreach (var c in copies)
            s += Fractal(c, scale, channel, octaves);
        return s / MathF.Sqrt(copies.Length);
    }

    // ----- main steps -----------------------------------------------------

    /// <summary>Radius of the level ground every base starts on.</summary>
    public const float BaseRadius = 122;

    private void Build()
    {
        string layout = _biome.Layouts.Length > 0 ? _biome.Layouts[_rng.Range(0, _biome.Layouts.Length)] : "river";
        if (_country.Coastal && layout is "plain" or "pass" && _rng.Chance(0.35f))
            layout = "strait";
        if (!_country.Coastal && layout is "strait" or "coast")
            layout = _rng.Chance(0.5f) ? "pass" : "river";
        if (_players > 2 && layout is "strait" or "coast" or "river")
            layout = "lake";
        _map.Layout = layout;

        PlaceStarts();
        PlaceHarbours(layout);
        ShapeTerrain(layout);
        PlaceRoute(layout);
        PlaceCities(layout);
        PlaceResources();
        BuildRoads();
        PlaceLandmarks();
        Scatter();
    }

    private void PlaceStarts()
    {
        float inset = 152 + Size * 0.03f;
        var p = new Vector2(inset + _rng.Range(0f, Size * 0.025f), inset + _rng.Range(0f, Size * 0.04f));
        var copies = Copies(p);
        for (int i = 0; i < Math.Max(2, _players); i++)
            _map.Starts.Add(copies[i]);
    }

    private readonly List<(Vector2 A, Vector2 B)> _channels = [];

    /// <summary>On maps with a sea every base gets a bay close by, joined to the open water by a channel along the edge.</summary>
    private void PlaceHarbours(string layout)
    {
        if (layout is not ("strait" or "coast" or "islands"))
            return;
        Vector2 s = _map.Starts[0],
            bay = s + new Vector2(BaseRadius + 86, -34);
        Vector2 bend = new(Size * 0.6f, Size * 0.055f),
            mouth = new(Size - 40, 40);
        Vector2[][] ways = [Copies(bay), Copies(bend), Copies(mouth)];
        for (int i = 0; i < _map.Starts.Count; i++)
        {
            _map.Harbours.Add(ways[0][i]);
            _channels.Add((ways[0][i], ways[1][i]));
            _channels.Add((ways[1][i], ways[2][i]));
        }
    }

    /// <summary>Distance from the diagonal that separates the two sides.</summary>
    private float FrontLine(Vector2 p) => (p.X + p.Y - Size) / MathF.Sqrt(2);

    /// <summary>How mountainous a spot is, 0..1. High ranges are barriers with passes between them.</summary>
    private float Mountain(Vector2 p)
    {
        float region = Smooth((Fair(p, 540, 6, 2) + 0.12f + (_biome.Hills - 6) * 0.05f) * 2.4f);
        if (region <= 0)
            return 0;
        float ridge = 1 - MathF.Abs(Fair(p, 330, 4, 3)) * 2.3f;
        return Math.Clamp((ridge - 0.42f) / 0.58f, 0, 1) * region;
    }

    private void ShapeTerrain(string layout)
    {
        int n1 = _n + 1;
        float hills = _biome.Hills,
            peak = 22 + hills * 3.2f;
        _map.HasSea = layout is "strait" or "coast" or "islands";
        System.Threading.Tasks.Parallel.For(0, n1, y =>
        {
            for (int x = 0; x < n1; x++)
            {
                var p = new Vector2(x, y) * GameMap.Cell;
                // rolling country, never low enough to flood
                float roll = Fair(p, 340, 0) * hills * 1.5f + Fair(p, 88, 1, 3) * hills * 0.5f;
                float h = 4.2f + (roll > 0 ? roll : roll * 0.32f);
                float m = Mountain(p);
                if (m > 0)
                    h += MathF.Pow(m, 1.25f) * peak * (1 + Fair(p, 46, 7, 3) * 0.55f);
                float wobble = Fair(p, 170, 2, 3) * 34;

                switch (layout)
                {
                    case "strait":
                    {
                        float d = MathF.Abs(FrontLine(p)) - 58 - wobble * 0.8f;
                        h = Math.Min(h, Lerp(-8, h, Smooth(d / 44)));
                        break;
                    }
                    case "river":
                    {
                        float bend = MathF.Sin((p.X - p.Y) / Size * 7.5f) * 46;
                        float d = MathF.Abs(FrontLine(p) + (_players <= 2 ? OddBend(p, bend) * Smooth(MathF.Abs(p.X - p.Y) / 160) : 0)) - 17 - wobble * 0.12f;
                        h = Math.Min(h, Lerp(-4f, h, Smooth(d / 34)));
                        break;
                    }
                    case "coast":
                    {
                        // sea in the two corners that hold no base
                        float d = MathF.Min(Vector2.Distance(p, new(Size, 0)), Vector2.Distance(p, new(0, Size))) - Size * 0.33f - wobble * 1.6f;
                        h = Math.Min(h, Lerp(-8, h, Smooth(d / 52)));
                        break;
                    }
                    case "lake":
                    {
                        float d = Vector2.Distance(p, new(Size / 2)) - Size * 0.1f - wobble;
                        h = Math.Min(h, Lerp(-6, h, Smooth(d / 46)));
                        break;
                    }
                    case "islands":
                    {
                        float land = Fair(p, 230, 5, 3) * 1.3f + 0.3f;
                        foreach (var s in _map.Starts)
                            land = MathF.Max(land, 1.7f - Vector2.Distance(p, s) / (BaseRadius + 60));
                        land = MathF.Max(land, 1.3f - Vector2.Distance(p, new(Size / 2)) / (Size * 0.13f));
                        land = MathF.Max(land, 1 - MathF.Abs(MathF.Abs(p.X - p.Y) - wobble) / 74f);
                        h = Lerp(-8, h, Smooth(land * 1.6f));
                        break;
                    }
                    case "pass":
                    {
                        float ridge = Smooth(1 - MathF.Abs(FrontLine(p) + wobble * 0.7f * MathF.Sign(p.X - p.Y)) / 92f);
                        float gap = MathF.Min(MathF.Abs(p.X - p.Y), MathF.Min(MathF.Abs(MathF.Abs(p.X - p.Y) - Size * 0.46f), Size)) / 62f;
                        h += ridge * Smooth(gap - 0.5f) * (34 + hills * 2.4f) * (1 + Fair(p, 40, 7, 3) * 0.5f);
                        break;
                    }
                }

                // small streams wander through the open country; every vehicle can wade through them
                if (layout is "plain" or "pass" or "river" or "lake" && m < 0.05f)
                {
                    float s = MathF.Abs(Fair(p, 480, 3, 2));
                    if (s < 0.03f)
                        h = MathF.Min(h, Lerp(-0.75f, h, Smooth((s - 0.006f) / 0.024f)));
                }

                foreach (var (a, b) in _channels)
                {
                    float d = Geo.SegmentDistance(p, a, b) - 46 - wobble * 0.35f;
                    if (d < 40)
                        h = Math.Min(h, Lerp(-7.5f, h, Smooth(d / 40)));
                }

                // a gentle rim keeps the edge of the map from looking cut off
                float edge = MathF.Min(MathF.Min(p.X, p.Y), MathF.Min(Size - p.X, Size - p.Y));
                if (h > 0 && !_map.HasSea)
                    h += Smooth(1 - edge / 60) * hills * 1.8f;

                foreach (var s in _map.Starts)
                    h = Lerp(3f, h, Smooth((Vector2.Distance(p, s) - BaseRadius) / 66));
                _map.Heights[y * n1 + x] = h;
            }
        });
        Classify();
    }

    /// <summary>Bend that flips sign for the mirrored half, keeping both banks identical.</summary>
    private float OddBend(Vector2 p, float bend) => MathF.Sign(p.X - p.Y) * MathF.Abs(bend) * 0.8f;

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private void Classify() => Classify(0, 0, _n - 1, _n - 1);

    private void Classify(int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(0, y0); y <= Math.Min(_n - 1, y1); y++)
        for (int x = Math.Max(0, x0); x <= Math.Min(_n - 1, x1); x++)
        {
            int i = _map.Index(x, y);
            if (_map.Kind[i] is Ground.Bridge or Ground.Road or Ground.Urban)
                continue;
            _map.Kind[i] = _map.NaturalKind(i);
            // a two-cell border keeps units from leaving the map
            if ((x == 0 || y == 0 || x == _n - 1 || y == _n - 1) && _map.Kind[i] != Ground.Water)
                _map.Kind[i] = Ground.Cliff;
        }
    }

    private void Flatten(Vector2 p, float radius, float height, float blend = 14)
    {
        int n1 = _n + 1,
            r = (int)((radius + blend) / GameMap.Cell) + 2;
        var (cx, cy) = _map.CellOf(p);
        for (int y = Math.Max(0, cy - r); y <= Math.Min(_n, cy + r); y++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(_n, cx + r); x++)
        {
            float d = Vector2.Distance(new Vector2(x, y) * GameMap.Cell, p);
            if (d > radius + blend)
                continue;
            ref float h = ref _map.Heights[y * n1 + x];
            h = Lerp(height, h, Smooth((d - radius) / blend));
        }
        Classify(cx - r, cy - r, cx + r, cy + r);
    }

    // ----- the place both sides fight for ---------------------------------

    private void PlaceRoute(string layout)
    {
        var mid = new Vector2(Size / 2);
        string name = _country.TradeRoute == "" ? "Central Crossing" : _country.TradeRoute;
        ZoneKind kind = layout switch
        {
            "strait" => ZoneKind.Strait,
            "coast" => ZoneKind.Port,
            "islands" => ZoneKind.Strait,
            "river" => ZoneKind.Bridge,
            "lake" => ZoneKind.Canal,
            "pass" => ZoneKind.Pass,
            _ => ZoneKind.Pipeline,
        };

        if (layout is "strait" or "river" or "lake" or "islands")
        {
            float island =
                layout == "strait" ? 38
                : layout == "lake" ? 46
                : 0;
            if (island > 0)
                Flatten(mid, island, 2.6f, 22);
            float reach =
                layout == "strait" ? 150
                : layout == "lake" ? Size * 0.1f + 96
                : 84;
            Bridge(mid, new Vector2(1, 1) / MathF.Sqrt(2), reach);
            if (_players > 2)
                Bridge(mid, new Vector2(1, -1) / MathF.Sqrt(2), reach);
            if (layout is "river" or "strait")
            {
                float side = Size * (layout == "river" ? 0.27f : 0.3f);
                foreach (var c in Copies(mid + new Vector2(side, -side) / MathF.Sqrt(2)).Take(2))
                    Bridge(c, new Vector2(1, 1) / MathF.Sqrt(2), reach + 34);
            }
        }
        else
            Flatten(mid, 46, layout == "pass" ? 5f : 4f, 44);
        _map.Zones.Add(
            new Zone
            {
                Id = 1,
                Kind = kind,
                Name = name,
                Pos = mid,
                Radius = 30,
                Extent = 30,
            }
        );
    }

    private readonly List<(Vector2 End, Vector2 Outward)> _bridgeEnds = [];

    /// <summary>Lays a passable strip over water and ramps its ends down to the banks.</summary>
    private void Bridge(Vector2 center, Vector2 dir, float reach)
    {
        float first = float.MaxValue,
            last = float.MinValue;
        for (int y = 0; y < _n; y++)
        for (int x = 0; x < _n; x++)
        {
            Vector2 d = _map.Center(x, y) - center;
            float along = MathF.Abs(Vector2.Dot(d, dir)),
                across = MathF.Abs(d.X * dir.Y - d.Y * dir.X);
            int i = _map.Index(x, y);
            if (along <= reach && across <= 6.2f && _map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Beach)
                _map.Kind[i] = Ground.Bridge;
            else if (along <= reach + 10 && across <= 9 && _map.Kind[i] == Ground.Cliff)
                _map.Kind[i] = Ground.Land;
        }
        // every stretch over water becomes sections of about 24 metres
        for (float t = -reach; t < reach; t++)
        {
            if (_map.Kind[_map.IndexOf(center + dir * t)] != Ground.Bridge)
                continue;
            float from = t;
            while (t < reach && _map.Kind[_map.IndexOf(center + dir * t)] == Ground.Bridge)
                t++;
            float length = t - from;
            (first, last) = (MathF.Min(first, from), MathF.Max(last, t));
            RaiseBanks(center, dir, from, t);
            if (length < 6)
                continue;
            int n = Math.Max(1, (int)MathF.Round(length / 24));
            for (int k = 0; k < n; k++)
                AddSection(center + dir * (from + length * (k + 0.5f) / n), dir, length / n, k == 0, k == n - 1);
        }
        if (first > last)
            return;
        // the road itself ends just behind the banks; BuildRoads leads it on to the next town
        const float approach = 16;
        Vector2 a = center + dir * (first - approach),
            b = center + dir * (last + approach);
        _map.Roads.Add((a, b, 9));
        _bridgeEnds.Add((a, -dir));
        _bridgeEnds.Add((b, dir));
    }

    private void AddSection(Vector2 pos, Vector2 dir, float length, bool first, bool last)
    {
        var s = new BridgeSection
        {
            Pos = pos,
            Dir = dir,
            Length = length,
        };
        var (cx, cy) = _map.CellOf(pos);
        for (int y = cy - 7; y <= cy + 7; y++)
        for (int x = cx - 7; x <= cx + 7; x++)
        {
            if (!_map.Inside(x, y) || _map.Kind[_map.Index(x, y)] != Ground.Bridge)
                continue;
            Vector2 d = _map.Center(x, y) - pos;
            float along = Vector2.Dot(d, dir),
                across = MathF.Abs(d.X * dir.Y - d.Y * dir.X);
            if (across <= 6.3f && (along >= -length / 2 || first && along > -length / 2 - 6) && (along < length / 2 || last && along < length / 2 + 6))
                s.Cells.Add(_map.Index(x, y));
        }
        _map.Bridges.Add(s);
    }

    /// <summary>Raises the banks to the height of the deck, so that the road runs onto the bridge without a step.</summary>
    private void RaiseBanks(Vector2 center, Vector2 dir, float first, float last)
    {
        const float ramp = 20;
        int n1 = _n + 1,
            r = (int)(((last - first) / 2 + ramp + 16) / GameMap.Cell) + 2;
        var (cx, cy) = _map.CellOf(center + dir * ((first + last) / 2));
        for (int y = Math.Max(0, cy - r); y <= Math.Min(_n, cy + r); y++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(_n, cx + r); x++)
        {
            Vector2 d = new Vector2(x, y) * GameMap.Cell - center;
            float along = Vector2.Dot(d, dir),
                across = MathF.Abs(d.X * dir.Y - d.Y * dir.X),
                beyond = MathF.Max(first - along, along - last);
            if (beyond is < -5 or > ramp || across > 15)
                continue;
            ref float h = ref _map.Heights[y * n1 + x];
            float want = Lerp(GameMap.DeckHeight, h, Smooth(beyond / ramp));
            if (want > h)
                h = Lerp(want, h, Smooth((across - 7) / 8));
        }
    }

    // ----- cities ---------------------------------------------------------

    /// <summary>One big city and several towns, far from the bases and from each other.</summary>
    private void PlaceCities(string layout)
    {
        var mid = new Vector2(Size / 2);
        string[] names = _country.Cities.Length > 0 ? _country.Cities : ["Old Town", "Harbour District", "New Quarter", "Hill Town"];
        var spots = new List<(Vector2 Pos, int Blocks)>();
        bool capital = layout is "plain" or "pass" or "coast"; // around the prize in the middle
        if (capital)
            spots.Add(
                (
                    mid,
                    layout == "pass" ? 3
                    : _n > 330 ? 5
                    : 4
                )
            );

        int pairs =
            _players > 2 ? 1
            : _n > 450 ? 3
            : 2;
        for (int k = 0; k < pairs; k++)
        {
            int blocks =
                k == 0 ? (_n > 330 ? 4 : 3)
                : _n > 330 ? 3
                : 2;
            float radius = blocks * 40 + 26,
                best = float.MinValue;
            Vector2 pick = default;
            for (int i = 0; i < 160; i++)
            {
                var p = new Vector2(_rng.Range(radius + 14, Size - radius - 14), _rng.Range(radius + 14, Size - radius - 14));
                var twins = Copies(p);
                float room = twins.Skip(1).Min(c => Vector2.Distance(c, p));
                if (room < radius * 2 + 120)
                    continue;
                float bases = _map.Starts.Min(s => Vector2.Distance(s, p)) - radius - BaseRadius;
                if (bases < 60)
                    continue;
                float others = spots.Count == 0 ? 400 : spots.Min(o => Vector2.Distance(o.Pos, p) - o.Blocks * 40 - radius);
                if (others < 90)
                    continue;
                if (_channels.Any(c => Geo.SegmentDistance(p, c.A, c.B) < radius * 0.7f + 40))
                    continue;
                float wet = 0,
                    steep = 0;
                for (int q = 0; q < 24; q++)
                {
                    float h = _map.HeightAt(p + Geo.Dir(q * 2.4f) * radius * MathF.Sqrt((q + 0.5f) / 24));
                    if (h < 1)
                        wet++;
                    steep += MathF.Max(0, h - 16) / 24;
                }
                if (wet > (layout is "strait" or "river" or "coast" or "islands" ? 7 : 3))
                    continue;
                float score = MathF.Min(others, 420) + MathF.Min(bases, 380) * 0.8f - steep * 26 - wet * 14 + _rng.Range(0f, 60f);
                if (score > best)
                {
                    best = score;
                    pick = p;
                }
            }
            if (best == float.MinValue)
                continue;
            foreach (var c in Copies(pick).Take(Math.Max(2, _players)))
                spots.Add((c, blocks));
        }

        int id = 2,
            named = 0;
        foreach (var (pos, blocks) in spots)
        {
            float radius = blocks * 40 + 26;
            if (pos != mid)
            {
                // the ground a city stands on is almost level, whatever was there before
                float mean = 0;
                for (int q = 0; q < 24; q++)
                    mean += MathF.Max(2.4f, MathF.Min(14, _map.HeightAt(pos + Geo.Dir(q * 2.4f) * radius * MathF.Sqrt((q + 0.5f) / 24)))) / 24;
                LevelCity(pos, radius, mean);
            }
            else if (capital)
                LevelCity(pos, radius, layout == "pass" ? 5 : 4);
            int people = BuildCity(pos, blocks, pos == mid);
            if (people == 0)
                continue;
            _map.Zones.Add(
                new Zone
                {
                    Id = id++,
                    Kind = ZoneKind.City,
                    Name = named < names.Length ? names[named] : $"{names[named % names.Length]} {(named / names.Length == 1 ? "New Town" : "Heights")}",
                    Pos = pos,
                    Radius = MathF.Min(radius, 58),
                    Extent = radius,
                    Population = people,
                    StartPopulation = people,
                }
            );
            named++;
        }
        RemoveStreetScraps(14);
        // both sides must find equally rich cities
        foreach (var twins in _map.Zones.Where(z => z.IsCity && z.Pos != mid).GroupBy(z => z.Extent))
        {
            int people = (int)twins.Average(z => z.Population) / 10 * 10;
            foreach (var z in twins)
                z.Population = z.StartPopulation = people;
        }
    }

    /// <summary>Levels the ground for a city but leaves rivers and the sea alone.</summary>
    private void LevelCity(Vector2 p, float radius, float height)
    {
        const float blend = 70;
        int n1 = _n + 1,
            r = (int)((radius + blend) / GameMap.Cell) + 2;
        var (cx, cy) = _map.CellOf(p);
        for (int y = Math.Max(0, cy - r); y <= Math.Min(_n, cy + r); y++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(_n, cx + r); x++)
        {
            float d = Vector2.Distance(new Vector2(x, y) * GameMap.Cell, p);
            if (d > radius + blend)
                continue;
            ref float h = ref _map.Heights[y * n1 + x];
            float flat = Lerp(height, h, Smooth((d - radius) / blend));
            h =
                h > 2.2f ? flat
                : h < 0.4f ? h
                : Lerp(h, flat, (h - 0.4f) / 1.8f);
        }
        Classify(cx - r, cy - r, cx + r, cy + r);
    }

    /// <summary>Water and cliffs can cut a street into pieces; bits that lead nowhere become open land again.</summary>
    private void RemoveStreetScraps(int smallest)
    {
        var seen = new bool[_n * _n];
        var piece = new List<int>();
        for (int start = 0; start < seen.Length; start++)
        {
            if (seen[start] || _map.Kind[start] != Ground.Road)
                continue;
            piece.Clear();
            piece.Add(start);
            seen[start] = true;
            for (int k = 0; k < piece.Count; k++)
            {
                int x = piece[k] % _n,
                    y = piece[k] / _n;
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    if (_map.Inside(nx, ny) && _map.Index(nx, ny) is var i && !seen[i] && _map.Kind[i] == Ground.Road)
                    {
                        seen[i] = true;
                        piece.Add(i);
                    }
            }
            if (piece.Count < smallest)
                foreach (int i in piece)
                    _map.Kind[i] = Ground.Land;
        }
    }

    private static readonly (string Id, int Size, int People)[] CityKinds =
    [
        ("house", 2, 40),
        ("shop", 2, 30),
        ("apartment", 3, 240),
        ("office", 3, 200),
        ("tower", 3, 420),
        ("school", 4, 160),
        ("hospital", 4, 200),
        ("landmark", 4, 30),
    ];

    /// <summary>Street grid with taller buildings towards the middle. Returns the number of inhabitants.</summary>
    private int BuildCity(Vector2 center, int blocks, bool keepMiddleOpen)
    {
        const int lot = 4,
            street = 2; // cells
        var (cx, cy) = _map.CellOf(center);
        int pitch = lot * 2 + street,
            people = 0,
            landmarks = 0,
            hospitals = 0,
            schools = 0,
            sites = Math.Max(1, blocks - 2);

        for (int by = -blocks; by <= blocks; by++)
        for (int bx = -blocks; bx <= blocks; bx++)
        {
            float ring = MathF.Sqrt(bx * bx + by * by) / blocks;
            if (ring > 1.12f)
                continue;
            int x0 = cx + bx * pitch - lot,
                y0 = cy + by * pitch - lot;

            for (int y = y0 - 1; y <= y0 + lot * 2; y++)
            for (int x = x0 - 1; x <= x0 + lot * 2; x++)
            {
                if (!_map.Inside(x, y))
                    continue;
                int i = _map.Index(x, y);
                if (_map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Cliff or Ground.Bridge)
                    continue;
                bool isStreet = x == x0 - 1 || y == y0 - 1 || x == x0 + lot * 2 || y == y0 + lot * 2;
                _map.Kind[i] = isStreet ? Ground.Road : Ground.Urban;
            }

            if (keepMiddleOpen && ring < 0.3f)
                continue; // the plaza around the control point
            for (int q = 0; q < 4; q++)
            {
                int lx = x0 + (q % 2) * lot,
                    ly = y0 + (q / 2) * lot;
                if (_rng.Chance(0.12f))
                {
                    AddPark(lx, ly, lot);
                    continue;
                }
                string kind =
                    ring < 0.42f ? _rng.Pick(["tower", "tower", "office", "office", "apartment"])
                    : ring < 0.75f ? _rng.Pick(["office", "apartment", "apartment", "shop"])
                    : _rng.Pick(["house", "house", "house", "shop", "apartment"]);
                if (landmarks < sites && ring < 0.5f && _rng.Chance(0.3f))
                {
                    kind = "landmark";
                    landmarks++;
                }
                else if (hospitals < sites && ring > 0.4f && _rng.Chance(0.2f))
                {
                    kind = "hospital";
                    hospitals++;
                }
                else if (schools < sites + 1 && ring > 0.6f && _rng.Chance(0.2f))
                {
                    kind = "school";
                    schools++;
                }

                var info = CityKinds.First(k => k.Id == kind);
                if (info.Size == 2) // two small houses share a lot
                    for (int k = 0; k < 2; k++)
                        people += TryAdd("city_" + kind, lx + 2 * (k % 2), ly + 2 * k, 2) ? info.People : 0;
                else
                    people += TryAdd("city_" + kind, lx, ly, info.Size) ? info.People : 0;
            }
        }
        return people;
    }

    private void AddPark(int lx, int ly, int lot)
    {
        for (int k = 0; k < 3; k++)
        {
            Vector2 p = new Vector2(lx + _rng.Range(0.6f, lot - 0.6f), ly + _rng.Range(0.6f, lot - 0.6f)) * GameMap.Cell;
            float angle = _rng.Range(0f, 6.28f),
                scale = _rng.Range(0.7f, 1f);
            if (_map.Inside(p) && _map.Kind[_map.IndexOf(p)] == Ground.Urban && _map.HeightAt(p) > 0.7f)
                _map.Props.Add(new Prop((byte)PropKind.Tree, p, angle, scale));
        }
    }

    private bool TryAdd(string def, int x, int y, int size)
    {
        for (int yy = y; yy < y + size; yy++)
        for (int xx = x; xx < x + size; xx++)
            if (!_map.Inside(xx, yy) || _map.Kind[_map.Index(xx, yy)] != Ground.Urban)
                return false;
        Vector2 p = new Vector2(x + size / 2f, y + size / 2f) * GameMap.Cell;
        if (_map.Starts.Any(s => Vector2.Distance(s, p) < BaseRadius + 20))
            return false;
        _map.CityBuildings.Add((def, p, _rng.Range(0, 4) * MathF.PI / 2));
        return true;
    }

    // ----- resources ------------------------------------------------------

    private void PlaceResources()
    {
        var mid = new Vector2(Size / 2);
        Vector2 s = _map.Starts[0],
            toMid = Vector2.Normalize(mid - s),
            side = new(-toMid.Y, toMid.X);

        // two fields and a well belong to the base; richer ones lie out in the country
        AddFields(s + side * 72 - toMid * 8, 26000);
        AddFields(s - side * 74 + toMid * 6, 26000);
        AddWells(s + toMid * 84 + side * 22);
        float far = Vector2.Distance(s, mid);
        AddFields(s + toMid * (far * 0.36f) + side * (far * 0.24f), 34000);
        AddFields(s + toMid * (far * 0.42f) - side * (far * 0.32f), 34000);
        AddFields(s + toMid * (far * 0.74f) + side * (far * 0.34f), 42000);
        AddWells(s + toMid * (far * 0.34f) - side * (far * 0.12f));
        AddWells(s + toMid * (far * 0.56f) + side * (far * 0.42f));
        if (_n > 330)
        {
            AddWells(s + toMid * (far * 0.3f) - side * (far * 0.5f));
            AddFields(s + toMid * (far * 0.62f) - side * (far * 0.6f), 42000);
        }
        if (_n > 450)
        {
            AddWells(s + toMid * (far * 0.7f) - side * (far * 0.34f));
            AddFields(s + toMid * (far * 0.2f) + side * (far * 0.5f), 34000);
        }
    }

    private bool FindOpen(ref Vector2 p, float clear)
    {
        for (int i = 0; i < 140; i++)
        {
            Vector2 q = _map.Clamp(p + _rng.InCircle(i * 1.1f), 24);
            var (x, y) = _map.CellOf(q);
            int r = (int)MathF.Ceiling(clear / GameMap.Cell);
            bool ok = true;
            for (int yy = y - r; yy <= y + r && ok; yy++)
            for (int xx = x - r; xx <= x + r && ok; xx++)
                ok = _map.Inside(xx, yy) && _map.Kind[_map.Index(xx, yy)] is Ground.Land or Ground.Beach && _map.Slope(xx, yy) < 2.6f;
            if (!ok || _map.CityBuildings.Any(b => Vector2.Distance(b.Pos, q) < clear + 14))
                continue;
            if (_map.OilWells.Any(o => Vector2.Distance(o, q) < 22) || _map.Fields.Any(f => Vector2.Distance(f.Pos, q) < 30))
                continue;
            if (_map.Zones.Any(z => z.IsRoute && Vector2.Distance(z.Pos, q) < 48))
                continue;
            p = q;
            return true;
        }
        return false;
    }

    private void AddFields(Vector2 p, float amount)
    {
        if (!FindOpen(ref p, 8))
            return;
        foreach (var c in Copies(p).Take(_map.Starts.Count))
            _map.Fields.Add(
                new ResourceField
                {
                    Id = _map.Fields.Count + 1,
                    Pos = c,
                    Amount = amount,
                    StartAmount = amount,
                }
            );
    }

    private void AddWells(Vector2 p)
    {
        if (!FindOpen(ref p, 6))
            return;
        foreach (var c in Copies(p).Take(_map.Starts.Count))
        {
            var (x, y) = _map.CellOf(c);
            _map.OilWells.Add(new Vector2(x + 1, y + 1) * GameMap.Cell);
        }
    }

    // ----- roads and scenery ----------------------------------------------

    private void BuildRoads()
    {
        // from every base to the trade route and the two nearest cities, then from city to city
        var trips = new List<(Vector2 From, Vector2 To)>();
        var route = _map.Zones.First(z => z.IsRoute).Pos;
        var cities = _map.Zones.Where(z => z.IsCity).Select(z => z.Pos).ToList();
        foreach (var s in _map.Starts)
        {
            trips.Add((s, route));
            foreach (var c in cities.OrderBy(c => Vector2.Distance(c, s)).Take(2))
                if (Vector2.Distance(c, route) > 1)
                    trips.Add((s, c));
        }
        foreach (var c in cities)
            if (Vector2.Distance(c, route) > 1)
                trips.Add((c, route));
        // no bridge ends in the open: both ends are joined to the nearest town or base on their side
        foreach (var (end, outward) in _bridgeEnds)
        {
            var near = cities.Concat(_map.Starts).Where(c => Vector2.Dot(c - end, outward) > 0).OrderBy(c => Vector2.Distance(c, end)).ToList();
            if (near.Count > 0)
                trips.Add((end, near[0]));
        }
        // roads lead past oil wells and raw materials, not across them
        var closed = new List<int>();
        foreach (var (spot, room) in _map.OilWells.Select(o => (o, 13f)).Concat(_map.Fields.Select(f => (f.Pos, 15f))))
            for (int i = 0; i < 81; i++)
            {
                var (cx, cy) = _map.CellOf(spot);
                int x = cx + i % 9 - 4,
                    y = cy + i / 9 - 4;
                if (!_map.Inside(x, y) || Vector2.Distance(_map.Center(x, y), spot) > room || _map.Occupant[_map.Index(x, y)] != 0)
                    continue;
                _map.Occupant[_map.Index(x, y)] = -1;
                closed.Add(_map.Index(x, y));
            }
        foreach (var (from, to) in trips)
        {
            _map.Touch(0, 0, _n, _n); // earlier roads make the next one cheaper, so roads join instead of running side by side
            var path = new Pathfinder(_map).FindPath(from, to, MoveClass.Wheeled);
            if (path == null)
                continue;
            Vector2 a = from;
            foreach (var b in path)
            {
                PaintRoad(a, b);
                _map.Roads.Add((a, b, 7));
                a = b;
            }
        }
        foreach (int i in closed)
            _map.Occupant[i] = 0;
        RemoveStreetScraps(6);
        _map.Touch(0, 0, _n, _n);
    }

    /// <summary>Finds a free spot beside the road for the landmark of every city and trade route.</summary>
    private void PlaceLandmarks()
    {
        foreach (var z in _map.Zones)
        {
            float best = float.MinValue;
            z.Landmark = z.Pos;
            if (z.Gate = _players <= 2 && z.Kind is ZoneKind.Bridge or ZoneKind.Pass)
                continue;
            for (int i = 0; i < 40; i++)
            {
                float r = i == 0 ? 0 : 5 + i * 0.35f;
                Vector2 p = z.Pos + Geo.Dir(i * 2.399963f) * r;
                if (!_map.Inside(p))
                    continue;
                float road = _map.Roads.Count == 0 ? 99 : _map.Roads.Min(k => Geo.SegmentDistance(p, k.A, k.B) - k.Width / 2);
                bool wet = _map.Kind[_map.IndexOf(p)] is Ground.Water or Ground.Shallow or Ground.Bridge or Ground.Cliff;
                bool taken = _map.Zones.Any(o => o.Gate && Vector2.Distance(o.Pos, p) < 13);
                float score = -r + (road < 4 ? -60 : 0) + (wet ? -25 : 0) + (taken ? -40 : 0);
                if (score > best)
                {
                    best = score;
                    z.Landmark = p;
                }
            }
        }
    }

    private void PaintRoad(Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        for (float t = 0; t <= len; t += 1.5f)
        {
            Vector2 p = Vector2.Lerp(a, b, len < 0.01f ? 0 : t / len);
            var (cx, cy) = _map.CellOf(p);
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (_map.Inside(x, y) && Vector2.Distance(_map.Center(x, y), p) < 4.2f && _map.Kind[_map.Index(x, y)] is Ground.Land or Ground.Beach)
                    _map.Kind[_map.Index(x, y)] = Ground.Road;
        }
    }

    private void Scatter()
    {
        Avenues();
        int tries = (int)(_n * _n * 0.42f);
        for (int i = 0; i < tries; i++)
        {
            var p = new Vector2(_rng.Range(4f, Size - 4), _rng.Range(4f, Size - 4));
            var g = _map.Kind[_map.IndexOf(p)];
            if (g is not (Ground.Land or Ground.Cliff or Ground.Beach))
                continue;
            float home = _map.Starts.Min(s => Vector2.Distance(s, p));
            if (home < BaseRadius - 8 || _map.Fields.Any(f => Vector2.Distance(f.Pos, p) < 16) || _map.OilWells.Any(o => Vector2.Distance(o, p) < 13))
                continue;
            if (_map.Zones.Any(z => z.IsRoute && Vector2.Distance(z.Pos, p) < 16) || NearRoad(p))
                continue;
            // dense woods with clear edges, single trees in between; high up they thin out
            float wood = Math.Clamp(Fractal(p, 150, 6, 4) * 3.4f + 0.42f, 0, 1),
                high = Math.Clamp((_map.HeightAt(p) - 26) / 16, 0, 1);
            float forest = 0.10f + wood * wood * (3 - 2 * wood) * 0.95f;
            if (g == Ground.Land && _rng.Next() < forest * _biome.Trees * (1 - high))
                _map.Props.Add(new Prop((byte)(_rng.Chance(0.22f) ? PropKind.Bush : PropKind.Tree), p, _rng.Range(0f, 6.28f), _rng.Range(0.75f, 1.35f)));
            else if (_rng.Chance(_biome.Rocks * (g == Ground.Cliff ? 0.4f : 0.05f + high * 0.2f)))
                _map.Props.Add(new Prop((byte)PropKind.Rock, p, _rng.Range(0f, 6.28f), _rng.Range(0.6f, 2.1f)));
        }
    }

    /// <summary>Rows of trees along parts of the country roads.</summary>
    private void Avenues()
    {
        if (_biome.Trees < 0.15f)
            return;
        foreach (var (a, b, width) in _map.Roads)
        {
            float len = Vector2.Distance(a, b);
            if (len < 8)
                continue;
            Vector2 dir = (b - a) / len,
                side = new(-dir.Y, dir.X);
            for (float t = 4; t < len; t += 8.5f)
            {
                Vector2 at = a + dir * t;
                if (Fractal(at, 90, 7, 2) < 0.05f)
                    continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 p = at + side * s * (width / 2 + 4.6f);
                    if (!_map.Inside(p) || _map.Kind[_map.IndexOf(p)] != Ground.Land || _map.Starts.Any(o => Vector2.Distance(o, p) < BaseRadius - 8))
                        continue;
                    if (
                        _map.Zones.Any(z => Vector2.Distance(z.Pos, p) < 18)
                        || _map.Fields.Any(f => Vector2.Distance(f.Pos, p) < 16)
                        || _map.OilWells.Any(o => Vector2.Distance(o, p) < 13)
                    )
                        continue;
                    if (_map.Roads.Any(o => Geo.SegmentDistance(p, o.A, o.B) < o.Width / 2 + 3.4f))
                        continue;
                    _map.Props.Add(new Prop((byte)PropKind.Tree, p, _rng.Range(0f, 6.28f), _rng.Range(0.95f, 1.2f)));
                }
            }
        }
    }

    private bool NearRoad(Vector2 p)
    {
        var (cx, cy) = _map.CellOf(p);
        for (int y = cy - 1; y <= cy + 1; y++)
        for (int x = cx - 1; x <= cx + 1; x++)
            if (_map.Inside(x, y) && _map.Kind[_map.Index(x, y)] is Ground.Road or Ground.Urban or Ground.Bridge)
                return true;
        return false;
    }

    // ----- checks ---------------------------------------------------------

    private bool IsFair()
    {
        var finder = new Pathfinder(_map);
        Vector2 s = _map.Starts[0];
        return _map.Fields.Count >= _map.Starts.Count * 3
            && _map.OilWells.Count >= _map.Starts.Count * 2
            && _map.Zones.Count(z => z.IsCity) >= Math.Min(2, _map.Starts.Count)
            && _map.Starts.All(o => finder.Connected(s, o, MoveClass.Tracked))
            && _map.Fields.All(f => finder.Connected(s, f.Pos, MoveClass.Wheeled))
            && _map.OilWells.All(o => finder.Connected(s, o, MoveClass.Foot))
            && _map.Zones.All(z => finder.Connected(s, z.Pos, MoveClass.Tracked))
            && _map.Harbours.All(h => finder.Connected(_map.Harbours[0], h, MoveClass.Ship));
    }
}
