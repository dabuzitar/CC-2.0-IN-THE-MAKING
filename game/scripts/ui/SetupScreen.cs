using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>Match setup: both countries, the battlefield, the weather and which weapons are allowed.</summary>
public partial class SetupScreen : Node
{
    private enum Choice
    {
        Me,
        Foe,
        Place,
    }

    private Game _game = null!;
    private GameData _data = null!;
    private GlobeView _globe = null!;
    private Control _ui = null!;
    private CountryCard _mine = null!,
        _theirs = null!;
    private VBoxContainer _difficulty = null!;
    private HBoxContainer _weathers = null!;
    private Control? _list;
    private LineEdit? _search;
    private GridContainer? _names;
    private readonly Dictionary<Choice, Button> _tabs = [];
    private readonly Dictionary<Choice, Color> _colors = [];
    private Label _hover = null!,
        _where = null!;
    private Choice _choice = Choice.Me;
    private static MatchSettings _set = new() { Location = "" };
    private static string _me = "",
        _foe = "",
        _place = "",
        _level = "medium";
    private bool _drag;
    private float _moved;
    private Vector2 _mouse;

    public static readonly (RuleGroup Group, string Icon, string Name, string Text)[] Switches =
    [
        (RuleGroup.Nuclear, "nuclear", "Nuclear weapons", "Nuclear silos, warheads and nuclear strikes"),
        (RuleGroup.LongRange, "ballistic", "Ballistic missiles", "Missile complexes, ballistic and cruise missile launchers"),
        (RuleGroup.Aircraft, "airRaid", "Jets and helicopters", "All aircraft with a crew, and air bases"),
        (RuleGroup.Ships, "sea", "Warships", "Ships, submarines and shipyards"),
        (RuleGroup.Drones, "droneSwarm", "Drones", "Unmanned aircraft and drone swarms"),
        (RuleGroup.Satellites, "satellite", "Satellites", "Ground stations and all satellite operations"),
    ];

    public void Setup(Game game)
    {
        _game = game;
        _data = game.Data;
        Look.Sounds = game.Click;
        if (_me == "")
        {
            _me = Known(Settings.Now.Country, "averica");
            _foe = Known(Settings.Now.Opponent, "rusovia");
            _place = _foe;
            _set.MapSize = "medium";
        }
        _globe = new GlobeView { Idle = false };
        AddChild(_globe);
        _ui = new Control { Theme = Look.Theme(), MouseFilter = Control.MouseFilterEnum.Pass };
        AddChild(_ui);
        _ui.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Look.FitInto(_ui, 1760, 1046);
        _ui.GuiInput += OnGlobe;

        var title = Look.Label("SKIRMISH", 38, null, true);
        _ui.AddChild(title);
        title.Position = new Vector2(28, 14);
        var back = Look.Button("BACK", game.Menu, 17, null, 120);
        _ui.AddChild(back);
        back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        back.OffsetLeft = -148;
        back.OffsetRight = -28;
        back.OffsetTop = 18;
        back.OffsetBottom = 54;

        // what a click on the planet chooses
        var tabs = Look.Row(6);
        _ui.AddChild(tabs);
        tabs.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        tabs.GrowHorizontal = Control.GrowDirection.Both;
        tabs.OffsetTop = 20;
        foreach (
            var (c, text, color) in new[]
            {
                (Choice.Me, "YOUR COUNTRY", new Color("#4aa3ff")),
                (Choice.Foe, "OPPONENT", new Color("#ff5a45")),
                (Choice.Place, "BATTLEFIELD", Look.Accent),
            }
        )
        {
            var b = Look.Button(text, () => Choose(c), 16, color, 170);
            _tabs[c] = b;
            _colors[c] = color;
            tabs.AddChild(b);
        }
        tabs.AddChild(Look.Button("LIST AND SEARCH", ToggleList, 16));
        _hover = Look.Label("", 22, null, true, HorizontalAlignment.Center);
        _hover.AddThemeConstantOverride("outline_size", 8);
        _hover.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        _ui.AddChild(_hover);
        _hover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _hover.OffsetTop = 74;
        _hover.OffsetBottom = 110;

        _ui.AddChild(_mine = new CountryCard());
        _mine.Setup("YOU", new Color("#4aa3ff"), 432);
        _mine.Position = new Vector2(24, 70);
        _ui.AddChild(_theirs = new CountryCard());
        _theirs.Setup("COMPUTER", new Color("#ff5a45"), 432);
        _theirs.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _theirs.GrowHorizontal = Control.GrowDirection.Begin;
        _theirs.OffsetRight = -24;
        _theirs.OffsetLeft = -456;
        _theirs.OffsetTop = 70;
        _difficulty = Look.Column(4);
        Battlefield();
        Refresh();
        _globe.Show(_me, _foe);
    }

    private string Known(string id, string other) =>
        _data.Countries.ContainsKey(id) ? id
        : _data.Countries.ContainsKey(other) ? other
        : _data.Countries.Keys.First();

    private void Choose(Choice c)
    {
        _choice = c;
        Refresh();
        _globe.Show(
            c switch
            {
                Choice.Me => _me,
                Choice.Foe => _foe,
                _ => _place,
            }
        );
    }

    private void Pick(string id)
    {
        switch (_choice)
        {
            case Choice.Me:
                if (id == _foe)
                    _foe = _me;
                _me = id;
                break;
            case Choice.Foe:
                if (id == _me)
                    _me = _foe;
                _foe = id;
                break;
            default:
                _place = id;
                break;
        }
        if (!Fits(_data.Weathers[_set.Weather]))
            _set.Weather = "clear";
        _game.Click("select");
        Refresh();
        _globe.Show(id);
    }

    private bool Fits(WeatherDef w) => w.Biomes.Length == 0 || w.Biomes.Contains(_data.Countries[_place].Biome);

    private void Refresh()
    {
        foreach (var (c, b) in _tabs)
        {
            b.AddThemeStyleboxOverride(
                "normal",
                Look.Box(c == _choice ? _colors[c].Darkened(0.45f) : Look.Back, c == _choice ? _colors[c].Lightened(0.3f) : _colors[c].Darkened(0.4f), 2, 4, 14)
            );
            b.AddThemeColorOverride("font_color", c == _choice ? Colors.White : _colors[c]);
        }
        _mine.Show(_data, _data.Countries[_me], Below(true));
        _difficulty.GetParent()?.RemoveChild(_difficulty);
        _difficulty.Empty();
        var row = Look.Row(6);
        foreach (var d in _data.Difficulties.Values)
            row.AddChild(
                Look.Button(
                        d.Name.ToUpperInvariant(),
                        () =>
                        {
                            _level = d.Id;
                            Refresh();
                        },
                        16,
                        d.Id == _level
                            ? d.Id switch
                            {
                                "easy" => Look.Good,
                                "hard" => Look.Bad,
                                _ => Look.Warn,
                            }
                            : null
                    )
                    .Grow()
            );
        _difficulty.AddChild(row);
        _difficulty.AddChild(Look.Paragraph(_data.Difficulties[_level].Description, 13, 396, Look.Dim));
        _theirs.Show(_data, _data.Countries[_foe], _difficulty, Below(false));
        _mine.ResetSize();
        _theirs.ResetSize();
        _globe.Mark(_me, _foe, _place);
        Weathers();
    }

    private Control Below(bool mine)
    {
        var row = Look.Row(6);
        row.AddChild(Look.Button("SEE ALL WEAPONS", Arsenal, 15).Grow());
        row.AddChild(
            Look.Button(
                "RANDOM",
                () =>
                {
                    var c = _choice;
                    _choice = mine ? Choice.Me : Choice.Foe;
                    Pick(_data.Countries.Keys.ElementAt((int)(GD.Randi() % _data.Countries.Count)));
                    _choice = c;
                    Refresh();
                },
                15
            )
        );
        return row;
    }

    // ----- battlefield ------------------------------------------------------------------

    private void Battlefield()
    {
        var panel = Look.Panel(Look.Back, Look.Accent.Darkened(0.45f), 16, 6);
        _ui.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.GrowVertical = Control.GrowDirection.Begin;
        panel.OffsetBottom = -20;
        var all = Look.Column(8);
        panel.AddChild(all);
        var head = Look.Row(12);
        head.AddChild(Look.Label("BATTLEFIELD", 14, Look.Accent, true));
        head.AddChild(_where = Look.Label("", 17, null, true));
        all.AddChild(head);
        var first = Look.Row(26);
        all.AddChild(first);
        Options(first, "MAP", [("small", "Small"), ("medium", "Medium"), ("large", "Large")], () => _set.MapSize, v => _set.MapSize = v);
        Options(first, "TIME", [("dawn", "Dawn"), ("day", "Day"), ("dusk", "Dusk"), ("night", "Night")], () => _set.Time, v => _set.Time = v);
        Options(
            first,
            "START MONEY",
            [("5000", "5,000"), ("10000", "10,000"), ("20000", "20,000"), ("50000", "50,000")],
            () => _set.StartMoney.ToString(),
            v => _set.StartMoney = int.Parse(v)
        );
        all.AddChild(Look.Label("WEATHER", 12, Look.Dim, true));
        all.AddChild(_weathers = Look.Row(5));
        all.AddChild(Look.Label("WEAPONS ALLOWED IN THIS MATCH  (click to switch off)", 12, Look.Dim, true));
        var rules = Look.Row(6);
        all.AddChild(rules);
        foreach (var (g, icon, name, text) in Switches)
        {
            var b = IconButton.Of(148, 74);
            b.Icon = Look.Icon("glyph_" + icon);
            b.TooltipText = text;
            var label = Look.Label(name, 13, null, true, HorizontalAlignment.Center);
            var box = Look.Column(2);
            box.AddChild(b);
            box.AddChild(label);
            void Paint()
            {
                bool on = !_set.Disabled.Contains(g);
                b.Locked = !on;
                b.Active = on;
                b.Tint = on ? Look.Good : Look.Bad;
                b.Corner = on ? "ON" : "OFF";
                b.CornerColor = on ? Look.Good : Look.Bad;
                label.AddThemeColorOverride("font_color", on ? Look.Text : Look.Bad);
                b.Refresh();
            }
            b.Clicked = () =>
            {
                if (!_set.Disabled.Remove(g))
                    _set.Disabled.Add(g);
                _game.Click("click");
                Paint();
            };
            Paint();
            rules.AddChild(box);
        }
        all.AddChild(Look.Button("START BATTLE", Start, 28, Look.Accent));
    }

    private static void Options(Container to, string title, (string Id, string Name)[] options, Func<string> now, Action<string> set)
    {
        var box = Look.Column(4);
        box.AddChild(Look.Label(title, 12, Look.Dim, true));
        var row = Look.Row(4);
        box.AddChild(row);
        void Fill()
        {
            row.Empty();
            foreach (var (id, name) in options)
                row.AddChild(
                    Look.Button(
                        name,
                        () =>
                        {
                            set(id);
                            Fill();
                        },
                        15,
                        now() == id ? Look.Accent : null
                    )
                );
        }
        Fill();
        to.AddChild(box);
    }

    private void Weathers()
    {
        var c = _data.Countries[_place];
        _where.Text = $"{c.Name}, {_data.Biomes[c.Biome].Name.ToLowerInvariant()}  ·  fought over: {c.TradeRoute}";
        _weathers.Empty();
        foreach (var w in _data.Weathers.Values)
        {
            var b = Look.Button(
                w.Name,
                () =>
                {
                    _set.Weather = w.Id;
                    Weathers();
                },
                15,
                w.Id == _set.Weather ? Look.Accent : null
            );
            b.Disabled = !Fits(w);
            b.TooltipText = b.Disabled ? "Does not happen in this climate" : w.Description;
            _weathers.AddChild(b);
        }
    }

    private void Start()
    {
        var s = Settings.Now;
        s.Country = _me;
        s.Opponent = _foe;
        s.Save();
        _set.Location = _place;
        _set.Seed = (int)(GD.Randi() % 100000) + 1;
        _set.Players =
        [
            new PlayerSetup
            {
                Country = _me,
                Computer = false,
                Team = 1,
            },
            new PlayerSetup
            {
                Country = _foe,
                Difficulty = _level,
                Team = 2,
            },
        ];
        _game.Battle(_set);
    }

    // ----- list of all countries ------------------------------------------------------------

    private void ToggleList()
    {
        if (_list != null)
        {
            _list.QueueFree();
            _list = null;
            return;
        }
        var panel = Look.Panel(Look.Back, null, 16, 6);
        _list = panel;
        _ui.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.OffsetTop = 72;
        var all = Look.Column(8);
        panel.AddChild(all);
        _search = new LineEdit
        {
            PlaceholderText = "Search a country, region or style ...",
            CustomMinimumSize = new Vector2(860, 40),
            ClearButtonEnabled = true,
        };
        _search.AddThemeFontSizeOverride("font_size", 18);
        _search.TextChanged += _ => FillList();
        all.AddChild(_search);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(860, 520), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        all.AddChild(scroll);
        _names = new GridContainer { Columns = 4 };
        _names.AddThemeConstantOverride("h_separation", 6);
        _names.AddThemeConstantOverride("v_separation", 6);
        scroll.AddChild(_names.Grow());
        FillList();
        _search.GrabFocus();
    }

    private void FillList()
    {
        _names!.Empty();
        string q = _search!.Text.Trim();
        bool Match(CountryDef c) =>
            q == ""
            || new[]
            {
                c.Name,
                c.Region,
                c.Capital,
                c.People,
                _data.Doctrines[c.Doctrine].Name,
                _data.Economies[c.Economy].Name,
                _data.IntelSystems[c.Intelligence].Name,
                _data.Artilleries[c.Artillery].Name,
            }.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase));
        foreach (var c in _data.Countries.Values.Where(Match).OrderBy(c => c.Name))
        {
            var b = new Button
            {
                Text = " " + c.Name,
                Icon = Look.Flag(c.Id),
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(206, 40),
                FocusMode = Control.FocusModeEnum.None,
                ClipText = true,
                TooltipText = $"{c.Region}: {c.Summary}",
            };
            b.AddThemeConstantOverride("icon_max_width", 42);
            b.AddThemeFontSizeOverride("font_size", 15);
            if (c.Id == _me || c.Id == _foe)
                b.AddThemeColorOverride("font_color", c.Id == _me ? new Color("#63b1ff") : new Color("#ff7a66"));
            b.Pressed += () =>
            {
                ToggleList();
                Pick(c.Id);
            };
            _names.AddChild(b);
        }
    }

    // ----- weapons of both sides --------------------------------------------------------------

    private void Arsenal()
    {
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.72f) };
        _ui.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer();
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = Look.Panel(Look.Back, null, 22, 6);
        center.AddChild(panel);
        var all = Look.Column(10);
        panel.AddChild(all);
        all.AddChild(Look.Label("WEAPONS OF BOTH SIDES", 28, Look.Accent, true, HorizontalAlignment.Center));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(1560, 760), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        all.AddChild(scroll);
        var sides = Look.Row(40);
        scroll.AddChild(sides);
        foreach (string id in new[] { _me, _foe })
        {
            var c = _data.Countries[id];
            var column = Look.Column(6);
            column.CustomMinimumSize = new Vector2(750, 0);
            sides.AddChild(column);
            var head = Look.Row(12);
            head.AddChild(Look.Picture(Look.Flag(id), 72, 48));
            head.AddChild(Look.Label(c.Name, 28, id == _me ? new Color("#63b1ff") : new Color("#ff7a66"), true));
            column.AddChild(head);
            var units = c.Arsenal.Select(a => _data.Entities[a]).Where(e => e.Cost > 0).ToList();
            foreach (
                var (name, want) in new (string, Func<EntityDef, bool>)[]
                {
                    ("Infantry", e => e.Kind == EntityKind.Infantry),
                    ("Vehicles", e => e.Kind == EntityKind.Vehicle),
                    ("Aircraft and drones", e => e.Kind is EntityKind.Jet or EntityKind.Helicopter or EntityKind.Drone),
                    ("Ships and submarines", e => e.IsNaval),
                    ("Defences and strategic weapons", e => e.IsBuilding && (e.Weapons.Length > 0 || e.Super != null)),
                }
            )
            {
                var list = units.Where(want).ToList();
                if (list.Count == 0)
                    continue;
                column.AddChild(Look.Label(name.ToUpperInvariant(), 13, Look.Dim, true));
                var grid = new GridContainer { Columns = 6 };
                grid.AddThemeConstantOverride("h_separation", 6);
                grid.AddThemeConstantOverride("v_separation", 6);
                foreach (var e in list)
                {
                    bool off = _set.Disabled.Contains(e.Group);
                    var box = Look.Column(0);
                    var b = IconButton.Of(118, 78);
                    b.Icon = Look.Photo(e.Id, c);
                    b.Locked = off;
                    b.Corner = off ? "OFF" : "$" + e.Cost;
                    b.CornerColor = off ? Look.Bad : Look.Text;
                    b.TooltipText = e.Description;
                    string title = c.Signature.Unit == e.Id ? c.Signature.Name : e.Name;
                    var l = Look.Label(
                        title,
                        12,
                        c.Signature.Unit == e.Id ? Look.Accent
                            : off ? Look.Bad
                            : Look.Text,
                        false,
                        HorizontalAlignment.Center
                    );
                    l.CustomMinimumSize = new Vector2(118, 32);
                    l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    l.VerticalAlignment = VerticalAlignment.Top;
                    box.AddChild(b);
                    box.AddChild(l);
                    grid.AddChild(box);
                }
                column.AddChild(grid);
            }
        }
        all.AddChild(Look.Button("CLOSE", () => shade.QueueFree(), 20, Look.Accent));
    }

    // ----- planet ---------------------------------------------------------------------------------

    private void OnGlobe(InputEvent e)
    {
        switch (e.XformedBy(Transform2D.Identity.Scaled(_ui.Scale))) // the planet fills the window, however small the interface is
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } m:
                if (m.Pressed)
                {
                    _drag = true;
                    _moved = 0;
                    break;
                }
                if (_drag && _moved < 6 && m.ButtonIndex == MouseButton.Left && _globe.CountryAt(m.Position) is { } id)
                    Pick(id);
                _drag = false;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                _globe.Zoom(1);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                _globe.Zoom(-1);
                break;
            case InputEventMouseMotion m:
                _mouse = m.Position;
                if (_drag)
                {
                    _moved += m.Relative.Length();
                    _globe.Drag(m.Relative);
                }
                break;
        }
    }

    public override void _Process(double delta)
    {
        string? id = GetViewport().GuiGetHoveredControl() == _ui && !_drag ? _globe.CountryAt(_mouse) : null;
        _globe.Hover(id);
        _hover.Text = id == null ? "" : _data.Countries[id].Name;
    }

    /// <summary>For automatic pictures.</summary>
    public void Open(string what)
    {
        if (what == "list")
            ToggleList();
        else if (what == "arsenal")
            Arsenal();
    }
}
