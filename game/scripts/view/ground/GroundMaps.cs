using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Pictures of the whole map for the ground shader: heights, soil, roads and farmland.</summary>
public sealed class GroundMaps
{
    /// <summary>Metres per pixel of the road picture, and pixels along one side of a cell in it.</summary>
    private const int RoadPixel = 2,
        PerCell = (int)GameMap.Cell / RoadPixel;

    /// <summary>Metres per pixel of the soil picture.</summary>
    private const float SoilPixel = GameMap.Step;

    /// <summary>Width of the pavement on both sides of a city street.</summary>
    private const float Pavement = 2.7f;

    private readonly World _w;
    private readonly GameMap _map;
    private readonly bool[] _street;
    private readonly int _rw,
        _rh;
    private byte[] _roads = [],
        _soil = [],
        _plants = [];

    /// <summary>Metres per pixel of the picture of woods and farmland.</summary>
    private const int PlantPixel = 32;

    public GroundMaps(World w)
    {
        (_w, _map) = (w, w.Map);
        (_rw, _rh) = ((int)_map.SizeX / RoadPixel, (int)_map.SizeY / RoadPixel);
        _street = Streets();
    }

    // ----- heights --------------------------------------------------------------

    /// <summary>One pixel per height point.</summary>
    public Image Heights()
    {
        var bytes = new byte[_map.Heights.Length * 4];
        Buffer.BlockCopy(_map.Heights, 0, bytes, 0, bytes.Length);
        var img = Image.CreateFromData(_map.Row, _map.Rows, false, Image.Format.Rf, bytes);
        img.Convert(Image.Format.Rh);
        return img;
    }

    /// <summary>Difference in height over the four metres around a spot.</summary>
    private float Steepness(int x, int y)
    {
        int i = Math.Clamp(y, 0, _map.Rows - 2) * _map.Row + Math.Clamp(x, 0, _map.Row - 2);
        float a = _map.Heights[i],
            b = _map.Heights[i + 1],
            c = _map.Heights[i + _map.Row],
            d = _map.Heights[i + _map.Row + 1];
        return MathF.Max(MathF.Max(a, b), MathF.Max(c, d)) - MathF.Min(MathF.Min(a, b), MathF.Min(c, d));
    }

    // ----- soil -----------------------------------------------------------------

    /// <summary>How much dirt, rock, sand and paving each spot has.</summary>
    public Image Soil()
    {
        int sw = _map.W * GameMap.Fine,
            sh = _map.H * GameMap.Fine;
        var v = new float[sw * sh * 4];
        Parallel.For(0, sh, y =>
        {
            float row = (y + 0.5f) * SoilPixel;
            // only what lies near this row can matter for its pixels
            var starts = _map.Starts.Where(s => MathF.Abs(s.Y - row) < 330).ToArray();
            var fields = _map.Fields.Where(f => MathF.Abs(f.Pos.Y - row) < 46).ToArray();
            var wells = _map.OilWells.Where(o => MathF.Abs(o.Y - row) < 42).ToArray();
            for (int x = 0; x < sw; x++)
            {
                var p = new V2((x + 0.5f) * SoilPixel, row);
                int cell = _map.Index(x / GameMap.Fine, y / GameMap.Fine);
                var kind = _map.Kind[cell];
                float h = _map.HeightAt(p),
                    n = Noise(p * 0.0105f, _w.Settings.Seed);
                float sand = Smooth(1.9f + n * 1.2f, 0.6f, h),
                    rock = Smooth(2.3f, 4.2f, Steepness(x, y) + n * 1.2f),
                    dirt = Smooth(0.18f, 0.5f, n) * 0.72f,
                    pave = kind is Ground.Urban ? 1 : 0;
                // high up only rock is left
                rock = MathF.Max(rock, Smooth(66 + n * 22, 112 + n * 22, h) * 0.8f);
                // the ground of a base is trodden bare in patches
                foreach (var s in starts)
                    dirt = MathF.Max(dirt, Smooth(0.02f, 0.42f, n) * Smooth(310, 150, V2.Distance(p, s)) * 0.7f);
                foreach (var f in fields)
                    dirt = MathF.Max(dirt, Smooth(32 + n * 14, 13, V2.Distance(p, f.Pos)));
                foreach (var o in wells)
                    dirt = MathF.Max(dirt, Smooth(27 + n * 12, 12, V2.Distance(p, o)));
                if (kind == Ground.Road)
                {
                    if (_street[cell])
                        pave = 1;
                    else
                        dirt = MathF.Max(dirt, 0.6f);
                }
                rock *= 1 - sand * 0.7f;
                dirt *= (1 - rock) * (1 - sand);
                int i = (y * sw + x) * 4;
                v[i] = dirt;
                v[i + 1] = rock;
                v[i + 2] = sand * (1 - rock);
                v[i + 3] = pave;
            }
        });
        // soften the steps between the pixels; only pavements keep their sharp edge
        var bytes = new byte[v.Length];
        Parallel.For(0, sh, y =>
        {
            for (int x = 0; x < sw; x++)
            for (int c = 0; c < 4; c++)
            {
                float sum = 0;
                if (c == 3)
                    sum = v[(y * sw + x) * 4 + 3] * 9;
                else
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        sum += v[(Math.Clamp(y + dy, 0, sh - 1) * sw + Math.Clamp(x + dx, 0, sw - 1)) * 4 + c];
                bytes[(y * sw + x) * 4 + c] = (byte)Math.Clamp(sum / 9 * 255, 0, 255);
            }
        });
        _soil = bytes;
        return Image.CreateFromData(sw, sh, false, Image.Format.Rgba8, bytes);
    }

    /// <summary>0..1, how much dirt, rock or sand a spot has instead of grass.</summary>
    public float Bare(V2 p)
    {
        int sw = _map.W * GameMap.Fine,
            x = Math.Clamp((int)(p.X / SoilPixel), 0, sw - 1),
            y = Math.Clamp((int)(p.Y / SoilPixel), 0, _map.H * GameMap.Fine - 1),
            i = (y * sw + x) * 4;
        return _soil.Length == 0 ? 0 : MathF.Max(_soil[i], MathF.Max(_soil[i + 1], _soil[i + 2])) / 255f;
    }

    /// <summary>Smooth random hills between -1 and 1, four layers of them.</summary>
    private static float Noise(V2 p, int seed)
    {
        float sum = 0,
            size = 0.52f;
        for (int k = 0; k < 4; k++, size *= 0.5f, p = p * 2.03f + new V2(17.3f, 5.1f))
        {
            int x = (int)MathF.Floor(p.X),
                y = (int)MathF.Floor(p.Y);
            float u = p.X - x,
                v = p.Y - y;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            float a = Hash(x, y),
                b = Hash(x + 1, y),
                c = Hash(x, y + 1),
                d = Hash(x + 1, y + 1);
            sum += (a + (b - a) * u + (c + (d - c) * u - a - (b - a) * u) * v) * size;
        }
        return Math.Clamp(sum * 1.35f, -1, 1);
        float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 32767.5f - 1;
        }
    }

    private static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // ----- farmland and woods -----------------------------------------------------

    /// <summary>One pixel per 32 metres. Red: where people till the ground, around the cities on flat land without woods. Green: how dense the trees are.</summary>
    public Image Plants()
    {
        const int size = PlantPixel;
        int fw = (int)_map.SizeX / size,
            fh = (int)_map.SizeY / size;
        var trees = new float[fw * fh];
        foreach (var p in _map.Props)
            if ((PropKind)p.Kind == PropKind.Tree)
                trees[Math.Clamp((int)p.Pos.Y / size, 0, fh - 1) * fw + Math.Clamp((int)p.Pos.X / size, 0, fw - 1)]++;
        var bytes = new byte[fw * fh * 2];
        Parallel.For(0, fh, y =>
        {
            for (int x = 0; x < fw; x++)
            {
                var p = new V2(x + 0.5f, y + 0.5f) * size;
                float near = 0;
                foreach (var z in _map.Zones)
                    if (z.IsCity)
                        near = MathF.Max(near, 1 - (V2.Distance(p, z.Pos) - z.Extent) / 900);
                near += Noise(p * 0.0021f, _w.Settings.Seed + 5) * 0.55f;
                float wood = 0,
                    steep = 0,
                    low = float.MaxValue;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    wood += trees[Math.Clamp(y + dy, 0, fh - 1) * fw + Math.Clamp(x + dx, 0, fw - 1)] / 9;
                    var q = _map.Clamp(p + new V2(dx, dy) * size * 0.7f);
                    float h = _map.HeightAt(q);
                    steep = MathF.Max(steep, MathF.Abs(h - _map.HeightAt(p)));
                    low = MathF.Min(low, h);
                }
                float home = _map.Starts.Min(s => V2.Distance(s, p));
                // nobody ploughs between the houses of a town
                bool town = false;
                const int cells = size / (int)GameMap.Cell;
                for (int cy = y * cells; cy < (y + 1) * cells; cy++)
                for (int cx = x * cells; cx < (x + 1) * cells; cx++)
                    town |= _map.Inside(cx, cy) && _map.Index(cx, cy) is var i && (_map.Kind[i] == Ground.Urban || _map.Parks.Contains(i));
                float farm = town
                    ? 0
                    : Smooth(0.25f, 0.6f, near) * Smooth(3.2f, 1.2f, wood) * Smooth(9, 4, steep) * Smooth(2.2f, 4, low) * Smooth(330, 440, home);
                bytes[(y * fw + x) * 2] = (byte)(farm * 255);
                bytes[(y * fw + x) * 2 + 1] = (byte)(Math.Clamp(wood / 9, 0, 1) * 255);
            }
        });
        _plants = bytes;
        return Image.CreateFromData(fw, fh, false, Image.Format.Rg8, bytes);
    }

    /// <summary>0..1, how surely the land around a spot is tilled.</summary>
    public float Farmed(V2 p)
    {
        int fw = (int)_map.SizeX / PlantPixel,
            x = Math.Clamp((int)p.X / PlantPixel, 0, fw - 1),
            y = Math.Clamp((int)p.Y / PlantPixel, 0, (int)_map.SizeY / PlantPixel - 1);
        return _plants.Length == 0 ? 0 : _plants[(y * fw + x) * 2] / 255f;
    }

    // ----- roads ----------------------------------------------------------------

    /// <summary>City streets come from the street grid, country roads from the list of routes.</summary>
    private bool[] Streets()
    {
        var street = new bool[_map.W * _map.H];
        // streets run past houses and past the lawns between them
        bool Urban(int x, int y) => _map.Inside(x, y) && _map.Index(x, y) is var i && (_map.Kind[i] == Ground.Urban || _map.Parks.Contains(i));
        for (int y = 0; y < _map.H; y++)
        for (int x = 0; x < _map.W; x++)
        {
            int i = _map.Index(x, y);
            if (_map.Kind[i] != Ground.Road)
                continue;
            var p = _map.Center(x, y);
            bool near = false;
            foreach (var z in _map.Zones)
                near |= z.IsCity && V2.DistanceSquared(z.Pos, p) < (z.Extent + 28) * (z.Extent + 28);
            for (int d = -2; d <= 2 && near && !street[i]; d++)
                street[i] = Urban(x + d, y) || Urban(x, y + d) || Urban(x + d, y + d) || Urban(x + d, y - d);
        }
        return street;
    }

    private bool IsStreet(int x, int y) => _map.Inside(x, y) && _street[_map.Index(x, y)];

    private static byte Signed(float metres) => (byte)Math.Clamp((metres / 16 + 0.5f) * 255, 0, 255);

    /// <summary>Red: metres to the road edge (inside is positive), green: metres to the centre line, blue: the same with a side.</summary>
    public Image Roads()
    {
        int n = _rw * _rh;
        var px = _roads = new byte[n * 3];
        for (int i = 0; i < n; i++)
            px[i * 3 + 1] = px[i * 3 + 2] = 255;
        void Edge(int i, float inside) => px[i * 3] = Math.Max(px[i * 3], Signed(inside));
        void Middle(int i, float signed)
        {
            byte far = (byte)Math.Clamp(MathF.Abs(signed) / 16 * 255, 0, 255);
            if (far >= px[i * 3 + 1])
                return;
            px[i * 3 + 1] = far;
            px[i * 3 + 2] = Signed(signed);
        }

        // where two roads meet or run into each other, no centre line is painted
        var nearest = new short[n];
        var clash = new System.Collections.Generic.HashSet<int>();
        Array.Fill(nearest, (short)-1);
        for (int k = 0; k < _map.Roads.Count; k++)
        {
            var (a, b, width) = _map.Roads[k];
            V2 along = b - a;
            float len = along.Length(),
                half = width / 2,
                reach = half + 8;
            int y0 = Math.Max(0, (int)((MathF.Min(a.Y, b.Y) - reach) / RoadPixel)),
                y1 = Math.Min(_rh - 1, (int)((MathF.Max(a.Y, b.Y) + reach) / RoadPixel));
            for (int y = y0; y <= y1; y++)
            {
                // the stretch of this row that can be close enough to the road
                float py = (y + 0.5f) * RoadPixel,
                    left = MathF.Min(a.X, b.X) - reach,
                    right = MathF.Max(a.X, b.X) + reach;
                if (len > 1 && MathF.Abs(along.Y) > 0.05f * len)
                {
                    float at = a.X + (py - a.Y) * along.X / along.Y,
                        wide = reach * len / MathF.Abs(along.Y);
                    left = MathF.Max(left, at - wide);
                    right = MathF.Min(right, at + wide);
                }
                int x1 = Math.Min(_rw - 1, (int)(right / RoadPixel));
                for (int x = Math.Max(0, (int)(left / RoadPixel)); x <= x1; x++)
                {
                    var p = new V2((x + 0.5f) * RoadPixel, py);
                    float d = Geo.SegmentDistance(p, a, b);
                    if (d > reach)
                        continue;
                    int i = y * _rw + x;
                    Edge(i, half - d);
                    float before = px[i * 3 + 1] / 255f * 16;
                    if (
                        nearest[i] is var o and >= 0
                        && MathF.Min(d, before) < 1.3f
                        && MathF.Max(d, before) is > 0.9f and < 6
                        && !(Math.Abs(o - k) == 1 && (_map.Roads[o].B == a || _map.Roads[o].A == b))
                    )
                        clash.Add(i);
                    if (d < before)
                        nearest[i] = (short)k;
                    V2 r = p - a;
                    Middle(i, along.X * r.Y - along.Y * r.X < 0 ? -d : d);
                }
            }
        }
        for (int cy = 0; cy < _map.H; cy++)
        for (int cx = 0; cx < _map.W; cx++)
            if (IsStreet(cx, cy))
                Street(cx, cy, Edge, Middle);
        foreach (int i in clash)
            px[i * 3 + 1] = 255;
        return Image.CreateFromData(_rw, _rh, false, Image.Format.Rgb8, px);
    }

    /// <summary>One cell of a city street, which is two cells wide: asphalt in the middle, a pavement along the houses.</summary>
    private void Street(int cx, int cy, Action<int, float> edge, Action<int, float> middle)
    {
        const float cell = GameMap.Cell;
        bool right = IsStreet(cx + 1, cy),
            left = IsStreet(cx - 1, cy),
            down = IsStreet(cx, cy + 1),
            up = IsStreet(cx, cy - 1);
        for (int y = 0; y < PerCell; y++)
        for (int x = 0; x < PerCell; x++)
        {
            float fx = (x + 0.5f) * RoadPixel,
                fy = (y + 0.5f) * RoadPixel,
                d = cell;
            if (!right)
                d = MathF.Min(d, cell - fx);
            if (!left)
                d = MathF.Min(d, fx);
            if (!down)
                d = MathF.Min(d, cell - fy);
            if (!up)
                d = MathF.Min(d, fy);
            int i = (cy * PerCell + y) * _rw + cx * PerCell + x;
            edge(i, d - Pavement);
            if (right && !left && down && up && !IsStreet(cx + 2, cy))
                middle(i, fx - cell);
            if (left && !right && down && up && !IsStreet(cx - 2, cy))
                middle(i, fx);
            if (down && !up && left && right && !IsStreet(cx, cy + 2))
                middle(i, fy - cell);
            if (up && !down && left && right && !IsStreet(cx, cy - 2))
                middle(i, fy);
        }
    }

    /// <summary>Metres inside the nearest road (positive) or beside it (negative, down to -8).</summary>
    public float RoadEdge(V2 p)
    {
        int x = Math.Clamp((int)p.X / RoadPixel, 0, _rw - 1),
            y = Math.Clamp((int)p.Y / RoadPixel, 0, _rh - 1);
        return (_roads[(y * _rw + x) * 3] / 255f - 0.5f) * 16;
    }
}
