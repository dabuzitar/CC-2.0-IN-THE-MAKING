using System;
using Godot;
using Meridian.App;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>
/// What the war leaves on the ground: burnt soil (red), tracks (green) and freshly dug earth (blue), one pixel per metre.
/// The map is cut into tiles. Only tiles with traces get a picture; when all pictures are in use, the oldest traces fade away.
/// </summary>
public sealed class GroundTraces
{
    /// <summary>Pixels along one tile, and the metres it covers: one pixel on every side repeats the neighbour, so no seams show.</summary>
    private const int Size = 256,
        Span = 254;

    private readonly int _across,
        _down,
        _w,
        _h;

    /// <summary>Picture of every tile (0 = none yet), what the shader knows of it, and the tile of every picture.</summary>
    private readonly byte[] _layerOf,
        _shown;
    private readonly int[] _tileOf;
    private readonly byte[]?[] _pictures;
    private readonly bool[] _dirty;
    private readonly double[] _used;
    private readonly Texture2DArray _texture = new();
    private readonly Image _index;
    private readonly ImageTexture _indexTexture;
    private bool _moved;
    private int _taken = 1;
    private readonly float[] _stamp = new float[256 * 256];
    private double _wait,
        _clock;

    /// <param name="pictures">How many tiles can have traces at the same time, at most 255.</param>
    public GroundTraces(float sizeX, float sizeY, ShaderMaterial soil, int pictures)
    {
        (_w, _h) = ((int)sizeX, (int)sizeY);
        (_across, _down) = ((_w + Span - 1) / Span, (_h + Span - 1) / Span);
        _layerOf = new byte[_across * _down];
        _shown = new byte[_layerOf.Length];
        int count = Math.Min(pictures, _layerOf.Length) + 1;
        _tileOf = new int[count];
        _pictures = new byte[count][];
        _dirty = new bool[count];
        _used = new double[count];
        var images = new Godot.Collections.Array<Image>();
        var empty = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        for (int i = 0; i < count; i++)
            images.Add(empty);
        _texture.CreateFromImages(images);
        _index = Image.CreateFromData(_across, _down, false, Image.Format.R8, _shown);
        _indexTexture = ImageTexture.CreateFromImage(_index);
        soil.SetShaderParameter("damage_map", _texture);
        soil.SetShaderParameter("damage_index", _indexTexture);
        soil.SetShaderParameter("damage_tiles", new Vector2(_across, _down));
        if (Content.LoadImage("textures/fx_small") is not { } fx)
            return;
        var shape = fx.GetRegion(new Rect2I(768, 256, 256, 256));
        shape.Convert(Image.Format.Rgba8);
        byte[] pixels = shape.GetData();
        for (int i = 0; i < _stamp.Length; i++)
            _stamp[i] = pixels[i * 4 + 3] / 255f;
    }

    /// <summary>The picture of a tile. The first trace on a tile takes a free picture, or the one that was painted on longest ago.</summary>
    private int LayerFor(int tile)
    {
        int layer = _layerOf[tile];
        if (layer == 0)
        {
            if (_taken < _tileOf.Length)
                layer = _taken++;
            else
            {
                layer = 1;
                for (int i = 2; i < _used.Length; i++)
                    if (_used[i] < _used[layer])
                        layer = i;
                _layerOf[_tileOf[layer]] = _shown[_tileOf[layer]] = 0;
                _moved = true;
                Array.Clear(_pictures[layer]!);
            }
            _pictures[layer] ??= new byte[Size * Size * 4];
            _tileOf[layer] = tile;
            _layerOf[tile] = (byte)layer;
            _dirty[layer] = true;
        }
        _used[layer] = _clock;
        return layer;
    }

    /// <summary>Calls the function for every pixel of a square, in all tiles that show it.</summary>
    private void Paint(int x0, int y0, int x1, int y1, Func<int, int, byte[], int, bool> pixel)
    {
        x0 = Math.Max(x0, 0);
        y0 = Math.Max(y0, 0);
        x1 = Math.Min(x1, _w - 1);
        y1 = Math.Min(y1, _h - 1);
        if (x0 > x1 || y0 > y1)
            return;
        for (int ty = Math.Max(0, (y0 - 1) / Span); ty <= Math.Min(_down - 1, (y1 + 1) / Span); ty++)
        for (int tx = Math.Max(0, (x0 - 1) / Span); tx <= Math.Min(_across - 1, (x1 + 1) / Span); tx++)
        {
            int layer = LayerFor(ty * _across + tx);
            var picture = _pictures[layer]!;
            int ox = tx * Span - 1,
                oy = ty * Span - 1;
            bool changed = false;
            for (int y = Math.Max(y0, oy); y <= Math.Min(y1, oy + Size - 1); y++)
            for (int x = Math.Max(x0, ox); x <= Math.Min(x1, ox + Size - 1); x++)
                changed |= pixel(x, y, picture, ((y - oy) * Size + x - ox) * 4);
            _dirty[layer] |= changed;
        }
    }

    /// <summary>Burns a mark of the given radius into the ground. Soil is the share of it that is dug up.</summary>
    public void Scorch(V2 pos, float radius, float strength, float soil)
    {
        int size = Math.Clamp((int)(radius * 2), 3, 1200),
            x0 = (int)pos.X - size / 2,
            y0 = (int)pos.Y - size / 2;
        float turn = pos.X * 3.7f + pos.Y * 1.3f,
            c = MathF.Cos(turn),
            s = MathF.Sin(turn);
        Paint(x0, y0, x0 + size - 1, y0 + size - 1, (px, py, picture, i) =>
        {
            float u = (px - x0 + 0.5f) / size - 0.5f,
                v = (py - y0 + 0.5f) / size - 0.5f;
            int sx = (int)((0.5f + u * c - v * s) * 255),
                sy = (int)((0.5f + u * s + v * c) * 255);
            if (sx < 0 || sy < 0 || sx > 255 || sy > 255)
                return false;
            float a = _stamp[sy * 256 + sx] * strength;
            if (a < 0.02f)
                return false;
            picture[i] = (byte)Math.Min(255, picture[i] + a * 0.8f * (255 - picture[i])); // many small marks add up, but their edges stay soft
            if (soil <= 0)
                return true;
            // dug-up earth lies in the crater and as a ring of clods around it
            float r = MathF.Sqrt(u * u + v * v) * 2,
                earth = soil * Math.Clamp(1.25f - MathF.Abs(r - 0.38f) * 2.6f, 0, 1) * (0.55f + 0.45f * a);
            picture[i + 2] = (byte)Math.Max(picture[i + 2], Math.Min(255, earth * 255));
            return true;
        });
    }

    /// <summary>Bare soil under and around a building, with a ragged edge a few metres outside of its yard.</summary>
    public void Dig(V2 pos, V2 half, float rim = 7)
    {
        float reach = rim * 1.7f;
        Paint((int)(pos.X - half.X - reach), (int)(pos.Y - half.Y - reach), (int)(pos.X + half.X + reach), (int)(pos.Y + half.Y + reach), (x, y, picture, i) =>
        {
            float dx = MathF.Abs(x + 0.5f - pos.X) - half.X,
                dy = MathF.Abs(y + 0.5f - pos.Y) - half.Y,
                far = MathF.Max(dx, dy) < 0 ? MathF.Max(dx, dy) : new V2(MathF.Max(dx, 0), MathF.Max(dy, 0)).Length(),
                rag =
                    MathF.Sin(x * 0.31f + 1.7f * MathF.Sin(y * 0.13f)) + MathF.Sin(y * 0.27f + 1.9f * MathF.Sin(x * 0.17f)) + 0.6f * MathF.Sin((x + y) * 0.71f);
            float b = 0.44f * Math.Clamp(1 - (far - rag * rim * 0.22f) / rim, 0, 1);
            if (b < 0.02f || picture[i + 2] >= b * 255)
                return false;
            picture[i + 2] = (byte)(b * 255);
            return true;
        });
    }

    /// <summary>Darkens the ground a little where heavy vehicles have driven.</summary>
    public void Track(V2 pos)
    {
        int x = (int)pos.X,
            y = (int)pos.Y;
        Paint(x, y, x, y, (_, _, picture, i) =>
        {
            if (picture[i + 1] > 216)
                return false;
            picture[i + 1] = (byte)Math.Min(230, picture[i + 1] + 76);
            return true;
        });
    }

    /// <summary>0..1, how badly this spot is burnt or dug up.</summary>
    public float Burnt(V2 p)
    {
        int x = Math.Clamp((int)p.X, 0, _w - 1),
            y = Math.Clamp((int)p.Y, 0, _h - 1),
            tx = Math.Min(_across - 1, x / Span),
            ty = Math.Min(_down - 1, y / Span);
        int layer = _layerOf[ty * _across + tx];
        if (layer == 0)
            return 0;
        var picture = _pictures[layer]!;
        int i = ((y - ty * Span + 1) * Size + x - tx * Span + 1) * 4;
        return Math.Max(picture[i], picture[i + 2]) / 255f;
    }

    /// <summary>Sends changed pictures to the graphics card, a few at a time.</summary>
    public void Update(double delta)
    {
        _clock += delta;
        if ((_wait += delta) < 0.08)
            return;
        _wait = 0;
        int sent = 0;
        for (int i = 1; i < _taken && sent < 3; i++)
        {
            if (!_dirty[i])
                continue;
            _dirty[i] = false;
            sent++;
            using var image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, _pictures[i]!);
            _texture.UpdateLayer(image, i);
            // a tile only shows its picture once the picture is there
            _moved |= _shown[_tileOf[i]] != i;
            _shown[_tileOf[i]] = (byte)i;
        }
        if (!_moved)
            return;
        _moved = false;
        _index.SetData(_across, _down, false, Image.Format.R8, _shown);
        _indexTexture.Update(_index);
    }
}
