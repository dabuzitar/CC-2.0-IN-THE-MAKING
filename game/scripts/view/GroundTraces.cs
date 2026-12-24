using System;
using Godot;
using Meridian.App;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>
/// What the war leaves on the ground: burnt soil (red), tracks (green) and freshly dug earth (blue), one pixel per metre.
/// The map is cut into tiles, so that a new mark only sends a small picture to the graphics card.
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
    private readonly byte[][] _tiles;
    private readonly bool[] _dirty;
    private readonly Texture2DArray _texture = new();
    private readonly float[] _stamp = new float[256 * 256];
    private double _wait;

    public GroundTraces(float sizeX, float sizeY, ShaderMaterial soil)
    {
        (_w, _h) = ((int)sizeX, (int)sizeY);
        (_across, _down) = ((_w + Span - 1) / Span, (_h + Span - 1) / Span);
        _tiles = new byte[_across * _down][];
        _dirty = new bool[_tiles.Length];
        var images = new Godot.Collections.Array<Image>();
        for (int i = 0; i < _tiles.Length; i++)
        {
            _tiles[i] = new byte[Size * Size * 4];
            images.Add(Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, _tiles[i]));
        }
        _texture.CreateFromImages(images);
        soil.SetShaderParameter("damage_map", _texture);
        soil.SetShaderParameter("damage_tiles", new Vector2(_across, _down));
        if (Content.LoadImage("textures/fx_small") is not { } fx)
            return;
        var shape = fx.GetRegion(new Rect2I(768, 256, 256, 256));
        shape.Convert(Image.Format.Rgba8);
        byte[] pixels = shape.GetData();
        for (int i = 0; i < _stamp.Length; i++)
            _stamp[i] = pixels[i * 4 + 3] / 255f;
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
            var tile = _tiles[ty * _across + tx];
            int ox = tx * Span - 1,
                oy = ty * Span - 1;
            bool changed = false;
            for (int y = Math.Max(y0, oy); y <= Math.Min(y1, oy + Size - 1); y++)
            for (int x = Math.Max(x0, ox); x <= Math.Min(x1, ox + Size - 1); x++)
                changed |= pixel(x, y, tile, ((y - oy) * Size + x - ox) * 4);
            _dirty[ty * _across + tx] |= changed;
        }
    }

    /// <summary>Burns a mark of the given radius into the ground. Soil is the share of it that is dug up.</summary>
    public void Scorch(V2 pos, float radius, float strength, float soil)
    {
        int size = Math.Clamp((int)(radius * 2), 3, 460),
            x0 = (int)pos.X - size / 2,
            y0 = (int)pos.Y - size / 2;
        float turn = pos.X * 3.7f + pos.Y * 1.3f,
            c = MathF.Cos(turn),
            s = MathF.Sin(turn);
        Paint(x0, y0, x0 + size - 1, y0 + size - 1, (px, py, tile, i) =>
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
            tile[i] = (byte)Math.Min(255, tile[i] + a * 0.8f * (255 - tile[i])); // many small marks add up, but their edges stay soft
            if (soil <= 0)
                return true;
            // dug-up earth lies in the crater and as a ring of clods around it
            float r = MathF.Sqrt(u * u + v * v) * 2,
                earth = soil * Math.Clamp(1.25f - MathF.Abs(r - 0.38f) * 2.6f, 0, 1) * (0.55f + 0.45f * a);
            tile[i + 2] = (byte)Math.Max(tile[i + 2], Math.Min(255, earth * 255));
            return true;
        });
    }

    /// <summary>Darkens the ground a little where heavy vehicles have driven.</summary>
    public void Track(V2 pos)
    {
        int x = (int)pos.X,
            y = (int)pos.Y;
        Paint(x, y, x, y, (_, _, tile, i) =>
        {
            if (tile[i + 1] > 216)
                return false;
            tile[i + 1] = (byte)Math.Min(230, tile[i + 1] + 76);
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
        var tile = _tiles[ty * _across + tx];
        int i = ((y - ty * Span + 1) * Size + x - tx * Span + 1) * 4;
        return Math.Max(tile[i], tile[i + 2]) / 255f;
    }

    /// <summary>Sends changed tiles to the graphics card, a few at a time.</summary>
    public void Update(double delta)
    {
        if ((_wait += delta) < 0.08)
            return;
        _wait = 0;
        int sent = 0;
        for (int i = 0; i < _tiles.Length && sent < 3; i++)
        {
            if (!_dirty[i])
                continue;
            _dirty[i] = false;
            sent++;
            using var image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, _tiles[i]);
            _texture.UpdateLayer(image, i);
        }
    }
}
