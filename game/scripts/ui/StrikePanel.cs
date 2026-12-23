using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>The strike planner: what kind of strike, which aircraft from which base, which target.</summary>
public partial class StrikePanel : PanelContainer
{
    private BattleScene _s = null!;
    private Commander _c = null!;
    private VBoxContainer _carriers = null!;
    private Label _title = null!, _text = null!, _target = null!, _best = null!;
    private Button _launch = null!;
    private TextureRect _icon = null!;
    private string _shown = "";
    private double _wait;

    public void Setup(BattleScene scene, Commander commander)
    {
        _s = scene;
        _c = commander;
        AddThemeStyleboxOverride("panel", Look.Box(Look.Back, Look.Of(Section.Offence).Darkened(0.35f), 1, 4, 14));
        CustomMinimumSize = new Vector2(430, 0);
        Visible = false;
        var all = Look.Column(8);
        AddChild(all);
        var head = Look.Row(12);
        head.AddChild(_icon = Look.Picture(null, 76, 57));
        var words = Look.Column(2).Grow();
        words.AddChild(Look.Label("STRIKE PLANNER", 13, Look.Of(Section.Offence), true));
        words.AddChild(_title = Look.Label("", 22, null, true));
        head.AddChild(words);
        head.AddChild(Look.Button("✕", _c.Cancel, 16));
        all.AddChild(head);
        all.AddChild(_text = Look.Paragraph("", 14, 400, Look.Dim));
        all.AddChild(_best = Look.Paragraph("", 14, 400, Look.Text));
        all.AddChild(Look.Label("1.  WHO FLIES", 13, Look.Accent, true));
        all.AddChild(_carriers = Look.Column(4));
        all.AddChild(Look.Label("2.  TARGET", 13, Look.Accent, true));
        all.AddChild(_target = Look.Paragraph("", 15, 400));
        all.AddChild(_launch = Look.Button("LAUNCH   (Enter)", _c.LaunchStrike, 20, new Color("#ff5a3c")));
    }

    public override void _Process(double delta)
    {
        Visible = _c.Tool == Tool.Strike && _c.Plan.Strike != null;
        if (!Visible) { _shown = ""; return; }
        if ((_wait -= delta) > 0 && _shown == _c.Plan.Strike!.Id) return;
        _wait = 0.15;
        var plan = _c.Plan;
        var d = plan.Strike!;
        if (_shown != d.Id) { _shown = d.Id; _title.Text = d.Name; _text.Text = d.Description; _best.Text = "Best against: " + d.BestAgainst; _icon.Texture = Look.Icon("glyph_" + d.Id); }

        // one line per base and aircraft type
        var able = plan.Able;
        var groups = able.GroupBy(e => (Unit: e.Def.Id, Base: e.Air?.BaseId ?? 0)).OrderBy(g => g.Key.Base).ToList();
        int bases = 0;
        var names = new Dictionary<int, string>();
        foreach (var b in _s.World.Of(_s.Me).Where(b => b.Slots != null)) names[b.Id] = b.Def.IsNaval ? _s.Player.NameOf(b.Def) : $"Air Base {++bases}";
        _carriers.Empty();
        if (groups.Count == 0) _carriers.AddChild(Look.Paragraph(d.Method == StrikeMethod.Silo ? "The silo is still charging." : "Nothing is ready. Aircraft must stand rearmed at their base.", 15, 400, Look.Bad));
        foreach (var g in groups.Take(6))
        {
            var row = Look.Row(8);
            row.AddChild(Look.Picture(Look.Icon(g.Key.Unit), 60, 45));
            var text = Look.Column(0).Grow();
            text.AddChild(Look.Label(_s.Player.NameOf(g.First().Def), 15, null, true));
            text.AddChild(Look.Label(names.TryGetValue(g.Key.Base, out var home) ? home : d.Method == StrikeMethod.Silo ? "Charged" : "In the field", 13, Look.Dim));
            row.AddChild(text);
            int chosen = g.Count(e => plan.Chosen.Contains(e.Id));
            row.AddChild(Look.Button("−", () => { plan.Add(g.Key.Unit, g.Key.Base, -1); _wait = 0; }, 18));
            var n = Look.Label($"{chosen} / {g.Count()}", 18, chosen > 0 ? Look.Good : Look.Dim, true, HorizontalAlignment.Center);
            n.CustomMinimumSize = new Vector2(58, 0);
            row.AddChild(n);
            row.AddChild(Look.Button("+", () => { plan.Add(g.Key.Unit, g.Key.Base, 1); _wait = 0; }, 18));
            _carriers.AddChild(row);
        }
        string why = plan.WhyNot();
        var victim = _s.World.Get(plan.Target);
        _target.Text = !plan.HasTarget ? d.Pattern == StrikePattern.Line ? "Click where the run starts, then where it ends." : "Click anywhere on the map. You can use the radar to move there, or the satellite view (Tab)."
            : victim != null && _s.Units.Shown(victim) ? $"{_s.World.Players[victim.Owner].NameOf(victim.Def)} ({_s.World.Players[victim.Owner].Name})" : $"Position N {plan.Pos.Y:0000}  E {plan.Pos.X:0000}";
        _target.AddThemeColorOverride("font_color", plan.HasTarget ? Look.Good : Look.Warn);
        _launch.Disabled = why != "";
        _launch.Text = why == "" ? "LAUNCH   (Enter)" : why;
        _launch.AddThemeFontSizeOverride("font_size", why == "" ? 20 : 15);
    }
}
