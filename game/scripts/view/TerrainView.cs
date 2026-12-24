using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Ground and water of the battlefield, the traces of war on it, and marks painted onto it.</summary>
public partial class TerrainView : Node3D
{
    private const int Chunk = 32,
        Rim = 28;

    /// <summary>From this distance on the ground is drawn with far fewer triangles.</summary>
    private const float Coarse = 900;

    private GameMap _map = null!;
    private World _w = null!;
    private Materials _paint = null!;
    private byte[] _roads = [];
    private bool[] _street = [];
    public GroundTraces Traces { get; private set; } = null!;
    public ShaderMaterial Soil { get; private set; } = null!;
    public ShaderMaterial Water { get; private set; } = null!;

    public readonly record struct Mark(V2 Pos, float Radius, Color Color, float Line = 0.5f);

    public void Setup(World w, Materials paint)
    {
        _w = w;
        _map = w.Map;
        _paint = paint;
        _street = Streets();
        var biome = w.Data.Biomes[w.Location.Biome];
        Soil = paint.Make("ground");
        Water = paint.Make("water");
        paint.Share("map_size", new Vector2(_map.SizeX, _map.SizeY));

        string[] layers = [.. biome.Ground.Take(4), "asphalt", "paving"];
        Soil.SetShaderParameter("ground_tex", Layers(layers, ""));
        Soil.SetShaderParameter("ground_nrm", Layers(layers, "_n"));
        Soil.SetShaderParameter("tint", Color.FromHtml(biome.Tint));
        Soil.SetShaderParameter("splat", ImageTexture.CreateFromImage(Splat(w)));
        Soil.SetShaderParameter("road_map", ImageTexture.CreateFromImage(Roads(w)));

        Traces = new GroundTraces(_map.SizeX, _map.SizeY, Soil);
        BuildGround();

        Water.SetShaderParameter("water_tex", Content.Texture("textures/water")!);
        Water.SetShaderParameter("deep", Color.FromHtml(biome.WaterColor));
        Water.SetShaderParameter(
            "chop",
            w.Weather.Id switch
            {
                "storm" or "blizzard" => 1f,
                "sandstorm" => 0.85f,
                "rain" or "snow" => 0.6f,
                _ => 0.4f,
            }
        );
        Water.SetShaderParameter("height_map", ImageTexture.CreateFromImage(HeightImage()));
        if (_map.Heights.Any(h => h < -0.05f))
        {
            float rim = Rim * GameMap.Cell;
            var plane = new PlaneMesh { Size = new Vector2(_map.SizeX + rim * 2, _map.SizeY + rim * 2) };
            AddChild(
                new MeshInstance3D
                {
                    Mesh = plane,
                    MaterialOverride = Water,
                    Position = new Vector3(_map.SizeX / 2, 0, _map.SizeY / 2),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                }
            );
        }
        foreach (var section in _map.Bridges)
            ShowBridge(section);
    }

    // ----- maps for the shader ----------------------------------------------

    private static Texture2DArray Layers(string[] names, string ending)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (string n in names)
        {
            var img = Content.LoadImage($"textures/ground/{n}{ending}") ?? Image.CreateEmpty(512, 512, false, Image.Format.Rgba8);
            img.Convert(Image.Format.Rgba8);
            if (img.GetWidth() != 512 || img.GetHeight() != 512)
                img.Resize(512, 512, Image.Interpolation.Lanczos);
            img.GenerateMipmaps();
            images.Add(img);
        }
        var array = new Texture2DArray();
        array.CreateFromImages(images);
        return array;
    }

    private Image HeightImage()
    {
        var bytes = new byte[_map.Heights.Length * 4];
        Buffer.BlockCopy(_map.Heights, 0, bytes, 0, bytes.Length);
        var img = Image.CreateFromData(_map.W + 1, _map.H + 1, false, Image.Format.Rf, bytes);
        img.Convert(Image.Format.Rh);
        return img;
    }

    /// <summary>Two pixels per cell: how much dirt, rock, sand and paving each spot has.</summary>
    private Image Splat(World w)
    {
        int sw = _map.W * 2,
            sh = _map.H * 2;
        var v = new float[sw * sh * 4];
        System.Threading.Tasks.Parallel.For(0, sh, y =>
        {
            for (int x = 0; x < sw; x++)
            {
                var p = new V2((x + 0.5f) * 2, (y + 0.5f) * 2);
                var kind = _map.Kind[_map.Index(x / 2, y / 2)];
                float h = _map.HeightAt(p),
                    slope = _map.Slope(Math.Clamp(x / 2, 2, _map.W - 3), Math.Clamp(y / 2, 2, _map.H - 3)),
                    n = Noise(p * 0.021f, w.Settings.Seed);
                float sand = Smooth(1.9f + n * 1.2f, 0.6f, h),
                    rock = Smooth(2.4f, 4.4f, slope + n * 1.4f),
                    dirt = Smooth(0.12f, 0.42f, n) * 0.75f,
                    pave = kind is Ground.Urban ? 1 : 0;
                // high up only rock is left
                rock = MathF.Max(rock, Smooth(34 + n * 16, 58 + n * 16, h) * 0.75f);
                // the outermost cells are only closed so that nobody leaves the map; they look like the land beside them
                bool rim = x < 6 || y < 6 || x >= sw - 6 || y >= sh - 6;
                if (kind == Ground.Cliff && !rim)
                    rock = MathF.Max(rock, 0.55f);
                foreach (var s in _map.Starts)
                    if (V2.DistanceSquared(p, s) < 80 * 80)
                        dirt = MathF.Max(dirt, Smooth(46 + n * 22, 16, V2.Distance(p, s)) * 0.85f);
                foreach (var f in _map.Fields)
                    if (V2.DistanceSquared(p, f.Pos) < 30 * 30)
                        dirt = MathF.Max(dirt, Smooth(17 + n * 8, 7, V2.Distance(p, f.Pos)));
                foreach (var o in _map.OilWells)
                    if (V2.DistanceSquared(p, o) < 26 * 26)
                        dirt = MathF.Max(dirt, Smooth(13 + n * 6, 6, V2.Distance(p, o)));
                if (kind == Ground.Road)
                {
                    if (_street[_map.Index(x / 2, y / 2)])
                        pave = 1;
                    else
                        dirt = MathF.Max(dirt, 0.7f);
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
        // soften the steps between cells
        var bytes = new byte[v.Length];
        System.Threading.Tasks.Parallel.For(0, sh, y =>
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
        return Image.CreateFromData(sw, sh, false, Image.Format.Rgba8, bytes);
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

    /// <summary>City streets come from the street grid, country roads from the list of routes.</summary>
    private bool[] Streets()
    {
        var street = new bool[_map.W * _map.H];
        for (int y = 0; y < _map.H; y++)
        for (int x = 0; x < _map.W; x++)
        {
            int i = _map.Index(x, y);
            if (_map.Kind[i] != Ground.Road)
                continue;
            var p = _map.Center(x, y);
            bool near = false;
            foreach (var z in _map.Zones)
                near |= z.IsCity && V2.DistanceSquared(z.Pos, p) < (z.Extent + 14) * (z.Extent + 14);
            for (int d = -2; d <= 2 && near && !street[i]; d++)
                street[i] = Urban(x + d, y) || Urban(x, y + d) || Urban(x + d, y + d) || Urban(x + d, y - d);
        }
        return street;
    }

    private bool IsStreet(int x, int y) => _map.Inside(x, y) && _street[_map.Index(x, y)];

    private bool Urban(int x, int y) => _map.Inside(x, y) && _map.Kind[_map.Index(x, y)] == Ground.Urban;

    /// <summary>One pixel per metre: distance to the road edge and to its centre line, up to 8 m, and on which side of that line.</summary>
    private Image Roads(World w)
    {
        int rw = (int)_map.SizeX,
            rh = (int)_map.SizeY;
        var edge = new float[rw * rh];
        var mid = new float[rw * rh];
        var side = new float[rw * rh];
        Array.Fill(edge, -8f);
        Array.Fill(mid, 16f);
        Array.Fill(side, 8f);
        void Middle(int i, float signed)
        {
            if (MathF.Abs(signed) < mid[i])
            {
                mid[i] = MathF.Abs(signed);
                side[i] = signed;
            }
        }

        // where two roads meet or run into each other, no centre line is painted
        var nearest = new int[rw * rh];
        var clash = new bool[rw * rh];
        Array.Fill(nearest, -1);
        for (int k = 0; k < _map.Roads.Count; k++)
        {
            var (a, b, width) = _map.Roads[k];
            float half = width / 2,
                reach = half + 8;
            int x0 = Math.Max(0, (int)(MathF.Min(a.X, b.X) - reach)),
                x1 = Math.Min(rw - 1, (int)(MathF.Max(a.X, b.X) + reach)),
                y0 = Math.Max(0, (int)(MathF.Min(a.Y, b.Y) - reach)),
                y1 = Math.Min(rh - 1, (int)(MathF.Max(a.Y, b.Y) + reach));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Geo.SegmentDistance(new V2(x + 0.5f, y + 0.5f), a, b);
                int i = y * rw + x;
                edge[i] = MathF.Max(edge[i], half - d);
                V2 r = new V2(x + 0.5f, y + 0.5f) - a,
                    along = b - a;
                if (
                    nearest[i] is var o and >= 0
                    && MathF.Min(d, mid[i]) < 0.6f
                    && MathF.Max(d, mid[i]) is > 0.4f and < 4.2f
                    && !(Math.Abs(o - k) == 1 && (_map.Roads[o].B == a || _map.Roads[o].A == b))
                )
                    clash[i] = true;
                if (d < mid[i])
                    nearest[i] = k;
                Middle(i, along.X * r.Y - along.Y * r.X < 0 ? -d : d);
            }
        }
        for (int cy = 0; cy < _map.H; cy++)
        for (int cx = 0; cx < _map.W; cx++)
        {
            if (!IsStreet(cx, cy))
                continue;
            bool right = IsStreet(cx + 1, cy),
                left = IsStreet(cx - 1, cy),
                down = IsStreet(cx, cy + 1),
                up = IsStreet(cx, cy - 1);
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                float fx = x + 0.5f,
                    fy = y + 0.5f,
                    d = 4;
                if (!right)
                    d = MathF.Min(d, 4 - fx);
                if (!left)
                    d = MathF.Min(d, fx);
                if (!down)
                    d = MathF.Min(d, 4 - fy);
                if (!up)
                    d = MathF.Min(d, fy);
                int i = (cy * 4 + y) * rw + cx * 4 + x;
                edge[i] = MathF.Max(edge[i], d - 0.55f);
                if (right && !left && down && up && !IsStreet(cx + 2, cy))
                    Middle(i, fx - 4);
                if (left && !right && down && up && !IsStreet(cx - 2, cy))
                    Middle(i, fx);
                if (down && !up && left && right && !IsStreet(cx, cy + 2))
                    Middle(i, fy - 4);
                if (up && !down && left && right && !IsStreet(cx, cy - 2))
                    Middle(i, fy);
            }
        }
        var bytes = _roads = new byte[rw * rh * 3];
        for (int i = 0; i < edge.Length; i++)
        {
            bytes[i * 3] = (byte)Math.Clamp((edge[i] / 16 + 0.5f) * 255, 0, 255);
            bytes[i * 3 + 1] = (byte)(clash[i] ? 255 : Math.Clamp(mid[i] / 16 * 255, 0, 255));
            bytes[i * 3 + 2] = (byte)Math.Clamp((side[i] / 16 + 0.5f) * 255, 0, 255);
        }
        return Image.CreateFromData(rw, rh, false, Image.Format.Rgb8, bytes);
    }

    /// <summary>Metres inside the nearest road (positive) or beside it (negative, down to -8).</summary>
    public float RoadEdge(V2 p)
    {
        int rw = (int)_map.SizeX,
            x = Math.Clamp((int)p.X, 0, rw - 1),
            y = Math.Clamp((int)p.Y, 0, (int)_map.SizeY - 1);
        return (_roads[(y * rw + x) * 3] / 255f - 0.5f) * 16;
    }

    // ----- ground mesh ------------------------------------------------------

    /// <summary>Height at a grid corner; beyond the map the edge simply continues.</summary>
    private float Corner(int x, int y) => _map.Heights[Math.Clamp(y, 0, _map.H) * (_map.W + 1) + Math.Clamp(x, 0, _map.W)];

    private readonly Dictionary<(int, int), (MeshInstance3D Near, MeshInstance3D Far)> _chunks = [];
    private readonly HashSet<(int, int)> _changed = [];

    private void BuildGround()
    {
        for (int cy = -Rim; cy < _map.H + Rim; cy += Chunk)
        for (int cx = -Rim; cx < _map.W + Rim; cx += Chunk)
        {
            var near = new MeshInstance3D
            {
                Mesh = ChunkMesh(cx, cy, 1),
                MaterialOverride = Soil,
                VisibilityRangeEnd = Coarse,
            };
            var far = new MeshInstance3D
            {
                Mesh = ChunkMesh(cx, cy, 4),
                MaterialOverride = Soil,
                VisibilityRangeBegin = Coarse,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _chunks[(cx, cy)] = (near, far);
            AddChild(near);
            AddChild(far);
        }
    }

    /// <summary>Shows changed heights, for example the levelled ground under a new building or a crater.</summary>
    public void Reshape(int x0, int y0, int w, int h)
    {
        foreach (var (cx, cy) in _chunks.Keys)
            if (x0 - 1 <= cx + Chunk && x0 + w + 1 >= cx && y0 - 1 <= cy + Chunk && y0 + h + 1 >= cy)
                _changed.Add((cx, cy));
    }

    /// <summary>Rebuilds changed pieces of the ground, a few per picture.</summary>
    private void Rebuild(int most)
    {
        while (most-- > 0 && _changed.Count > 0)
        {
            var at = _changed.First();
            _changed.Remove(at);
            _chunks[at].Near.Mesh = ChunkMesh(at.Item1, at.Item2, 1);
            _chunks[at].Far.Mesh = ChunkMesh(at.Item1, at.Item2, 4);
        }
    }

    private ArrayMesh ChunkMesh(int cx, int cy, int step)
    {
        int w = Math.Min(Chunk, _map.W + Rim - cx) / step,
            h = Math.Min(Chunk, _map.H + Rim - cy) / step,
            row = w + 1;
        var pos = new Vector3[row * (h + 1)];
        var nrm = new Vector3[pos.Length];
        var idx = new int[w * h * 6];
        for (int y = 0; y <= h; y++)
        for (int x = 0; x <= w; x++)
        {
            int gx = cx + x * step,
                gy = cy + y * step;
            pos[y * row + x] = new Vector3(gx * GameMap.Cell, Corner(gx, gy), gy * GameMap.Cell);
            nrm[y * row + x] = new Vector3(Corner(gx - 1, gy) - Corner(gx + 1, gy), GameMap.Cell * 2, Corner(gx, gy - 1) - Corner(gx, gy + 1)).Normalized();
        }
        int k = 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int a = y * row + x,
                b = a + 1,
                c = a + row,
                d = c + 1;
            // split every square along the shorter diagonal, so that ridges and craters do not look like saw teeth
            if (MathF.Abs(pos[a].Y - pos[d].Y) < MathF.Abs(pos[b].Y - pos[c].Y))
            {
                idx[k++] = a;
                idx[k++] = b;
                idx[k++] = d;
                idx[k++] = a;
                idx[k++] = d;
                idx[k++] = c;
            }
            else
            {
                idx[k++] = a;
                idx[k++] = b;
                idx[k++] = c;
                idx[k++] = b;
                idx[k++] = d;
                idx[k++] = c;
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pos;
        arrays[(int)Mesh.ArrayType.Normal] = nrm;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // ----- bridges ----------------------------------------------------------

    private readonly Dictionary<BridgeSection, MultiMeshInstance3D> _bridges = [];

    /// <summary>Draws one piece of a bridge: whole, or as broken stumps with slabs lying in the water.</summary>
    public void ShowBridge(BridgeSection b)
    {
        if (_bridges.Remove(b, out var old))
            old.QueueFree();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        if (b.Broken)
            Ruin(st, b);
        else
            Deck(st, b.Pos, b.Dir, -b.Length / 2, b.Length / 2);
        st.GenerateNormals();
        var node = new MultiMeshInstance3D { Multimesh = Copies.Of(st.Commit(), 1), MaterialOverride = _paint.Model };
        node.Multimesh.SetInstanceTransform(0, Transform3D.Identity);
        node.Multimesh.SetInstanceCustomData(0, new Color(9, b.Broken ? 0.75f : 0, 1000, 0.3f));
        AddChild(node);
        _bridges[b] = node;
    }

    private const float DeckWidth = 11.6f;
    private static readonly Color Asphalt = new(0.20f, 0.20f, 0.21f, 0),
        Concrete = new(0.58f, 0.57f, 0.54f, 0),
        Paint = new(0.8f, 0.78f, 0.7f, 0),
        Steel = new(0.33f, 0.36f, 0.38f, 0);

    /// <summary>Height of the deck. The ground must never poke through it, neither in the middle nor at the kerbs.</summary>
    private float DeckAt(V2 a, V2 dir, float t)
    {
        V2 side = new(-dir.Y, dir.X);
        float h = GameMap.DeckHeight + 0.02f;
        for (int k = -2; k <= 2; k++)
            h = MathF.Max(h, _map.HeightAt(_map.Clamp(a + dir * t + side * (DeckWidth * 0.25f * k))));
        return h + 0.09f;
    }

    private void Deck(SurfaceTool st, V2 a, V2 dir, float from, float to)
    {
        V2 side = new(-dir.Y, dir.X);
        float half = DeckWidth / 2;
        Vector3 At(float t, float s, float h) => (a + dir * t + side * s).To3(h);
        int n = Math.Max(1, (int)MathF.Round((to - from) / 4));
        float step = (to - from) / n;
        for (int i = 0; i < n; i++)
        {
            float t = from + i * step,
                u = t + step,
                h0 = DeckAt(a, dir, t),
                h1 = DeckAt(a, dir, u);
            Quad(st, At(t, -half, h0), At(u, -half, h1), At(u, half, h1), At(t, half, h0), Asphalt);
            if (i % 2 == 0)
                Quad(st, At(t, -0.12f, h0 + 0.03f), At(u, -0.12f, h1 + 0.03f), At(u, 0.12f, h1 + 0.03f), At(t, 0.12f, h0 + 0.03f), Paint);
            foreach (float s in new[] { -1f, 1f })
            {
                // kerb, side beam and railing
                float o = s * half,
                    k = s * (half - 0.7f);
                Box(st, At(t, k, h0), At(u, k, h1), At(t, o, h0), At(u, o, h1), -1.1f, 0.28f, Concrete);
                Box(st, At(t, o - s * 0.18f, h0), At(u, o - s * 0.18f, h1), At(t, o, h0), At(u, o, h1), 0.95f, 1.12f, Steel);
                Box(st, At(t, o - s * 0.18f, h0), At(u, o - s * 0.18f, h1), At(t, o, h0), At(u, o, h1), 0.58f, 0.66f, Steel);
                Box(st, At(t, o - s * 0.2f, h0), At(t + 0.22f, o - s * 0.2f, h0), At(t, o, h0), At(t + 0.22f, o, h0), 0.28f, 1.0f, Steel);
            }
            Quad(st, At(t, half, h0 - 1.1f), At(u, half, h1 - 1.1f), At(u, -half, h1 - 1.1f), At(t, -half, h0 - 1.1f), Concrete);
        }
        // girders under the deck and a pier at both ends
        foreach (float s in new[] { -0.6f, 0, 0.6f })
            Box(
                st,
                At(from, half * s - 0.35f, DeckAt(a, dir, from)),
                At(to, half * s - 0.35f, DeckAt(a, dir, to)),
                At(from, half * s + 0.35f, DeckAt(a, dir, from)),
                At(to, half * s + 0.35f, DeckAt(a, dir, to)),
                -2.0f,
                -1.05f,
                Steel
            );
        Pier(st, a, dir, from + 0.9f, 1);
        Pier(st, a, dir, to - 0.9f, 1);
    }

    private void Pier(SurfaceTool st, V2 a, V2 dir, float t, float tall)
    {
        V2 side = new(-dir.Y, dir.X);
        Vector3 At(float x, float s) => (a + dir * x + side * s).To3(0);
        float bed = _map.HeightAt(_map.Clamp(a + dir * t)),
            top = DeckAt(a, dir, t) - 1.9f,
            half = DeckWidth / 2;
        if (bed > -0.4f)
            return;
        float end = Mathf.Lerp(bed, top, tall);
        foreach (float s in new[] { -0.58f, 0.58f })
            Box(st, At(t - 0.8f, half * s - 1f), At(t + 0.8f, half * s - 1f), At(t - 0.8f, half * s + 1f), At(t + 0.8f, half * s + 1f), bed - 1, end, Concrete);
        if (tall >= 1)
            Box(
                st,
                At(t - 1.1f, -half * 0.9f),
                At(t + 1.1f, -half * 0.9f),
                At(t - 1.1f, half * 0.9f),
                At(t + 1.1f, half * 0.9f),
                top - 0.2f,
                top + 0.75f,
                Concrete
            );
    }

    private void Ruin(SurfaceTool st, BridgeSection b)
    {
        V2 a = b.Pos,
            dir = b.Dir,
            side = new(-dir.Y, dir.X);
        float half = DeckWidth / 2,
            end = b.Length / 2;
        var rng = new Random((int)(a.X * 31 + a.Y));
        // stumps of different length on both sides
        for (int e = -1; e <= 1; e += 2)
        for (int k = 0; k < 5; k++)
        {
            float s0 = -half + k * DeckWidth / 5,
                s1 = s0 + DeckWidth / 5,
                len = 1.2f + rng.NextSingle() * 3.6f,
                t0 = e * end,
                t1 = e * (end - len),
                h = DeckAt(a, dir, t0);
            float sag = rng.NextSingle() * 0.7f;
            Vector3 At(float t, float s, float y) => (a + dir * t + side * s).To3(y);
            var (p, q) = e < 0 ? (t0, t1) : (t1, t0);
            var (hp, hq) = e < 0 ? (h, h - sag) : (h - sag, h);
            Box(st, At(p, s0, hp), At(q, s0, hq), At(p, s1, hp), At(q, s1, hq), -1.0f, 0.02f, k is 0 or 4 ? Concrete : Asphalt);
        }
        Pier(st, a, dir, -end + 0.9f, 1);
        Pier(st, a, dir, end - 0.9f, 0.7f);
        // slabs that slid into the water
        for (int k = 0; k < 4; k++)
        {
            V2 at = a + dir * ((k - 1.5f) * b.Length * 0.2f) + side * ((rng.NextSingle() - 0.5f) * 5),
                x = Geo.Rotate(dir, (rng.NextSingle() - 0.5f) * 0.9f),
                z = new(-x.Y, x.X);
            float bed = MathF.Max(_map.HeightAt(_map.Clamp(at)), -1.6f),
                l = 2.6f + rng.NextSingle() * 2,
                w = 2 + rng.NextSingle() * 2.4f,
                tilt = 0.8f + rng.NextSingle() * 1.6f;
            Vector3 At(float u, float v, float y) => (at + x * u + z * v).To3(y);
            Box(st, At(-l, -w, bed), At(l, -w, bed + tilt), At(-l, w, bed + 0.3f), At(l, w, bed + tilt + 0.3f), 0, 0.9f, k % 2 == 0 ? Asphalt : Concrete);
        }
    }

    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        foreach (var v in new[] { a, b, c, a, c, d })
        {
            st.SetColor(color);
            st.SetUV(new Vector2(0, 0.85f));
            st.SetUV2(new Vector2(0, 1));
            st.AddVertex(v);
        }
    }

    /// <summary>Block over a ground outline a-b-d-c between two heights relative to that outline.</summary>
    private static void Box(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float low, float high, Color color)
    {
        Vector3 l = Vector3.Up * low,
            h = Vector3.Up * high;
        if ((b - a).Cross(c - a).Y > 0)
            (a, b, c, d) = (c, d, a, b);
        Quad(st, a + h, b + h, d + h, c + h, color);
        Quad(st, a + l, b + l, b + h, a + h, color);
        Quad(st, d + l, c + l, c + h, d + h, color);
        Quad(st, b + l, d + l, d + h, b + h, color);
        Quad(st, c + l, a + l, a + h, c + h, color);
    }

    // ----- traces of war ----------------------------------------------------

    /// <summary>Burns a mark of the given radius into the ground.</summary>
    public void Scorch(V2 pos, float radius, float strength = 0.9f, float soil = 0) => Traces.Scorch(pos, radius, strength, soil);

    /// <summary>Darkens the ground a little where heavy vehicles have driven.</summary>
    public void Track(V2 pos) => Traces.Track(pos);

    public override void _Process(double delta)
    {
        Traces.Update(delta);
        Rebuild(2);
    }

    // ----- marks ------------------------------------------------------------

    public void SetMarks(List<Mark> marks)
    {
        var v = new Vector4[10];
        var c = new Color[10];
        int n = Math.Min(10, marks.Count);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector4(marks[i].Pos.X, marks[i].Pos.Y, marks[i].Radius, marks[i].Line);
            c[i] = marks[i].Color;
        }
        Soil.SetShaderParameter("mark_count", n);
        if (n == 0)
            return;
        Soil.SetShaderParameter("marks", v);
        Soil.SetShaderParameter("mark_color", c);
    }

    public void SetStrip(V2 a, V2 b, float width, Color color)
    {
        Soil.SetShaderParameter("strip", new Vector4(a.X, a.Y, b.X, b.Y));
        Soil.SetShaderParameter("strip_width", width);
        Soil.SetShaderParameter("strip_color", color);
    }

    public void SetGrid(V2 center, float radius, float strength) => Soil.SetShaderParameter("grid", new Vector4(center.X, center.Y, radius, strength));
}
