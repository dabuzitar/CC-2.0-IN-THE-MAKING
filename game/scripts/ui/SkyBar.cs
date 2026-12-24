using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>
/// The two satellite buttons above the radar: the live view from orbit, and the scan that shows every enemy for a while.
/// When something is missing for them, the same click researches or builds it.
/// </summary>
public partial class SkyBar : HBoxContainer
{
    public const string Scan = "discovery_scan";
    private BattleScene _s = null!;
    private Commander _c = null!;
    private SkyButton _view = null!,
        _scan = null!;
    private double _wait;
    private World W => _s.World;
    private Player P => _s.Player;

    public void Setup(BattleScene scene, Commander commander)
    {
        (_s, _c) = (scene, commander);
        AddThemeConstantOverride("separation", 6);
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(
            _view = new SkyButton
            {
                Icon = Look.Icon("glyph_satellite"),
                Title = "SATELLITE VIEW",
                Clicked = View,
                TooltipText = "The whole map from orbit. With a working Space Centre you see every enemy base, unit and city live. (Tab)",
            }.Grow(true, true)
        );
        AddChild(
            _scan = new SkyButton
            {
                Icon = Look.Icon("glyph_discover") ?? Look.Icon("glyph_reveal"),
                Title = "FIND ENEMIES",
                Clicked = Find,
                TooltipText = "Shows every enemy on the whole map for 20 seconds. Again every 60 seconds. (F)",
            }.Grow(true, true)
        );
    }

    private void View()
    {
        if (!_s.SatelliteView && !_s.SeeAll && !W.Owns(P.Id, Role.SatelliteUplink) && Shortcut.Take(_s, _c, Centre))
            return;
        _s.SetSatellite(!_s.SatelliteView);
    }

    private string Centre => W.FindDef(P, Role.SatelliteUplink)?.Id ?? "";

    public void Find()
    {
        if (!W.Data.Operations.TryGetValue(Scan, out var o))
            return;
        string why = W.Strategic.WhyNot(P, o);
        if (why == "")
        {
            _c.StartOperation(o);
            Look.Sounds?.Invoke("launch_order");
        }
        else if (!Shortcut.Take(_s, _c, Scan))
            W.Notice(P.Id, "not_available", P.Home, why);
    }

    public override void _Process(double delta)
    {
        if ((_wait -= delta) > 0)
            return;
        _wait = 0.1;
        bool centre = W.Owns(P.Id, Role.SatelliteUplink),
            works = W.Vision.SatellitesWork(P.Id);
        _view.Show(
            _s.SatelliteView ? "Click to return"
                : works ? "Live  (Tab)"
                : centre
                    ? P.Blackout ? "No electricity"
                        : "Blinded by the enemy"
                : Missing(Centre, "Needs a Space Centre"),
            works ? 1 : -1,
            works,
            _s.SatelliteView
        );
        if (!W.Data.Operations.TryGetValue(Scan, out var o) || !W.Allowed(o.Group))
        {
            _scan.Visible = false;
            return;
        }
        string why = W.Strategic.WhyNot(P, o);
        int left = P.OperationReadyAt.GetValueOrDefault(o.Id) - W.Tick,
            shown = P.ScanUntil - W.Tick;
        _scan.Show(
            shown > 0 ? $"All shown: {shown / World.TicksPerSecond + 1} s"
                : why == "" ? "Ready: click"
                : left > 0 ? $"Again in {left / World.TicksPerSecond + 1} s"
                : Missing(Scan, why),
            left > 0 ? 1 - left / (W.Strategic.CooldownOf(P, o) * World.TicksPerSecond)
                : why == "" ? 1
                : -1,
            why == "",
            shown > 0
        );
    }

    /// <summary>What is missing, short enough for the button.</summary>
    private string Missing(string id, string why)
    {
        if (id != "" && P.Knows(W.Data, id) is false && W.Data.LockedBy.GetValueOrDefault(id) is { } u)
            return P.Researching == u.Id ? $"Research: {(int)(P.ResearchProgress * 100)}%"
                : ProductionSystem.Ordered(P, u.Id) ? "Research is ordered"
                : W.Owns(P.Id, Role.Research) ? $"Research it: ${W.Production.Chain(P, u).Sum(x => x.Cost)}"
                : "Needs research";
        if (W.Of(P.Id).FirstOrDefault(e => e.Def.Role == Role.SatelliteUplink && e.Site != null) is { } site)
            return $"Being built: {(int)(site.Site!.Progress * 100)}%";
        return why;
    }
}

/// <summary>Icon, name, state and a thin clock below.</summary>
public partial class SkyButton : Control
{
    public Texture2D? Icon;
    public string Title = "";
    public Action? Clicked;
    private string _state = "";
    private float _charge = -1;
    private bool _ready,
        _on,
        _over,
        _down;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => Over(true);
        MouseExited += () => Over(false);
    }

    private void Over(bool over)
    {
        (_over, _down) = (over, false);
        QueueRedraw();
    }

    public void Show(string state, float charge, bool ready, bool on)
    {
        if (state == _state && MathF.Abs(charge - _charge) < 0.004f && ready == _ready && on == _on)
            return;
        (_state, _charge, _ready, _on) = (state, charge, ready, on);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } m)
            return;
        AcceptEvent();
        if (!m.Pressed && _down)
            Clicked?.Invoke();
        _down = m.Pressed;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        var all = new Rect2(Vector2.Zero, s);
        var tint = Look.Of(Section.Satellite);
        DrawRect(all, Look.Back);
        if (_on || _over || _down)
            DrawRect(
                all,
                new Color(
                    tint,
                    _on ? 0.32f
                        : _down ? 0.26f
                        : 0.14f
                )
            );
        if (Icon != null)
        {
            Vector2 t = Icon.GetSize();
            float k = MathF.Min(30 / t.X, 30 / t.Y);
            DrawTextureRect(Icon, new Rect2(new Vector2(18, s.Y / 2 - 1) - t * k / 2, t * k), false, _ready || _on ? Colors.White : new Color(1, 1, 1, 0.55f));
        }
        DrawString(Look.Bold, new Vector2(36, 18), Title, HorizontalAlignment.Left, s.X - 38, 12, _ready || _on ? Look.Text : Look.Dim);
        int size = 12;
        while (size > 10 && Look.Font.GetStringSize(_state, HorizontalAlignment.Left, -1, size).X > s.X - 40)
            size--;
        DrawString(
            Look.Font,
            new Vector2(36, 34),
            _state,
            HorizontalAlignment.Left,
            s.X - 38,
            size,
            _ready ? Look.Good
                : _on ? Look.Accent
                : Look.Dim
        );
        if (_charge >= 0)
        {
            DrawRect(new Rect2(0, s.Y - 4, s.X, 4), new Color(0, 0, 0, 0.6f));
            DrawRect(new Rect2(0, s.Y - 4, s.X * Math.Clamp(_charge, 0, 1), 4), _ready ? Look.Good : tint);
        }
        DrawRect(all.Grow(-0.5f), _ready || _on || _over ? tint : Look.Edge, false, _on ? 2 : 1);
    }
}
