using System;
using Godot;

namespace Meridian.Ui;

/// <summary>Picture button of the command bar with price, queue counter and the clock-like progress shade.</summary>
public partial class IconButton : Control
{
    public Texture2D? Icon;
    /// <summary>Small text bottom right (price), and in a circle top left (number in the queue).</summary>
    public string Corner = "", Badge = "", Key = "";
    public Color Tint = Look.Accent, CornerColor = Look.Text;
    /// <summary>0..1 while something is running, otherwise negative.</summary>
    public float Progress = -1;
    public bool Enabled = true, Active, Locked;
    public Action? Clicked, RightClicked;
    public Action<IconButton?>? Hovered;
    public object? Data;

    private bool _over, _down;
    private int _seen;
    private float _flash;

    public static IconButton Of(float w, float h) => new() { CustomMinimumSize = new Vector2(w, h), MouseFilter = MouseFilterEnum.Stop };

    public override void _Ready()
    {
        MouseEntered += () => { _over = true; QueueRedraw(); Hovered?.Invoke(this); };
        MouseExited += () => { _over = _down = false; QueueRedraw(); Hovered?.Invoke(null); };
    }

    /// <summary>Repaints only when something visible has changed.</summary>
    public void Refresh()
    {
        var h = new HashCode();
        h.Add(Icon); h.Add(Corner); h.Add(Badge); h.Add(Enabled); h.Add(Active); h.Add(Locked); h.Add((int)(Progress * 200)); h.Add(CornerColor);
        int now = h.ToHashCode();
        if (now == _seen) return;
        _seen = now;
        QueueRedraw();
    }

    public override void _Process(double delta) { if (_flash > 0) { _flash -= (float)delta * 5; QueueRedraw(); } }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } m) return;
        AcceptEvent();
        if (m.Pressed) { _down = true; QueueRedraw(); return; }
        if (!_down) return;
        _down = false;
        _flash = 1;
        QueueRedraw();
        if (m.ButtonIndex == MouseButton.Left) Clicked?.Invoke(); else RightClicked?.Invoke();
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        var all = new Rect2(Vector2.Zero, s);
        DrawRect(all, _over ? new Color(0.15f, 0.21f, 0.26f) : new Color(0.075f, 0.108f, 0.138f));
        // light falls on the upper half
        DrawRect(new Rect2(0, 0, s.X, s.Y * 0.45f), new Color(1, 1, 1, 0.035f));
        if (Active) DrawRect(all, new Color(Tint, 0.22f));
        float push = _down ? 1.5f : 0;
        if (Icon != null)
        {
            Vector2 t = Icon.GetSize();
            float k = MathF.Min((s.X - 8) / t.X, (s.Y - 6) / t.Y);
            var at = new Rect2((s - t * k) / 2 + new Vector2(0, push), t * k);
            DrawTextureRect(Icon, at, false, Locked ? new Color(0.36f, 0.42f, 0.48f, 0.55f) : Enabled ? Colors.White : new Color(0.55f, 0.6f, 0.65f, 0.8f));
        }
        if (Progress is >= 0 and < 1) Shade(Progress);
        if (_flash > 0) DrawRect(all, new Color(1, 1, 1, 0.25f * _flash));
        if (Corner != "")
        {
            float w = Look.Bold.GetStringSize(Corner, HorizontalAlignment.Left, -1, 13).X;
            DrawRect(new Rect2(s.X - w - 8, s.Y - 17, w + 8, 17), new Color(0, 0, 0, 0.62f));
            DrawString(Look.Bold, new Vector2(s.X - w - 4, s.Y - 4), Corner, HorizontalAlignment.Left, -1, 13, Locked ? Look.Dim : CornerColor);
        }
        if (Badge != "")
        {
            DrawCircle(new Vector2(13, 13), 11, new Color(0, 0, 0, 0.7f));
            DrawCircle(new Vector2(13, 13), 9.5f, Tint.Darkened(0.3f));
            float w = Look.Bold.GetStringSize(Badge, HorizontalAlignment.Left, -1, 14).X;
            DrawString(Look.Bold, new Vector2(13 - w / 2, 18), Badge, HorizontalAlignment.Left, -1, 14, Colors.White);
        }
        if (Key != "") DrawString(Look.Font, new Vector2(s.X - 13, 13), Key, HorizontalAlignment.Left, -1, 11, new Color(1, 1, 1, 0.45f));
        DrawRect(all.Grow(-0.5f), _over && !Locked ? Tint : Active ? Tint.Darkened(0.15f) : new Color(0.17f, 0.25f, 0.31f), false, _over || Active ? 2 : 1);
    }

    /// <summary>Darkens the part that is still to do, running clockwise from the top.</summary>
    private void Shade(float done)
    {
        Vector2 c = Size / 2;
        float from = done * Mathf.Tau;
        var points = new System.Collections.Generic.List<Vector2> { c, Edge(from) };
        foreach (float corner in new[] { MathF.Atan2(c.X, c.Y), Mathf.Pi - MathF.Atan2(c.X, c.Y), Mathf.Pi + MathF.Atan2(c.X, c.Y), Mathf.Tau - MathF.Atan2(c.X, c.Y) }) if (corner > from + 0.001f) points.Add(Edge(corner));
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
