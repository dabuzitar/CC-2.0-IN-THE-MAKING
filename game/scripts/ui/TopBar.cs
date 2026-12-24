using System;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>Money, electricity, world opinion, units, rank and time along the upper edge.</summary>
public partial class TopBar : PanelContainer
{
    private BattleScene _s = null!;
    private Label _money = null!,
        _income = null!,
        _power = null!,
        _opinion = null!,
        _units = null!,
        _clock = null!,
        _speed = null!,
        _rate = null!;
    private ProgressBar _powerBar = null!;
    private RankBadge _rank = null!;
    private float _moneyShown;
    private double _wait;

    public void Setup(BattleScene scene, Action research, Action menu)
    {
        _s = scene;
        MouseFilter = MouseFilterEnum.Stop;
        var style = Look.Box(Look.Back, null, 1, 0, 12);
        style.BorderColor = Look.Edge;
        style.BorderWidthBottom = 2;
        AddThemeStyleboxOverride("panel", style);
        var row = Look.Row(10);
        AddChild(row);
        var p = _s.Player;
        row.AddChild(Look.Picture(Look.Flag(p.Country.Id), 48, 30));
        row.AddChild(Look.Label(p.Country.Name.ToUpperInvariant(), 18, null, true));
        Gap(22);
        Part("glyph_money", "Money, and income per minute");
        row.AddChild(_money = Look.Label("", 22, Look.Of(Section.Economy), true));
        _money.CustomMinimumSize = new Vector2(96, 0);
        row.AddChild(_income = Look.Label("", 14, Look.Dim));
        _income.CustomMinimumSize = new Vector2(88, 0);
        Gap(6);
        Part(
            "glyph_power",
            "Electricity used / produced, in megawatts. With too little, production slows down. With far too little, radar, air defence and silos go dark. Power stations can be bombed: yours and theirs."
        );
        row.AddChild(_power = Look.Label("", 16, null, true));
        row.AddChild(_powerBar = Meter(86, new Color("#ffe06a")));
        Gap(6);
        Part("glyph_opinion", "World opinion. It falls when civilians are harmed or nuclear weapons are used. A low opinion cuts trade and raises prices.");
        row.AddChild(_opinion = Look.Label("", 16, null, true));
        _opinion.CustomMinimumSize = new Vector2(46, 0);
        Gap(6);
        Part("glyph_offence", "Units / limit");
        row.AddChild(_units = Look.Label("", 16, null, true));
        _units.CustomMinimumSize = new Vector2(60, 0);
        Gap(6);
        row.AddChild(
            _rank = new RankBadge
            {
                CustomMinimumSize = new Vector2(226, 34),
                Clicked = research,
                TooltipText =
                    "Your command rank. Destroying enemies, finishing buildings and research, taking cities and bringing convoys home earn experience. Every rank opens new research and operations. Click for the research tree (F6).",
            }
        );
        row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow());
        row.AddChild(_rate = Look.Label("", 13, Look.Dim));
        row.AddChild(Look.Label(_s.World.Weather.Name, 14, Look.Dim));
        row.AddChild(_clock = Look.Label("", 18, null, true, HorizontalAlignment.Right));
        _clock.CustomMinimumSize = new Vector2(64, 0);
        var slower = Look.Button("−", () => _s.Speed = MathF.Max(0.5f, _s.Speed / 2), 16);
        slower.TooltipText = "Slower";
        row.AddChild(slower);
        row.AddChild(_speed = Look.Label("", 16, Look.Accent, true, HorizontalAlignment.Center));
        _speed.CustomMinimumSize = new Vector2(34, 0);
        var faster = Look.Button("+", () => _s.Speed = MathF.Min(4, _s.Speed * 2), 16);
        faster.TooltipText = "Faster";
        row.AddChild(faster);
        row.AddChild(Look.Button("MENU", menu, 15));
        _moneyShown = p.Money;

        void Gap(float w) => row.AddChild(new Control { CustomMinimumSize = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore });
        void Part(string icon, string tip)
        {
            var t = Look.Picture(Look.Icon(icon), 34, 26);
            t.MouseFilter = MouseFilterEnum.Stop;
            t.TooltipText = tip;
            row.AddChild(t);
        }
    }

    public static ProgressBar Meter(float w, Color color)
    {
        var b = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(w, 9),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MaxValue = 1,
            Step = 0.001,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        Paint(b, color);
        return b;
    }

    public static void Paint(ProgressBar b, Color color)
    {
        b.AddThemeStyleboxOverride("background", Look.Box(new Color(0, 0, 0, 0.55f), null, 1, 2, 0));
        b.AddThemeStyleboxOverride("fill", Look.Box(color, null, 1, 2, 0));
    }

    public override void _Process(double delta)
    {
        var (w, p) = (_s.World, _s.Player);
        _moneyShown += (p.Money - _moneyShown) * (1 - MathF.Exp(-(float)delta * 9));
        _money.Text = Look.Money(MathF.Abs(_moneyShown - p.Money) < 2 ? p.Money : _moneyShown);
        if ((_wait -= delta) > 0)
            return;
        _wait = 0.3;
        _rank.CustomMinimumSize = new Vector2(GetViewportRect().Size.X < Hud.Comfortable ? 150 : 226, 34);
        _income.Text = $"+{(int)p.Income.Total:N0}/min";
        _income.AddThemeColorOverride("font_color", p.Income.TradeProblem != "" ? Look.Warn : Look.Dim);
        _income.TooltipText = p.Income.TradeProblem;
        _income.MouseFilter = MouseFilterEnum.Stop;
        bool blink = p.Blackout && (Time.GetTicksMsec() / 400) % 2 == 0;
        _power.Text = p.Blackout ? "BLACKOUT" : $"{p.PowerUsed * Explain.Megawatts} / {p.PowerMade * Explain.Megawatts} MW";
        var color =
            blink ? Colors.White
            : p.Blackout ? Look.Bad
            : p.LowPower ? Look.Bad
            : p.PowerUsed > p.PowerMade * 0.9f ? Look.Warn
            : Look.Text;
        _power.AddThemeColorOverride("font_color", color);
        _powerBar.Value = p.PowerMade > 0 ? Math.Min(1, p.PowerUsed / (double)p.PowerMade) : 1;
        Paint(
            _powerBar,
            p.LowPower ? Look.Bad
                : p.PowerUsed > p.PowerMade * 0.9f ? Look.Warn
                : new Color("#7fe08a")
        );
        _opinion.Text = $"{p.Opinion:0}%";
        _opinion.AddThemeColorOverride(
            "font_color",
            p.Opinion < 25 ? Look.Bad
                : p.Opinion < 45 ? Look.Warn
                : Look.Text
        );
        _units.Text = $"{w.Production.UnitsOf(p)} / {w.Production.UnitCap}";
        _rank.Show(p.Rank, w.Data.Rules.RankThresholds.Length, w.Politics.RankName(p.Rank), w.Politics.RankProgress(p));
        _clock.Text = Look.Clock(w.Time);
        _speed.Text = _s.Paused ? "II" : $"{_s.Speed:0.#}x";
        _rate.Text = Settings.Now.ShowFrameRate ? $"{Engine.GetFramesPerSecond():0} fps  " : "";
    }
}

/// <summary>Chevrons, the name of the rank and the way to the next one.</summary>
public partial class RankBadge : Control
{
    public Action? Clicked;
    private int _rank = 1,
        _ranks = 5;
    private string _name = "";
    private float _progress;
    private bool _over;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () =>
        {
            _over = true;
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _over = false;
            QueueRedraw();
        };
    }

    public void Show(int rank, int ranks, string name, float progress)
    {
        if (rank == _rank && name == _name && MathF.Abs(progress - _progress) < 0.004f)
            return;
        (_rank, _ranks, _name, _progress) = (rank, ranks, name, progress);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            AcceptEvent();
            Clicked?.Invoke();
        }
    }

    public override void _Draw()
    {
        if (_over)
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(Look.Accent, 0.15f));
        Chevrons(this, new Vector2(18, Size.Y / 2), _rank, Look.Accent);
        DrawString(Look.Bold, new Vector2(40, 15), _name.ToUpperInvariant(), HorizontalAlignment.Left, Size.X - 44, 14, Look.Text);
        float w = Size.X - 48;
        DrawRect(new Rect2(40, 21, w, 7), new Color(0, 0, 0, 0.55f));
        DrawRect(new Rect2(40, 21, w * (_rank >= _ranks ? 1 : _progress), 7), Look.Accent);
    }

    /// <summary>One to four stripes, and a star for the highest rank.</summary>
    public static void Chevrons(CanvasItem on, Vector2 c, int rank, Color color)
    {
        if (rank >= 5)
        {
            var star = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = i % 2 == 0 ? 12 : 5,
                    a = i * Mathf.Pi / 5 - Mathf.Pi / 2;
                star[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            }
            on.DrawColoredPolygon(star, color);
            return;
        }
        for (int i = 0; i < rank; i++)
        {
            float y = c.Y + (rank - 1) * 3f - i * 6f;
            on.DrawPolyline([new Vector2(c.X - 10, y + 4), new Vector2(c.X, y - 2), new Vector2(c.X + 10, y + 4)], color, 3, true);
        }
    }
}
