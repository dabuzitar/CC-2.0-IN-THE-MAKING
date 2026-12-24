using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>
/// Lower right corner: photograph, state, queue and orders of whatever is selected, friend or foe.
/// Bombs, missiles and secured areas have files of their own.
/// </summary>
public partial class SelectionCard : VBoxContainer
{
    private BattleScene _s = null!;
    private Commander _c = null!;
    private readonly List<Action> _live = [];
    private string _key = "";
    private double _wait;
    public const int Wide = 416;

    public void Setup(BattleScene scene, Commander commander)
    {
        (_s, _c) = (scene, commander);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 5);
        _c.Changed += Build;
        Build();
    }

    public override void _Process(double delta)
    {
        if ((_wait -= delta) > 0)
            return;
        _wait = 0.1;
        if (Key() != _key)
            Build();
        foreach (var a in _live)
            a();
    }

    private string Key()
    {
        var one = _c.Selected.Count == 1 ? _s.World.Get(_c.Selected[0]) : null;
        return string.Join(",", _c.Selected.Take(40))
            + Settings.Now.Mouse
            + _s.Player.Upgrades.Count
            + (_s.World.Guards.Get(_c.Area) is { } area ? $"|{area.Id}:{string.Join(",", area.Units)}" : "")
            + (
                one == null
                    ? ""
                    : $"|{one.Owner}{one.Site == null}{one.Cargo?.Count}{(one.Factory is { Queue.Count: > 0 } f ? string.Join(",", f.Queue.Select(q => q.Def.Id)) : "")}"
            );
    }

    private void Build()
    {
        this.Empty();
        _live.Clear();
        _key = Key();
        if (_s.World.Guards.Get(_c.Area) is { } area)
        {
            Area(area);
            foreach (var a in _live)
                a();
            return;
        }
        var units = _c.Units.ToList();
        if (units.Count == 0)
        {
            Overview();
            return;
        }
        if (units.Count == 1)
            Single(units[0]);
        else
            Many(units);
        AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow(false, true));
        Orders(units);
        foreach (var a in _live)
            a();
    }

    /// <summary>Nothing selected: who we fight, and how the mouse works.</summary>
    private void Overview()
    {
        var w = _s.World;
        AddChild(Look.Label("DESTROY EVERY BUILDING OF", 12, Look.Accent, true));
        foreach (var foe in w.Fighters.Where(f => f.Id != _s.Me).Take(3))
        {
            var row = Look.Row(10);
            row.AddChild(Look.Picture(Look.Flag(foe.Country.Id), 72, 48));
            var text = Look.Column(0).Grow();
            text.AddChild(Look.Label(foe.Country.Name, 19, _s.TeamColor(foe.Id).Lightened(0.35f), true));
            text.AddChild(Look.Label($"{foe.Country.Leader.Name} · {foe.Doctrine.Name}", 13, Look.Dim));
            row.AddChild(text);
            row.AddChild(Look.Label(foe.Defeated ? "defeated" : foe.Difficulty?.Name ?? "", 13, Look.Dim));
            AddChild(row);
        }
        if (!Settings.Now.Tips)
            return;
        AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow(false, true));
        foreach (var (key, what) in Help())
        {
            var row = Look.Row(8);
            var k = Look.Label(key, 13, Look.Accent, true);
            k.CustomMinimumSize = new Vector2(104, 0);
            row.AddChild(k);
            row.AddChild(Look.Label(what, 13, Look.Text));
            AddChild(row);
        }
    }

    /// <summary>The most important controls of the chosen mouse scheme.</summary>
    public static IEnumerable<(string Key, string What)> Help() =>
        (
            Settings.Now.Mouse switch
            {
                MouseScheme.LeftAttacks => new[] { ("Right button", "select"), ("Left button", "attack what you point at, or go there") },
                MouseScheme.LeftOrders => [("Left button", "select, move and attack"), ("Right button", "let go")],
                _ => [("Left button", "select"), ("Right button", "move and attack")],
            }
        ).Concat([
            ("Drag", "select a group  ·  click twice: all of a kind"),
            ("Q  ·  W  ·  G", "whole army  ·  all aircraft  ·  secure an area"),
            ("Space  ·  Tab", "last alarm  ·  satellite view"),
        ]);

    private void Single(Entity e)
    {
        var (w, data) = (_s.World, _s.World.Data);
        var owner = w.Players[e.Owner];
        bool mine = e.Owner == _s.Me,
            arms = mine && e.Site == null && (e.Super != null || e.Def.Loads.Count > 0);
        var row = Look.Row(12);
        // bombs and missiles need the room below
        var (wide, high) = arms ? (111, 74) : (156, 104);
        row.AddChild(
            Look.Framed(Look.Photo(e.Def.Id, owner.IsNeutral ? null : owner.Country), wide, high, owner.IsNeutral ? Look.Edge : _s.TeamColor(e.Owner))
        );
        var text = Look.Column(2).Grow();
        var name = Look.Paragraph(owner.NameOf(e.Def), 19, 230);
        name.AddThemeFontOverride("font", Look.Bold);
        text.AddChild(name);
        var state = Look.Label("", 13, Look.Dim);
        text.AddChild(state);
        var bar = TopBar.Meter(226, Look.Good);
        text.AddChild(bar);
        var facts = Look.Label("", 13, Look.Text);
        facts.ClipText = true;
        text.AddChild(facts);
        row.AddChild(text);
        AddChild(row);
        _live.Add(() =>
        {
            float h = Math.Clamp(e.HealthShare, 0, 1);
            bar.Value = e.Site?.Progress ?? h;
            TopBar.Paint(
                bar,
                e.Site != null ? Look.Accent
                    : h > 0.6f ? Look.Good
                    : h > 0.3f ? Look.Warn
                    : Look.Bad
            );
            state.Text =
                mine ? Doing(e)
                : owner.IsNeutral ? "Belongs to nobody"
                : "Enemy: " + owner.Name;
            state.AddThemeColorOverride("font_color", mine || owner.IsNeutral ? Look.Dim : Look.Bad.Lightened(0.25f));
            var parts = new List<string> { $"{(int)MathF.Ceiling(e.Health)} / {(int)e.MaxHealth}" };
            if (e.Rank > 0)
                parts.Add(
                    e.Rank switch
                    {
                        1 => "Veteran",
                        2 => "Elite",
                        _ => "Heroic",
                    }
                );
            if (e.Weapons.FirstOrDefault() is { } g && g.Mount.Ammo > 0)
                parts.Add($"{g.Def.Name} {g.Ammo}/{g.Mount.Ammo}");
            if (e.Def.Population > 0)
                parts.Add($"{e.Def.Population} people");
            if (e.Convoy != null)
                parts.Add($"goods worth ${(int)e.Convoy.Value}");
            if (Explain.Electricity(e.Def) is { Length: > 0 } power)
                parts.Add(power);
            facts.Text = string.Join("  ·  ", parts);
        });
        if (arms)
        {
            if (e.Super != null)
                Missiles(e);
            else
                Loads([e]);
            return;
        }
        if (mine && e.Factory is { Queue.Count: > 0 } f)
        {
            Queue(e, f);
            return;
        }
        AddChild(Look.Paragraph(e.Def.Description, 13, Wide - 4, Look.Text));
        string about = mine ? Explain.Strong(data, e.Def) : Explain.Weak(data, e.Def);
        if (about != "")
            AddChild(Look.Paragraph(about + ".", 13, Wide - 4, mine ? Look.Good : Look.Warn));
    }

    private void Queue(Entity e, FactoryPart f)
    {
        var line = Look.Row(4);
        for (int i = 0; i < f.Queue.Count; i++)
        {
            int index = i;
            var q = f.Queue[i];
            var b = IconButton.Of(i == 0 ? 78 : 41, 48);
            b.Icon = Look.Photo(q.Def.Id, _s.Player.Country);
            b.Clicked = b.RightClicked = () => _s.Order(new Command(CommandKind.CancelTrain, _s.Me) { Target = e.Id, Number = index });
            b.TooltipText = $"{_s.Player.NameOf(q.Def)}: click to cancel";
            if (i == 0)
                _live.Add(() =>
                {
                    b.Progress = q.Progress;
                    b.Refresh();
                });
            line.AddChild(b);
        }
        AddChild(line);
    }

    private string Doing(Entity e)
    {
        var w = _s.World;
        if (e.Site != null)
            return $"Under construction, {(int)(e.Site.Progress * 100)}%";
        if (w.Tick < e.DisabledUntil)
            return "Switched off by an electronic attack";
        if (e.Def.IsBuilding)
            return e.Factory is { Blocked: true } ? "Waiting for a free place"
                : e.Factory is { Queue.Count: > 0 } q ? $"Building {_s.Player.NameOf(q.Queue[0].Def)}, {(int)(q.Queue[0].Progress * 100)}%"
                : e.Def.Power < 0 && _s.Player.Blackout ? "Blackout: switched off"
                : e.Def.Power < 0 && _s.Player.LowPower ? "Slow: not enough electricity"
                : e.Super != null ? _c.Stock(e).Text
                : "Working";
        if (e.Convoy is { } convoy)
            return convoy.Phase switch
            {
                ConvoyPhase.Out => "Carrying goods to the trade route",
                ConvoyPhase.Trading => "Exchanging goods",
                _ => "Bringing the money home",
            };
        if (e.Air is { } air && air.Phase == AirPhase.Parked)
            return air.Rearm > 0 ? $"Rearming, {air.Rearm:0} s" : "Ready: choose a load, then the target";
        if (e.Harvest is { } h && e.Order.Kind is OrderKind.Harvest or OrderKind.Idle)
            return h.Phase switch
            {
                HarvestPhase.Loading => "Loading raw materials",
                HarvestPhase.Unloading => "Unloading",
                HarvestPhase.ToDepot => "Bringing back a load",
                HarvestPhase.FindField => "Looking for raw materials",
                _ => "On the way to raw materials",
            };
        return e.Order.Kind switch
        {
            OrderKind.Move => "Moving",
            OrderKind.AttackMove => "Advancing",
            OrderKind.Attack or OrderKind.AttackGround => "Attacking",
            OrderKind.Hold => "Holding position",
            OrderKind.Build => "Building",
            OrderKind.Repair => "Repairing",
            OrderKind.Capture => "Capturing",
            OrderKind.Enter => "Boarding",
            OrderKind.Strike => "Flying a strike",
            OrderKind.ReturnToBase => "Returning to base",
            OrderKind.Guard => "Guarding",
            OrderKind.Secure => "Securing an area",
            _ => e.Target != 0 ? "In combat" : "Waiting for orders",
        };
    }

    private void Many(List<Entity> units)
    {
        AddChild(Look.Label($"{units.Count} SELECTED", 12, Look.Accent, true));
        if (units.All(u => u.Owner == _s.Me && u.Def.Loads.Count > 0))
        {
            Loads(units);
            return;
        }
        var grid = new GridContainer { Columns = 6, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        foreach (var g in units.GroupBy(u => u.Def).OrderByDescending(g => g.Key.Cost).Take(12))
        {
            var b = IconButton.Of(65, 54);
            b.Icon = Look.Photo(g.Key.Id, _s.World.Players[g.First().Owner].Country);
            b.Corner = g.Count() > 1 ? g.Count().ToString() : "";
            var ids = g.Select(u => u.Id).ToArray();
            b.Clicked = () =>
            {
                if (Input.IsKeyPressed(Godot.Key.Shift))
                    _c.Select(_c.Selected.Except(ids).ToArray());
                else
                    _c.Select(ids);
            };
            b.TooltipText = $"{_s.Player.NameOf(g.Key)}: click to select only these, Shift to leave them out";
            _live.Add(() =>
            {
                var alive = ids.Select(_s.World.Get).OfType<Entity>().ToList();
                b.CornerColor =
                    alive.Count == 0 || alive.Average(u => u.HealthShare) > 0.6f ? Look.Good
                    : alive.Average(u => u.HealthShare) > 0.3f ? Look.Warn
                    : Look.Bad;
                b.Refresh();
            });
            grid.AddChild(b);
        }
        AddChild(grid);
    }

    private void Orders(List<Entity> units)
    {
        var row = Look.Row(4);
        AddChild(row);
        IconButton Add(string glyph, string tip, Action act, string key = "")
        {
            var b = IconButton.Of(43, 38);
            b.Icon = Look.Icon("glyph_" + glyph);
            b.Key = key;
            b.TooltipText = tip;
            b.Clicked = act;
            row.AddChild(b);
            return b;
        }
        if (units is [var one] && (one.Flight != null || one.Super != null))
        {
            // an aircraft itself, or the missile that has just left this silo
            Func<Ride?>? Ride() =>
                one.Super == null ? Rides.With(_s, one)
                : _s.World.Projectiles.FindLast(p => p.Alive && p.Source == one.Id) is { } missile ? Rides.With(_s, missile)
                : null;
            var watch = Add("watch", one.Super == null ? "Fly along with it (Esc: back)" : "Fly along with the missile (Esc: back)", () =>
            {
                if (Ride() is not { } ride || ride() == null)
                    return;
                _s.SetSatellite(false);
                _s.Rig.Board(ride);
            });
            _live.Add(() =>
            {
                watch.Enabled = Ride()?.Invoke() != null;
                watch.Refresh();
            });
        }
        if (units.All(u => u.Owner == _s.Me && u.Convoy == null))
        {
            bool mobile = units.Any(u => !u.Def.IsBuilding),
                armed = units.Any(u => u.Armed && !u.Def.IsBuilding);
            if (armed)
                Add("attack", "Advance and fight everything on the way (A)", () => _c.Use(Tool.AttackMove), "A");
            if (mobile)
            {
                Add("defence", "Secure an area: draw a circle, and they protect everything inside (G)", () => _c.Use(Tool.Secure), "G");
                Add("stop", "Stop (S)", () => _c.Simple(CommandKind.Stop), "S");
                Add("hold", "Hold position (H)", () => _c.Simple(CommandKind.Hold), "H");
                Add("scatter_units", "Scatter (X)", () => _c.Simple(CommandKind.Scatter), "X");
            }
            if (units.Any(u => u.Air != null))
                Add("return", "Return to base (B)", () => _c.Simple(CommandKind.ReturnToBase), "B");
            if (units.Any(u => u.Cargo is { Count: > 0 }))
                Add("unload", "Everybody out (U)", () => _c.Simple(CommandKind.Unload), "U");
            if (units.Any(u => u.Def.CanRepair))
                Add("repair", "Repair something", () => _c.Use(Tool.Repair));
            if (units.Any(u => u.Factory != null))
                Add("rally", "Where new units gather. A right click on the ground does the same.", () => _c.Use(Tool.Rally));
            if (units.All(u => u.Def.IsBuilding))
            {
                int back = (int)units.Sum(u => (u.Site?.Paid ?? _s.Player.CostOf(u.Def)) * _s.World.Data.Rules.SellRefund);
                Add("sell", $"Sell for {Look.Money(back)}", () => _s.Order(new Command(CommandKind.Sell, _s.Me) { Units = [.. units.Select(u => u.Id)] }));
            }
        }
        row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow());
        var free = Look.Button("DESELECT", _c.ClearSelection, 12);
        free.TooltipText = "Let go of everything (Esc)";
        free.CustomMinimumSize = new Vector2(0, 38);
        row.AddChild(free);
    }
}
