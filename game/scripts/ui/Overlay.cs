using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Health bars, selection rings, order lines and place names drawn on top of the battlefield.</summary>
public partial class Overlay : Control
{
    private BattleScene _s = null!;
    private Commander _c = null!;
    private Projector _p;
    private readonly List<(V2 Pos, Color Color, double Start)> _clicks = [];
    private string _refusal = "";
    private double _refusedAt = -9;
    private static readonly Vector2[] Circle = [.. Enumerable.Range(0, 25).Select(i => new Vector2(MathF.Cos(i * Mathf.Tau / 24), MathF.Sin(i * Mathf.Tau / 24)))];

    public void Setup(BattleScene scene, Commander commander)
    {
        _s = scene;
        _c = commander;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        _c.Ordered += (p, color) => _clicks.Add((p, color, Now));
        _c.Refused += why => { _refusal = why; _refusedAt = Now; };
    }

    private static double Now => Time.GetTicksMsec() / 1000.0;
    public override void _Process(double delta) => QueueRedraw();
    private Vector3 On(V2 p, float up = 0.3f) => p.To3(MathF.Max(0, _s.World.Map.SurfaceAt(_s.World.Map.Clamp(p, 0))) + up);

    public override void _Draw()
    {
        _p = new Projector(_s.Rig.Camera);
        var w = _s.World;
        Zones();
        Lines();
        bool satellite = _s.SatelliteView;
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Contained || e.LastHitTick < w.Tick - 80 && e.Site == null && e.Id != _c.Hovered && e.CapturingBy < 0 && !_c.Selected.Contains(e.Id) && !(e.Owner == _s.Me && e.HealthShare < 0.6f)) continue;
            if (!_s.Units.Shown(e)) continue;
            Bars(e, satellite);
        }
        foreach (int id in _c.Selected) if (w.Get(id) is { } e && _s.Units.Shown(e)) Ring(Seen(e), e.Def.IsBuilding ? e.Def.Radius * 0.98f : e.Def.Radius * 1.12f, e.Owner == _s.Me ? new Color(0.45f, 1, 0.55f, 0.9f) : w.Hostile(_s.Me, e.Owner) ? new Color(1, 0.35f, 0.28f, 0.9f) : new Color(1, 0.9f, 0.5f, 0.9f), 2);
        if (_c.Hovered != 0 && !_c.Selected.Contains(_c.Hovered) && w.Get(_c.Hovered) is { } h) Ring(Seen(h), h.Def.Radius * 1.05f, new Color(1, 1, 1, 0.4f), 1.3f);

        for (int i = _clicks.Count - 1; i >= 0; i--)
        {
            float t = (float)(Now - _clicks[i].Start) / 0.55f;
            if (t >= 1) { _clicks.RemoveAt(i); continue; }
            Ring(On(_clicks[i].Pos), 3.6f * (1 - t) + 0.4f, _clicks[i].Color with { A = 1 - t * 0.6f }, 2.5f);
            Ring(On(_clicks[i].Pos), 1.6f * (1 - t) + 0.2f, _clicks[i].Color with { A = 1 - t }, 2);
        }
        if (_c.Box is { } box) { DrawRect(box, new Color(0.45f, 1, 0.55f, 0.09f)); DrawRect(box, new Color(0.45f, 1, 0.55f, 0.9f), false, 1.5f); }
        Hints();
        if (satellite) SatelliteFrame();
    }

    private Vector3 Seen(Entity e) => V2.Lerp(e.PrevPos, e.Pos, _s.Alpha).To3(MathF.Max(0, Mathf.Lerp(e.PrevAlt, e.Alt, _s.Alpha)) + 0.3f);

    private void Ring(Vector3 at, float radius, Color color, float width)
    {
        if (!_p.To(at, out var c) || !_p.OnScreen(c, 200)) return;
        var pts = new Vector2[Circle.Length];
        for (int i = 0; i < pts.Length; i++) if (!_p.To(at + new Vector3(Circle[i].X * radius, 0, Circle[i].Y * radius), out pts[i])) return;
        DrawPolyline(pts, new Color(0, 0, 0, color.A * 0.45f), width + 2, true);
        DrawPolyline(pts, color, width, true);
    }

    private void Bars(Entity e, bool satellite)
    {
        Vector3 top = Seen(e) + Vector3.Up * (e.Def.Kind == EntityKind.Infantry ? 3.6f : e.Def.IsBuilding ? MathF.Min(e.Def.Height, 14) : e.Def.Height + 0.8f);
        if (!_p.To(top, out var c, out float k) || !_p.OnScreen(c, 40)) return;
        float half = Math.Clamp(e.Def.Radius * k * 0.75f, 15, 58), h = e.Def.IsBuilding ? 6 : 5, share = Math.Clamp(e.HealthShare, 0, 1);
        var bar = new Rect2(MathF.Round(c.X - half), MathF.Round(c.Y - 12), half * 2, h);
        if (e.Site is { } site)
        {
            DrawRect(bar.Grow(1), new Color(0, 0, 0, 0.75f));
            DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * site.Progress, h)), Look.Accent);
            string text = $"{(int)(site.Progress * 100)}%";
            Shadowed(new Vector2(c.X, c.Y - 16), text, 14, Look.Text);
            return;
        }
        DrawRect(bar.Grow(1), new Color(0, 0, 0, 0.75f));
        var color = share > 0.6f ? new Color(0.35f, 0.92f, 0.42f) : share > 0.3f ? new Color(1, 0.82f, 0.25f) : new Color(1, 0.3f, 0.22f);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * share, h)), color);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * share, h * 0.4f)), new Color(1, 1, 1, 0.25f));
        for (int i = 0; i < e.Rank; i++)
        {
            Vector2 o = new(bar.End.X + 6, bar.Position.Y + 4 - i * 4.5f);
            DrawPolyline([o + new Vector2(-4, 2), o + new Vector2(0, -2), o + new Vector2(4, 2)], new Color(1, 0.85f, 0.35f), 2, true);
        }
        if (e.Cargo is { Count: > 0 } cargo && e.Owner == _s.Me) for (int i = 0; i < cargo.Count; i++) DrawRect(new Rect2(bar.Position.X + i * 6, bar.End.Y + 2, 4, 4), Look.Good);
        if (e.CapturingBy >= 0) { DrawRect(new Rect2(bar.Position + new Vector2(0, h + 3), new Vector2(bar.Size.X, 4)), new Color(0, 0, 0, 0.7f)); DrawRect(new Rect2(bar.Position + new Vector2(0, h + 3), new Vector2(bar.Size.X * Math.Clamp(e.CaptureProgress, 0, 1), 4)), Look.Warn); }
        if (e.Owner == _s.Me && e.Air != null && e.Weapons.Length > 0 && _c.Selected.Contains(e.Id))
            for (int i = 0; i < Math.Min(8, e.Weapons.Max(x => x.Mount.Ammo)); i++) DrawRect(new Rect2(bar.Position.X + i * 6, bar.End.Y + 2, 4, 4), i < e.Weapons.Max(x => x.Ammo) ? Look.Accent : new Color(0.25f, 0.25f, 0.25f, 0.8f));
        if (e.Id == _c.Hovered)
        {
            var owner = _s.World.Players[e.Owner];
            string name = owner.NameOf(e.Def);
            if (owner.IsNeutral && e.Def.Population > 0) name += $" · {e.Def.Population} people";
            Shadowed(new Vector2(c.X, bar.Position.Y - 6), name, 14, owner.IsNeutral ? Look.Text : _s.TeamColor(e.Owner).Lightened(0.35f));
        }
    }

    private void Shadowed(Vector2 at, string text, int size, Color color)
    {
        float w = Look.Bold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var p = new Vector2(MathF.Round(at.X - w / 2), MathF.Round(at.Y));
        DrawStringOutline(Look.Bold, p, text, HorizontalAlignment.Left, -1, size, 5, new Color(0, 0, 0, 0.8f));
        DrawString(Look.Bold, p, text, HorizontalAlignment.Left, -1, size, color);
    }

    private void Zones()
    {
        var w = _s.World;
        var used = new List<Rect2>();
        foreach (var z in w.Map.Zones)
        {
            if (!_s.SeeAll && _s.Player.Fog[w.Map.IndexOf(z.Pos)] == 0) continue;
            if (!_p.To(On(z.Pos, z.IsRoute ? 15 : 13), out var c) || !_p.OnScreen(c, 60)) continue;
            var color = z.Owner == w.NeutralId || z.Owner < 0 ? new Color(0.9f, 0.9f, 0.85f) : _s.TeamColor(z.Owner).Lightened(0.2f);
            string text = z.IsCity ? $"{z.Name}  ·  {z.Population / 1000f:0.#}k" : z.Name;
            float half = Look.Bold.GetStringSize(text, HorizontalAlignment.Left, -1, 15).X / 2 + 24;
            // a city around a trade route: one name above the other
            while (used.Any(u => u.Intersects(new Rect2(c.X - half, c.Y - 15, half * 2, 24)))) c.Y -= 30;
            var box = new Rect2(c.X - half, c.Y - 15, half * 2, 24);
            used.Add(box);
            DrawRect(box, new Color(0.02f, 0.035f, 0.05f, 0.62f));
            DrawRect(new Rect2(box.Position, new Vector2(3, box.Size.Y)), color);
            Vector2 mark = box.Position + new Vector2(14, 12);
            if (z.IsRoute) DrawColoredPolygon([mark + new Vector2(0, -7), mark + new Vector2(7, 0), mark + new Vector2(0, 7), mark + new Vector2(-7, 0)], color); else DrawCircle(mark, 5.5f, color);
            DrawString(Look.Bold, new Vector2(c.X - half + 26, c.Y + 3), text, HorizontalAlignment.Left, -1, 15, Look.Text);
            if (z.Progress > 0 && z.Claimant >= 0)
            {
                DrawRect(new Rect2(box.Position.X, box.End.Y, box.Size.X, 5), new Color(0, 0, 0, 0.7f));
                DrawRect(new Rect2(box.Position.X, box.End.Y, box.Size.X * Math.Clamp(z.Progress, 0, 1), 5), _s.TeamColor(z.Claimant));
            }
            if (z.Contested) Shadowed(c + new Vector2(0, 26), "Contested", 13, Look.Bad);
        }
    }

    /// <summary>Where selected units are going, and where new units gather.</summary>
    private void Lines()
    {
        if (_c.Selected.Count > 14) return;
        foreach (var e in _c.Units)
        {
            if (e.Owner != _s.Me) continue;
            if (e.Factory is { Rally: { } rally }) { Line(Seen(e), On(rally), new Color(0.6f, 0.9f, 1, 0.55f)); Ring(On(rally), 1.4f, new Color(0.6f, 0.9f, 1, 0.8f), 2); }
            if (e.Def.IsBuilding || e.Order.Kind == OrderKind.Idle) continue;
            var target = _s.World.Get(e.Order.Target);
            V2 to = target != null && _s.Units.Shown(target) ? target.Pos : e.HasGoal ? e.Goal : e.Order.Pos;
            if (to == default || V2.Distance(to, e.Pos) < 4) continue;
            bool attack = e.Order.Kind is OrderKind.Attack or OrderKind.AttackMove or OrderKind.AttackGround or OrderKind.Strike;
            Line(Seen(e), On(to), attack ? new Color(1, 0.4f, 0.3f, 0.4f) : new Color(0.5f, 1, 0.6f, 0.33f));
            Vector3 last = On(to);
            foreach (var o in e.Queue) if (o.Pos != default) { Line(last, On(o.Pos), new Color(0.5f, 1, 0.6f, 0.25f)); last = On(o.Pos); }
        }
    }

    private void Line(Vector3 a, Vector3 b, Color color) { if (_p.To(a, out var p) && _p.To(b, out var q)) DrawLine(p, q, color, 1.5f, true); }

    private void Hints()
    {
        Vector2 m = GetLocalMousePosition() + new Vector2(22, 26);
        string text = "";
        var color = Look.Text;
        if (Now - _refusedAt < 1.8) { text = _refusal; color = Look.Bad; }
        else text = _c.Tool switch
        {
            Tool.Place => _c.PlaceProblem != "" ? _c.PlaceProblem : "Click to build · R turns", Tool.AttackMove => "Attack everything on the way", Tool.Guard => "Guard this place or unit", Tool.Rally => "New units gather here", Tool.Sell => "Sell which building?", Tool.Repair => "Repair what?",
            Tool.Operation when _c.Operation is { } o => o.Target == OperationTarget.Line ? _c.LineStart == null ? $"{o.Name}: click the start" : "Click the end" : $"{o.Name}: click the target", _ => ""
        };
        if (_c.Tool == Tool.Place && _c.PlaceProblem != "") color = Look.Bad;
        if (text == "") return;
        float w = Look.Font.GetStringSize(text, HorizontalAlignment.Left, -1, 15).X;
        m.X = MathF.Min(m.X, Size.X - w - 20);
        DrawRect(new Rect2(m - new Vector2(8, 16), new Vector2(w + 16, 24)), new Color(0.02f, 0.035f, 0.05f, 0.82f));
        DrawString(Look.Font, m, text, HorizontalAlignment.Left, -1, 15, color);
    }

    private void SatelliteFrame()
    {
        Vector2 s = Size, c = s / 2;
        var line = new Color(0.55f, 0.95f, 0.8f, 0.35f);
        for (float y = 0; y < s.Y; y += 4) DrawLine(new Vector2(0, y), new Vector2(s.X, y), new Color(0, 0, 0, 0.07f));
        DrawLine(c - new Vector2(40, 0), c - new Vector2(12, 0), line, 2); DrawLine(c + new Vector2(12, 0), c + new Vector2(40, 0), line, 2); DrawLine(c - new Vector2(0, 40), c - new Vector2(0, 12), line, 2); DrawLine(c + new Vector2(0, 12), c + new Vector2(0, 40), line, 2);
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            Vector2 k = new(x == 0 ? 60 : s.X - 60, y == 0 ? 74 : s.Y - 320), dx = new(x == 0 ? 60 : -60, 0), dy = new(0, y == 0 ? 60 : -60);
            DrawLine(k, k + dx, line, 2.5f); DrawLine(k, k + dy, line, 2.5f);
        }
        var f = _s.Rig.Focus;
        DrawString(Look.Font, new Vector2(c.X - 170, 84), $"SATELLITE  N {f.Z:0000}  E {f.X:0000}  ALT {_s.Rig.Camera.GlobalPosition.Y:000} m", HorizontalAlignment.Left, -1, 15, new Color(0.6f, 1, 0.85f, 0.8f));
    }
}
