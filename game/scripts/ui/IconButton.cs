using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Meridian.Ui;

/// <summary>Picture button of the command bar with name, price, queue counter and the clock-like progress shade.</summary>
public partial class IconButton : Control
{
    public Texture2D? Icon;

    /// <summary>Name on the lower edge.</summary>
    public string Title = "";

    /// <summary>Small text in the upper right corner (price), and in a circle top left (number in the queue).</summary>
    public string Corner = "",
        Badge = "",
        Key = "";
    public Color Tint = Look.Accent,
        CornerColor = Look.Text;

    /// <summary>0..1 while something is running, otherwise negative.</summary>
    public float Progress = -1;
    public bool Enabled = true,
        Active,
        Locked;
    public Action? Clicked,
        RightClicked;
    public Action<IconButton?>? Hovered;
    public object? Data;

    private bool _over,
        _down;
    private int _seen;
    private float _flash;

    public static IconButton Of(float w, float h) => new() { CustomMinimumSize = new Vector2(w, h), MouseFilter = MouseFilterEnum.Stop };

    public override void _Ready()
    {
        MouseEntered += () =>
        {
            _over = true;
            QueueRedraw();
            Hovered?.Invoke(this);
        };
        MouseExited += () =>
        {
            _over = _down = false;
            QueueRedraw();
            Hovered?.Invoke(null);
        };
    }

    /// <summary>Repaints only when something visible has changed.</summary>
    public void Refresh()
    {
        var h = new HashCode();
        h.Add(Icon);
        h.Add(Corner);
        h.Add(Badge);
        h.Add(Enabled);
        h.Add(Active);
        h.Add(Locked);
        h.Add((int)(Progress * 200));
        h.Add(CornerColor);
        h.Add(Title);
        int now = h.ToHashCode();
        if (now == _seen)
            return;
        _seen = now;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_flash > 0)
        {
            _flash -= (float)delta * 5;
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } m)
            return;
        AcceptEvent();
        if (m.Pressed)
        {
            _down = true;
            QueueRedraw();
            return;
        }
        if (!_down)
            return;
        _down = false;
        _flash = 1;
        QueueRedraw();
        if (m.ButtonIndex == MouseButton.Left)
            Clicked?.Invoke();
        else
            RightClicked?.Invoke();
    }

    private static bool Fits(string text, int size, float width) => Look.Bold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X <= width;

    /// <summary>The name at the lower edge; a long one is broken into two lines, so that it never becomes too small to read.</summary>
    private void DrawTitle(Vector2 s)
    {
        float width = s.X - 8;
        string first = "",
            second = Title;
        int size = 13;
        if (!Fits(Title, 12, width) && Title.Contains(' '))
        {
            // break where both lines are about equally long
            int cut = Enumerable.Range(1, Title.Length - 2).Where(i => Title[i] == ' ').MinBy(i => Math.Abs(i - Title.Length / 2f));
            (first, second) = (Title[..cut], Title[(cut + 1)..]);
            size = 12;
        }
        while (size > 9 && !(Fits(first, size, width) && Fits(second, size, width)))
            size--;

        // the picture darkens towards the name
        float top = s.Y - (first == "" ? 30 : 44),
            full = top + 16;
        Color none = new(0, 0, 0, 0),
            half = new(0, 0, 0, 0.62f),
            most = new(0, 0, 0, 0.92f);
        DrawPolygon([new Vector2(0, top), new Vector2(s.X, top), new Vector2(s.X, full), new Vector2(0, full)], [none, none, half, half]);
        DrawPolygon([new Vector2(0, full), new Vector2(s.X, full), s, new Vector2(0, s.Y)], [half, half, most, most]);
        Line(second, s.Y - 5);
        if (first != "")
            Line(first, s.Y - 6 - size);

        void Line(string text, float y)
        {
            DrawStringOutline(Look.Bold, new Vector2(4, y), text, HorizontalAlignment.Center, width, size, 4, new Color(0, 0, 0, 0.7f));
            DrawString(Look.Bold, new Vector2(4, y), text, HorizontalAlignment.Center, width, size, Locked ? new Color(0.74f, 0.8f, 0.84f) : Colors.White);
        }
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        var all = new Rect2(Vector2.Zero, s);
        bool photo = Icon != null && Icon.GetWidth() > Icon.GetHeight() * 1.4f;
        DrawRect(all, _over ? new Color(0.15f, 0.21f, 0.26f) : new Color(0.075f, 0.108f, 0.138f));
        if (Icon != null)
        {
            Vector2 t = Icon.GetSize();
            float light =
                Locked ? 0.8f
                : Enabled ? 1
                : 0.86f;
            if (_over)
                light = MathF.Min(1.12f, light * 1.2f);
            var tint = new Color(light, light, light);
            if (photo)
            {
                // a photograph fills the whole button; what sticks out is cut off
                float k = MathF.Max(s.X / t.X, s.Y / t.Y) * (_down ? 1.03f : 1);
                Vector2 part = s / k;
                DrawTextureRectRegion(Icon, all, new Rect2((t - part) / 2, part), tint);
            }
            else
            {
                float k = MathF.Min((s.X - 8) / t.X, (s.Y - (Title != "" ? 22 : 6)) / t.Y);
                DrawTextureRect(
                    Icon,
                    new Rect2((s - new Vector2(0, Title != "" ? 16 : 0) - t * k) / 2 + new Vector2(0, _down ? 1.5f : 0), t * k),
                    false,
                    Locked ? new Color(0.36f, 0.42f, 0.48f, 0.55f)
                        : Enabled ? Colors.White
                        : new Color(0.55f, 0.6f, 0.65f, 0.8f)
                );
            }
        }
        if (Active)
            DrawRect(all, new Color(Tint, 0.20f));
        if (Progress is >= 0 and < 1)
            Shade(Progress);
        if (_flash > 0)
            DrawRect(all, new Color(1, 1, 1, 0.25f * _flash));
        if (Title != "")
            DrawTitle(s);
        if (Locked && Look.Icon("glyph_lock") is { } closed)
        {
            DrawRect(new Rect2(0, 0, 25, 20), new Color(0, 0, 0, 0.62f));
            DrawTextureRect(closed, new Rect2(2, 1.5f, 21, 17), false, new Color(1, 1, 1, 0.85f));
        }
        if (Corner != "")
        {
            float w = Look.Bold.GetStringSize(Corner, HorizontalAlignment.Left, -1, 13).X,
                y = Title != "" ? 0 : s.Y - 17;
            DrawRect(new Rect2(s.X - w - 8, y, w + 8, 17), new Color(0, 0, 0, 0.68f));
            DrawString(Look.Bold, new Vector2(s.X - w - 4, y + 13), Corner, HorizontalAlignment.Left, -1, 13, Locked ? Look.Dim : CornerColor);
        }
        if (Badge != "")
        {
            DrawCircle(new Vector2(13, 13), 11, new Color(0, 0, 0, 0.7f));
            DrawCircle(new Vector2(13, 13), 9.5f, Tint.Darkened(0.3f));
            float w = Look.Bold.GetStringSize(Badge, HorizontalAlignment.Left, -1, 14).X;
            DrawString(Look.Bold, new Vector2(13 - w / 2, 18), Badge, HorizontalAlignment.Left, -1, 14, Colors.White);
        }
        if (Key != "")
            DrawString(Look.Font, new Vector2(s.X - 13, 13), Key, HorizontalAlignment.Left, -1, 11, new Color(1, 1, 1, 0.45f));
        // steel edge: light above, dark below, and the colour of the section when it matters
        DrawRect(all.Grow(-0.5f), new Color(0, 0, 0, 0.85f), false, 1);
        DrawLine(new Vector2(1, 1.5f), new Vector2(s.X - 1, 1.5f), new Color(1, 1, 1, 0.20f), 1);
        DrawLine(new Vector2(1.5f, 1), new Vector2(1.5f, s.Y - 1), new Color(1, 1, 1, 0.09f), 1);
        if (_over && !Locked || Active)
            DrawRect(all.Grow(-1), _over && !Locked ? Tint : Tint.Darkened(0.15f), false, 2);
    }

    /// <summary>Darkens the part that is still to do, running clockwise from the top.</summary>
    private void Shade(float done)
    {
        Vector2 c = Size / 2;
        float from = done * Mathf.Tau;
        var points = new List<Vector2> { c, Edge(from) };
        foreach (
            float corner in new[]
            {
                MathF.Atan2(c.X, c.Y),
                Mathf.Pi - MathF.Atan2(c.X, c.Y),
                Mathf.Pi + MathF.Atan2(c.X, c.Y),
                Mathf.Tau - MathF.Atan2(c.X, c.Y),
            }
        )
            if (corner > from + 0.001f)
                points.Add(Edge(corner));
        points.Add(Edge(Mathf.Tau - 0.0001f));
        DrawColoredPolygon([.. points], new Color(0, 0, 0, 0.62f));
        DrawLine(c, Edge(from), new Color(1, 1, 1, 0.65f), 1.5f, true);

        Vector2 Edge(float a)
        {
            Vector2 d = new(MathF.Sin(a), -MathF.Cos(a));
            float k = MathF.Min(MathF.Abs(d.X) < 1e-5f ? 1e9f : c.X / MathF.Abs(d.X), MathF.Abs(d.Y) < 1e-5f ? 1e9f : c.Y / MathF.Abs(d.Y));
            return c + d * k;
        }
    }
}
