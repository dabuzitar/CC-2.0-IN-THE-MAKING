using System;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>
/// A strike from the first click to the last explosion: its way, every enemy along it, the reach of their air defence,
/// the bombs and missiles in the air, and what they have destroyed.
/// </summary>
public partial class Overlay
{
    private static readonly Color StrikeColor = new("#ff9550"),
        PreyColor = new("#ff4a36"),
        RoundColor = new("#ffd257");

    private void Strikes()
    {
        var sights = _s.Sights;
        foreach (var way in sights.Ways)
            Way(way);
        if (sights.Ways.Count > 0)
            Prey(sights);
        Rounds();
        foreach (var loss in sights.Losses)
            Destroyed(loss);
    }

    /// <summary>Running dashes from the aircraft or the base to the target, and a circle around what will be hit.</summary>
    private void Way(StrikeWay way)
    {
        V2 from = way.From;
        string text = way.Name;
        if (way.Watch is { } watch)
        {
            var team = watch.Units.Select(_s.World.Get).OfType<Entity>().Where(e => e.Order.Kind == OrderKind.Strike).ToList();
            if (team.Count > 0)
            {
                from = team.MinBy(e => V2.DistanceSquared(e.Pos, way.To))!.Pos;
                text += $"  ·  {team.Count} aircraft, {V2.Distance(from, way.To) / 1000:0.0} km";
            }
            else
                from = way.To;
            if (watch.Released)
                text = $"{way.Name}  ·  weapons away";
        }
        float dash = Math.Clamp(_s.Rig.Distance * 0.045f, 9, 70);
        float length = V2.Distance(from, way.To);
        if (length > dash)
        {
            V2 dir = (way.To - from) / length;
            float start = (float)(Now * dash * 1.5f % (dash * 2)) - dash;
            for (float s = start; s < length; s += dash * 2)
            {
                float a = MathF.Max(0, s),
                    b = MathF.Min(length, s + dash);
                if (b > a && _p.To(On(from + dir * a, 2), out var p) && _p.To(On(from + dir * b, 2), out var q) && (_p.OnScreen(p, 60) || _p.OnScreen(q, 60)))
                {
                    DrawLine(p, q, new Color(0, 0, 0, 0.45f), 6, true);
                    DrawLine(p, q, StrikeColor with { A = 0.95f }, 3, true);
                }
            }
        }
        Border(way.To, way.Reach, PreyColor);
        if (way.End != way.To)
            Border(way.End, way.Reach, PreyColor);
        if (way.Watch != null && _p.To(On(way.To, 4), out var c) && _p.OnScreen(c, 60))
            Tag(c + new Vector2(0, 34), text, StrikeColor, 14);
    }

    /// <summary>Corners and names for the enemies along the way, and the reach of everything that can shoot at the aircraft.</summary>
    private void Prey(Sights sights)
    {
        int names = 0,
            rings = 0;
        bool flying = sights.Ways.Any(o => o.Watch == null ? _c.Plan.Strike?.Method == StrikeMethod.Aircraft : !o.Watch.Released);
        foreach (var (id, def, at, owner, hit) in sights.Enemies)
        {
            var e = _s.World.Get(id);
            bool seen = e != null && _s.Units.Shown(e);
            Vector3 place = seen ? Seen(e!) : On(at);
            float reach = 0;
            foreach (var m in def.Weapons)
                if (_s.World.Data.Weapons[m.Weapon] is { HitsAir: true, Projectile: not ProjectileKind.Bullet } gun)
                    reach = MathF.Max(reach, gun.Range);
            if (flying && reach > 300 && !def.IsAir && rings++ < 7)
                Border(at, reach, new Color(1, 0.25f, 0.2f, 0.5f));
            if (!_p.To(place + Vector3.Up * MathF.Min(def.Height, 16) * 0.45f, out var c, out float k) || !_p.OnScreen(c, 40))
                continue;
            float half = Corners(c, def.Radius * k, hit ? PreyColor : StrikeColor, hit ? 1 : 0.8f);
            if (names < 14 && (def.IsBuilding || reach > 300 || hit && names < 6))
            {
                names++;
                string name = _s.World.Players[owner].NameOf(def);
                Named(c - new Vector2(0, half * 0.82f + 8), reach > 300 ? name + "  ·  air defence" : name, 13, hit ? new Color(1, 0.72f, 0.65f) : Look.Text);
            }
        }
    }

    /// <summary>Four corners around something. Returns half the width of the frame in pixels.</summary>
    private float Corners(Vector2 c, float radius, Color color, float alpha)
    {
        float half = Math.Clamp(radius * 1.05f, 12, 190),
            arm = MathF.Max(5, half * 0.3f);
        foreach (bool shade in new[] { true, false })
        foreach (var (x, y) in Sides)
        {
            Vector2 q = c + new Vector2(x * half, y * half * 0.82f);
            DrawPolyline(
                [q - new Vector2(x * arm, 0), q, q - new Vector2(0, y * arm)],
                shade ? new Color(0, 0, 0, 0.55f * alpha) : color with { A = alpha },
                shade ? 4.5f : 2.2f,
                true
            );
        }
        return half;
    }

    private static readonly (int X, int Y)[] Sides = [(-1, -1), (1, -1), (-1, 1), (1, 1)];

    /// <summary>Bombs and big missiles in the air: ours in yellow, theirs in red with the seconds that are left.</summary>
    private void Rounds()
    {
        int texts = 0;
        foreach (var p in _s.World.Projectiles)
        {
            bool heavy = p.Def.Projectile is ProjectileKind.Bomb or ProjectileKind.Cruise or ProjectileKind.Ballistic or ProjectileKind.Glider;
            if (!p.Alive || !heavy && !(p.Owner == _s.Me && p.Def.Mass > 0))
                continue;
            bool mine = p.Owner == _s.Me;
            Vector3 at = p.Prev.To3().Lerp(p.Pos.To3(), _s.Alpha);
            if (!mine && !_s.CanSee(_s.World.Map.Clamp(at.ToSim(), 0)) || !_p.To(at, out var c, out float k) || !_p.OnScreen(c, 12))
                continue;
            var color = mine ? RoundColor : PreyColor;
            float r = Math.Clamp(3 * k, 5, 11);
            // the shadow line to the ground shows how high it still is
            if (_p.To(On(at.ToSim()), out var g) && g.DistanceTo(c) > 14)
                DrawLine(c, g, color with { A = 0.28f }, 1.2f, true);
            Vector2[] shape = [c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0), c + new Vector2(0, -r)];
            DrawPolyline(shape, new Color(0, 0, 0, 0.6f), 4, true);
            DrawPolyline(shape, color, 2, true);
            if (p.Def.Projectile == ProjectileKind.Bomb || texts++ >= 5)
                continue;
            float left = p.Def.Projectile == ProjectileKind.Cruise ? V2.Distance(at.ToSim(), p.Aim) / MathF.Max(1, p.Speed) : p.Life - p.Age;
            Shadowed(c - new Vector2(0, r + 7), $"{p.Def.Name}  {MathF.Ceiling(left)} s", 12, color.Lightened(0.35f));
        }
    }

    /// <summary>A cross and a word where a target has just been destroyed.</summary>
    private void Destroyed(Loss loss)
    {
        float t = (float)(_s.Clock - loss.Since) / Sights.Remembered;
        if (!_p.To(On(loss.Pos, 3 + 14 * t), out var c) || !_p.OnScreen(c, 40))
            return;
        float alpha = Math.Clamp((1 - t) * 3, 0, 1),
            r = 9 + 10 * MathF.Max(0, 1 - t * 9);
        foreach (var (color, width) in new[] { (new Color(0, 0, 0, 0.6f * alpha), 7f), (PreyColor with { A = alpha }, 3.5f) })
        {
            DrawLine(c + new Vector2(-r, -r), c + new Vector2(r, r), color, width, true);
            DrawLine(c + new Vector2(r, -r), c + new Vector2(-r, r), color, width, true);
        }
        Tag(c + new Vector2(0, 27), $"{loss.Name}  ·  destroyed", PreyColor, 13, alpha);
    }
}
