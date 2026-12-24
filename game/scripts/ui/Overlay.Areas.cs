using System;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Secured areas: a circle on the ground, and in the middle the shield that selects it. Also the places for naval bases.</summary>
public partial class Overlay
{
    private static readonly Color AreaColor = new("#5fb6ff"),
        AreaAlarm = new("#ff5a44");

    private void Areas()
    {
        foreach (var a in _s.World.Guards.All)
        {
            if (a.Owner != _s.Me)
                continue;
            bool chosen = _c.Area == a.Id,
                over = _c.AreaUnder == a.Id;
            var color = a.Intruders.Count > 0 ? AreaAlarm : AreaColor;
            Border(a.Pos, a.Radius, color with { A = chosen || over ? 1 : 0.62f });
            if (chosen)
            {
                foreach (var (id, post) in a.Posts)
                    if (_s.World.Get(id) is { } e && V2.Distance(e.Pos, post) > 12)
                        Line(Seen(e), On(post), color with { A = 0.3f });
                foreach (int id in a.Units)
                    if (_s.World.Get(id) is { Flying: true, Air: not null, Order.Kind: OrderKind.Guard } jet)
                        Round(jet, color);
            }
            if (!ShieldAt(a, out var c))
                continue;
            float size = (over ? 25 : 22) + (a.Intruders.Count > 0 ? 2.5f * MathF.Abs(MathF.Sin((float)Now * 6)) : 0);
            Shield(c, size, color, chosen);
            Shadowed(
                c + new Vector2(0, size + 17),
                a.Intruders.Count > 0 ? (a.Intruders.Count == 1 ? "Intruder!" : $"{a.Intruders.Count} intruders!") : $"{a.Units.Count} on guard",
                13,
                color.Lightened(0.4f)
            );
        }
        if (_c.Tool == Tool.Secure && _c.Circle is { } plan)
        {
            Border(plan.Pos, plan.Radius, AreaColor);
            if (_p.To(On(plan.Pos, 6), out var m))
            {
                Shield(m, 22, AreaColor, true);
                Shadowed(m + new Vector2(0, 39), $"{plan.Radius:0} m", 13, AreaColor.Lightened(0.4f));
            }
        }
        if (_c.Placing?.Role == Role.Shipyard)
            foreach (var at in _s.World.Map.Harbours)
                if (_p.To(On(at, 6), out var h) && _p.OnScreen(h, 30))
                {
                    HarbourSign(h, 17);
                    Shadowed(h + new Vector2(0, 38), "Good harbour", 13, Look.Text);
                }
    }

    /// <summary>The wide circle that a jet flies above the area, with a mark on the jet itself.</summary>
    private void Round(Entity jet, Color color)
    {
        const int n = 72;
        float radius = AirSystem.PatrolRadius(jet.Def);
        for (int i = 0; i < n; i += 2)
            if (
                _p.To((jet.Order.Pos2 + Geo.Dir(i * Mathf.Tau / n) * radius).To3(jet.Alt), out var p)
                && _p.To((jet.Order.Pos2 + Geo.Dir((i + 1) * Mathf.Tau / n) * radius).To3(jet.Alt), out var q)
                && (_p.OnScreen(p, 20) || _p.OnScreen(q, 20))
            )
                DrawLine(p, q, color.Lightened(0.25f) with { A = 0.75f }, 2.2f, true);
        Ring(Seen(jet), jet.Def.Radius * 1.4f, color with { A = 0.9f }, 1.6f);
    }

    /// <summary>Place of the shield on the screen; the mouse uses the same place.</summary>
    private bool ShieldAt(SecuredArea a, out Vector2 at) => _p.To(On(a.Pos, 6), out at) && _p.OnScreen(at, 30);

    /// <summary>A shield like on a coat of arms, light on the left and dark on the right, with a star.</summary>
    private void Shield(Vector2 c, float r, Color color, bool chosen)
    {
        Vector2[] Shape(float k) => [.. ShieldLine.Select(p => c + p * r * k)];
        DrawColoredPolygon(Shape(1.18f), chosen ? Colors.White : new Color(0.01f, 0.02f, 0.03f, 0.85f));
        DrawColoredPolygon(Shape(1.04f), new Color(0.02f, 0.04f, 0.07f));
        DrawColoredPolygon(Shape(0.9f), color.Darkened(0.42f));
        DrawColoredPolygon([.. ShieldLine.Where(p => p.X <= 0).Select(p => c + p * r * 0.9f)], color.Darkened(0.12f));
        var star = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.Pi / 5 - Mathf.Pi / 2,
                k = i % 2 == 0 ? 0.42f : 0.17f;
            star[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * k - new Vector2(0, r * 0.08f);
        }
        DrawColoredPolygon(star, Colors.White);
    }

    private static readonly Vector2[] ShieldLine =
    [
        new(0, -1),
        new(0.42f, -0.86f),
        new(0.86f, -0.8f),
        new(0.86f, -0.05f),
        new(0.7f, 0.42f),
        new(0.38f, 0.78f),
        new(0, 1),
        new(-0.38f, 0.78f),
        new(-0.7f, 0.42f),
        new(-0.86f, -0.05f),
        new(-0.86f, -0.8f),
        new(-0.42f, -0.86f),
    ];

    private void HarbourSign(Vector2 c, float r)
    {
        DrawCircle(c, r * 1.35f, new Color(0.02f, 0.05f, 0.08f, 0.8f));
        DrawArc(c, r * 1.35f, 0, Mathf.Tau, 28, AreaColor, 2, true);
        DrawArc(c - new Vector2(0, r * 0.66f), r * 0.2f, 0, Mathf.Tau, 14, Colors.White, 2.4f, true);
        DrawLine(c - new Vector2(0, r * 0.46f), c + new Vector2(0, r * 0.8f), Colors.White, 2.8f, true);
        DrawLine(c + new Vector2(-r * 0.4f, -r * 0.2f), c + new Vector2(r * 0.4f, -r * 0.2f), Colors.White, 2.8f, true);
        DrawArc(c + new Vector2(0, r * 0.1f), r * 0.7f, 0.25f, Mathf.Pi - 0.25f, 18, Colors.White, 2.8f, true);
    }

    private string SecureHint()
    {
        if (_c.Circle is { Radius: > 0 } circle && _c.Drawing)
            return $"Let go to secure {circle.Radius:0} m around the shield";
        return _c.Area != 0 ? "Click the new place, or draw a circle of another size"
            : _c.Mine ? "Click, or press and draw a circle: your units protect everything inside"
            : "Click, or press and draw a circle: free units nearby will protect it";
    }
}
