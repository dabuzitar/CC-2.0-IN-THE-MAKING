using System;
using System.Collections.Generic;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>
/// Nobody overlooks an enemy: every enemy unit in sight carries a red mark that also shows through trees and houses,
/// whoever shoots at us blinks, the last known place of the others stays marked for a while,
/// and arrows at the edge of the screen point to attacks and approaching aircraft.
/// </summary>
public partial class Overlay
{
    private const float Blink = 3;
    private readonly Dictionary<int, double> _shots = [];

    private void Listen(SimEvent e)
    {
        if (e.Kind == SimEventKind.Shot && e.Player != _s.Me && _s.World.Hostile(_s.Me, e.Player))
            _shots[e.Entity] = _s.Clock;
        if (_shots.Count <= 400)
            return;
        foreach (var (id, when) in _shots)
            if (_s.Clock - when > Blink)
                _shots.Remove(id);
    }

    private void Enemies()
    {
        var w = _s.World;
        Entity? closest = null;
        float near = 3200;
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Contained || e.Def.Expendable || !w.Hostile(_s.Me, e.Owner) || !_s.Units.Shown(e))
                continue;
            if (e.IsAirborne && V2.Distance(e.Pos, _s.Player.Home) is var gap && gap < near)
                (closest, near) = (e, gap);
            bool shoots = _shots.TryGetValue(e.Id, out double when) && _s.Clock - when < Blink;
            if (e.Def.IsBuilding && !shoots)
                continue;
            float up = e.Def.Kind == EntityKind.Infantry ? 5 : MathF.Min(e.Def.Height, 16) + 3;
            if (!_p.To(Seen(e) + Vector3.Up * up, out var c, out float k) || !_p.OnScreen(c, 8))
                continue;
            // health bars stand where the mark would be; close to the camera nobody needs it
            float light = shoots ? 1 : Math.Clamp((7.5f - k) / 2.5f, 0, 0.92f);
            if (light < 0.1f)
                continue;
            float r = shoots ? 7 + 2 * MathF.Abs(MathF.Sin((float)Now * 7)) : 5;
            c.Y -= e.LastHitTick > w.Tick - 80 ? 20 : 6;
            Vector2[] mark = [c + new Vector2(-r, -r), c + new Vector2(r, -r), c + new Vector2(0, r * 0.7f)];
            DrawColoredPolygon(
                [mark[0] + new Vector2(-2.5f, -1.5f), mark[1] + new Vector2(2.5f, -1.5f), mark[2] + new Vector2(0, 3)],
                new Color(0, 0, 0, 0.6f * light)
            );
            DrawColoredPolygon(mark, (shoots ? new Color(1, 0.5f, 0.2f) : new Color(1, 0.24f, 0.18f)) with { A = light });
        }
        if (!_s.SeeAll && !_s.Live)
            LastKnown();
        if (closest != null)
            Pointer(
                closest.Pos,
                closest.Alt,
                PreyColor,
                $"{(closest.Def.Kind == EntityKind.Jet ? "Aircraft" : closest.Def.Kind == EntityKind.Drone ? "Drone" : "Helicopter")}  {near / 1000:0.0} km"
            );
        if (_s.Player.LastAlarmPos != default && w.Tick - _s.Player.LastAlarmTick < 9 * World.TicksPerSecond)
            Pointer(_s.Player.LastAlarmPos, 0, new Color(1, 0.62f, 0.2f), "Under attack");
    }

    /// <summary>Units that have left our sight: a hollow mark where they were last seen, paler every second.</summary>
    private void LastKnown()
    {
        var w = _s.World;
        foreach (var (id, g) in _s.Player.Contacts)
        {
            if (w.Get(id) is { } e && _s.Units.Shown(e) || !_p.To(On(g.Pos, 4), out var c) || !_p.OnScreen(c, 8))
                continue;
            float alpha = 0.75f * (1 - (w.Tick - g.Tick) / (VisionSystem.ContactSeconds * World.TicksPerSecond));
            if (alpha <= 0.03f)
                continue;
            const float r = 6;
            Vector2[] mark = [c + new Vector2(-r, -r), c + new Vector2(r, -r), c + new Vector2(0, r * 0.7f), c + new Vector2(-r, -r)];
            DrawPolyline(mark, new Color(0, 0, 0, alpha * 0.6f), 4, true);
            DrawPolyline(mark, new Color(1, 0.4f, 0.33f, alpha), 1.8f, true);
        }
    }

    // ----- the edge of the screen ---------------------------------------------------------

    /// <summary>The part of the screen that is not covered by bars.</summary>
    private Rect2 Stage => new(30, 76, Size.X - 60, Size.Y - Hud.BarHeight - 106);

    /// <summary>Where the line from the middle to a place outside the picture leaves the screen, and its direction.</summary>
    private (Vector2 At, Vector2 Way) Edge(V2 pos)
    {
        // behind the camera as well: the direction on the ground, turned like the camera
        V2 d = pos - new V2(_s.Rig.Focus.X, _s.Rig.Focus.Z);
        Vector2 way = new Vector2(d.X, d.Y).Rotated(_s.Rig.Satellite ? 0 : _s.Rig.Yaw).Normalized();
        var view = Stage;
        float t = MathF.Min(view.Size.X / 2 / MathF.Max(0.001f, MathF.Abs(way.X)), view.Size.Y / 2 / MathF.Max(0.001f, MathF.Abs(way.Y)));
        return (view.GetCenter() + way * t, way);
    }

    /// <summary>An arrow at the edge of the screen towards something that is not in the picture.</summary>
    private void Pointer(V2 pos, float alt, Color color, string text)
    {
        if (_p.To(On(pos, alt), out var c) && Stage.HasPoint(c))
            return;
        var (at, way) = Edge(pos);
        Vector2 side = way.Orthogonal();
        float beat = 3 * MathF.Abs(MathF.Sin((float)Now * 5));
        at -= way * (6 + beat);
        DrawColoredPolygon([at + way * 19, at - way * 5 + side * 15, at + way * 1, at - way * 5 - side * 15], new Color(0, 0, 0, 0.6f));
        DrawColoredPolygon([at + way * 15, at - way * 2 + side * 11, at + way * 3, at - way * 2 - side * 11], color);
        float half = Look.Bold.GetStringSize(text, HorizontalAlignment.Left, -1, 14).X / 2 + 14;
        Vector2 label = at - way * 26 + new Vector2(0, 5);
        label.X = Math.Clamp(label.X, half, Size.X - half);
        Named(label, text, 14, color.Lightened(0.35f));
    }
}
