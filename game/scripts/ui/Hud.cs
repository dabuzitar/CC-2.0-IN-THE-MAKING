using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Audio;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Everything around the battlefield: top bar, radar, the five sections, selection card, messages and menus.</summary>
public partial class Hud : Control
{
    public const int BarHeight = 212, RadarSize = 288, CardWidth = 430;

    private BattleScene _s = null!;
    private Commander _c = null!;
    private Catalogue _items = null!;
    private Minimap _map = null!;
    private NoticeFeed _feed = null!;
    private Action<string> _leave = null!;
    private Section _section = Section.Offence;
    private string _page = "Bases";
    private int _context;
    private double _wait, _slow;

    private readonly Dictionary<Section, Button> _tabs = [];
    private readonly List<(IconButton Button, Item Item)> _buttons = [];
    private VBoxContainer _side = null!, _card = null!, _timers = null!;
    private HBoxContainer _grid = null!;
    private PanelContainer _tip = null!;
    private VBoxContainer _tipText = null!;
    private Item? _tipItem;
    private Label _money = null!, _income = null!, _power = null!, _opinion = null!, _units = null!, _rank = null!, _clock = null!, _speed = null!, _rate = null!;
    private ProgressBar _powerBar = null!, _rankBar = null!;
    private Button _satellite = null!;
    private Control? _window;
    private readonly List<Action> _live = [];
    private float _moneyShown;
    public TvPanel Tv = null!;

    public void Setup(BattleScene scene, Action<string> leave)
    {
        _s = scene;
        _leave = leave;
        Name = "Hud";
        Theme = Look.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        Look.Sounds = name => _s.Audio.Ui(name, -6);

        AddChild(_c = new Commander());
        _c.Setup(scene);
        var over = new Overlay();
        AddChild(over);
        over.Setup(scene, _c);
        _items = new Catalogue(scene, _c);

        BuildBar();
        BuildTop();
        BuildTip();

        var banner = Look.Label("", 34, new Color(1, 0.25f, 0.18f), true, HorizontalAlignment.Center);
        banner.AddThemeConstantOverride("outline_size", 10);
        banner.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        banner.OffsetTop = 120; banner.OffsetBottom = 170;
        AddChild(banner);
        AddChild(_feed = new NoticeFeed { Position = new Vector2(16, 64), CustomMinimumSize = new Vector2(400, 0) });
        _feed.Setup(scene, _map, banner);

        var planner = new StrikePanel();
        AddChild(planner);
        planner.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        planner.GrowHorizontal = GrowDirection.Begin; planner.GrowVertical = GrowDirection.Begin;
        planner.OffsetRight = -14; planner.OffsetBottom = -BarHeight - 14;
        planner.Setup(scene, _c);

        AddChild(Tv = new TvPanel());
        Tv.Setup(scene);

        _c.Changed += OnSelection;
        _c.SectionWanted += s => Open(s);
        _c.MenuWanted += PauseMenu;
        scene.Happened += OnEvent;
        Resized += Fit;
        Voice.Attach(this);
        var radio = new Radio(this);
        radio.Prepare(scene.World.Data.Entities.Values.Where(d => scene.Player.Arsenal.Contains(d.Id)));
        _c.Spoken += mood => radio.Answer(_c.Units.FirstOrDefault(u => u.Owner == scene.Me && !u.Def.IsBuilding), mood);
        _moneyShown = scene.Player.Money;
        Open(Section.Offence, "Bases");
        BuildCard();
    }

    // ----- layout ---------------------------------------------------------------------

    private void BuildBar()
    {
        var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var style = Look.Box(Look.Back, null, 1, 0, 0);
        style.BorderColor = Look.Edge; style.BorderWidthTop = 2; style.ShadowColor = new Color(0, 0, 0, 0.4f); style.ShadowSize = 8;
        bar.AddThemeStyleboxOverride("panel", style);
        AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        bar.OffsetTop = -BarHeight;
        var row = Look.Row(0);
        bar.AddChild(row);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(RadarSize + 14, 0), MouseFilter = MouseFilterEnum.Ignore });

        var middle = Look.Column(4).Grow(true, true);
        row.AddChild(middle);
        var tabs = Look.Row(3);
        middle.AddChild(tabs);
        foreach (var s in new[] { Section.Offence, Section.Defence, Section.Economy, Section.Intelligence, Section.Satellite })
        {
            var color = Look.Of(s);
            var b = new Button { Text = "  " + Look.NameOf(s).ToUpperInvariant(), Icon = Look.Icon(s switch { Section.Offence => "glyph_offence", Section.Defence => "glyph_defence", Section.Economy => "glyph_economy", Section.Intelligence => "glyph_intelligence", _ => "glyph_satellite" }), FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 34), ToggleMode = true };
            b.AddThemeConstantOverride("icon_max_width", 32);
            b.AddThemeFontSizeOverride("font_size", 15);
            b.AddThemeFontOverride("font", Look.Bold);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var box = Look.Box(state == "normal" ? new Color(0, 0, 0, 0) : new Color(color, state == "hover" ? 0.10f : 0.20f), null, 1, 0, 14);
                box.BorderColor = color; box.BorderWidthBottom = state.Contains("pressed") ? 3 : 0;
                b.AddThemeStyleboxOverride(state, box);
            }
            b.AddThemeColorOverride("font_color", Look.Dim); b.AddThemeColorOverride("font_pressed_color", color); b.AddThemeColorOverride("font_hover_pressed_color", color);
            b.Pressed += () => { _s.Audio.Ui("click", -6); Open(s); };
            b.TooltipText = $"F{tabs.GetChildCount() + 1}";
            _tabs[s] = b;
            tabs.AddChild(b.Grow());
        }
        var content = Look.Row(10).Grow(true, true);
        middle.AddChild(content);
        _side = Look.Column(1);
        _side.CustomMinimumSize = new Vector2(196, 0);
        content.AddChild(_side);
        var scroll = new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, HorizontalScrollMode = ScrollContainer.ScrollMode.Auto }.Grow(true, true);
        content.AddChild(scroll);
        scroll.AddChild(_grid = Look.Row(14));

        var right = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, 0) };
        var line = Look.Box(new Color(1, 1, 1, 0.018f), null, 1, 0, 12);
        line.BorderColor = Look.Edge; line.BorderWidthLeft = 1;
        right.AddThemeStyleboxOverride("panel", line);
        right.AddChild(_card = Look.Column(5));
        row.AddChild(right);

        // the radar stands out above the bar
        var frame = Look.Panel(Look.Back, null, 6, 6);
        AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        frame.OffsetLeft = 6; frame.OffsetTop = -RadarSize - 6; frame.OffsetRight = RadarSize + 6; frame.OffsetBottom = -6;
        frame.AddChild(_map = new Minimap());
        _map.Setup(_s, _c);
        _satellite = Look.Button("", () => _s.SetSatellite(!_s.SatelliteView), 14);
        _satellite.Icon = Look.Icon("glyph_satellite");
        _satellite.AddThemeConstantOverride("icon_max_width", 34);
        _satellite.TooltipText = "Satellite view (Tab)";
        AddChild(_satellite);
        _satellite.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _satellite.OffsetLeft = 12; _satellite.OffsetTop = -RadarSize; _satellite.OffsetRight = 68; _satellite.OffsetBottom = -RadarSize + 34;
    }

    private void BuildTop()
    {
        var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var style = Look.Box(Look.Back, null, 1, 0, 12);
        style.BorderColor = Look.Edge; style.BorderWidthBottom = 2;
        bar.AddThemeStyleboxOverride("panel", style);
        AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        bar.OffsetBottom = 46;
        var row = Look.Row(10);
        bar.AddChild(row);
        var p = _s.Player;
        row.AddChild(Look.Picture(Look.Flag(p.Country.Id), 48, 30));
        row.AddChild(Look.Label(p.Country.Name.ToUpperInvariant(), 18, null, true));
        Gap(26);
        Part("glyph_money", "Money, and income per minute"); row.AddChild(_money = Look.Label("", 22, Look.Of(Section.Economy), true)); _money.CustomMinimumSize = new Vector2(96, 0); row.AddChild(_income = Look.Label("", 14, Look.Dim)); _income.CustomMinimumSize = new Vector2(88, 0);
        Gap(8);
        Part("glyph_power", "Electricity: used / produced. With too little, radar and defences stop and production slows down."); row.AddChild(_power = Look.Label("", 16, null, true)); row.AddChild(_powerBar = Meter(86, new Color("#ffe06a")));
        Gap(8);
        Part("glyph_opinion", "World opinion. It falls when civilians are harmed or nuclear weapons are used. A low opinion cuts trade and raises prices."); row.AddChild(_opinion = Look.Label("", 16, null, true)); _opinion.CustomMinimumSize = new Vector2(46, 0);
        Gap(8);
        Part("glyph_offence", "Units / limit"); row.AddChild(_units = Look.Label("", 16, null, true)); _units.CustomMinimumSize = new Vector2(60, 0);
        Gap(8);
        Part("glyph_rank", "Command rank. Fighting earns experience; each rank opens new operations."); row.AddChild(_rank = Look.Label("", 16, null, true)); row.AddChild(_rankBar = Meter(74, Look.Accent));
        row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow());
        row.AddChild(_rate = Look.Label("", 13, Look.Dim));
        row.AddChild(Look.Label(_s.World.Weather.Name, 14, Look.Dim));
        row.AddChild(_clock = Look.Label("", 18, null, true, HorizontalAlignment.Right)); _clock.CustomMinimumSize = new Vector2(64, 0);
        var slower = Look.Button("−", () => _s.Speed = MathF.Max(0.5f, _s.Speed / 2), 16); slower.TooltipText = "Slower"; row.AddChild(slower);
        row.AddChild(_speed = Look.Label("", 16, Look.Accent, true, HorizontalAlignment.Center)); _speed.CustomMinimumSize = new Vector2(34, 0);
        var faster = Look.Button("+", () => _s.Speed = MathF.Min(4, _s.Speed * 2), 16); faster.TooltipText = "Faster"; row.AddChild(faster);
        row.AddChild(Look.Button("MENU", PauseMenu, 15));

        _timers = Look.Column(4);
        AddChild(_timers);
        _timers.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _timers.OffsetLeft = -330; _timers.OffsetRight = -14; _timers.OffsetTop = 58;

        void Gap(float w) => row.AddChild(new Control { CustomMinimumSize = new Vector2(w, 0), MouseFilter = MouseFilterEnum.Ignore });
        void Part(string icon, string tip) { var t = Look.Picture(Look.Icon(icon), 34, 26); t.MouseFilter = MouseFilterEnum.Stop; t.TooltipText = tip; row.AddChild(t); }
    }

    private static ProgressBar Meter(float w, Color color)
    {
        var b = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(w, 9), SizeFlagsVertical = SizeFlags.ShrinkCenter, MaxValue = 1, Step = 0.001, MouseFilter = MouseFilterEnum.Ignore };
        Paint(b, color);
        return b;
    }

    private static void Paint(ProgressBar b, Color color) { b.AddThemeStyleboxOverride("background", Look.Box(new Color(0, 0, 0, 0.55f), null, 1, 2, 0)); b.AddThemeStyleboxOverride("fill", Look.Box(color, null, 1, 2, 0)); }

    private void BuildTip()
    {
        _tip = Look.Panel(Look.Back, null, 12);
        _tip.MouseFilter = MouseFilterEnum.Ignore;
        _tip.Visible = false;
        _tip.AddChild(_tipText = Look.Column(3));
        AddChild(_tip);
        _tip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _tip.GrowVertical = GrowDirection.Begin;
        _tip.OffsetLeft = RadarSize + 22; _tip.OffsetBottom = -BarHeight - 10; _tip.OffsetTop = _tip.OffsetBottom;
    }

    public IReadOnlyList<Item> Items => _items.Items;
    public IconButton? ButtonOf(string id) => _buttons.FirstOrDefault(b => b.Item.Id == id).Button;

    // ----- the five sections --------------------------------------------------------------

    public void Open(Section s, string? page = null)
    {
        _section = s;
        if (page != null) _page = page;
        _context = 0;
        Page();
    }

    private void OnSelection()
    {
        // a chosen factory shows what it makes, a construction rig shows all buildings
        var own = _c.Units.Where(e => e.Owner == _s.Me).ToList();
        int context = own.Count > 0 && own.All(e => e.Def == own[0].Def) && (own[0].Factory != null && own[0].Def.Produces.Length > 0 || own[0].Def.CanBuild) ? own[0].Id : 0;
        if (context != _context) { _context = context; Page(); }
        BuildCard();
    }

    private void Page()
    {
        foreach (var (s, b) in _tabs) b.SetPressedNoSignal(_context == 0 && s == _section);
        foreach (var c in _grid.GetChildren()) { _grid.RemoveChild(c); c.QueueFree(); }
        _buttons.Clear();
        ShowTip(null);
        var maker = _s.World.Get(_context);
        if (maker != null)
        {
            if (maker.Def.CanBuild)
                foreach (var g in _items.Items.OfType<Catalogue.EntityItem>().Where(i => i.Def.IsBuilding).GroupBy(i => i.Section)) Group(Look.NameOf(g.Key), g, Look.Of(g.Key));
            else Group(_s.Player.NameOf(maker.Def), _items.Items.OfType<Catalogue.EntityItem>().Where(i => !i.Def.IsBuilding && maker.Def.Produces.Contains(i.Def.Role)), Look.Accent);
        }
        else if (_section == Section.Offence) Group(_page, _items.Items.Where(i => i.Section == Section.Offence && Catalogue.PageName(i) == _page), Look.Of(_section));
        else
        {
            var mine = _items.Items.Where(i => i.Section == _section).ToList();
            Group("Buildings", mine.Where(i => i is Catalogue.EntityItem { Def.IsBuilding: true }), Look.Of(_section));
            Group("Units", mine.Where(i => i is Catalogue.EntityItem { Def.IsBuilding: false }), Look.Of(_section));
            Group("Operations", mine.Where(i => i is Catalogue.OperationItem), Look.Of(_section));
            Group("Research", mine.Where(i => i is Catalogue.UpgradeItem), Look.Of(_section));
        }
        Side();
        Fit();
        RefreshButtons();
    }

    /// <summary>Makes the buttons narrower when a page is wider than the space for it, so that nothing hides behind the right panel.</summary>
    private void Fit()
    {
        var grids = _grid.GetChildren().Select(box => box.GetChild(1)).OfType<GridContainer>().ToList();
        if (grids.Count == 0) return;
        float room = GetViewportRect().Size.X - RadarSize - 14 - CardWidth - (_side.Visible ? 206 : 0) - 8;
        float gaps = (grids.Count - 1) * 14 + grids.Sum(g => (g.Columns - 1) * 4);
        float width = Math.Clamp(MathF.Floor((room - gaps) / grids.Sum(g => g.Columns)), 54, 88);
        foreach (var (b, _) in _buttons) b.CustomMinimumSize = new Vector2(width, 70);
    }

    private void Group(string title, IEnumerable<Item> items, Color color)
    {
        var list = items.ToList();
        if (list.Count == 0) return;
        var box = Look.Column(2);
        box.AddChild(Look.Label(title.ToUpperInvariant(), 11, color.Lerp(Look.Dim, 0.4f), true));
        var grid = new GridContainer { Columns = Math.Max(1, (list.Count + 1) / 2), MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4); grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var item in list)
        {
            var b = IconButton.Of(88, 70);
            b.Icon = item.Icon;
            b.Tint = Look.Of(item.Section);
            b.Clicked = () => { _s.Audio.Ui("click", -6); item.Click(Input.IsKeyPressed(Key.Shift)); _wait = 0; };
            b.RightClicked = () => { item.RightClick(); _wait = 0; };
            b.Hovered = h => ShowTip(h == null ? null : item);
            grid.AddChild(b);
            _buttons.Add((b, item));
        }
        box.AddChild(grid);
        _grid.AddChild(box);
    }

    private void RefreshButtons()
    {
        foreach (var (b, item) in _buttons)
        {
            var st = item.State();
            b.Enabled = st.Ready; b.Locked = st.Locked; b.Progress = st.Progress; b.Active = st.Active;
            b.Badge = st.Count > 0 ? st.Count.ToString() : "";
            b.Corner = st.Cost > 0 ? "$" + st.Cost : item is Catalogue.UpgradeItem && _s.Player.Has(item.Id) ? "✓" : "";
            b.CornerColor = st.Why == "Not enough money" ? Look.Bad : Look.Text;
            b.Refresh();
        }
        if (_tipItem != null) FillTip();
    }

    private void ShowTip(Item? item)
    {
        _tipItem = item;
        _tip.Visible = item != null;
        if (item != null) FillTip();
    }

    private string _tipKey = "";
    private void FillTip()
    {
        var item = _tipItem!;
        var st = item.State();
        string key = item.Id + st.Why + st.Cost + item.Facts();
        if (key == _tipKey && _tipText.GetChildCount() > 0) return;
        _tipKey = key;
        _tipText.Empty();
        var head = Look.Row(14);
        head.AddChild(Look.Label(item.Name, 20, Look.Of(item.Section).Lightened(0.25f), true));
        if (st.Cost > 0) head.AddChild(Look.Label(Look.Money(st.Cost), 18, st.Why == "Not enough money" ? Look.Bad : Look.Of(Section.Economy), true));
        _tipText.AddChild(head);
        _tipText.AddChild(Look.Paragraph(item.Text, 15, 560));
        string facts = item.Facts();
        if (facts != "") _tipText.AddChild(Look.Paragraph(facts, 14, 560, Look.Dim));
        if (st.Why != "") _tipText.AddChild(Look.Label(st.Why, 15, st.Why is "In progress" or "Finished" ? Look.Good : Look.Bad, true));
        _tip.ResetSize();
        _tip.OffsetBottom = -BarHeight - 10; _tip.OffsetTop = _tip.OffsetBottom;
    }

    /// <summary>Left column of the section: pages of the offensive, or a short report.</summary>
    private void Side()
    {
        _side.Empty();
        _live.Clear();
        _side.Visible = _s.World.Get(_context) is not { Def.CanBuild: true };
        var w = _s.World;
        var p = _s.Player;
        if (_context != 0 && w.Get(_context) is { } maker)
        {
            _side.AddChild(Look.Label(maker.Def.CanBuild ? "BUILD" : "PRODUCE", 12, Look.Accent, true));
            _side.AddChild(Look.Paragraph(maker.Def.CanBuild ? "Choose a building and click on the map. The rig drives there and builds it." : "Click to order, Shift for five, right-click to cancel.", 13, 190, Look.Dim));
            return;
        }
        switch (_section)
        {
            case Section.Offence:
                foreach (string page in Catalogue.OffencePages)
                {
                    if (!_items.Items.Any(i => i.Section == Section.Offence && Catalogue.PageName(i) == page)) continue;
                    var b = new Button { Text = page, Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 20) };
                    b.AddThemeFontSizeOverride("font_size", 13);
                    bool on = page == _page;
                    foreach (string s in new[] { "normal", "hover", "pressed" }) { var box = Look.Box(new Color(Look.Of(Section.Offence), on ? 0.22f : s == "normal" ? 0 : 0.1f), null, 1, 0, 10); box.ContentMarginTop = box.ContentMarginBottom = 1; box.BorderColor = Look.Of(Section.Offence); box.BorderWidthLeft = on ? 3 : 0; b.AddThemeStyleboxOverride(s, box); }
                    b.AddThemeColorOverride("font_color", on ? Look.Of(Section.Offence).Lightened(0.3f) : Look.Dim);
                    b.Pressed += () => { _s.Audio.Ui("click", -6); Open(Section.Offence, page); };
                    _side.AddChild(b);
                }
                break;
            case Section.Economy:
                Line("Raw materials", () => Rate(p.Income.Materials)); Line("Oil", () => Rate(p.Income.Oil)); Line("Cities", () => Rate(p.Income.Cities)); Line("World trade", () => Rate(p.Income.Trade), () => p.Income.TradeLoss > 40 ? Look.Bad : Look.Good); Line("Other", () => Rate(p.Income.Domestic + p.Income.Interest + p.Income.Aid));
                var problem = Look.Paragraph("", 12, 192, Look.Bad);
                _side.AddChild(problem);
                _live.Add(() => { problem.Text = p.Income.TradeProblem; problem.TooltipText = p.Income.TradeAdvice; problem.MouseFilter = MouseFilterEnum.Stop; });
                break;
            case Section.Intelligence:
                _side.AddChild(Look.Label("WHAT WE KNOW", 12, Look.Of(Section.Intelligence), true));
                foreach (var foe in w.Fighters.Where(f => f.Team != p.Team).Take(4))
                {
                    var bar = Meter(190, Look.Of(Section.Intelligence));
                    var name = Look.Label("", 13);
                    _side.AddChild(name); _side.AddChild(bar);
                    _live.Add(() => { bar.Value = p.Intel[foe.Id] / 100; name.Text = $"{foe.Country.Name}: {p.IntelLevel(foe.Id) switch { 0 => "nothing", 1 => "rough picture", 2 => "buildings", 3 => "buildings and units", _ => "everything, live" }}"; });
                }
                _side.AddChild(Look.Paragraph("More knowledge lets satellites zoom in closer and shows more on the radar.", 12, 192, Look.Dim));
                break;
            case Section.Defence:
                _side.AddChild(Look.Label("READY FOR DEFENCE", 12, Look.Of(Section.Defence), true));
                Line("Guns", () => Count(Role.GunTurret, Role.AntiTankTurret, Role.Bunker, Role.CoastalBattery)); Line("Air defence", () => Count(Role.SamSite, Role.Sam, Role.AntiAir)); Line("Interceptors", () => Count(Role.InterceptorSite)); Line("Missiles stopped", () => p.Stats.MissilesStopped.ToString());
                break;
            case Section.Satellite:
                _side.AddChild(Look.Label("SATELLITES", 12, Look.Of(Section.Satellite), true));
                var state = Look.Paragraph("", 13, 192, Look.Dim);
                _side.AddChild(state);
                _live.Add(() => state.Text = !w.Owns(p.Id, Role.SatelliteUplink) ? "Build a Satellite Ground Station to see enemy bases from orbit." : w.Tick < p.SatelliteJamUntil ? "Our satellites are blinded!" : p.LowPower ? "No electricity for the ground station." : "Connected. How close you can zoom depends on your intelligence.");
                var view = Look.Button("SATELLITE VIEW  (Tab)", () => _s.SetSatellite(!_s.SatelliteView), 14, Look.Of(Section.Satellite));
                _side.AddChild(view);
                break;
        }
        foreach (var a in _live) a();

        string Rate(float perMinute) => (perMinute >= 0 ? "+" : "") + ((int)MathF.Round(perMinute)).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string Count(params Role[] roles) => roles.Sum(r => w.Count(p.Id, r)).ToString();
        void Line(string name, Func<string> value, Func<Color>? color = null)
        {
            var row = Look.Row(4);
            row.AddChild(Look.Label(name, 14, Look.Dim).Grow());
            var l = Look.Label("", 14, Look.Text, true, HorizontalAlignment.Right);
            row.AddChild(l);
            _side.AddChild(row);
            _live.Add(() => { l.Text = value(); if (color != null) l.AddThemeColorOverride("font_color", color()); });
        }
    }

    // ----- selection card --------------------------------------------------------------------

    private readonly List<Action> _cardLive = [];
    private string _cardKey = "";

    private void BuildCard()
    {
        _card.Empty();
        _cardLive.Clear();
        var units = _c.Units.ToList();
        _cardKey = CardKey();
        if (units.Count == 0) { Overview(); return; }
        if (units.Count == 1) Single(units[0]); else Many(units);
        _card.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow(false, true));
        Orders(units);
        foreach (var a in _cardLive) a();
    }

    private string CardKey() => string.Join(",", _c.Selected.Take(40)) + "|" + (_c.Selected.Count == 1 && _s.World.Get(_c.Selected[0]) is { } e ? $"{e.Owner}{e.Site == null}{e.Factory?.Queue.Count}{e.Cargo?.Count}{(e.Factory is { Queue.Count: > 0 } f ? string.Join(",", f.Queue.Select(q => q.Def.Id)) : "")}" : "");

    private void Overview()
    {
        var w = _s.World;
        _card.AddChild(Look.Label("OPPONENTS", 12, Look.Accent, true));
        foreach (var foe in w.Fighters.Where(f => f.Id != _s.Me).Take(3))
        {
            var row = Look.Row(10);
            row.AddChild(Look.Picture(Look.Flag(foe.Country.Id), 54, 36));
            var text = Look.Column(0).Grow();
            text.AddChild(Look.Label(foe.Country.Name, 17, _s.TeamColor(foe.Id).Lightened(0.35f), true));
            text.AddChild(Look.Label($"{foe.Country.Leader.Name} · {foe.Doctrine.Name}", 13, Look.Dim));
            row.AddChild(text);
            row.AddChild(Look.Label(foe.Defeated ? "defeated" : foe.Difficulty?.Name ?? "", 13, Look.Dim));
            _card.AddChild(row);
        }
        if (!Settings.Now.Tips) return;
        _card.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow(false, true));
        _card.AddChild(Look.Paragraph("Left button selects, right button gives orders. A: attack move · Q: whole army · W: all aircraft · Ctrl+1-9: groups · Space: last alarm · Middle button turns the view.", 13, CardWidth - 30, Look.Dim));
    }

    private void Single(Entity e)
    {
        var owner = _s.World.Players[e.Owner];
        var row = Look.Row(12);
        var frame = Look.Panel(Look.Raised, e.Owner == _s.World.NeutralId ? Look.Edge : _s.TeamColor(e.Owner), 3);
        frame.AddChild(Look.Picture(Look.Icon(e.Def.Id), 104, 78));
        row.AddChild(frame);
        var text = Look.Column(1).Grow();
        text.AddChild(Look.Label(owner.NameOf(e.Def), 19, null, true));
        var state = Look.Label("", 13, Look.Dim);
        text.AddChild(state);
        var bar = Meter(150, Look.Good);
        bar.CustomMinimumSize = new Vector2(150, 8);
        text.AddChild(bar);
        var facts = Look.Label("", 13, Look.Text);
        text.AddChild(facts);
        row.AddChild(text);
        _card.AddChild(row);
        _cardLive.Add(() =>
        {
            float h = Math.Clamp(e.HealthShare, 0, 1);
            bar.Value = e.Site?.Progress ?? h;
            Paint(bar, e.Site != null ? Look.Accent : h > 0.6f ? Look.Good : h > 0.3f ? Look.Warn : Look.Bad);
            state.Text = e.Owner == _s.Me ? Doing(e) : owner.IsNeutral ? "Civilian" : owner.Name;
            var parts = new List<string> { $"{(int)MathF.Ceiling(e.Health)} / {(int)e.MaxHealth}" };
            if (e.Rank > 0) parts.Add(e.Rank switch { 1 => "Veteran", 2 => "Elite", _ => "Heroic" });
            if (e.Weapons.FirstOrDefault() is { } g) parts.Add(g.Mount.Ammo > 0 ? $"{g.Def.Name} {g.Ammo}/{g.Mount.Ammo}" : g.Def.Name);
            if (e.Def.Population > 0) parts.Add($"{e.Def.Population} people");
            facts.Text = string.Join("  ·  ", parts);
        });
        if (e.Owner != _s.Me) return;
        if (e.Factory is { Queue.Count: > 0 } f)
        {
            var line = Look.Row(4);
            for (int i = 0; i < f.Queue.Count; i++)
            {
                int index = i;
                var q = f.Queue[i];
                var b = IconButton.Of(i == 0 ? 62 : 42, 42);
                b.Icon = Look.Icon(q.Def.Id);
                b.Clicked = b.RightClicked = () => _s.Order(new Command(CommandKind.CancelTrain, _s.Me) { Target = e.Id, Number = index });
                b.TooltipText = $"{_s.Player.NameOf(q.Def)}: click to cancel";
                if (i == 0) _cardLive.Add(() => { b.Progress = q.Progress; b.Refresh(); });
                line.AddChild(b);
            }
            _card.AddChild(line);
        }
        if (e.Super is { } super && e.Site == null)
        {
            var charge = Meter(380, new Color("#ff5a3c"));
            _card.AddChild(charge);
            _cardLive.Add(() => charge.Value = super.Charge);
        }
    }

    private string Doing(Entity e)
    {
        var w = _s.World;
        if (e.Site != null) return $"Under construction, {(int)(e.Site.Progress * 100)}%";
        if (w.Tick < e.DisabledUntil) return "Switched off by an electronic attack";
        if (e.Def.IsBuilding) return e.Factory is { Blocked: true } ? "Waiting for a free place" : e.Factory is { Queue.Count: > 0 } q ? $"Building {_s.Player.NameOf(q.Queue[0].Def)}, {(int)(q.Queue[0].Progress * 100)}%" : e.Def.Power < 0 && _s.Player.LowPower ? "Not enough electricity" : e.Super is { } s ? s.Ready ? "Ready to launch" : $"Charging, {(int)(s.Charge * 100)}%" : "Working";
        if (e.Air is { } air && air.Phase == AirPhase.Parked) return air.Rearm > 0 ? $"Rearming, {air.Rearm:0} s" : "Ready at the base";
        if (e.Harvest is { } h && e.Order.Kind is OrderKind.Harvest or OrderKind.Idle) return h.Phase switch { HarvestPhase.Loading => "Loading raw materials", HarvestPhase.Unloading => "Unloading", HarvestPhase.ToDepot => "Bringing back a load", HarvestPhase.FindField => "Looking for raw materials", _ => "On the way to raw materials" };
        return e.Order.Kind switch { OrderKind.Move => "Moving", OrderKind.AttackMove => "Advancing", OrderKind.Attack or OrderKind.AttackGround => "Attacking", OrderKind.Hold => "Holding position", OrderKind.Build => "Building", OrderKind.Repair => "Repairing", OrderKind.Capture => "Capturing", OrderKind.Enter => "Boarding", OrderKind.Strike => "Flying a strike", OrderKind.ReturnToBase => "Returning to base", OrderKind.Guard => "Guarding", _ => e.Target != 0 ? "In combat" : "Waiting for orders" };
    }

    private void Many(List<Entity> units)
    {
        _card.AddChild(Look.Label($"{units.Count} UNITS", 12, Look.Accent, true));
        var grid = new GridContainer { Columns = 7, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4); grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var g in units.GroupBy(u => u.Def).OrderByDescending(g => g.Key.Cost).Take(14))
        {
            var b = IconButton.Of(54, 44);
            b.Icon = Look.Icon(g.Key.Id);
            b.Badge = "";
            b.Corner = g.Count() > 1 ? g.Count().ToString() : "";
            var ids = g.Select(u => u.Id).ToArray();
            b.Clicked = () => { if (Input.IsKeyPressed(Key.Shift)) _c.Select(_c.Selected.Except(ids).ToArray()); else _c.Select(ids); };
            b.TooltipText = $"{_s.Player.NameOf(g.Key)}: click to select only these, Shift to leave them out";
            _cardLive.Add(() => { var alive = ids.Select(_s.World.Get).OfType<Entity>().ToList(); b.CornerColor = alive.Count == 0 || alive.Average(u => u.HealthShare) > 0.6f ? Look.Good : alive.Average(u => u.HealthShare) > 0.3f ? Look.Warn : Look.Bad; b.Refresh(); });
            grid.AddChild(b);
        }
        _card.AddChild(grid);
    }

    private void Orders(List<Entity> units)
    {
        if (units.Any(u => u.Owner != _s.Me)) return;
        var row = Look.Row(4);
        bool mobile = units.Any(u => !u.Def.IsBuilding), armed = units.Any(u => u.Armed && !u.Def.IsBuilding);
        void Add(string glyph, string tip, Action act, string key = "")
        {
            var b = IconButton.Of(48, 40);
            b.Icon = Look.Icon("glyph_" + glyph); b.Key = key;
            b.TooltipText = tip;
            b.Clicked = act;
            row.AddChild(b);
        }
        if (armed) Add("attack", "Attack move: advance and fight everything on the way (A)", () => _c.Use(Tool.AttackMove), "A");
        if (mobile) { Add("stop", "Stop (S)", () => _c.Simple(CommandKind.Stop), "S"); Add("hold", "Hold position (H)", () => _c.Simple(CommandKind.Hold), "H"); Add("guard", "Guard a place or unit (G)", () => _c.Use(Tool.Guard), "G"); Add("scatter_units", "Scatter (X)", () => _c.Simple(CommandKind.Scatter), "X"); }
        if (units.Any(u => u.Air != null)) Add("return", "Return to base (B)", () => _c.Simple(CommandKind.ReturnToBase), "B");
        if (units.Any(u => u.Cargo is { Count: > 0 })) Add("unload", "Everybody out (U)", () => _c.Simple(CommandKind.Unload), "U");
        if (units.Any(u => u.Def.CanRepair)) Add("repair", "Repair something", () => _c.Use(Tool.Repair));
        if (units.Any(u => u.Factory != null)) Add("rally", "Where new units gather. A right-click on the map does the same.", () => _c.Use(Tool.Rally));
        if (units.All(u => u.Def.IsBuilding))
        {
            int back = (int)units.Sum(u => (u.Site?.Paid ?? _s.Player.CostOf(u.Def)) * _s.World.Data.Rules.SellRefund);
            Add("sell", $"Sell for {Look.Money(back)}", () => { _s.Order(new Command(CommandKind.Sell, _s.Me) { Units = [.. units.Select(u => u.Id)] }); });
        }
        _card.AddChild(row);
    }

    // ----- every frame ---------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        Voice.Update();
        var (w, p) = (_s.World, _s.Player);
        _moneyShown += (p.Money - _moneyShown) * (1 - MathF.Exp(-(float)delta * 9));
        _money.Text = Look.Money(MathF.Abs(_moneyShown - p.Money) < 2 ? p.Money : _moneyShown);
        if (_s.SatelliteView) SatelliteFloor();
        if ((_wait -= delta) > 0) return;
        _wait = 0.1;
        if (CardKey() != _cardKey) BuildCard();
        RefreshButtons();
        foreach (var a in _cardLive) a();
        if ((_slow -= 0.1) > 0) return;
        _slow = 0.3;
        foreach (var a in _live) a();
        _income.Text = $"+{(int)p.Income.Total:N0}/min";
        _income.AddThemeColorOverride("font_color", p.Income.TradeProblem != "" ? Look.Warn : Look.Dim);
        _income.TooltipText = p.Income.TradeProblem; _income.MouseFilter = MouseFilterEnum.Stop;
        _power.Text = $"{p.PowerUsed} / {p.PowerMade}";
        _power.AddThemeColorOverride("font_color", p.LowPower ? Look.Bad : Look.Text);
        _powerBar.Value = p.PowerMade > 0 ? Math.Min(1, p.PowerUsed / (double)p.PowerMade) : 1;
        Paint(_powerBar, p.LowPower ? Look.Bad : new Color("#ffe06a"));
        _opinion.Text = $"{p.Opinion:0}%";
        _opinion.AddThemeColorOverride("font_color", p.Opinion < 25 ? Look.Bad : p.Opinion < 45 ? Look.Warn : Look.Text);
        _units.Text = $"{w.Production.UnitsOf(p)} / {w.Production.UnitCap}";
        _rank.Text = p.Rank.ToString();
        var steps = w.Data.Rules.RankThresholds;
        _rankBar.Value = p.Rank >= steps.Length ? 1 : (p.Experience - steps[p.Rank - 1]) / Math.Max(1, steps[p.Rank] - steps[p.Rank - 1]);
        _clock.Text = Look.Clock(w.Time);
        _speed.Text = _s.Paused ? "II" : $"{_s.Speed:0.#}x";
        _rate.Text = Settings.Now.ShowFrameRate ? $"{Engine.GetFramesPerSecond():0} fps  " : "";
        _satellite.Disabled = !w.Owns(p.Id, Role.SatelliteUplink) && !_s.SatelliteView;
        if (_satellite.Disabled) _satellite.TooltipText = "Needs a Satellite Ground Station"; else _satellite.TooltipText = "Satellite view (Tab)";
        Timers();
    }

    /// <summary>The better our intelligence about the owner of a place, the closer the satellite may look.</summary>
    private void SatelliteFloor()
    {
        var (w, p) = (_s.World, _s.Player);
        var focus = _s.Rig.Focus.ToSim();
        if (_s.SeeAll || w.Vision.Visible(p.Id, focus)) { _s.Rig.SatelliteFloor = 60; return; }
        var near = w.Fighters.Where(f => f.Team != p.Team).OrderBy(f => V2.Distance(f.Home, focus)).FirstOrDefault();
        int level = !w.Owns(p.Id, Role.SatelliteUplink) || p.LowPower || w.Tick < p.SatelliteJamUntil ? 0 : w.Tick < p.LiveFeedUntil ? 4 : near == null ? 0 : p.IntelLevel(near.Id);
        _s.Rig.SatelliteFloor = new[] { 320f, 240, 170, 110, 60 }[level];
    }

    private void Timers()
    {
        _timers.Empty();
        var (w, p) = (_s.World, _s.Player);
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Super == null || e.Site != null) continue;
            bool mine = e.Owner == p.Id;
            if (!mine && !p.Known.ContainsKey(e.Id) && !_s.Units.Shown(e)) continue;
            float left = (1 - e.Super.Charge) * e.Def.Super!.ChargeSeconds / MathF.Max(0.1f, w.Players[e.Owner].Bonus("strategic.charge"));
            var row = Look.Row(8);
            row.Alignment = BoxContainer.AlignmentMode.End;
            row.AddChild(Look.Label($"{w.Players[e.Owner].Country.Name}: {e.Def.Name}", 15, mine ? Look.Text : Look.Bad.Lightened(0.2f)));
            row.AddChild(Look.Label(e.Super.Ready ? "READY" : Look.Clock(left), 18, e.Super.Ready ? Look.Bad : Look.Warn, true));
            var box = Look.Panel(new Color(0.02f, 0.035f, 0.05f, 0.7f), mine ? Look.Edge : Look.Bad.Darkened(0.4f), 8);
            box.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            box.AddChild(row);
            _timers.AddChild(box);
        }
    }

    // ----- events ------------------------------------------------------------------------------------

    private void OnEvent(SimEvent e)
    {
        switch (e.Kind)
        {
            case SimEventKind.Notice: _feed.Show(e); break;
            case SimEventKind.MatchOver: GetTree().CreateTimer(2.5).Timeout += () => EndScreen(e.Player == _s.Player.Team); break;
            case SimEventKind.Broadcast when e.Player == _s.Me: Tv.Open(); break;
            case SimEventKind.BroadcastReply when e.Player == _s.Me: Tv.Reply(e.Text); break;
        }
    }

    // ----- windows -------------------------------------------------------------------------------------

    private VBoxContainer Window(string title, Color color, float width)
    {
        _window?.QueueFree();
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _window = shade;
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = Look.Panel(Look.Back, color.Darkened(0.3f), 26, 6);
        panel.CustomMinimumSize = new Vector2(width, 0);
        center.AddChild(panel);
        var body = Look.Column(12);
        panel.AddChild(body);
        body.AddChild(Look.Label(title, 34, color, true, HorizontalAlignment.Center));
        return body;
    }

    private void CloseWindow() { _window?.QueueFree(); _window = null; }

    public void PauseMenu()
    {
        if (_window != null) { CloseWindow(); _s.Paused = false; return; }
        _s.Paused = true;
        var body = Window("PAUSED", Look.Accent, 420);
        body.AddChild(Look.Button("Continue", () => { CloseWindow(); _s.Paused = false; }, 20, Look.Accent));
        body.AddChild(Look.Button("Options", () => { var o = new OptionsPanel(); _window!.AddChild(o); o.Setup(() => o.QueueFree()); }, 18));
        body.AddChild(Look.Button("Start this battle again", () => _leave("again"), 18));
        body.AddChild(Look.Button("Give up", () => { CloseWindow(); _s.Paused = false; _s.Order(new Command(CommandKind.Surrender, _s.Me)); }, 18));
        body.AddChild(Look.Button("Leave to main menu", () => _leave("menu"), 18));
    }

    public void EndScreen(bool won)
    {
        _s.Audio.Ui(won ? "victory" : "defeat");
        Voice.Say(won ? "Victory is ours, commander." : "We have been defeated.");
        _s.SetSeeAll(true);
        var body = Window(won ? "VICTORY" : "DEFEAT", won ? Look.Good : Look.Bad, 860);
        body.AddChild(Look.Label($"{_s.World.Map.Layout[..1].ToUpperInvariant() + _s.World.Map.Layout[1..]} map in {_s.World.Location.Name}  ·  {Look.Clock(_s.World.Time)}", 16, Look.Dim, false, HorizontalAlignment.Center));
        var players = _s.World.Fighters.ToList();
        var table = new GridContainer { Columns = players.Count + 1 };
        table.AddThemeConstantOverride("h_separation", 34); table.AddThemeConstantOverride("v_separation", 7);
        body.AddChild(table);
        table.AddChild(new Control());
        foreach (var p in players) { var h = Look.Row(10); h.AddChild(Look.Picture(Look.Flag(p.Country.Id), 48, 32)); h.AddChild(Look.Label(p.Country.Name, 19, _s.TeamColor(p.Id).Lightened(0.3f), true)); table.AddChild(h); }
        void Row(string name, Func<Player, string> value) { table.AddChild(Look.Label(name, 16, Look.Dim)); foreach (var p in players) table.AddChild(Look.Label(value(p), 17, null, true)); }
        Row("Money earned", p => Look.Money(p.Stats.MoneyEarned)); Row("Units built", p => p.Stats.UnitsBuilt.ToString()); Row("Units destroyed", p => p.Stats.UnitsKilled.ToString()); Row("Units lost", p => p.Stats.UnitsLost.ToString()); Row("Buildings destroyed", p => p.Stats.BuildingsKilled.ToString()); Row("Buildings lost", p => p.Stats.BuildingsLost.ToString());
        Row("Strikes flown", p => p.Stats.StrikesFlown.ToString()); Row("Missiles stopped", p => p.Stats.MissilesStopped.ToString()); Row("Civilians harmed", p => p.Stats.CiviliansHarmed.ToString()); Row("World opinion", p => $"{p.Opinion:0}%");
        var row = Look.Row(12);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        row.AddChild(Look.Button("Look around", CloseWindow, 18)); row.AddChild(Look.Button("Play again", () => _leave("again"), 18)); row.AddChild(Look.Button("Main menu", () => _leave("menu"), 18, Look.Accent));
        body.AddChild(row);
    }
}
