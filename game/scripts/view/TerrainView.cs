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
    private const int Chunk = 32, Rim = 28;
    /// <summary>Metres per pixel of the damage map.</summary>
    private const float DamageScale = 1f;

    private GameMap _map = null!;
    // two bytes per pixel: burnt, driven over
    private byte[] _damage = [];
    private int _damageW, _damageH;
    private Image _damageImage = null!;
    private ImageTexture _damageTex = null!;
    private readonly float[] _stamp = new float[256 * 256];
    private bool _damageDirty;
    private double _damageWait;
    public ShaderMaterial Soil { get; private set; } = null!;
    public ShaderMaterial Water { get; private set; } = null!;

    public readonly record struct Mark(V2 Pos, float Radius, Color Color, float Line = 0.5f);

    public void Setup(World w, Materials paint)
    {
        _map = w.Map;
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

        (_damageW, _damageH) = ((int)(_map.SizeX / DamageScale), (int)(_map.SizeY / DamageScale));
        _damage = new byte[_damageW * _damageH * 2];
        _damageImage = Image.CreateFromData(_damageW, _damageH, false, Image.Format.Rg8, _damage);
        _damageTex = ImageTexture.CreateFromImage(_damageImage);
        Soil.SetShaderParameter("damage_map", _damageTex);
        if (Content.LoadImage("textures/fx_small") is { } fx)
        {
            var shape = fx.GetRegion(new Rect2I(768, 256, 256, 256));
            shape.Convert(Image.Format.Rgba8);
            byte[] pixels = shape.GetData();
            for (int i = 0; i < _stamp.Length; i++) _stamp[i] = pixels[i * 4 + 3] / 255f;
        }

        BuildGround();

        Water.SetShaderParameter("water_tex", Content.Texture("textures/water")!);
        Water.SetShaderParameter("deep", Color.FromHtml(biome.WaterColor));
        Water.SetShaderParameter("chop", w.Weather.Id switch { "storm" or "blizzard" => 1f, "sandstorm" => 0.85f, "rain" or "snow" => 0.6f, _ => 0.4f });
        Water.SetShaderParameter("height_map", ImageTexture.CreateFromImage(HeightImage()));
        if (_map.Heights.Any(h => h < -0.05f))
        {
            float rim = Rim * GameMap.Cell;
            var plane = new PlaneMesh { Size = new Vector2(_map.SizeX + rim * 2, _map.SizeY + rim * 2) };
            AddChild(new MeshInstance3D { Mesh = plane, MaterialOverride = Water, Position = new Vector3(_map.SizeX / 2, 0, _map.SizeY / 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        BuildBridges(paint);
    }

    // ----- maps for the shader ----------------------------------------------

    private static Texture2DArray Layers(string[] names, string ending)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (string n in names)
        {
            var img = Content.LoadImage($"textures/ground/{n}{ending}") ?? Image.CreateEmpty(512, 512, false, Image.Format.Rgba8);
            img.Convert(Image.Format.Rgba8);
            if (img.GetWidth() != 512 || img.GetHeight() != 512) img.Resize(512, 512, Image.Interpolation.Lanczos);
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
        int sw = _map.W * 2, sh = _map.H * 2;
        var v = new float[sw * sh * 4];
        var noise = new FastNoiseLite { Seed = w.Settings.Seed, Frequency = 0.021f, FractalOctaves = 4 };
        for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
            {
                var p = new V2((x + 0.5f) * 2, (y + 0.5f) * 2);
                var kind = _map.Kind[_map.Index(x / 2, y / 2)];
                float h = _map.HeightAt(p), slope = _map.Slope(Math.Clamp(x / 2, 2, _map.W - 3), Math.Clamp(y / 2, 2, _map.H - 3)), n = noise.GetNoise2D(p.X, p.Y);
                float sand = Smooth(1.9f + n * 1.2f, 0.6f, h), rock = Smooth(2.6f, 4.6f, slope + n * 1.4f), dirt = Smooth(0.12f, 0.42f, n) * 0.75f, pave = kind is Ground.Urban ? 1 : 0;
                // the outermost cells are only closed so that nobody leaves the map; they look like the land beside them
                bool rim = x < 6 || y < 6 || x >= sw - 6 || y >= sh - 6;
                if (kind == Ground.Cliff && !rim) rock = MathF.Max(rock, 0.55f);
                foreach (var s in _map.Starts) dirt = MathF.Max(dirt, Smooth(46 + n * 22, 16, V2.Distance(p, s)) * 0.85f);
                foreach (var f in _map.Fields) dirt = MathF.Max(dirt, Smooth(17 + n * 8, 7, V2.Distance(p, f.Pos)));
                foreach (var o in _map.OilWells) dirt = MathF.Max(dirt, Smooth(13 + n * 6, 6, V2.Distance(p, o)));
                if (kind == Ground.Road) { if (IsStreet(x / 2, y / 2)) pave = 1; else dirt = MathF.Max(dirt, 0.7f); }
                rock *= 1 - sand * 0.7f; dirt *= (1 - rock) * (1 - sand);
                int i = (y * sw + x) * 4;
                v[i] = dirt; v[i + 1] = rock; v[i + 2] = sand * (1 - rock); v[i + 3] = pave;
            }
        // soften the steps between cells
        var bytes = new byte[v.Length];
        for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
                for (int c = 0; c < 4; c++)
                {
                    float sum = 0;
                    if (c == 3) sum = v[(y * sw + x) * 4 + 3] * 9;
                    else for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) sum += v[(Math.Clamp(y + dy, 0, sh - 1) * sw + Math.Clamp(x + dx, 0, sw - 1)) * 4 + c];
                    bytes[(y * sw + x) * 4 + c] = (byte)Math.Clamp(sum / 9 * 255, 0, 255);
                }
        return Image.CreateFromData(sw, sh, false, Image.Format.Rgba8, bytes);
    }

    private static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>City streets come from the street grid, country roads from the list of routes.</summary>
    private bool IsStreet(int x, int y)
    {
        if (!_map.Inside(x, y) || _map.Kind[_map.Index(x, y)] != Ground.Road) return false;
        var p = _map.Center(x, y);
        foreach (var z in _map.Zones) if (z.IsCity && V2.Distance(z.Pos, p) < z.Radius + 14) for (int d = -2; d <= 2; d++) if (Urban(x + d, y) || Urban(x, y + d) || Urban(x + d, y + d) || Urban(x + d, y - d)) return true;
        return false;
    }

    private bool Urban(int x, int y) => _map.Inside(x, y) && _map.Kind[_map.Index(x, y)] == Ground.Urban;

    /// <summary>One pixel per metre: distance to the road edge and to its centre line, up to 8 m, and on which side of that line.</summary>
    private Image Roads(World w)
    {
        int rw = (int)_map.SizeX, rh = (int)_map.SizeY;
        var edge = new float[rw * rh]; var mid = new float[rw * rh]; var side = new float[rw * rh];
        Array.Fill(edge, -8f); Array.Fill(mid, 16f); Array.Fill(side, 8f);
        void Middle(int i, float signed) { if (MathF.Abs(signed) < mid[i]) { mid[i] = MathF.Abs(signed); side[i] = signed; } }

        // where two roads meet or run into each other, no centre line is painted
        var nearest = new int[rw * rh]; var clash = new bool[rw * rh];
        Array.Fill(nearest, -1);
        for (int k = 0; k < _map.Roads.Count; k++)
        {
            var (a, b, width) = _map.Roads[k];
            float half = width / 2, reach = half + 8;
            int x0 = Math.Max(0, (int)(MathF.Min(a.X, b.X) - reach)), x1 = Math.Min(rw - 1, (int)(MathF.Max(a.X, b.X) + reach)), y0 = Math.Max(0, (int)(MathF.Min(a.Y, b.Y) - reach)), y1 = Math.Min(rh - 1, (int)(MathF.Max(a.Y, b.Y) + reach));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Geo.SegmentDistance(new V2(x + 0.5f, y + 0.5f), a, b);
                    int i = y * rw + x;
                    edge[i] = MathF.Max(edge[i], half - d);
                    V2 r = new V2(x + 0.5f, y + 0.5f) - a, along = b - a;
                    if (nearest[i] is var o and >= 0 && MathF.Min(d, mid[i]) < 0.6f && MathF.Max(d, mid[i]) is > 0.4f and < 4.2f && !(Math.Abs(o - k) == 1 && (_map.Roads[o].B == a || _map.Roads[o].A == b))) clash[i] = true;
                    if (d < mid[i]) nearest[i] = k;
                    Middle(i, along.X * r.Y - along.Y * r.X < 0 ? -d : d);
                }
        }
        for (int cy = 0; cy < _map.H; cy++)
            for (int cx = 0; cx < _map.W; cx++)
            {
                if (!IsStreet(cx, cy)) continue;
                bool right = IsStreet(cx + 1, cy), left = IsStreet(cx - 1, cy), down = IsStreet(cx, cy + 1), up = IsStreet(cx, cy - 1);
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        float fx = x + 0.5f, fy = y + 0.5f, d = 4;
                        if (!right) d = MathF.Min(d, 4 - fx);
                        if (!left) d = MathF.Min(d, fx);
                        if (!down) d = MathF.Min(d, 4 - fy);
                        if (!up) d = MathF.Min(d, fy);
                        int i = (cy * 4 + y) * rw + cx * 4 + x;
                        edge[i] = MathF.Max(edge[i], d - 0.55f);
                        if (right && !left && down && up && !IsStreet(cx + 2, cy)) Middle(i, fx - 4);
                        if (left && !right && down && up && !IsStreet(cx - 2, cy)) Middle(i, fx);
                        if (down && !up && left && right && !IsStreet(cx, cy + 2)) Middle(i, fy - 4);
                        if (up && !down && left && right && !IsStreet(cx, cy - 2)) Middle(i, fy);
                    }
            }
        var bytes = new byte[rw * rh * 3];
        for (int i = 0; i < edge.Length; i++)
        {
            bytes[i * 3] = (byte)Math.Clamp((edge[i] / 16 + 0.5f) * 255, 0, 255);
            bytes[i * 3 + 1] = (byte)(clash[i] ? 255 : Math.Clamp(mid[i] / 16 * 255, 0, 255));
            bytes[i * 3 + 2] = (byte)Math.Clamp((side[i] / 16 + 0.5f) * 255, 0, 255);
        }
        return Image.CreateFromData(rw, rh, false, Image.Format.Rgb8, bytes);
    }

    // ----- ground mesh ------------------------------------------------------

    /// <summary>Height at a grid corner; beyond the map the edge simply continues.</summary>
    private float Corner(int x, int y) => _map.Heights[Math.Clamp(y, 0, _map.H) * (_map.W + 1) + Math.Clamp(x, 0, _map.W)];

    private readonly Dictionary<(int, int), MeshInstance3D> _chunks = [];

    private void BuildGround()
    {
        for (int cy = -Rim; cy < _map.H + Rim; cy += Chunk)
            for (int cx = -Rim; cx < _map.W + Rim; cx += Chunk)
            {
                var node = new MeshInstance3D { Mesh = ChunkMesh(cx, cy), MaterialOverride = Soil };
                _chunks[(cx, cy)] = node;
                AddChild(node);
            }
    }

    /// <summary>Shows changed heights, for example the levelled ground under a new building.</summary>
    public void Reshape(int x0, int y0, int w, int h)
    {
        foreach (var ((cx, cy), node) in _chunks)
            if (x0 - 1 <= cx + Chunk && x0 + w + 1 >= cx && y0 - 1 <= cy + Chunk && y0 + h + 1 >= cy) node.Mesh = ChunkMesh(cx, cy);
    }

    private ArrayMesh ChunkMesh(int cx, int cy)
    {
        int w = Math.Min(Chunk, _map.W + Rim - cx), h = Math.Min(Chunk, _map.H + Rim - cy), row = w + 1;
        var pos = new Vector3[row * (h + 1)]; var nrm = new Vector3[pos.Length]; var idx = new int[w * h * 6];
        for (int y = 0; y <= h; y++)
            for (int x = 0; x <= w; x++)
            {
                int gx = cx + x, gy = cy + y;
                pos[y * row + x] = new Vector3(gx * GameMap.Cell, Corner(gx, gy), gy * GameMap.Cell);
                nrm[y * row + x] = new Vector3(Corner(gx - 1, gy) - Corner(gx + 1, gy), GameMap.Cell * 2, Corner(gx, gy - 1) - Corner(gx, gy + 1)).Normalized();
            }
        int k = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = y * row + x, b = a + 1, c = a + row, d = c + 1;
                idx[k++] = a; idx[k++] = b; idx[k++] = c; idx[k++] = b; idx[k++] = d; idx[k++] = c;
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pos; arrays[(int)Mesh.ArrayType.Normal] = nrm; arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // ----- bridges ----------------------------------------------------------

    private void BuildBridges(Materials paint)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool any = false;
        foreach (var (a, b, width) in _map.Roads)
        {
            float len = V2.Distance(a, b);
            if (width < 8 || len < 8) continue;
            V2 dir = (b - a) / len;
            // the deck spans from the first to the last bridge cell and ramps down to the banks
            float first = -1, last = -1;
            for (float t = 0; t <= len; t += 1) if (_map.Kind[_map.IndexOf(a + dir * t)] == Ground.Bridge) { if (first < 0) first = t; last = t; }
            if (first < 0) continue;
            any = true;
            Deck(st, a, dir, first - 3, last + 3, 11.6f);
        }
        if (!any) return;
        st.GenerateNormals();
        var node = new MultiMeshInstance3D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = st.Commit(), InstanceCount = 1 },
            MaterialOverride = paint.Model
        };
        node.Multimesh.SetInstanceTransform(0, Transform3D.Identity);
        node.Multimesh.SetInstanceCustomData(0, new Color(9, 0, 1000, 0.3f));
        AddChild(node);
    }

    private const float DeckHeight = 2.2f;

    private void Deck(SurfaceTool st, V2 a, V2 dir, float from, float to, float width)
    {
        V2 side = new(-dir.Y, dir.X);
        float half = width / 2;
        Vector3 At(float t, float s, float h) => (a + dir * t + side * s).To3(h);
        // the ground must never poke through the deck, neither in the middle nor at the kerbs
        float Height(float t)
        {
            float h = DeckHeight * Smooth(from, from + 7, t) * Smooth(to, to - 7, t) + 0.02f;
            for (int k = -2; k <= 2; k++) h = MathF.Max(h, _map.HeightAt(_map.Clamp(a + dir * t + side * (half * 0.5f * k))));
            return h + 0.09f;
        }
        var asphalt = new Color(0.20f, 0.20f, 0.21f, 0); var concrete = new Color(0.58f, 0.57f, 0.54f, 0); var line = new Color(0.8f, 0.78f, 0.7f, 0); var steel = new Color(0.33f, 0.36f, 0.38f, 0);
        const float step = 4;
        for (float t = from; t < to; t += step)
        {
            float u = MathF.Min(t + step, to), h0 = Height(t), h1 = Height(u);
            Quad(st, At(t, -half, h0), At(u, -half, h1), At(u, half, h1), At(t, half, h0), asphalt);
            if ((int)(t / step) % 2 == 0) Quad(st, At(t, -0.12f, h0 + 0.03f), At(u, -0.12f, h1 + 0.03f), At(u, 0.12f, h1 + 0.03f), At(t, 0.12f, h0 + 0.03f), line);
            foreach (float s in new[] { -1f, 1f })
            {
                // kerb, side beam and railing
                float o = s * half, i = s * (half - 0.7f);
                Box(st, At(t, i, h0), At(u, i, h1), At(t, o, h0), At(u, o, h1), -1.1f, 0.28f, concrete);
                Box(st, At(t, o - s * 0.18f, h0), At(u, o - s * 0.18f, h1), At(t, o, h0), At(u, o, h1), 0.95f, 1.12f, steel);
                Box(st, At(t, o - s * 0.2f, h0), At(t + 0.22f, o - s * 0.2f, h0), At(t, o, h0), At(t + 0.22f, o, h0), 0.28f, 1.0f, steel);
            }
            Quad(st, At(t, half, h0 - 1.1f), At(u, half, h1 - 1.1f), At(u, -half, h1 - 1.1f), At(t, -half, h0 - 1.1f), concrete);
            if ((int)(t / step) % 4 == 2)
            {
                float bed = _map.HeightAt(_map.Clamp(a + dir * t));
                if (bed < -0.5f) foreach (float s in new[] { -0.62f, 0.62f }) Box(st, At(t - 0.9f, half * s - 0.9f, 0), At(t + 0.9f, half * s - 0.9f, 0), At(t - 0.9f, half * s + 0.9f, 0), At(t + 0.9f, half * s + 0.9f, 0), bed - 1, h0 - 1, concrete);
            }
        }
    }

    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        foreach (var v in new[] { a, b, c, a, c, d }) { st.SetColor(color); st.SetUV(new Vector2(0, 0.85f)); st.SetUV2(new Vector2(0, 1)); st.AddVertex(v); }
    }

    /// <summary>Block over a ground outline a-b-d-c between two heights relative to that outline.</summary>
    private static void Box(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float low, float high, Color color)
    {
        Vector3 l = Vector3.Up * low, h = Vector3.Up * high;
        if ((b - a).Cross(c - a).Y > 0) (a, b, c, d) = (c, d, a, b);
        Quad(st, a + h, b + h, d + h, c + h, color);
        Quad(st, a + l, b + l, b + h, a + h, color); Quad(st, d + l, c + l, c + h, d + h, color);
        Quad(st, b + l, d + l, d + h, b + h, color); Quad(st, c + l, a + l, a + h, c + h, color);
    }

    // ----- traces of war ----------------------------------------------------

    /// <summary>Burns a mark of the given radius into the ground.</summary>
    public void Scorch(V2 pos, float radius, float strength = 0.9f)
    {
        int size = Math.Clamp((int)(radius * 2 / DamageScale), 3, 220), x0 = (int)(pos.X / DamageScale) - size / 2, y0 = (int)(pos.Y / DamageScale) - size / 2;
        float turn = pos.X * 3.7f + pos.Y * 1.3f, c = MathF.Cos(turn), s = MathF.Sin(turn);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int px = x0 + x, py = y0 + y;
                if (px < 0 || py < 0 || px >= _damageW || py >= _damageH) continue;
                float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                int sx = (int)((0.5f + u * c - v * s) * 255), sy = (int)((0.5f + u * s + v * c) * 255);
                if (sx < 0 || sy < 0 || sx > 255 || sy > 255) continue;
                float a = _stamp[sy * 256 + sx] * strength;
                if (a < 0.02f) continue;
                ref byte burnt = ref _damage[(py * _damageW + px) * 2];
                burnt = (byte)Math.Min(255, burnt + a * (255 - burnt * 0.6f));
            }
        _damageDirty = true;
    }

    /// <summary>Darkens the ground a little where heavy vehicles have driven.</summary>
    public void Track(V2 pos)
    {
        int x = (int)(pos.X / DamageScale), y = (int)(pos.Y / DamageScale);
        if (x < 0 || y < 0 || x >= _damageW || y >= _damageH) return;
        ref byte worn = ref _damage[(y * _damageW + x) * 2 + 1];
        if (worn > 216) return;
        worn = (byte)Math.Min(230, worn + 76);
        _damageDirty = true;
    }

    public override void _Process(double delta)
    {
        if (!_damageDirty || (_damageWait += delta) < 0.12) return;
        _damageWait = 0;
        _damageDirty = false;
        _damageImage.SetData(_damageW, _damageH, false, Image.Format.Rg8, _damage);
        _damageTex.Update(_damageImage);
    }

    // ----- marks ------------------------------------------------------------

    public void SetMarks(List<Mark> marks)
    {
        var v = new Vector4[10]; var c = new Color[10];
        int n = Math.Min(10, marks.Count);
        for (int i = 0; i < n; i++) { v[i] = new Vector4(marks[i].Pos.X, marks[i].Pos.Y, marks[i].Radius, marks[i].Line); c[i] = marks[i].Color; }
        Soil.SetShaderParameter("mark_count", n);
        if (n == 0) return;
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
