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
        for (int i = 0; i < _noiseSeed.Length; i++) _noiseSeed[i] = _rng.Range(0f, 1000f);
    }

    public static readonly Dictionary<string, int> Sizes = new() { ["small"] = 128, ["medium"] = 168, ["large"] = 216 };

    public static GameMap Create(CountryDef country, BiomeDef biome, string size, int players, int seed)
    {
        for (int attempt = 0; ; attempt++)
        {
            var g = new MapGenerator(country, biome, Sizes.GetValueOrDefault(size, 168), players, seed + attempt * 7919);
            g.Build();
            if (g.IsFair() || attempt == 12) return g._map;
        }
    }

    // ----- symmetry -------------------------------------------------------

    private float Size => _n * GameMap.Cell;

    /// <summary>All mirrored copies of a point: 2 for a duel, 4 for bigger matches.</summary>
    private Vector2[] Copies(Vector2 p)
    {
        var half = new Vector2(Size / 2);
        Vector2 q = p - half;
        return _players <= 2
            ? [p, half - q]
            : [p, half + new Vector2(-q.Y, q.X), half - q, half + new Vector2(q.Y, -q.X)];
    }

    private float Noise(float x, float y, int channel)
    {
        x += _noiseSeed[channel]; y += _noiseSeed[(channel + 3) % 8];
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float tx = x - xi, ty = y - yi;
        tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
        static float Hash(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; }
        float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
        return (a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty) * 2 - 1;
    }

    private float Fractal(Vector2 p, float scale, int channel, int octaves = 4)
    {
        float sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++) { sum += Noise(p.X / scale, p.Y / scale, channel) * amp; norm += amp; amp *= 0.5f; scale *= 0.5f; }
        return sum / norm;
    }

    /// <summary>Same value at every mirrored copy.</summary>
    private float Fair(Vector2 p, float scale, int channel, int octaves = 4)
    {
        float s = 0;
        var copies = Copies(p);
        foreach (var c in copies) s += Fractal(c, scale, channel, octaves);
        return s / MathF.Sqrt(copies.Length);
    }

    // ----- main steps -----------------------------------------------------

    private void Build()
    {
        string layout = _biome.Layouts.Length > 0 ? _biome.Layouts[_rng.Range(0, _biome.Layouts.Length)] : "river";
        if (_country.Coastal && layout is "plain" or "pass" && _rng.Chance(0.35f)) layout = "strait";
        if (!_country.Coastal && layout is "strait" or "coast") layout = _rng.Chance(0.5f) ? "pass" : "river";
        if (_players > 2 && layout is "strait" or "coast" or "river") layout = "lake";
        _map.Layout = layout;

        PlaceStarts();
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
        float inset = Size * 0.17f;
        var p = new Vector2(inset + _rng.Range(0f, Size * 0.03f), inset + _rng.Range(0f, Size * 0.05f));
        var copies = Copies(p);
        for (int i = 0; i < Math.Max(2, _players); i++) _map.Starts.Add(copies[i]);
    }

    /// <summary>Distance from the diagonal that separates the two sides.</summary>
    private float FrontLine(Vector2 p) => (p.X + p.Y - Size) / MathF.Sqrt(2);

    private void ShapeTerrain(string layout)
    {
        int n1 = _n + 1;
        float hills = _biome.Hills;
        for (int y = 0; y < n1; y++)
            for (int x = 0; x < n1; x++)
            {
                var p = new Vector2(x, y) * GameMap.Cell;
                float h = 3.2f + Fair(p, 150, 0) * hills * 0.75f + Fair(p, 46, 1, 3) * hills * 0.28f;
                float wobble = Fair(p, 120, 2, 2) * 16;

                switch (layout)
                {
                    case "strait":
                    {
                        float d = MathF.Abs(FrontLine(p)) - 26 - wobble * 0.6f;
                        h = Math.Min(h, Lerp(-7, h, Smooth(d / 26)));
                        _map.HasSea = true;
                        break;
                    }
                    case "river":
                    {
                        float bend = MathF.Sin((p.X - p.Y) / Size * 5.5f) * 14;
                        float d = MathF.Abs(FrontLine(p) + (_players <= 2 ? OddBend(p, bend) : 0)) - 9;
                        h = Math.Min(h, Lerp(-3.4f, h, Smooth(d / 16)));
                        break;
                    }
                    case "coast":
                    {
                        // sea in the two corners that hold no base
                        float d = MathF.Min(Vector2.Distance(p, new(Size, 0)), Vector2.Distance(p, new(0, Size))) - Size * 0.34f - wobble;
                        h = Math.Min(h, Lerp(-7, h, Smooth(d / 30)));
                        _map.HasSea = true;
                        break;
                    }
                    case "lake":
                    {
                        float d = Vector2.Distance(p, new(Size / 2)) - Size * 0.12f - wobble * 0.5f;
                        h = Math.Min(h, Lerp(-5, h, Smooth(d / 24)));
                        break;
                    }
                    case "islands":
                    {
                        float land = Fair(p, 95, 5, 3) * 1.1f + 0.35f;
                        foreach (var s in _map.Starts) land = MathF.Max(land, 1.6f - Vector2.Distance(p, s) / (Size * 0.19f));
                        land = MathF.Max(land, 1.15f - Vector2.Distance(p, new(Size / 2)) / (Size * 0.15f));
                        land = MathF.Max(land, 0.9f - MathF.Abs(p.X - p.Y) / 30f);
                        h = Lerp(-7, h, Smooth(land * 1.6f));
                        _map.HasSea = true;
                        break;
                    }
                    case "pass":
                    {
                        float ridge = Smooth(1 - MathF.Abs(FrontLine(p)) / 34f);
                        float gap = MathF.Min(MathF.Abs(p.X - p.Y), MathF.Min(MathF.Abs(MathF.Abs(p.X - p.Y) - Size * 0.42f), Size)) / 26f;
                        h += ridge * Smooth(gap - 0.5f) * (16 + hills);
                        break;
                    }
                }

                // a gentle rim keeps the edge of the map from looking cut off
                float edge = MathF.Min(MathF.Min(p.X, p.Y), MathF.Min(Size - p.X, Size - p.Y));
                if (h > 0 && layout is not ("strait" or "coast" or "islands")) h += Smooth(1 - edge / 22) * hills * 0.7f;

                foreach (var s in _map.Starts)
                {
                    float t = Smooth((Vector2.Distance(p, s) - 58) / 34);
                    h = Lerp(3f, h, t);
                }
                _map.Heights[y * n1 + x] = h;
            }
        Classify();
    }

    /// <summary>Bend that flips sign for the mirrored half, keeping both banks identical.</summary>
    private float OddBend(Vector2 p, float bend) => MathF.Sign(p.X - p.Y) * MathF.Abs(bend) * 0.8f;

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    private void Classify()
    {
        for (int y = 0; y < _n; y++)
            for (int x = 0; x < _n; x++)
            {
                int i = _map.Index(x, y);
                if (_map.Kind[i] is Ground.Bridge or Ground.Road or Ground.Urban) continue;
                float h = _map.HeightAt(_map.Center(x, y));
                _map.Kind[i] = h < -1.5f ? Ground.Water
                    : h < -0.1f ? Ground.Shallow
                    : _map.Slope(x, y) > 4.4f ? Ground.Cliff
                    : h < 1.1f ? Ground.Beach : Ground.Land;
            }
        // a two-cell border keeps units from leaving the map
        for (int i = 0; i < _n; i++)
            foreach (int c in new[] { _map.Index(i, 0), _map.Index(i, _n - 1), _map.Index(0, i), _map.Index(_n - 1, i) })
                if (_map.Kind[c] != Ground.Water) _map.Kind[c] = Ground.Cliff;
    }

    private void Flatten(Vector2 p, float radius, float height, float blend = 14)
    {
        int n1 = _n + 1;
        for (int y = 0; y < n1; y++)
            for (int x = 0; x < n1; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y) * GameMap.Cell, p);
                if (d > radius + blend) continue;
                ref float h = ref _map.Heights[y * n1 + x];
                h = Lerp(height, h, Smooth((d - radius) / blend));
            }
    }

    // ----- the place both sides fight for ---------------------------------

    private void PlaceRoute(string layout)
    {
        var mid = new Vector2(Size / 2);
        string name = _country.TradeRoute == "" ? "Central Crossing" : _country.TradeRoute;
        ZoneKind kind = layout switch
        {
            "strait" => ZoneKind.Strait, "coast" => ZoneKind.Port, "islands" => ZoneKind.Strait, "river" => ZoneKind.Bridge,
            "lake" => ZoneKind.Canal, "pass" => ZoneKind.Pass, _ => ZoneKind.Pipeline
        };

        if (layout is "strait" or "river" or "lake" or "islands")
        {
            float island = layout == "strait" ? 22 : layout == "lake" ? 26 : 0;
            if (island > 0) Flatten(mid, island, 2.4f, 12);
            Classify();
            float reach = layout == "strait" ? 74 : layout == "lake" ? Size * 0.12f + 48 : 46;
            Bridge(mid, new Vector2(1, 1) / MathF.Sqrt(2), reach);
            if (_players > 2) Bridge(mid, new Vector2(1, -1) / MathF.Sqrt(2), reach);
            if (layout is "river" or "strait")
            {
                float side = Size * (layout == "river" ? 0.27f : 0.3f);
                foreach (var c in Copies(mid + new Vector2(side, -side) / MathF.Sqrt(2)).Take(2)) Bridge(c, new Vector2(1, 1) / MathF.Sqrt(2), reach);
            }
        }
        else
        {
            Flatten(mid, 24, layout == "pass" ? 4f : 3f, 18);
            Classify();
        }
        _map.Zones.Add(new Zone { Id = 1, Kind = kind, Name = name, Pos = mid, Radius = 22 });
    }

    /// <summary>Lays a passable strip over water and ramps its ends down to the banks.</summary>
    private void Bridge(Vector2 center, Vector2 dir, float reach)
    {
        for (int y = 0; y < _n; y++)
            for (int x = 0; x < _n; x++)
            {
                Vector2 d = _map.Center(x, y) - center;
                float along = MathF.Abs(Vector2.Dot(d, dir)), across = MathF.Abs(d.X * dir.Y - d.Y * dir.X);
                int i = _map.Index(x, y);
                if (along <= reach && across <= 6.2f && _map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Beach) _map.Kind[i] = Ground.Bridge;
                else if (along <= reach + 10 && across <= 9 && _map.Kind[i] == Ground.Cliff) _map.Kind[i] = Ground.Land;
            }
        RaiseBanks(center, dir, reach);
        _map.Roads.Add((center - dir * reach, center + dir * reach, 9));
    }

    /// <summary>Raises the banks to the height of the deck, so that the road runs onto the bridge without a step.</summary>
    private void RaiseBanks(Vector2 center, Vector2 dir, float reach)
    {
        float first = float.MaxValue, last = float.MinValue;
        for (float t = -reach; t <= reach; t++)
            if (_map.Kind[_map.IndexOf(center + dir * t)] == Ground.Bridge) { first = MathF.Min(first, t); last = MathF.Max(last, t); }
        if (first > last) return;
        const float ramp = 20;
        int n1 = _n + 1;
        for (int y = 0; y < n1; y++)
            for (int x = 0; x < n1; x++)
            {
                Vector2 d = new Vector2(x, y) * GameMap.Cell - center;
                float along = Vector2.Dot(d, dir), across = MathF.Abs(d.X * dir.Y - d.Y * dir.X), beyond = MathF.Max(first - along, along - last);
                if (beyond is < -5 or > ramp || across > 15) continue;
                ref float h = ref _map.Heights[y * n1 + x];
                float want = Lerp(GameMap.DeckHeight, h, Smooth(beyond / ramp));
                if (want > h) h = Lerp(want, h, Smooth((across - 7) / 8));
            }
    }

    // ----- cities ---------------------------------------------------------

    private void PlaceCities(string layout)
    {
        var mid = new Vector2(Size / 2);
        string[] names = _country.Cities.Length > 0 ? _country.Cities : ["Old Town", "Harbour District", "New Quarter", "Hill Town"];
        int id = 2, named = 0;
        float side = Size * 0.31f;
        var spots = new List<(Vector2 Pos, int Blocks)>();

        if (layout is "plain" or "pass" or "coast") // big city around the prize in the middle
            spots.Add((mid, layout == "pass" ? 2 : 3));
        Vector2 flank = mid + new Vector2(side, -side * 0.62f);
        foreach (var c in Copies(flank).Take(Math.Max(2, _players))) spots.Add((c, _n > 140 ? 3 : 2));
        if (_n > 190) foreach (var c in Copies(mid + new Vector2(side * 0.15f, -side * 0.75f)).Take(2)) spots.Add((c, 2));

        foreach (var (pos, blocks) in spots)
        {
            float radius = blocks * 15 + 8;
            if (pos != mid)
            {
                // move out of the water if needed
                float h = _map.HeightAt(pos);
                if (h < 1.5f) Flatten(pos, radius * 0.8f, 2.6f, 16); else Flatten(pos, radius, MathF.Max(h, 2.2f), 16);
                Classify();
            }
            int people = BuildCity(pos, blocks, pos == mid);
            if (people == 0) continue;
            _map.Zones.Add(new Zone
            {
                Id = id++, Kind = ZoneKind.City, Name = names[Math.Min(named++, names.Length - 1)], Pos = pos, Radius = radius + 6,
                Population = people, StartPopulation = people
            });
        }
        RemoveStreetScraps(14);
        // both sides must find equally rich cities
        foreach (var twins in _map.Zones.Where(z => z.IsCity && z.Pos != mid).GroupBy(z => z.Radius))
        {
            int people = (int)twins.Average(z => z.Population) / 10 * 10;
            foreach (var z in twins) z.Population = z.StartPopulation = people;
        }
    }

    /// <summary>Water and cliffs can cut a street into pieces; bits that lead nowhere become open land again.</summary>
    private void RemoveStreetScraps(int smallest)
    {
        var seen = new bool[_n * _n];
        var piece = new List<int>();
        for (int start = 0; start < seen.Length; start++)
        {
            if (seen[start] || _map.Kind[start] != Ground.Road) continue;
            piece.Clear(); piece.Add(start); seen[start] = true;
            for (int k = 0; k < piece.Count; k++)
            {
                int x = piece[k] % _n, y = piece[k] / _n;
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    if (_map.Inside(nx, ny) && _map.Index(nx, ny) is var i && !seen[i] && _map.Kind[i] == Ground.Road) { seen[i] = true; piece.Add(i); }
            }
            if (piece.Count < smallest) foreach (int i in piece) _map.Kind[i] = Ground.Land;
        }
    }

    private static readonly (string Id, int Size, int People)[] CityKinds =
        [("house", 2, 60), ("shop", 2, 40), ("apartment", 3, 420), ("office", 3, 350), ("tower", 3, 900), ("school", 4, 260), ("hospital", 4, 300), ("landmark", 4, 50)];

    /// <summary>Street grid with taller buildings towards the middle. Returns the number of inhabitants.</summary>
    private int BuildCity(Vector2 center, int blocks, bool keepMiddleOpen)
    {
        const int lot = 4, street = 2; // cells
        var (cx, cy) = _map.CellOf(center);
        int pitch = lot * 2 + street, people = 0;
        bool landmark = false, hospital = false, school = false;

        for (int by = -blocks; by <= blocks; by++)
            for (int bx = -blocks; bx <= blocks; bx++)
            {
                float ring = MathF.Sqrt(bx * bx + by * by) / blocks;
                if (ring > 1.12f) continue;
                int x0 = cx + bx * pitch - lot, y0 = cy + by * pitch - lot;

                for (int y = y0 - 1; y <= y0 + lot * 2; y++)
                    for (int x = x0 - 1; x <= x0 + lot * 2; x++)
                    {
                        if (!_map.Inside(x, y)) continue;
                        int i = _map.Index(x, y);
                        if (_map.Kind[i] is Ground.Water or Ground.Shallow or Ground.Cliff or Ground.Bridge) continue;
                        bool isStreet = x == x0 - 1 || y == y0 - 1 || x == x0 + lot * 2 || y == y0 + lot * 2;
                        _map.Kind[i] = isStreet ? Ground.Road : Ground.Urban;
                    }

                if (keepMiddleOpen && ring < 0.3f) continue; // the plaza around the control point
                for (int q = 0; q < 4; q++)
                {
                    int lx = x0 + (q % 2) * lot, ly = y0 + (q / 2) * lot;
                    if (_rng.Chance(0.12f)) { AddPark(lx, ly, lot); continue; }
                    string kind = ring < 0.45f ? _rng.Pick(["tower", "office", "office", "apartment"])
                        : ring < 0.85f ? _rng.Pick(["office", "apartment", "apartment", "shop"]) : _rng.Pick(["house", "house", "shop", "apartment"]);
                    if (!landmark && ring < 0.5f) { kind = "landmark"; landmark = true; }
                    else if (!hospital && ring > 0.4f) { kind = "hospital"; hospital = true; }
                    else if (!school && ring > 0.6f) { kind = "school"; school = true; }

                    var info = CityKinds.First(k => k.Id == kind);
                    if (info.Size == 2) // two small houses share a lot
                        for (int k = 0; k < 2; k++) people += TryAdd("city_" + kind, lx + 2 * (k % 2), ly + 2 * k, 2) ? info.People : 0;
                    else people += TryAdd("city_" + kind, lx, ly, info.Size) ? info.People : 0;
                }
            }
        return people;
    }

    private void AddPark(int lx, int ly, int lot)
    {
        for (int k = 0; k < 3; k++)
        {
            Vector2 p = new Vector2(lx + _rng.Range(0.6f, lot - 0.6f), ly + _rng.Range(0.6f, lot - 0.6f)) * GameMap.Cell;
            float angle = _rng.Range(0f, 6.28f), scale = _rng.Range(0.7f, 1f);
            if (_map.Inside(p) && _map.Kind[_map.IndexOf(p)] == Ground.Urban && _map.HeightAt(p) > 0.7f) _map.Props.Add(new Prop((byte)PropKind.Tree, p, angle, scale));
        }
    }

    private bool TryAdd(string def, int x, int y, int size)
    {
        for (int yy = y; yy < y + size; yy++)
            for (int xx = x; xx < x + size; xx++)
                if (!_map.Inside(xx, yy) || _map.Kind[_map.Index(xx, yy)] != Ground.Urban) return false;
        Vector2 p = new Vector2(x + size / 2f, y + size / 2f) * GameMap.Cell;
        if (_map.Starts.Any(s => Vector2.Distance(s, p) < 62)) return false;
        _map.CityBuildings.Add((def, p, _rng.Range(0, 4) * MathF.PI / 2));
        return true;
    }

    // ----- resources ------------------------------------------------------

    private void PlaceResources()
    {
        var mid = new Vector2(Size / 2);
        Vector2 s = _map.Starts[0], toMid = Vector2.Normalize(mid - s), side = new(-toMid.Y, toMid.X);

        AddFields(s + side * 40 - toMid * 6, 26000);
        AddFields(s - side * 44 + toMid * 4, 26000);
        AddFields(s + toMid * (Size * 0.24f) + side * (Size * 0.16f), 34000);
        if (_n > 140) AddFields(s + toMid * (Size * 0.2f) - side * (Size * 0.2f), 34000);

        AddWells(s + toMid * 46 + side * 12);
        AddWells(s + toMid * (Size * 0.27f) - side * (Size * 0.1f));
        if (_n > 140) AddWells(s + toMid * (Size * 0.14f) + side * (Size * 0.27f));
    }

    private bool FindOpen(ref Vector2 p, float clear)
    {
        for (int i = 0; i < 90; i++)
        {
            Vector2 q = _map.Clamp(p + _rng.InCircle(i * 0.8f), 20);
            var (x, y) = _map.CellOf(q);
            int r = (int)MathF.Ceiling(clear / GameMap.Cell);
            bool ok = true;
            for (int yy = y - r; yy <= y + r && ok; yy++)
                for (int xx = x - r; xx <= x + r && ok; xx++)
                    ok = _map.Inside(xx, yy) && _map.Kind[_map.Index(xx, yy)] is Ground.Land or Ground.Beach && _map.Slope(xx, yy) < 2.6f;
            if (!ok || _map.CityBuildings.Any(b => Vector2.Distance(b.Pos, q) < clear + 14)) continue;
            if (_map.OilWells.Any(o => Vector2.Distance(o, q) < 18) || _map.Fields.Any(f => Vector2.Distance(f.Pos, q) < 24)) continue;
            p = q;
            return true;
        }
        return false;
    }

    private void AddFields(Vector2 p, float amount)
    {
        if (!FindOpen(ref p, 8)) return;
        foreach (var c in Copies(p).Take(_map.Starts.Count))
            _map.Fields.Add(new ResourceField { Id = _map.Fields.Count + 1, Pos = c, Amount = amount, StartAmount = amount });
    }

    private void AddWells(Vector2 p)
    {
        if (!FindOpen(ref p, 6)) return;
        foreach (var c in Copies(p).Take(_map.Starts.Count))
        {
            var (x, y) = _map.CellOf(c);
            _map.OilWells.Add(new Vector2(x + 1, y + 1) * GameMap.Cell);
        }
    }

    // ----- roads and scenery ----------------------------------------------

    private void BuildRoads()
    {
        var finder = new Pathfinder(_map);
        var stops = _map.Zones.Select(z => z.Pos).ToList();
        foreach (var s in _map.Starts)
            foreach (var z in stops.OrderBy(z => Vector2.Distance(z, s)).Take(2))
            {
                var path = finder.FindPath(s, z, MoveClass.Wheeled);
                if (path == null) continue;
                Vector2 a = s;
                foreach (var b in path) { PaintRoad(a, b); _map.Roads.Add((a, b, 7)); a = b; }
            }
        RemoveStreetScraps(6);
    }

    /// <summary>Finds a free spot beside the road for the landmark of every city and trade route.</summary>
    private void PlaceLandmarks()
    {
        foreach (var z in _map.Zones)
        {
            float best = float.MinValue;
            z.Landmark = z.Pos;
            if (z.Gate = _players <= 2 && z.Kind is ZoneKind.Bridge or ZoneKind.Pass) continue;
            for (int i = 0; i < 40; i++)
            {
                float r = i == 0 ? 0 : 5 + i * 0.35f;
                Vector2 p = z.Pos + Geo.Dir(i * 2.399963f) * r;
                if (!_map.Inside(p)) continue;
                float road = _map.Roads.Count == 0 ? 99 : _map.Roads.Min(k => Geo.SegmentDistance(p, k.A, k.B) - k.Width / 2);
                bool wet = _map.Kind[_map.IndexOf(p)] is Ground.Water or Ground.Shallow or Ground.Bridge or Ground.Cliff;
                bool taken = _map.Zones.Any(o => o.Gate && Vector2.Distance(o.Pos, p) < 13);
                float score = -r + (road < 4 ? -60 : 0) + (wet ? -25 : 0) + (taken ? -40 : 0);
                if (score > best) { best = score; z.Landmark = p; }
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
        int tries = (int)(_n * _n * 0.16f);
        for (int i = 0; i < tries; i++)
        {
            var p = new Vector2(_rng.Range(4f, Size - 4), _rng.Range(4f, Size - 4));
            var g = _map.Kind[_map.IndexOf(p)];
            if (g is not (Ground.Land or Ground.Cliff or Ground.Beach)) continue;
            if (_map.Starts.Any(s => Vector2.Distance(s, p) < 50) || _map.Fields.Any(f => Vector2.Distance(f.Pos, p) < 14) || _map.OilWells.Any(o => Vector2.Distance(o, p) < 12)) continue;
            if (NearRoad(p)) continue;
            float forest = Fractal(p, 60, 6, 3) * 0.75f + 0.28f;
            if (g == Ground.Land && _rng.Next() < forest * _biome.Trees)
                _map.Props.Add(new Prop((byte)(_rng.Chance(0.24f) ? PropKind.Bush : PropKind.Tree), p, _rng.Range(0f, 6.28f), _rng.Range(0.75f, 1.3f)));
            else if (_rng.Chance(_biome.Rocks * (g == Ground.Cliff ? 0.5f : 0.09f)))
                _map.Props.Add(new Prop((byte)PropKind.Rock, p, _rng.Range(0f, 6.28f), _rng.Range(0.6f, 1.7f)));
        }
    }

    private bool NearRoad(Vector2 p)
    {
        var (cx, cy) = _map.CellOf(p);
        for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (_map.Inside(x, y) && _map.Kind[_map.Index(x, y)] is Ground.Road or Ground.Urban or Ground.Bridge) return true;
        return false;
    }

    // ----- checks ---------------------------------------------------------

    private bool IsFair()
    {
        var finder = new Pathfinder(_map);
        Vector2 s = _map.Starts[0];
        return _map.Fields.Count >= _map.Starts.Count * 2
            && _map.Starts.All(o => finder.Connected(s, o, MoveClass.Tracked))
            && _map.Fields.All(f => finder.Connected(s, f.Pos, MoveClass.Wheeled))
            && _map.OilWells.All(o => finder.Connected(s, o, MoveClass.Foot))
            && _map.Zones.All(z => finder.Connected(s, z.Pos, MoveClass.Tracked));
    }
}
