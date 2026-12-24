using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

public enum GoalKind
{
    Take,
    Attack,
    Protect,
}

/// <summary>Something worth doing right now, in plain words, with the place where it happens.</summary>
public sealed record Goal(GoalKind Kind, string Text, string Why, V2 Pos, float Weight, bool Alarm = false, int Entity = 0);

/// <summary>Works out what the player should take, attack and protect. The list, the markers on the battlefield and the radar all use it.</summary>
public sealed class Goals(BattleScene s)
{
    public List<Goal> All { get; private set; } = [];
    private double _next;

    public static Color ColorOf(GoalKind k) =>
        k switch
        {
            GoalKind.Take => new Color("#ffd257"),
            GoalKind.Attack => new Color("#ff6a52"),
            _ => new Color("#6fb8ff"),
        };

    public static string NameOf(GoalKind k) =>
        k switch
        {
            GoalKind.Take => "TAKE",
            GoalKind.Attack => "ATTACK",
            _ => "PROTECT",
        };

    public void Update(double delta)
    {
        if ((_next -= delta) > 0)
            return;
        _next = 0.8;
        var found = new List<Goal>();
        Take(found);
        Attack(found);
        Protect(found);
        All =
        [
            .. found
                .GroupBy(g => g.Kind)
                .OrderBy(g => g.Key)
                .SelectMany(g => g.OrderByDescending(x => x.Weight + (x.Alarm ? 50 : 0)).Take(g.Key == GoalKind.Protect ? 3 : 2)),
        ];
    }

    private World W => s.World;
    private Player P => s.Player;

    private static string PerMinute(float v) => $"+${(int)(v / 5) * 5} a minute";

    private float Near(V2 at) => 10 * (1 - Math.Clamp(V2.Distance(at, P.Home) / MathF.Max(W.Map.SizeX, W.Map.SizeY), 0, 1));

    private void Take(List<Goal> to)
    {
        if (W.Economy.Route is { } route && route.Owner != P.Id && (route.Owner < 0 || W.Players[route.Owner].Team != P.Team))
        {
            bool blocked = route.Owner >= 0;
            to.Add(
                new Goal(
                    GoalKind.Take,
                    $"{route.Name}: {PerMinute(W.Economy.RouteGain(P))}",
                    blocked
                        ? $"{W.Players[route.Owner].Name} holds {route.Name} and blocks our trade. Drive them out and keep troops inside the circle."
                        : "Nobody holds the trade route yet. Send a few troops into the circle and keep them there.",
                    route.Pos,
                    blocked ? 90 : 80,
                    blocked
                )
            );
        }
        foreach (var z in W.Map.Zones.Where(z => z.IsCity && z.Owner != P.Id && (z.Owner < 0 || W.Players[z.Owner].Team != P.Team)))
            to.Add(
                new Goal(
                    GoalKind.Take,
                    $"{z.Name}: {PerMinute(W.Economy.CityGain(P, z))}",
                    "A city pays taxes to whoever holds it. Send soldiers or vehicles into the circle.",
                    z.Pos,
                    55 + Near(z.Pos) * 2
                )
            );
        float oil = W.Economy.OilGain(P);
        if (oil > 0)
            foreach (var at in W.Map.OilWells)
                if (W.Production.WellAt(at) is { } well && W.Tick >= well.BurningUntil)
                    to.Add(
                        new Goal(
                            GoalKind.Take,
                            $"Oil well: {PerMinute(oil)}",
                            "A free oil well. Build an oil pump on it (Economy section).",
                            at,
                            56 + Near(at) * 2.2f,
                            false,
                            well.Id
                        )
                    );
    }

    private void Attack(List<Goal> to)
    {
        var known = Targets.Known(s);
        foreach (var t in known.Where(t => t.Def.Super != null))
        {
            float charge = W.Get(t.Entity) is { Super: { } sup } && t.Live ? sup.Charge : -1;
            float left = charge < 0 ? 0 : (1 - charge) * t.Def.Super!.ChargeSeconds / MathF.Max(0.1f, W.Players[t.Owner].Bonus("strategic.charge"));
            to.Add(
                new Goal(
                    GoalKind.Attack,
                    charge >= 1 ? $"{t.Def.Name}: ready to launch!"
                        : charge >= 0 ? $"{t.Def.Name}: ready in {Look.Clock(left)}"
                        : t.Def.Name,
                    "Their most dangerous weapon. Destroy it before it is ready: a Deep Strike or many bombs at once.",
                    t.Pos,
                    100,
                    charge > 0.75f,
                    t.Entity
                )
            );
        }
        var convoy = W.Entities.Where(e => e.Alive && e.Convoy != null && W.Hostile(P.Id, e.Owner) && s.Units.Shown(e)).ToList();
        if (convoy.Count > 0)
            to.Add(
                new Goal(
                    GoalKind.Attack,
                    $"Trade convoy: you get ${(int)(convoy.Sum(e => e.Convoy!.Value) * W.Data.Rules.ConvoyLoot)}",
                    "Destroy the lorries of the enemy. Half of the goods are yours.",
                    convoy[0].Pos,
                    78,
                    false,
                    convoy[0].Id
                )
            );
        if (known.FirstOrDefault(t => t.Def.Role is Role.Power or Role.Reactor) is { Def: not null } plant)
            to.Add(
                new Goal(
                    GoalKind.Attack,
                    plant.Def.Name,
                    "Without electricity their radar, air defence and silos switch off.",
                    plant.Pos,
                    60,
                    false,
                    plant.Entity
                )
            );
        if (known.FirstOrDefault(t => t.Def.Role == Role.Derrick) is { Def: not null } pump)
            to.Add(
                new Goal(
                    GoalKind.Attack,
                    "Oil pump: hit their income",
                    "Every pump you destroy costs them money. The well burns for a while.",
                    pump.Pos,
                    52,
                    false,
                    pump.Entity
                )
            );
        if (known.FirstOrDefault(t => t.Def.Role == Role.Airbase) is { Def: not null } field)
            to.Add(
                new Goal(GoalKind.Attack, "Air base: ground their jets", "Without an air base their jets cannot rearm.", field.Pos, 50, false, field.Entity)
            );
        if (known.Count == 0)
            to.Add(
                new Goal(
                    GoalKind.Attack,
                    "Find the enemy base first",
                    "Send a drone or a jet across the map, build a Radar Station, or use an Intelligence operation.",
                    default,
                    40
                )
            );
    }

    private void Protect(List<Goal> to)
    {
        var mine = W.Of(P.Id).ToList();
        bool Hit(Entity e) => W.Tick - e.LastHitTick < 100;
        var convoy = mine.Where(e => e.Convoy != null).ToList();
        if (convoy.Count > 0)
            to.Add(
                new Goal(
                    GoalKind.Protect,
                    $"Trade convoy: ${(int)convoy.Sum(e => e.Convoy!.Value)}",
                    "Our lorries carry goods to the trade route and bring the money home. Guard the road.",
                    convoy[0].Pos,
                    72,
                    convoy.Any(Hit),
                    convoy[0].Id
                )
            );
        if (W.Economy.Route is { } route && route.Owner == P.Id)
            to.Add(
                new Goal(
                    GoalKind.Protect,
                    $"{route.Name}: {PerMinute(W.Economy.RouteGain(P))}",
                    "We hold the trade route. Without troops inside the circle the enemy takes it.",
                    route.Pos,
                    68,
                    route.Contested || route.Progress > 0
                )
            );
        foreach (var e in mine.Where(e => e.Super != null))
            to.Add(new Goal(GoalKind.Protect, e.Def.Name, "Every enemy bomber looks for it. Keep air defence close.", e.Pos, 58, Hit(e), e.Id));
        var plants = mine.Where(e => e.Site == null && e.Def.Role is Role.Power or Role.Reactor).ToList();
        if (plants.Count > 0 && P.PowerUsed > 0)
        {
            var worst = plants.FirstOrDefault(Hit) ?? plants.OrderByDescending(e => e.Def.Power).First();
            bool tight = P.PowerMade - worst.Def.Power < P.PowerUsed;
            if (tight || Hit(worst))
                to.Add(
                    new Goal(
                        GoalKind.Protect,
                        P.PowerShare < 1 ? "Electricity: we need more" : "Electricity: no reserve",
                        "If we lose one more power station, everything slows down or goes dark. Build another one.",
                        worst.Pos,
                        62,
                        P.PowerShare < 1 || Hit(worst),
                        worst.Id
                    )
                );
        }
        var pumps = mine.Where(e => e.Def.Role == Role.Derrick && e.Site == null).ToList();
        if (pumps.Count > 0)
        {
            var at = pumps.FirstOrDefault(Hit) ?? pumps[0];
            to.Add(
                new Goal(
                    GoalKind.Protect,
                    $"{pumps.Count} oil {(pumps.Count == 1 ? "pump" : "pumps")}: {PerMinute(P.Income.Oil)}",
                    "Oil pays steadily as long as the pumps stand.",
                    at.Pos,
                    48,
                    Hit(at),
                    at.Id
                )
            );
        }
        foreach (var z in W.Map.Zones.Where(z => z.IsCity && z.Owner == P.Id))
            to.Add(
                new Goal(
                    GoalKind.Protect,
                    $"{z.Name}: {PerMinute(W.Economy.CityGain(P, z))}",
                    "This city pays taxes to us. Keep a few troops in it.",
                    z.Pos,
                    45,
                    z.Contested || z.Progress > 0
                )
            );
    }
}

/// <summary>The list of objectives in the upper left corner. A click shows the place.</summary>
public partial class GoalList : PanelContainer
{
    private BattleScene _s = null!;
    private Goals _goals = null!;
    private Minimap _map = null!;
    private VBoxContainer _rows = null!;
    private Label _title = null!;
    private bool _open = true;
    private string _shown = "";

    public void Setup(BattleScene scene, Goals goals, Minimap map)
    {
        (_s, _goals, _map) = (scene, goals, map);
        MouseFilter = MouseFilterEnum.Stop;
        var style = Look.Box(new Color(0.02f, 0.035f, 0.05f, 0.74f), null, 1, 3, 10);
        style.BorderColor = Look.Accent;
        style.BorderWidthLeft = 3;
        AddThemeStyleboxOverride("panel", style);
        CustomMinimumSize = new Vector2(330, 0);
        SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var all = Look.Column(3);
        AddChild(all);
        all.AddChild(_title = Look.Label("", 13, Look.Accent, true));
        all.AddChild(_rows = Look.Column(1));
        GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } m && m.Position.Y < 26)
            {
                _open = !_open;
                _shown = "";
                _s.Audio.Ui("click", -8);
            }
        };
        TooltipText = "Click the title to fold the list away.";
    }

    public override void _Process(double delta)
    {
        _goals.Update(delta);
        string now = _open + string.Join("|", _goals.All.Select(g => g.Kind + g.Text + g.Alarm));
        if (now == _shown)
            return;
        _shown = now;
        _title.Text = (_open ? "▾  " : "▸  ") + "OBJECTIVES";
        _rows.Visible = _open;
        if (!_open)
        {
            ResetSize();
            return;
        }
        _rows.Empty();
        foreach (var g in _goals.All)
        {
            var row = new Button
            {
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 24),
                TooltipText = g.Why,
                ClipText = true,
                Alignment = HorizontalAlignment.Left,
            };
            foreach (string state in new[] { "normal", "hover", "pressed" })
                row.AddThemeStyleboxOverride(
                    state,
                    new StyleBoxFlat
                    {
                        BgColor = new Color(
                            Goals.ColorOf(g.Kind),
                            state == "hover" ? 0.2f
                                : g.Alarm ? 0.13f
                                : 0
                        ),
                    }
                );
            var line = Look.Row(7);
            row.AddChild(line);
            line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            line.AddChild(new GoalIcon { Kind = g.Kind, CustomMinimumSize = new Vector2(22, 22) });
            var kind = Look.Label(Goals.NameOf(g.Kind), 11, Goals.ColorOf(g.Kind), true);
            kind.CustomMinimumSize = new Vector2(54, 0);
            line.AddChild(kind);
            var text = Look.Label(g.Text, 14, g.Alarm ? Goals.ColorOf(g.Kind).Lightened(0.4f) : Look.Text, g.Alarm);
            text.ClipText = true;
            line.AddChild(text.Grow());
            row.Pressed += () =>
            {
                if (g.Pos == default)
                    return;
                _s.Audio.Ui("click", -6);
                _s.Rig.JumpTo(_s.World.Get(g.Entity)?.Pos ?? g.Pos, false);
                _map.Ping(g.Pos, Goals.ColorOf(g.Kind));
            };
            _rows.AddChild(row);
        }
        ResetSize();
    }
}

/// <summary>Flag, crosshair or shield. Also used by the markers on the battlefield.</summary>
public partial class GoalIcon : Control
{
    public GoalKind Kind;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw() => Paint(this, Size / 2, 8, Kind);

    public static void Paint(CanvasItem on, Vector2 c, float r, GoalKind kind)
    {
        var color = Goals.ColorOf(kind);
        switch (kind)
        {
            case GoalKind.Take:
                on.DrawLine(c + new Vector2(-r * 0.6f, -r), c + new Vector2(-r * 0.6f, r), color, 2, true);
                on.DrawColoredPolygon([c + new Vector2(-r * 0.6f, -r), c + new Vector2(r, -r * 0.55f), c + new Vector2(-r * 0.6f, r * 0.05f)], color);
                break;
            case GoalKind.Attack:
                on.DrawArc(c, r * 0.72f, 0, Mathf.Tau, 24, color, 2, true);
                foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
                    on.DrawLine(c + d * r * 0.4f, c + d * r * 1.15f, color, 2, true);
                break;
            default:
                on.DrawColoredPolygon(
                    [
                        c + new Vector2(-r * 0.8f, -r * 0.8f),
                        c + new Vector2(0, -r),
                        c + new Vector2(r * 0.8f, -r * 0.8f),
                        c + new Vector2(r * 0.7f, r * 0.25f),
                        c + new Vector2(0, r),
                        c + new Vector2(-r * 0.7f, r * 0.25f),
                    ],
                    color.Darkened(0.35f)
                );
                on.DrawPolyline(
                    [
                        c + new Vector2(-r * 0.8f, -r * 0.8f),
                        c + new Vector2(0, -r),
                        c + new Vector2(r * 0.8f, -r * 0.8f),
                        c + new Vector2(r * 0.7f, r * 0.25f),
                        c + new Vector2(0, r),
                        c + new Vector2(-r * 0.7f, r * 0.25f),
                        c + new Vector2(-r * 0.8f, -r * 0.8f),
                    ],
                    color,
                    1.6f,
                    true
                );
                break;
        }
    }
}
