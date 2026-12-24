using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>The strike planner: what kind of strike, which aircraft from which base, which target. A click on the map launches it.</summary>
public partial class StrikePanel : PanelContainer
{
    private const int Wide = 408;
    private BattleScene _s = null!;
    private Commander _c = null!;
    private VBoxContainer _carriers = null!,
        _targets = null!;
    private Label _title = null!,
        _text = null!,
        _how = null!,
        _best = null!,
        _who = null!;
    private Button _launch = null!;
    private TextureRect _photo = null!;
    private string _shown = "",
        _listed = "",
        _able = "";
    private double _wait;

    public void Setup(BattleScene scene, Commander commander)
    {
        (_s, _c) = (scene, commander);
        AddThemeStyleboxOverride("panel", Look.Box(Look.Back, Look.Of(Section.Offence).Darkened(0.35f), 1, 4, 12));
        CustomMinimumSize = new Vector2(Wide + 26, 0);
        Visible = false;
        var all = Look.Column(6);
        AddChild(all);
        var head = Look.Row(12);
        var frame = Look.Framed(null, 132, 84, Look.Of(Section.Offence).Darkened(0.2f));
        _photo = (TextureRect)frame.GetChild(0);
        head.AddChild(frame);
        var words = Look.Column(1).Grow();
        words.AddChild(Look.Label("STRIKE PLANNER", 12, Look.Of(Section.Offence), true));
        words.AddChild(_title = Look.Paragraph("", 20, Wide - 200));
        _title.AddThemeFontOverride("font", Look.Bold);
        words.AddChild(_best = Look.Paragraph("", 13, Wide - 200, Look.Good));
        head.AddChild(words);
        var close = Look.Button("✕", _c.Cancel, 16);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        head.AddChild(close);
        all.AddChild(head);
        all.AddChild(_text = Look.Paragraph("", 13, Wide, Look.Dim));
        all.AddChild(_who = Look.Label("1.  WHO FLIES", 13, Look.Accent, true));
        all.AddChild(_carriers = Look.Column(4));
        all.AddChild(Look.Label("2.  CLICK THE TARGET", 13, Look.Accent, true));
        all.AddChild(_how = Look.Paragraph("", 14, Wide));
        all.AddChild(_targets = Look.Column(3));
        all.AddChild(_launch = Look.Button("LAUNCH   (Enter)", _c.LaunchStrike, 19, new Color("#ff5a3c")));
    }

    public override void _Process(double delta)
    {
        Visible = _c.Tool == Tool.Strike && _c.Plan.Strike != null;
        if (!Visible)
        {
            _shown = _listed = _able = "";
            return;
        }
        if ((_wait -= delta) > 0 && _shown == _c.Plan.Strike!.Id)
            return;
        _wait = 0.15;
        var plan = _c.Plan;
        var d = plan.Strike!;
        if (_shown != d.Id)
        {
            _shown = d.Id;
            _title.Text = d.Name;
            _text.Text = d.Description;
            _best.Text = "Best against: " + char.ToLowerInvariant(d.BestAgainst[0]) + d.BestAgainst[1..];
            _photo.Texture = Look.Photo(d.Id, _s.Player.Country);
        }
        _who.Visible = _carriers.Visible = plan.Only == 0;
        if (plan.Only == 0)
            Carriers(plan, d);
        Suggestions(plan, d);
        string why = plan.WhyNot();
        _how.Text =
            _c.LineStart != null ? "Now click where the bomb run ends."
            : d.Pattern == StrikePattern.Line ? "Click where the bomb run starts, then where it ends."
            : "Click anywhere on the map and it is on its way. Shift: plan another one afterwards.";
        _launch.Visible = plan.HasTarget || why != "" && !why.StartsWith("Click");
        _launch.Disabled = why != "";
        _launch.Text = why == "" ? "LAUNCH" + (plan.Price > 0 ? $"  ·  {Look.Money(plan.Price)}" : "") + "   (Enter)" : why;
        _launch.AddThemeFontSizeOverride("font_size", why == "" ? 19 : 14);
        ResetSize();
    }

    /// <summary>One line per base and aircraft type.</summary>
    private void Carriers(StrikePlan plan, StrikeDef d)
    {
        var groups = plan
            .Able.GroupBy(e => (Unit: e.Def.Id, Base: e.Air?.BaseId ?? 0))
            .OrderBy(g => g.Key.Base)
            .ThenBy(g => StrategicSystem.PriceOf(g.First().Def, d))
            .ToList();
        string now = string.Join("|", groups.Select(g => $"{g.Key}{g.Count()}{g.Count(e => plan.Chosen.Contains(e.Id))}"));
        if (now == _able && _carriers.GetChildCount() > 0)
            return;
        _able = now;
        int bases = 0;
        var names = new Dictionary<int, string>();
        foreach (var b in _s.World.Of(_s.Me).Where(b => b.Slots != null))
            names[b.Id] = b.Def.IsNaval ? _s.Player.NameOf(b.Def) : $"Air base {++bases}";
        _carriers.Empty();
        if (groups.Count == 0)
            _carriers.AddChild(
                Look.Paragraph(
                    d.Method == StrikeMethod.Silo ? "The missile is still being loaded."
                        : d.Method == StrikeMethod.Launcher ? "No launcher is loaded."
                        : "Nothing is ready. Aircraft must stand rearmed at their base.",
                    14,
                    Wide,
                    Look.Bad
                )
            );
        foreach (var g in groups.Take(5))
        {
            var row = Look.Row(8);
            row.AddChild(Look.Framed(Look.Photo(g.Key.Unit, _s.Player.Country), 69, 42, Look.Edge));
            var text = Look.Column(0).Grow();
            var name = Look.Label(_s.Player.NameOf(g.First().Def), 15, null, true);
            name.ClipText = true;
            text.AddChild(name.Grow());
            string home =
                names.TryGetValue(g.Key.Base, out var place) ? place
                : d.Method == StrikeMethod.Silo ? "Loaded"
                : "In the field";
            int rounds = StrategicSystem.RoundsOf(g.First().Def, d),
                price = StrategicSystem.PriceOf(g.First().Def, d);
            text.AddChild(Look.Label($"{home}  ·  {rounds} x" + (price > 0 ? $"  ·  ${price}" : ""), 13, Look.Dim));
            row.AddChild(text);
            int chosen = g.Count(e => plan.Chosen.Contains(e.Id));
            row.AddChild(
                Look.Button(
                    "−",
                    () =>
                    {
                        plan.Add(g.Key.Unit, g.Key.Base, -1);
                        _wait = 0;
                    },
                    17
                )
            );
            var n = Look.Label($"{chosen} / {g.Count()}", 18, chosen > 0 ? Look.Good : Look.Dim, true, HorizontalAlignment.Center);
            n.CustomMinimumSize = new Vector2(54, 0);
            row.AddChild(n);
            row.AddChild(
                Look.Button(
                    "+",
                    () =>
                    {
                        plan.Add(g.Key.Unit, g.Key.Base, 1);
                        _wait = 0;
                    },
                    17
                )
            );
            _carriers.AddChild(row);
        }
    }

    /// <summary>The best targets our intelligence knows. A click shows the place and aims there, LAUNCH does the rest.</summary>
    private void Suggestions(StrikePlan plan, StrikeDef d)
    {
        bool sea = d.Id == "sea";
        var known = sea ? [] : Targets.Known(_s).Take(5).ToList();
        string now = string.Join("|", known.Select(t => t.Entity)) + ">" + plan.Target;
        if (now == _listed && _targets.GetChildCount() > 0)
            return;
        _listed = now;
        _targets.Empty();
        if (sea)
            return;
        if (known.Count == 0)
        {
            _targets.AddChild(
                Look.Paragraph("We do not know the enemy base yet. A drone, a radar station, spies or satellites will show targets here.", 13, Wide, Look.Warn)
            );
            return;
        }
        _targets.AddChild(Look.Label("Best targets we know:", 13, Look.Dim));
        foreach (var t in known)
        {
            bool aimed = plan.HasTarget && plan.Target == t.Entity;
            var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
            foreach (string state in new[] { "normal", "hover", "pressed" })
                b.AddThemeStyleboxOverride(
                    state,
                    Look.Box(
                        new Color(
                            Look.Bad,
                            aimed ? 0.26f
                                : state == "hover" ? 0.18f
                                : 0.06f
                        ),
                        null,
                        1,
                        2,
                        4
                    )
                );
            var row = Look.Row(8);
            b.AddChild(row);
            row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var small = Look.Picture(Look.Photo(t.Def.Id, _s.World.Players[t.Owner].Country), 48, 32, true);
            small.ClipContents = true;
            row.AddChild(small);
            row.AddChild(Look.Label(_s.World.Players[t.Owner].NameOf(t.Def), 14, null, true).Grow());
            row.AddChild(Look.Label(t.Live ? "seen now  " : "seen before  ", 12, t.Live ? Look.Good : Look.Dim));
            b.Pressed += () =>
            {
                _s.Audio.Ui("select", -6);
                _s.Rig.JumpTo(t.Pos, false);
                if (d.Pattern == StrikePattern.Line)
                {
                    var dir = System.Numerics.Vector2.Normalize(t.Pos - _s.Player.Home) * plan.Row / 2;
                    plan.Aim(t.Pos - dir, t.Pos + dir, 0);
                }
                else
                    plan.Aim(t.Pos, null, t.Entity);
                _wait = 0;
            };
            _targets.AddChild(b);
        }
    }
}
