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

/// <summary>Everything around the battlefield: top bar, radar, the five sections, objectives, super weapons, messages and menus.</summary>
public partial class Hud : Control
{
    public const int BarHeight = 236,
        RadarSize = 296,
        CardWidth = 442;

    private BattleScene _s = null!;
    private Commander _c = null!;
    private Catalogue _items = null!;
    private Minimap _map = null!;
    private NoticeFeed _feed = null!;
    private Action<string> _leave = null!;
    private Section _section = Section.Offence;
    private string _page = "Bases";
    private int _context;
    private double _wait,
        _slow;

    private readonly Dictionary<Section, Button> _tabs = [];
    private readonly List<(IconButton Button, Item Item)> _buttons = [];
    private VBoxContainer _side = null!;
    private HBoxContainer _grid = null!;
    private PanelContainer _tip = null!;
    private LivePicture _livePicture = null!;
    private HBoxContainer _tipBody = null!;
    private Item? _tipItem;
    private Button _satellite = null!;
    private Control? _window;
    private ResearchScreen? _research;
    private readonly List<Action> _live = [];
    public TvPanel Tv = null!;
    public Goals Goals = null!;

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
        Pointers.Install();

        Goals = new Goals(scene);
        AddChild(_c = new Commander());
        _c.Setup(scene);
        var over = new Overlay();
        AddChild(over);
        over.Setup(scene, _c, Goals);
        _items = new Catalogue(scene, _c);

        BuildBar();
        var top = new TopBar();
        AddChild(top);
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        top.OffsetBottom = 46;
        top.Setup(scene, Research, PauseMenu);
        BuildTip();

        var banner = Look.Label("", 34, new Color(1, 0.25f, 0.18f), true, HorizontalAlignment.Center);
        banner.AddThemeConstantOverride("outline_size", 10);
        banner.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        banner.OffsetTop = 120;
        banner.OffsetBottom = 170;
        AddChild(banner);

        // upper left: objectives, below them the messages
        var left = Look.Column(10);
        AddChild(left);
        left.Position = new Vector2(16, 58);
        left.CustomMinimumSize = new Vector2(400, 0);
        var goals = new GoalList();
        left.AddChild(goals);
        goals.Setup(scene, Goals, _map);
        left.AddChild(_feed = new NoticeFeed());
        _feed.Setup(scene, _map, banner);

        // upper right: super weapons
        var supers = new SuperBar();
        AddChild(supers);
        supers.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        supers.OffsetLeft = -314;
        supers.OffsetRight = -14;
        supers.OffsetTop = 58;
        supers.Setup(scene, _c, Research);

        var planner = new StrikePanel();
        AddChild(planner);
        planner.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        planner.GrowHorizontal = GrowDirection.Begin;
        planner.GrowVertical = GrowDirection.Begin;
        planner.OffsetRight = -14;
        planner.OffsetBottom = -BarHeight - 14;
        planner.Setup(scene, _c);

        AddChild(_livePicture = new LivePicture());
        _livePicture.Setup(scene);

        AddChild(Tv = new TvPanel());
        Tv.Setup(scene);

        _c.Changed += OnSelection;
        _c.SectionWanted += s => Open(s);
        _c.ResearchWanted += Research;
        _c.MenuWanted += PauseMenu;
        scene.Happened += OnEvent;
        Resized += Fit;
        Voice.Attach(this);
        var radio = new Radio(this);
        radio.Prepare(scene.World.Data.Entities.Values.Where(d => scene.Player.Arsenal.Contains(d.Id)));
        _c.Spoken += mood => radio.Answer(_c.Units.FirstOrDefault(u => u.Owner == scene.Me && !u.Def.IsBuilding), mood);
        Open(Section.Offence, "Bases");
    }

    public override void _ExitTree() => Pointers.Remove();

    // ----- layout ---------------------------------------------------------------------

    private void BuildBar()
    {
        var bar = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        var style = Look.Box(Look.Back, null, 1, 0, 0);
        style.BorderColor = Look.Edge;
        style.BorderWidthTop = 2;
        style.ShadowColor = new Color(0, 0, 0, 0.4f);
        style.ShadowSize = 8;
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
            var b = new Button
            {
                Text = "  " + Look.NameOf(s).ToUpperInvariant(),
                Icon = Look.Icon(
                    s switch
                    {
                        Section.Offence => "glyph_offence",
                        Section.Defence => "glyph_defence",
                        Section.Economy => "glyph_economy",
                        Section.Intelligence => "glyph_intelligence",
                        _ => "glyph_satellite",
                    }
                ),
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new Vector2(0, 34),
                ToggleMode = true,
            };
            b.AddThemeConstantOverride("icon_max_width", 32);
            b.AddThemeFontSizeOverride("font_size", 15);
            b.AddThemeFontOverride("font", Look.Bold);
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var box = Look.Box(state == "normal" ? new Color(0, 0, 0, 0) : new Color(color, state == "hover" ? 0.10f : 0.20f), null, 1, 0, 14);
                box.BorderColor = color;
                box.BorderWidthBottom = state.Contains("pressed") ? 3 : 0;
                b.AddThemeStyleboxOverride(state, box);
            }
            b.AddThemeColorOverride("font_color", Look.Dim);
            b.AddThemeColorOverride("font_pressed_color", color);
            b.AddThemeColorOverride("font_hover_pressed_color", color);
            b.Pressed += () =>
            {
                _s.Audio.Ui("click", -6);
                Open(s);
            };
            b.TooltipText = $"F{tabs.GetChildCount() + 1}";
            _tabs[s] = b;
            tabs.AddChild(b.Grow());
        }
        var tree = Look.Button("RESEARCH", Research, 15, new Color("#d08bff"));
        tree.Icon = Look.Icon("glyph_rank");
        tree.AddThemeConstantOverride("icon_max_width", 30);
        tree.TooltipText = "The research tree: new weapons, better weapons and secret projects (F6)";
        tree.CustomMinimumSize = new Vector2(150, 34);
        tabs.AddChild(tree);
        var content = Look.Row(10).Grow(true, true);
        middle.AddChild(content);
        _side = Look.Column(1);
        _side.CustomMinimumSize = new Vector2(196, 0);
        content.AddChild(_side);
        var scroll = new ScrollContainer
        {
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
        }.Grow(true, true);
        content.AddChild(scroll);
        scroll.AddChild(_grid = Look.Row(14));

        var right = new PanelContainer { CustomMinimumSize = new Vector2(CardWidth, 0) };
        var line = Look.Box(new Color(1, 1, 1, 0.018f), null, 1, 0, 12);
        line.BorderColor = Look.Edge;
        line.BorderWidthLeft = 1;
        right.AddThemeStyleboxOverride("panel", line);
        var card = new SelectionCard();
        right.AddChild(card);
        card.Setup(_s, _c);
        row.AddChild(right);

        // the radar stands out above the bar
        var frame = Look.Panel(Look.Back, null, 6, 6);
        AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        frame.OffsetLeft = 6;
        frame.OffsetTop = -RadarSize - 6;
        frame.OffsetRight = RadarSize + 6;
        frame.OffsetBottom = -6;
        frame.AddChild(_map = new Minimap());
        _map.Setup(_s, _c, Goals);
        _satellite = Look.Button("", () => _s.SetSatellite(!_s.SatelliteView), 14);
        _satellite.Icon = Look.Icon("glyph_satellite");
        _satellite.AddThemeConstantOverride("icon_max_width", 34);
        _satellite.TooltipText = "Satellite view (Tab)";
        AddChild(_satellite);
        _satellite.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _satellite.OffsetLeft = 12;
        _satellite.OffsetTop = -RadarSize;
        _satellite.OffsetRight = 68;
        _satellite.OffsetBottom = -RadarSize + 34;
    }

    private void BuildTip()
    {
        _tip = Look.Panel(Look.Back, null, 10);
        _tip.MouseFilter = MouseFilterEnum.Ignore;
        _tip.Visible = false;
        _tip.AddChild(_tipBody = Look.Row(14));
        AddChild(_tip);
        _tip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _tip.GrowVertical = GrowDirection.Begin;
        _tip.OffsetLeft = RadarSize + 22;
        _tip.OffsetBottom = -BarHeight - 10;
        _tip.OffsetTop = _tip.OffsetBottom;
    }

    public IReadOnlyList<Item> Items => _items.Items;

    public IconButton? ButtonOf(string id) => _buttons.FirstOrDefault(b => b.Item.Id == id).Button;

    // ----- the five sections --------------------------------------------------------------

    public void Open(Section s, string? page = null)
    {
        _section = s;
        if (page != null)
            _page = page;
        _context = 0;
        Page();
    }

    private void OnSelection()
    {
        // a chosen factory shows what it makes, a construction rig shows all buildings
        var own = _c.Units.Where(e => e.Owner == _s.Me).ToList();
        int context =
            own.Count > 0 && own.All(e => e.Def == own[0].Def) && (own[0].Factory != null && own[0].Def.Produces.Length > 0 || own[0].Def.CanBuild)
                ? own[0].Id
                : 0;
        if (context != _context)
        {
            _context = context;
            Page();
        }
    }

    private void Page()
    {
        foreach (var (s, b) in _tabs)
            b.SetPressedNoSignal(_context == 0 && s == _section);
        foreach (var c in _grid.GetChildren())
        {
            _grid.RemoveChild(c);
            c.QueueFree();
        }
        _buttons.Clear();
        ShowTip(null);
        var maker = _s.World.Get(_context);
        if (maker != null)
        {
            if (maker.Def.CanBuild)
                foreach (var g in _items.Items.OfType<Catalogue.EntityItem>().Where(i => i.Def.IsBuilding).GroupBy(i => i.Section))
                    Group(Look.NameOf(g.Key), g, Look.Of(g.Key));
            else
                Group(
                    _s.Player.NameOf(maker.Def),
                    _items.Items.OfType<Catalogue.EntityItem>().Where(i => !i.Def.IsBuilding && maker.Def.Produces.Contains(i.Def.Role)),
                    Look.Accent
                );
        }
        else if (_section == Section.Offence)
            Group(_page, _items.Items.Where(i => i.Section == Section.Offence && Catalogue.PageName(i) == _page), Look.Of(_section));
        else
        {
            var mine = _items.Items.Where(i => i.Section == _section).ToList();
            Group("Buildings", mine.Where(i => i is Catalogue.EntityItem { Def.IsBuilding: true }), Look.Of(_section));
            Group("Units", mine.Where(i => i is Catalogue.EntityItem { Def.IsBuilding: false }), Look.Of(_section));
            Group("Operations", mine.Where(i => i is Catalogue.OperationItem), Look.Of(_section));
        }
        Side();
        Fit();
        RefreshButtons();
    }

    /// <summary>Makes the buttons narrower when a page is wider than the space for it, so that nothing hides behind the right panel.</summary>
    private void Fit()
    {
        var grids = _grid.GetChildren().Select(box => box.GetChild(1)).OfType<GridContainer>().ToList();
        if (grids.Count == 0)
            return;
        float room = GetViewportRect().Size.X - RadarSize - 14 - CardWidth - (_side.Visible ? 206 : 0) - 8;
        float gaps = (grids.Count - 1) * 14 + grids.Sum(g => (g.Columns - 1) * 4);
        float width = Math.Clamp(MathF.Floor((room - gaps) / grids.Sum(g => g.Columns)), 58, 126);
        foreach (var (b, item) in _buttons)
        {
            b.CustomMinimumSize = new Vector2(width, 84);
            b.Title = width >= 74 ? item.Name : "";
        }
    }

    private void Group(string title, IEnumerable<Item> items, Color color)
    {
        var list = items.ToList();
        if (list.Count == 0)
            return;
        var box = Look.Column(2);
        box.AddChild(Look.Label(title.ToUpperInvariant(), 11, color.Lerp(Look.Dim, 0.4f), true));
        var grid = new GridContainer { Columns = Math.Max(1, (list.Count + 1) / 2), MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var item in list)
        {
            var b = IconButton.Of(116, 84);
            b.Icon = item.Icon;
            b.Title = item.Name;
            b.Tint = Look.Of(item.Section);
            b.Clicked = () =>
            {
                _s.Audio.Ui("click", -6);
                item.Click(Input.IsKeyPressed(Key.Shift));
                _wait = 0;
            };
            b.RightClicked = () =>
            {
                item.RightClick();
                _wait = 0;
            };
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
            b.Enabled = st.Ready;
            b.Locked = st.Locked;
            b.Progress = st.Progress;
            b.Active = st.Active;
            b.Badge = st.Count > 0 ? st.Count.ToString() : "";
            b.Corner = st.Cost > 0 ? "$" + st.Cost : "";
            b.CornerColor = st.Why == "Not enough money" ? Look.Bad : Look.Text;
            b.Refresh();
        }
        if (_tipItem != null)
        {
            FillTip();
            PlaceTip();
        }
    }

    private void ShowTip(Item? item)
    {
        _tipItem = item;
        _tip.Visible = item != null;
        if (item != null)
        {
            FillTip();
            PlaceTip();
        }
    }

    /// <summary>The explanation stands beside the radar, and moves aside while a live picture is shown there.</summary>
    private void PlaceTip()
    {
        _tip.OffsetLeft = _livePicture.Visible ? _livePicture.OffsetLeft + _livePicture.Size.X + 10 : RadarSize + 22;
        _tip.OffsetRight = _tip.OffsetLeft;
    }

    private string _tipKey = "";

    private void FillTip()
    {
        var item = _tipItem!;
        var st = item.State();
        string key = item.Id + st.Why + st.Cost + item.Facts();
        if (key == _tipKey && _tipBody.GetChildCount() > 0)
            return;
        _tipKey = key;
        _tipBody.Empty();
        _tipBody.AddChild(Look.Framed(item.Icon, 186, 124, Look.Of(item.Section).Darkened(0.2f)));
        var text = Look.Column(3);
        _tipBody.AddChild(text);
        var head = Look.Row(14);
        head.AddChild(Look.Label(item.Name, 20, Look.Of(item.Section).Lightened(0.25f), true));
        if (st.Cost > 0)
            head.AddChild(Look.Label(Look.Money(st.Cost), 18, st.Why == "Not enough money" ? Look.Bad : Look.Of(Section.Economy), true));
        text.AddChild(head);
        text.AddChild(Look.Paragraph(item.Text, 15, 560));
        string good = item.Good();
        if (good != "")
            text.AddChild(Look.Paragraph(good + ".", 14, 560, Look.Good));
        string facts = item.Facts();
        if (facts != "")
            text.AddChild(Look.Paragraph(facts, 14, 560, Look.Dim));
        if (st.Why != "")
            text.AddChild(Look.Label(st.Why, 15, st.Why is "In progress" or "Finished" ? Look.Good : Look.Bad, true));
        _tip.ResetSize();
        _tip.OffsetBottom = -BarHeight - 10;
        _tip.OffsetTop = _tip.OffsetBottom;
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
            _side.AddChild(
                Look.Paragraph(
                    maker.Def.CanBuild
                        ? "Choose a building and click on the map. The rig drives there and builds it."
                        : "Click to order, Shift for five, right-click to cancel.",
                    13,
                    190,
                    Look.Dim
                )
            );
            return;
        }
        switch (_section)
        {
            case Section.Offence:
                foreach (string page in Catalogue.OffencePages)
                {
                    if (!_items.Items.Any(i => i.Section == Section.Offence && Catalogue.PageName(i) == page))
                        continue;
                    var b = new Button
                    {
                        Text = page,
                        Alignment = HorizontalAlignment.Left,
                        FocusMode = FocusModeEnum.None,
                        CustomMinimumSize = new Vector2(0, 20),
                    };
                    b.AddThemeFontSizeOverride("font_size", 13);
                    bool on = page == _page;
                    foreach (string s in new[] { "normal", "hover", "pressed" })
                    {
                        var box = Look.Box(
                            new Color(
                                Look.Of(Section.Offence),
                                on ? 0.22f
                                    : s == "normal" ? 0
                                    : 0.1f
                            ),
                            null,
                            1,
                            0,
                            10
                        );
                        box.ContentMarginTop = box.ContentMarginBottom = 1;
                        box.BorderColor = Look.Of(Section.Offence);
                        box.BorderWidthLeft = on ? 3 : 0;
                        b.AddThemeStyleboxOverride(s, box);
                    }
                    b.AddThemeColorOverride("font_color", on ? Look.Of(Section.Offence).Lightened(0.3f) : Look.Dim);
                    b.Pressed += () =>
                    {
                        _s.Audio.Ui("click", -6);
                        Open(Section.Offence, page);
                    };
                    _side.AddChild(b);
                }
                break;
            case Section.Economy:
                Line("Raw materials", () => Rate(p.Income.Materials));
                Line("Oil", () => Rate(p.Income.Oil));
                Line("Cities", () => Rate(p.Income.Cities));
                Line("World trade", () => Rate(p.Income.Trade), () => p.Income.TradeLoss > 40 ? Look.Bad : Look.Good);
                Line("Other", () => Rate(p.Income.Domestic + p.Income.Interest + p.Income.Aid));
                var problem = Look.Paragraph("", 12, 192, Look.Bad);
                _side.AddChild(problem);
                _live.Add(() =>
                {
                    problem.Text = p.Income.TradeProblem;
                    problem.TooltipText = p.Income.TradeAdvice;
                    problem.MouseFilter = MouseFilterEnum.Stop;
                });
                break;
            case Section.Intelligence:
                _side.AddChild(Look.Label("WHAT WE KNOW", 12, Look.Of(Section.Intelligence), true));
                foreach (var foe in w.Fighters.Where(f => f.Team != p.Team).Take(4))
                {
                    var bar = TopBar.Meter(190, Look.Of(Section.Intelligence));
                    var name = Look.Label("", 13);
                    _side.AddChild(name);
                    _side.AddChild(bar);
                    _live.Add(() =>
                    {
                        bar.Value = p.Intel[foe.Id] / 100;
                        name.Text =
                            $"{foe.Country.Name}: {p.IntelLevel(foe.Id) switch { 0 => "nothing", 1 => "rough picture", 2 => "buildings", 3 => "buildings and units", _ => "everything, live" }}";
                    });
                }
                _side.AddChild(Look.Paragraph("More knowledge lets satellites zoom in closer and shows more on the radar.", 12, 192, Look.Dim));
                break;
            case Section.Defence:
                _side.AddChild(Look.Label("READY FOR DEFENCE", 12, Look.Of(Section.Defence), true));
                Line("Guns", () => Count(Role.GunTurret, Role.AntiTankTurret, Role.Bunker, Role.CoastalBattery));
                Line("Air defence", () => Count(Role.SamSite, Role.Sam, Role.AntiAir));
                Line("Interceptors", () => Count(Role.InterceptorSite));
                Line("Missiles stopped", () => p.Stats.MissilesStopped.ToString());
                break;
            case Section.Satellite:
                _side.AddChild(Look.Label("SATELLITES", 12, Look.Of(Section.Satellite), true));
                var state = Look.Paragraph("", 13, 192, Look.Dim);
                _side.AddChild(state);
                _live.Add(() =>
                    state.Text =
                        !w.Owns(p.Id, Role.SatelliteUplink) ? "Build a Satellite Ground Station to see enemy bases from orbit."
                        : w.Tick < p.SatelliteJamUntil ? "Our satellites are blinded!"
                        : p.Blackout ? "No electricity for the ground station."
                        : "Connected. How close you can zoom depends on your intelligence."
                );
                var view = Look.Button("SATELLITE VIEW  (Tab)", () => _s.SetSatellite(!_s.SatelliteView), 14, Look.Of(Section.Satellite));
                _side.AddChild(view);
                break;
        }
        foreach (var a in _live)
            a();

        string Rate(float perMinute) =>
            (perMinute >= 0 ? "+" : "") + ((int)MathF.Round(perMinute)).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string Count(params Role[] roles) => roles.Sum(r => w.Count(p.Id, r)).ToString();
        void Line(string name, Func<string> value, Func<Color>? color = null)
        {
            var row = Look.Row(4);
            row.AddChild(Look.Label(name, 14, Look.Dim).Grow());
            var l = Look.Label("", 14, Look.Text, true, HorizontalAlignment.Right);
            row.AddChild(l);
            _side.AddChild(row);
            _live.Add(() =>
            {
                l.Text = value();
                if (color != null)
                    l.AddThemeColorOverride("font_color", color());
            });
        }
    }

    // ----- every frame ---------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        Voice.Update();
        if (_s.SatelliteView)
            SatelliteFloor();
        if ((_wait -= delta) > 0)
            return;
        _wait = 0.1;
        RefreshButtons();
        if ((_slow -= 0.1) > 0)
            return;
        _slow = 0.3;
        foreach (var a in _live)
            a();
        bool uplink = _s.World.Owns(_s.Me, Role.SatelliteUplink);
        _satellite.Disabled = !uplink && !_s.SatelliteView;
        _satellite.TooltipText = _satellite.Disabled ? "Needs a Satellite Ground Station" : "Satellite view (Tab)";
    }

    /// <summary>The better our intelligence about the owner of a place, the closer the satellite may look.</summary>
    private void SatelliteFloor()
    {
        var (w, p) = (_s.World, _s.Player);
        var focus = _s.Rig.Focus.ToSim();
        if (_s.SeeAll || w.Vision.Visible(p.Id, focus))
        {
            _s.Rig.SatelliteFloor = 60;
            return;
        }
        var near = w.Fighters.Where(f => f.Team != p.Team).OrderBy(f => V2.Distance(f.Home, focus)).FirstOrDefault();
        int level =
            !w.Owns(p.Id, Role.SatelliteUplink) || p.Blackout || w.Tick < p.SatelliteJamUntil ? 0
            : w.Tick < p.LiveFeedUntil ? 4
            : near == null ? 0
            : p.IntelLevel(near.Id);
        _s.Rig.SatelliteFloor = new[] { 900f, 620, 400, 240, 90 }[level];
    }

    /// <summary>Opens or closes the research tree. The battle waits meanwhile.</summary>
    public void Research()
    {
        if (_research != null)
        {
            _research.QueueFree();
            _research = null;
            _s.Paused = false;
            return;
        }
        if (_window != null || _s.World.Over)
            return;
        _c.Cancel();
        _s.Paused = true;
        AddChild(_research = new ResearchScreen());
        _research.Setup(_s, Research, d =>
        {
            Research();
            _c.StartPlacing(d);
        });
    }

    // ----- events ------------------------------------------------------------------------------------

    private void OnEvent(SimEvent e)
    {
        switch (e.Kind)
        {
            case SimEventKind.Notice:
                _feed.Show(e);
                if (e.Id == "rank_up" && e.Player == _s.Me)
                    AddChild(new Promotion(_s, Research));
                break;
            case SimEventKind.MatchOver:
                GetTree().CreateTimer(2.5).Timeout += () => EndScreen(e.Player == _s.Player.Team);
                break;
            case SimEventKind.Broadcast when e.Player == _s.Me:
                Tv.Open();
                break;
            case SimEventKind.BroadcastReply when e.Player == _s.Me:
                Tv.Reply(e.Text);
                break;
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

    private void CloseWindow()
    {
        _window?.QueueFree();
        _window = null;
    }

    public void PauseMenu()
    {
        if (_research != null)
        {
            Research();
            return;
        }
        if (_window != null)
        {
            CloseWindow();
            _s.Paused = false;
            return;
        }
        _s.Paused = true;
        var body = Window("PAUSED", Look.Accent, 420);
        body.AddChild(
            Look.Button(
                "Continue",
                () =>
                {
                    CloseWindow();
                    _s.Paused = false;
                },
                20,
                Look.Accent
            )
        );
        body.AddChild(
            Look.Button(
                "Options",
                () =>
                {
                    var o = new OptionsPanel();
                    _window!.AddChild(o);
                    o.Setup(() => o.QueueFree());
                },
                18
            )
        );
        body.AddChild(Look.Button("Start this battle again", () => _leave("again"), 18));
        body.AddChild(
            Look.Button(
                "Give up",
                () =>
                {
                    CloseWindow();
                    _s.Paused = false;
                    _s.Order(new Command(CommandKind.Surrender, _s.Me));
                },
                18
            )
        );
        body.AddChild(Look.Button("Leave to main menu", () => _leave("menu"), 18));
    }

    public void EndScreen(bool won)
    {
        _s.Audio.Ui(won ? "victory" : "defeat");
        Voice.Say(won ? "Victory is ours, commander." : "We have been defeated.");
        _s.SetSeeAll(true);
        var body = Window(won ? "VICTORY" : "DEFEAT", won ? Look.Good : Look.Bad, 860);
        body.AddChild(
            Look.Label(
                $"{_s.World.Map.Layout[..1].ToUpperInvariant() + _s.World.Map.Layout[1..]} map in {_s.World.Location.Name}  ·  {Look.Clock(_s.World.Time)}",
                16,
                Look.Dim,
                false,
                HorizontalAlignment.Center
            )
        );
        var players = _s.World.Fighters.ToList();
        var table = new GridContainer { Columns = players.Count + 1 };
        table.AddThemeConstantOverride("h_separation", 34);
        table.AddThemeConstantOverride("v_separation", 7);
        body.AddChild(table);
        table.AddChild(new Control());
        foreach (var p in players)
        {
            var h = Look.Row(10);
            h.AddChild(Look.Picture(Look.Flag(p.Country.Id), 48, 32));
            h.AddChild(Look.Label(p.Country.Name, 19, _s.TeamColor(p.Id).Lightened(0.3f), true));
            table.AddChild(h);
        }
        void Row(string name, Func<Player, string> value)
        {
            table.AddChild(Look.Label(name, 16, Look.Dim));
            foreach (var p in players)
                table.AddChild(Look.Label(value(p), 17, null, true));
        }
        Row("Money earned", p => Look.Money(p.Stats.MoneyEarned));
        Row("Units built", p => p.Stats.UnitsBuilt.ToString());
        Row("Units destroyed", p => p.Stats.UnitsKilled.ToString());
        Row("Units lost", p => p.Stats.UnitsLost.ToString());
        Row("Buildings destroyed", p => p.Stats.BuildingsKilled.ToString());
        Row("Buildings lost", p => p.Stats.BuildingsLost.ToString());
        Row("Strikes flown", p => p.Stats.StrikesFlown.ToString());
        Row("Missiles stopped", p => p.Stats.MissilesStopped.ToString());
        Row("Civilians harmed", p => p.Stats.CiviliansHarmed.ToString());
        Row("World opinion", p => $"{p.Opinion:0}%");
        var row = Look.Row(12);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        row.AddChild(Look.Button("Look around", CloseWindow, 18));
        row.AddChild(Look.Button("Play again", () => _leave("again"), 18));
        row.AddChild(Look.Button("Main menu", () => _leave("menu"), 18, Look.Accent));
        body.AddChild(row);
    }
}
