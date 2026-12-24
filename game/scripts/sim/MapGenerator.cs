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
        ["small"] = 448,
        ["medium"] = 640,
        ["large"] = 896,
    };

    public static GameMap Create(CountryDef country, BiomeDef biome, string size, int players, int seed)
    {
        // every country has its own land, even with the same number
        int own = 0;
        foreach (char c in country.Id)
            own = (own * 31 + c) % 1000003;
        for (int attempt = 0; ; attempt++)
        {
            var g = new MapGenerator(country, biome, Sizes.GetValueOrDefault(size, 640), players, seed + attempt * 7919 + own);
            g.Build();
            g._map.Flaw = g.Flaw();
            g._map.Attempts = attempt + 1;
            if (g._map.Flaw == "" || attempt == 9)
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
    public const float BaseRadius = 340;

    /// <summary>From the middle of a headquarters to its gate, where the road begins.</summary>
    private const float GateDistance = 42;

    private void Build()
    {
        string layout = _biome.Layouts.Length > 0 ? _biome.Layouts[_rng.Range(0, _biome.Layouts.Length)] : "river";
        // countries without a coast get great lakes and a wide river instead of a strait
        if (!_country.Coastal && layout is "strait" or "coast" or "islands")
            layout = _rng.Chance(0.5f) ? "plain" : "river";
        if (_players > 2 && layout is "strait" or "coast" or "river")
            layout = "lake";
        _map.Layout = layout;
        _tall = layout is "strait" or "islands" or "river";

        PlaceStarts();
        PlaceHarbours();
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
        float inset = BaseRadius + 60 + Size * 0.035f + _rng.Range(0f, Size * 0.025f);
        var p = new Vector2(inset);
        var copies = Copies(p);
        for (int i = 0; i < Math.Max(2, _players); i++)
            _map.Starts.Add(copies[i]);
    }

    /// <summary>Arms of the sea: from where to where, and half their width.</summary>
    private readonly List<(Vector2 A, Vector2 B, float Half)> _channels = [];

    /// <summary>The bridges are high enough for warships.</summary>
    private bool _tall;

    private void Join(float half, params Vector2[] way)
    {
        for (int i = 0; i + 1 < way.Length; i++)
            _channels.Add((way[i], way[i + 1], half));
    }

    /// <summary>
    /// Every map has a sea, and every base a bay close by. In a duel there are two seas, one on either side of the land;
    /// both of them reach from one base to the other. In bigger matches the sea runs all around the land.
    /// </summary>
    private void PlaceHarbours()
    {
        const float bend = 105;
        Vector2 s = _map.Starts[0],
            bay = s + new Vector2(BaseRadius + 180, -70);
        if (_players > 2)
        {
            Vector2[][] way =
            [
                Copies(bay),
                Copies(new Vector2(Size * 0.6f, Size * 0.055f)),
                Copies(new Vector2(Size - 90, 90)),
                Copies(new Vector2(Size - 90, bay.X)),
            ];
            int n = _map.Starts.Count;
            for (int i = 0; i < n; i++)
            {
                _map.Harbours.Add(way[0][i]);
                Join(bend, way[0][i], way[1][i], way[2][i], way[3][i], way[0][(i + 1) % n]);
            }
            return;
        }
        float wide = 40 + Size * 0.045f;
        Vector2 arm = new(bay.X + 230, Size * 0.012f);
        // the same place seen from the enemy's base, on the same sea; and the same place on the other sea
        Vector2 Enemy(Vector2 q) => new(Size - q.Y, Size - q.X);
        Vector2 Other(Vector2 q) => new(Size - q.X, Size - q.Y);
        _map.Harbours.AddRange([bay, Enemy(bay), Other(Enemy(bay)), Other(bay)]);
        foreach (var on in new Func<Vector2, Vector2>[] { q => q, Other })
        {
            Join(bend, on(bay), on(arm));
            Join(wide, on(arm), on(new Vector2(Size, 0)), on(Enemy(arm)));
            Join(bend, on(Enemy(arm)), on(Enemy(bay)));
        }
    }

    /// <summary>Metres to the shore of the seas along the edges; negative out on the water.</summary>
    private float Shore(Vector2 p, float corner, float wobble)
    {
        float d =
            _players <= 2
                ? MathF.Min(Vector2.Distance(p, new(Size, 0)), Vector2.Distance(p, new(0, Size))) - Size * corner - wobble * 1.6f
                : MathF.Min(MathF.Min(p.X, p.Y), MathF.Min(Size - p.X, Size - p.Y)) - Size * 0.05f - wobble;
        foreach (var (a, b, half) in _channels)
            d = MathF.Min(d, Geo.SegmentDistance(p, a, b) - half - wobble * (half > 120 ? 1.5f : 0.35f));
        return d;
    }

    /// <summary>Distance from the diagonal that separates the two sides.</summary>
    private float FrontLine(Vector2 p) => (p.X + p.Y - Size) / MathF.Sqrt(2);

    /// <summary>
    /// The battlefield is level country: broad, gentle waves of a few metres, streams that can be waded, and the sea.
    /// Mountains only stand on the horizon, beyond the border.
    /// </summary>
    private void ShapeTerrain(string layout)
    {
        int n1 = _map.Row;
        float swell = 1.4f + MathF.Min(_biome.Hills, 14) * 0.12f,
            corner = layout switch
            {
                "coast" => 0.44f,
                "plain" or "pass" => 0.25f,
                _ => 0.17f,
            };
        _map.HasSea = true;
        if (_tall)
            _map.DeckHeight = 22;
        // the second half of a duel map is the first half turned around, so only one of them has to be computed
        int rows = _players <= 2 ? n1 / 2 + 1 : n1;
        System.Threading.Tasks.Parallel.For(0, rows, y =>
        {
            for (int x = 0; x < n1; x++)
            {
                var p = new Vector2(x, y) * GameMap.Step;
                float h = 7.6f + Math.Clamp(Fair(p, 900, 0, 3) * swell * 1.6f, -1.7f, 4) + Fair(p, 210, 1, 2) * 0.35f;
                float wobble = Fair(p, 400, 2, 3) * 80;

                switch (layout)
                {
                    case "strait":
                    {
                        float d = MathF.Abs(FrontLine(p)) - 150 - wobble * 0.8f;
                        h = Math.Min(h, Lerp(-15, h, Smooth(d / 100)));
                        break;
                    }
                    case "river":
                    {
                        float bend = MathF.Sin((p.X - p.Y) / Size * 7.5f) * 150;
                        float d = MathF.Abs(FrontLine(p) + (_players <= 2 ? OddBend(p, bend) * Smooth(MathF.Abs(p.X - p.Y) / 420) : 0)) - 72 - wobble * 0.12f;
                        h = Math.Min(h, Lerp(-12, h, Smooth(d / 72)));
                        break;
                    }
                    case "lake":
                    {
                        float d = Vector2.Distance(p, new(Size / 2)) - Size * 0.1f - wobble;
                        h = Math.Min(h, Lerp(-11, h, Smooth(d / 100)));
                        break;
                    }
                    case "islands":
                    {
                        float land = Fair(p, 620, 5, 3) * 1.3f + 0.3f;
                        foreach (var s in _map.Starts)
                            land = MathF.Max(land, 1.7f - Vector2.Distance(p, s) / (BaseRadius + 150));
                        land = MathF.Max(land, 1.3f - Vector2.Distance(p, new(Size / 2)) / (Size * 0.13f));
                        land = MathF.Max(land, 1 - MathF.Abs(MathF.Abs(p.X - p.Y) - wobble) / 190f);
                        h = Lerp(-15, h, Smooth(land * 1.6f));
                        break;
                    }
                }

                // small streams wander through the open country; every vehicle can wade through them
                if (layout is not ("strait" or "islands"))
                {
                    float s = MathF.Abs(Fair(p, 1250, 3, 2));
                    if (s < 0.034f)
                        h = MathF.Min(h, Lerp(-1.1f, h, Smooth((s - 0.004f) / 0.03f)));
                }

                float sea = Shore(p, corner, wobble);
                if (sea < 110)
                    h = Math.Min(h, Lerp(-14, h, Smooth(sea / 110)));

                foreach (var s in _map.Starts)
                    h = Lerp(6, h, Smooth((Vector2.Distance(p, s) - BaseRadius) / 190));
                _map.Heights[y * n1 + x] = h;
            }
        });
        for (int i = rows * n1; i < _map.Heights.Length; i++)
            _map.Heights[i] = _map.Heights[_map.Heights.Length - 1 - i];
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

    private void Flatten(Vector2 p, float radius, float height, float blend) =>
        Mould(p, radius + blend, (h, at) => Lerp(height, h, Smooth((Vector2.Distance(at, p) - radius) / blend)));

    /// <summary>Gives every height point within a circle a new height and works out again what kind of ground lies there.</summary>
    private void Mould(Vector2 p, float radius, Func<float, Vector2, float> shape)
    {
        int x0 = Math.Max(0, (int)((p.X - radius) / GameMap.Step)),
            x1 = Math.Min(_map.Row - 1, (int)((p.X + radius) / GameMap.Step) + 1),
            y0 = Math.Max(0, (int)((p.Y - radius) / GameMap.Step)),
            y1 = Math.Min(_map.Rows - 1, (int)((p.Y + radius) / GameMap.Step) + 1);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var at = new Vector2(x, y) * GameMap.Step;
            if (Vector2.DistanceSquared(at, p) > radius * radius)
                continue;
            ref float h = ref _map.Heights[y * _map.Row + x];
            h = shape(h, at);
        }
        Classify(x0 / GameMap.Fine - 1, y0 / GameMap.Fine - 1, x1 / GameMap.Fine + 1, y1 / GameMap.Fine + 1);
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
                layout == "strait" ? 90
                : layout == "lake" ? 105
                : 0;
            if (island > 0)
                Flatten(mid, island, _map.DeckHeight + 0.6f, _tall ? 100 : 48);
            float reach =
                layout == "strait" ? 370
                : layout == "lake" ? Size * 0.1f + 230
                : 200;
            Bridge(mid, new Vector2(1, 1) / MathF.Sqrt(2), reach);
            if (_players > 2)
                Bridge(mid, new Vector2(1, -1) / MathF.Sqrt(2), reach);
            if (layout is "river" or "strait")
            {
                float side = Size * (layout == "river" ? 0.27f : 0.3f);
                foreach (var c in Copies(mid + new Vector2(side, -side) / MathF.Sqrt(2)).Take(2))
                    Bridge(c, new Vector2(1, 1) / MathF.Sqrt(2), reach + 80);
            }
        }
        else
            Flatten(mid, 110, 8, 110);
        _map.Zones.Add(
            new Zone
            {
                Id = 1,
                Kind = kind,
                Name = name,
                Pos = mid,
                Radius = 64,
                Extent = 64,
            }
        );
    }

    private readonly List<(Vector2 End, Vector2 Outward)> _bridgeEnds = [];

    /// <summary>Half the width of the strip of cells that a bridge covers.</summary>
    private const float DeckHalf = 12.4f;

    /// <summary>Length of the slope that leads up to a bridge, width of its sides, and how far the bank reaches out below the deck.</summary>
    private (float Long, float Wide, float Under) Ramp => _tall ? (190, 48, 40) : (46, 16, 12);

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
            if (along <= reach && across <= DeckHalf && _map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Beach)
                _map.Kind[i] = Ground.Bridge;
        }
        // every stretch over water becomes sections: short ones over a river, long ones where ships pass between the piers
        float span = _tall ? 104 : 48;
        var decks = new List<(float From, float To)>();
        for (float t = -reach; t < reach; t++)
        {
            if (_map.Kind[_map.IndexOf(center + dir * t)] != Ground.Bridge)
                continue;
            float from = t;
            while (t < reach && _map.Kind[_map.IndexOf(center + dir * t)] == Ground.Bridge)
                t++;
            float length = t - from,
                under = MathF.Min(Ramp.Under, length * 0.2f);
            (first, last) = (MathF.Min(first, from), MathF.Max(last, t));
            decks.Add((from, t));
            RaiseBanks(center, dir, from, t, under);
            if (length < 12)
                continue;
            int n = Math.Max(1, (int)MathF.Round(length / span));
            for (int k = 0; k < n; k++)
                AddSection(center + dir * (from + length * (k + 0.5f) / n), dir, length / n, k == 0 ? under : 0, k == n - 1 ? under : 0);
        }
        if (first > last)
            return;
        // the banks reach out of the water now, and the way up to the bridge is no cliff
        Vector2 middle = (center + dir * ((first + last) / 2)) / GameMap.Cell;
        int box = (int)(((last - first) / 2 + Ramp.Long + Ramp.Wide) / GameMap.Cell) + 2;
        Classify((int)middle.X - box, (int)middle.Y - box, (int)middle.X + box, (int)middle.Y + box);
        for (float t = first - Ramp.Long; t <= last + Ramp.Long; t += 4)
        for (float s = -DeckHalf - 6; s <= DeckHalf + 6; s += 4)
        {
            Vector2 p = center + dir * t + new Vector2(-dir.Y, dir.X) * s;
            if (_map.Inside(p) && _map.Kind[_map.IndexOf(p)] == Ground.Cliff)
                _map.Kind[_map.IndexOf(p)] = Ground.Land;
        }
        // the road itself ends just behind the banks; BuildRoads leads it on to the next town
        float approach = MathF.Max(34, Ramp.Long);
        Vector2 a = center + dir * (first - approach),
            b = center + dir * (last + approach);
        // the asphalt on the ground stops where the deck begins
        float land = first - approach;
        foreach (var (from, to) in decks)
        {
            _map.Roads.Add((center + dir * land, center + dir * (from + 1), 13));
            land = to - 1;
        }
        _map.Roads.Add((center + dir * land, b, 13));
        _bridgeEnds.Add((a, -dir));
        _bridgeEnds.Add((b, dir));
    }

    /// <param name="near">Metres of sloping bank below the start of the section, 0 if it begins on a pier.</param>
    /// <param name="far">The same for its end.</param>
    private void AddSection(Vector2 pos, Vector2 dir, float length, float near, float far)
    {
        var s = new BridgeSection
        {
            Pos = pos,
            Dir = dir,
            Length = length,
        };
        var (cx, cy) = _map.CellOf(pos);
        int r = (int)(length / 2 / GameMap.Cell) + 4;
        for (int y = cy - r; y <= cy + r; y++)
        for (int x = cx - r; x <= cx + r; x++)
        {
            if (!_map.Inside(x, y) || _map.Kind[_map.Index(x, y)] != Ground.Bridge)
                continue;
            Vector2 d = _map.Center(x, y) - pos;
            float along = Vector2.Dot(d, dir),
                across = MathF.Abs(d.X * dir.Y - d.Y * dir.X);
            if (across <= DeckHalf + 0.1f && along >= length / -2 - (near > 0 ? 12 : 0) && along < length / 2 + (far > 0 ? 12 : 0))
                s.Cells.Add(_map.Index(x, y));
            if (
                _tall
                && along > length / -2 + MathF.Max(near, 9)
                && along < length / 2 - MathF.Max(far, 9)
                && _map.NaturalKind(_map.Index(x, y)) == Ground.Water
            )
                _map.Fairway[_map.Index(x, y)] = true;
        }
        _map.Bridges.Add(s);
    }

    /// <summary>Raises the banks to the height of the deck, so that the road runs onto the bridge without a step.</summary>
    private void RaiseBanks(Vector2 center, Vector2 dir, float first, float last, float under)
    {
        var (ramp, wide, _) = Ramp;
        int n1 = _map.Row,
            r = (int)(((last - first) / 2 + ramp + DeckHalf + wide) / GameMap.Step) + 2;
        Vector2 middle = (center + dir * ((first + last) / 2)) / GameMap.Step;
        int cx = (int)middle.X,
            cy = (int)middle.Y;
        for (int y = Math.Max(0, cy - r); y <= Math.Min(n1 - 1, cy + r); y++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(n1 - 1, cx + r); x++)
        {
            Vector2 d = new Vector2(x, y) * GameMap.Step - center;
            float along = Vector2.Dot(d, dir),
                across = MathF.Abs(d.X * dir.Y - d.Y * dir.X),
                beyond = MathF.Max(first - along, along - last);
            if (beyond < -under || beyond > ramp || across > DeckHalf + wide + 2)
                continue;
            ref float h = ref _map.Heights[y * n1 + x];
            float want = beyond < 0 ? Lerp(_map.DeckHeight, h, MathF.Pow(-beyond / under, 0.8f)) : Lerp(_map.DeckHeight, h, Smooth(beyond / ramp));
            if (want > h)
                h = Lerp(want, h, Smooth((across - DeckHalf - 2) / wide));
        }
    }

    // ----- cities ---------------------------------------------------------

    /// <summary>Metres from the middle of a city to its last houses. A block with its street is 80 metres long.</summary>
    private static float CityRadius(int blocks) => blocks * 80 + 52;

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
                    : _n > 500 ? 5
                    : 4
                )
            );

        int pairs =
            _players > 2 ? 1
            : _n > 800 ? 4
            : _n > 500 ? 3
            : 2;
        for (int k = 0; k < pairs; k++)
        {
            int blocks =
                k == 0 ? (_n > 500 ? 4 : 3)
                : k == 1 && _n > 500 ? 3
                : 2;
            float radius = CityRadius(blocks),
                best = float.MinValue;
            Vector2 pick = default;
            for (int i = 0; i < 160; i++)
            {
                var p = new Vector2(_rng.Range(radius + 60, Size - radius - 60), _rng.Range(radius + 60, Size - radius - 60));
                var twins = Copies(p);
                float room = twins.Skip(1).Min(c => Vector2.Distance(c, p));
                if (room < radius * 2 + 420)
                    continue;
                float bases = _map.Starts.Min(s => Vector2.Distance(s, p)) - radius - BaseRadius;
                if (bases < 260)
                    continue;
                float others = spots.Count == 0 ? 1300 : spots.Min(o => Vector2.Distance(o.Pos, p) - CityRadius(o.Blocks) - radius);
                if (others < 320)
                    continue;
                if (_channels.Any(c => Geo.SegmentDistance(p, c.A, c.B) < radius * 0.7f + c.Half))
                    continue;
                float wet = 0;
                for (int q = 0; q < 24; q++)
                {
                    float h = _map.HeightAt(p + Geo.Dir(q * 2.4f) * radius * MathF.Sqrt((q + 0.5f) / 24));
                    if (h < 1.6f)
                        wet++;
                }
                if (wet > (layout is "strait" or "river" or "islands" ? 7 : 4))
                    continue;
                float score = MathF.Min(others, 1400) + MathF.Min(bases, 1200) * 0.8f - wet * 44 + _rng.Range(0f, 200f);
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
            float radius = CityRadius(blocks);
            if (pos != mid)
            {
                // the ground a city stands on is almost level, whatever was there before
                float mean = 0;
                for (int q = 0; q < 24; q++)
                    mean += MathF.Max(5, MathF.Min(28, _map.HeightAt(pos + Geo.Dir(q * 2.4f) * radius * MathF.Sqrt((q + 0.5f) / 24)))) / 24;
                LevelCity(pos, radius, mean);
            }
            else if (capital)
                LevelCity(pos, radius, 8);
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
                    Radius = MathF.Min(radius, 120),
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
        const float blend = 170;
        Mould(p, radius + blend, (h, at) =>
        {
            float flat = Lerp(height, h, Smooth((Vector2.Distance(at, p) - radius) / blend));
            return h > 4 ? flat
                : h < 0.8f ? h
                : Lerp(h, flat, (h - 0.8f) / 3.2f);
        });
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

    /// <summary>Buildings of a town. Narrow ones share a lot of 32 x 32 m with a neighbour, the others fill it.</summary>
    private static readonly (string Id, bool Narrow, int People)[] CityKinds =
    [
        ("house", true, 40),
        ("shop", true, 60),
        ("apartment", false, 240),
        ("office", false, 200),
        ("tower", false, 420),
        ("school", false, 160),
        ("hospital", false, 200),
        ("landmark", false, 30),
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

            // streets on all four sides, shared with the neighbours
            for (int y = y0 - street; y < y0 + lot * 2 + street; y++)
            for (int x = x0 - street; x < x0 + lot * 2 + street; x++)
            {
                if (!_map.Inside(x, y))
                    continue;
                int i = _map.Index(x, y);
                if (_map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Cliff or Ground.Bridge)
                    continue;
                bool isStreet = x < x0 || y < y0 || x >= x0 + lot * 2 || y >= y0 + lot * 2;
                _map.Kind[i] = isStreet ? Ground.Road : Ground.Urban;
            }

            if (keepMiddleOpen && ring < 0.3f)
                continue; // the plaza around the control point
            // the fronts of one block look to the two streets on its left and right, those of the next to the streets above and below
            bool along = ((bx + by) & 1) == 0;
            // a block of small houses has nothing else in it, so that its gardens lie side by side
            string? all = ring >= 0.75f ? _rng.Pick(["house", "house", "house", "shop"]) : null;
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
                    : _rng.Chance(0.12f) ? "apartment"
                    : all!;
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
                float front = along ? (q % 2 == 0 ? MathF.PI : 0) : (q / 2 == 0 ? -MathF.PI / 2 : MathF.PI / 2);
                if (!info.Narrow)
                    people += TryAdd("city_" + kind, lx, ly, lot, lot, front) ? info.People : 0;
                else // two long plots side by side, each with its house at the street
                    for (int k = 0; k < 2; k++)
                    {
                        bool built = along ? TryAdd("city_" + kind, lx, ly + 2 * k, lot, 2, front) : TryAdd("city_" + kind, lx + 2 * k, ly, 2, lot, front);
                        people += built ? info.People : 0;
                        if (built && kind == "house")
                            AddGarden(new Vector2(lx + (along ? 2 : 2 * k + 1), ly + (along ? 2 * k + 1 : 2)) * GameMap.Cell, front);
                    }
            }
        }
        return people;
    }

    /// <summary>One to three trees behind a house. They stand where its model leaves room for them.</summary>
    private void AddGarden(Vector2 plot, float front)
    {
        foreach (var spot in new Vector2[] { new(-13.6f, 1.6f), new(-9.4f, 5.6f), new(12.6f, 0.9f) })
            if (_rng.Chance(0.6f))
            {
                Vector2 p = plot + Geo.Rotate(spot, front);
                _map.Props.Add(new Prop((byte)PropKind.Tree, p, _rng.Range(0f, 6.28f), _rng.Range(0.34f, 0.55f)));
            }
    }

    /// <summary>A lawn with old trees between the houses.</summary>
    private void AddPark(int lx, int ly, int lot)
    {
        for (int y = ly; y < ly + lot; y++)
        for (int x = lx; x < lx + lot; x++)
            if (!_map.Inside(x, y) || _map.Kind[_map.Index(x, y)] != Ground.Urban || _map.HeightAt(new Vector2(x + 0.5f, y + 0.5f) * GameMap.Cell) < 2f)
                return;
        for (int y = ly; y < ly + lot; y++)
        for (int x = lx; x < lx + lot; x++)
        {
            _map.Kind[_map.Index(x, y)] = Ground.Land;
            _map.Parks.Add(_map.Index(x, y));
        }
        for (int k = 0; k < 11; k++)
        {
            Vector2 p = new Vector2(lx + _rng.Range(0.4f, lot - 0.4f), ly + _rng.Range(0.4f, lot - 0.4f)) * GameMap.Cell;
            if (!_map.Props.Skip(Math.Max(0, _map.Props.Count - 11)).Any(o => Vector2.Distance(o.Pos, p) < 4.5f))
                _map.Props.Add(new Prop((byte)(k > 8 ? PropKind.Bush : PropKind.Tree), p, _rng.Range(0f, 6.28f), _rng.Range(0.6f, 1.0f)));
        }
    }

    /// <param name="front">Direction in which its entrance looks.</param>
    private bool TryAdd(string def, int x, int y, int w, int h, float front)
    {
        for (int yy = y; yy < y + h; yy++)
        for (int xx = x; xx < x + w; xx++)
            if (!_map.Inside(xx, yy) || _map.Kind[_map.Index(xx, yy)] != Ground.Urban)
                return false;
        Vector2 p = new Vector2(x + w / 2f, y + h / 2f) * GameMap.Cell;
        if (_map.Starts.Any(s => Vector2.Distance(s, p) < BaseRadius + 40))
            return false;
        _map.CityBuildings.Add((def, p, front));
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
        AddFields(s + side * 230 - toMid * 26, 26000);
        AddFields(s - side * 234 + toMid * 20, 26000);
        AddWells(s + toMid * 262 + side * 70);
        float far = Vector2.Distance(s, mid);
        AddFields(s + toMid * (far * 0.36f) + side * (far * 0.24f), 34000);
        AddFields(s + toMid * (far * 0.42f) - side * (far * 0.32f), 34000);
        AddFields(s + toMid * (far * 0.74f) + side * (far * 0.34f), 42000);
        AddWells(s + toMid * (far * 0.34f) - side * (far * 0.12f));
        AddWells(s + toMid * (far * 0.56f) + side * (far * 0.42f));
        if (_n > 500)
        {
            AddWells(s + toMid * (far * 0.3f) - side * (far * 0.5f));
            AddFields(s + toMid * (far * 0.62f) - side * (far * 0.6f), 42000);
        }
        if (_n > 800)
        {
            AddWells(s + toMid * (far * 0.7f) - side * (far * 0.34f));
            AddFields(s + toMid * (far * 0.2f) + side * (far * 0.5f), 34000);
        }
    }

    private bool FindOpen(ref Vector2 p, float clear)
    {
        for (int i = 0; i < 140; i++)
        {
            Vector2 q = _map.Clamp(p + _rng.InCircle(i * 2.6f), 60);
            var (x, y) = _map.CellOf(q);
            int r = (int)MathF.Ceiling(clear / GameMap.Cell);
            bool ok = true;
            for (int yy = y - r; yy <= y + r && ok; yy++)
            for (int xx = x - r; xx <= x + r && ok; xx++)
                ok = _map.Inside(xx, yy) && _map.Kind[_map.Index(xx, yy)] is Ground.Land or Ground.Beach && _map.Slope(xx, yy) < 5;
            if (!ok || _map.CityBuildings.Any(b => Vector2.Distance(b.Pos, q) < clear + 30))
                continue;
            if (_map.OilWells.Any(o => Vector2.Distance(o, q) < 50) || _map.Fields.Any(f => Vector2.Distance(f.Pos, q) < 66))
                continue;
            if (_map.Zones.Any(z => z.IsRoute && Vector2.Distance(z.Pos, q) < 104))
                continue;
            p = q;
            return true;
        }
        return false;
    }

    private void AddFields(Vector2 p, float amount)
    {
        if (!FindOpen(ref p, 16))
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
        if (!FindOpen(ref p, 12))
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
        var trips = new List<(Vector2 From, Vector2 To, Vector2 Ahead)>();
        var route = _map.Zones.First(z => z.IsRoute).Pos;
        var cities = _map.Zones.Where(z => z.IsCity).Select(z => z.Pos).ToList();
        // no bridge ends in the open: both ends are joined to the nearest town or base on their side.
        // These come first, so that every later road runs into them.
        foreach (var (end, outward) in _bridgeEnds)
        {
            var near = cities.Concat(_map.Starts).Where(c => Vector2.Dot(c - end, outward) > 0).OrderBy(c => Vector2.Distance(c, end)).ToList();
            if (near.Count > 0)
                trips.Add((end, near[0], outward));
        }
        // from every base to the trade route and the two nearest cities, then from city to city
        foreach (var s in _map.Starts)
        {
            // the road begins at the gate of the headquarters
            var front = _map.Front(s);
            var gate = s + front * GateDistance;
            trips.Add((gate, route, front));
            foreach (var c in cities.OrderBy(c => Vector2.Distance(c, s)).Take(2))
                if (Vector2.Distance(c, route) > 1)
                    trips.Add((gate, c, front));
        }
        foreach (var c in cities)
            if (Vector2.Distance(c, route) > 1)
                trips.Add((c, route, default));
        // roads lead past oil wells and raw materials, not across them
        var closed = new List<int>();
        foreach (var (spot, room) in _map.OilWells.Select(o => (o, 27f)).Concat(_map.Fields.Select(f => (f.Pos, 31f))))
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
        var roads = new RoadBuilder(_map);
        foreach (var (from, to, ahead) in trips)
            roads.Lay(from, to, ahead);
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
                float r = i == 0 ? 0 : 11 + i * 0.8f;
                Vector2 p = z.Pos + Geo.Dir(i * 2.399963f) * r;
                if (!_map.Inside(p))
                    continue;
                float road = _map.Roads.Count == 0 ? 99 : _map.Roads.Min(k => Geo.SegmentDistance(p, k.A, k.B) - k.Width / 2);
                bool wet = _map.Kind[_map.IndexOf(p)] is Ground.Water or Ground.Shallow or Ground.Bridge or Ground.Cliff;
                bool taken = _map.Zones.Any(o => o.Gate && Vector2.Distance(o.Pos, p) < 28);
                float score = -r + (road < 9 ? -130 : 0) + (wet ? -55 : 0) + (taken ? -90 : 0);
                if (score > best)
                {
                    best = score;
                    z.Landmark = p;
                }
            }
        }
    }

    private void Scatter()
    {
        Avenues();
        int tries = (int)(_n * _n * 0.42f);
        for (int i = 0; i < tries; i++)
        {
            var p = new Vector2(_rng.Range(8f, Size - 8), _rng.Range(8f, Size - 8));
            var g = _map.Kind[_map.IndexOf(p)];
            if (g is not (Ground.Land or Ground.Cliff or Ground.Beach))
                continue;
            float home = _map.Starts.Min(s => Vector2.Distance(s, p));
            if (home < BaseRadius - 10 || _map.Fields.Any(f => Vector2.Distance(f.Pos, p) < 34) || _map.OilWells.Any(o => Vector2.Distance(o, p) < 28))
                continue;
            if (_map.Zones.Any(z => z.IsRoute && Vector2.Distance(z.Pos, p) < 40) || NearRoad(p))
                continue;
            // dense woods with clear edges, single trees in between
            float wood = Math.Clamp(Fractal(p, 340, 6, 4) * 3.4f + 0.42f, 0, 1);
            float forest = 0.10f + wood * wood * (3 - 2 * wood) * 0.95f;
            if (g == Ground.Land && _map.HeightAt(p) > 1.9f && _rng.Next() < forest * _biome.Trees)
                _map.Props.Add(new Prop((byte)(_rng.Chance(0.22f) ? PropKind.Bush : PropKind.Tree), p, _rng.Range(0f, 6.28f), _rng.Range(0.75f, 1.35f)));
            else if (_rng.Chance(_biome.Rocks * (g == Ground.Cliff ? 0.4f : 0.05f)))
                _map.Props.Add(new Prop((byte)PropKind.Rock, p, _rng.Range(0f, 6.28f), _rng.Range(0.6f, 2.1f)));
        }
    }

    /// <summary>Rows of trees along parts of the country roads.</summary>
    private void Avenues()
    {
        if (_biome.Trees < 0.15f)
            return;
        float next = 6;
        var end = Vector2.Zero;
        foreach (var (a, b, width) in _map.Roads)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.1f)
                continue;
            Vector2 dir = (b - a) / len,
                side = new(-dir.Y, dir.X);
            // the row goes on around the bends of the same road
            float t = end == a ? next : 6;
            end = b;
            for (; t < len; t += 14)
            {
                Vector2 at = a + dir * t;
                if (Fractal(at, 200, 7, 2) < 0.05f)
                    continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 p = at + side * s * (width / 2 + 6);
                    if (
                        !_map.Inside(p)
                        || _map.Kind[_map.IndexOf(p)] != Ground.Land
                        || _map.HeightAt(p) < 1.9f
                        || _map.Starts.Any(o => Vector2.Distance(o, p) < BaseRadius - 10)
                    )
                        continue;
                    if (
                        _map.Zones.Any(z => Vector2.Distance(z.Pos, p) < 40)
                        || _map.Fields.Any(f => Vector2.Distance(f.Pos, p) < 34)
                        || _map.OilWells.Any(o => Vector2.Distance(o, p) < 28)
                    )
                        continue;
                    if (_map.Roads.Any(o => Geo.SegmentDistance(p, o.A, o.B) < o.Width / 2 + 4.6f))
                        continue;
                    _map.Props.Add(new Prop((byte)PropKind.Tree, p, _rng.Range(0f, 6.28f), _rng.Range(0.6f, 0.85f)));
                }
            }
            next = t - len;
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

    /// <summary>What makes the map unusable, or empty.</summary>
    /// <summary>Harbours that have to be joined by water: all of them, or in a duel the two on the same sea.</summary>
    private IEnumerable<(Vector2 A, Vector2 B)> Seas()
    {
        var all = _map.Harbours;
        return _players > 2 ? all.Select(h => (all[0], h)) : [(all[0], all[1]), (all[2], all[3])];
    }

    private string Flaw()
    {
        var finder = new Pathfinder(_map);
        Vector2 s = _map.Starts[0];
        return _map.Fields.Count < _map.Starts.Count * 3 ? "too few fields"
            : _map.OilWells.Count < _map.Starts.Count * 2 ? "too few oil wells"
            : _map.Zones.Count(z => z.IsCity) < Math.Min(2, _map.Starts.Count) ? "too few cities"
            : !_map.Starts.All(o => finder.Connected(s, o, MoveClass.Tracked)) ? "no way between the bases"
            : !_map.Fields.All(f => finder.Connected(s, f.Pos, MoveClass.Wheeled)) ? "no way to a field"
            : !_map.OilWells.All(o => finder.Connected(s, o, MoveClass.Foot)) ? "no way to an oil well"
            : !_map.Zones.All(z => finder.Connected(s, z.Pos, MoveClass.Tracked)) ? "no way to a city"
            : !Seas().All(h => finder.Connected(h.A, h.B, MoveClass.Ship)) ? "no way between the harbours"
            : "";
    }
}
