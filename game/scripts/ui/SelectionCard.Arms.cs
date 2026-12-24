using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>What the selected jets can take along, and which missiles stand in a silo. A click starts aiming, the next one launches.</summary>
public partial class SelectionCard
{
    private static readonly Color Fire = new("#ff5a3c");

    private void Heading(string text) => AddChild(Look.Label(text, 12, Look.Accent, true));

    /// <summary>One bomb or missile as a button with number, price and lock.</summary>
    private IconButton Arm(StrikeDef d, float w, float h, Action use, int rounds, int price)
    {
        var b = IconButton.Of(w, h);
        b.Icon = Look.Photo(d.Id, _s.Player.Country);
        b.Title = d.Label;
        b.Tint = Fire;
        b.Corner = price > 0 ? "$" + price : "";
        b.Badge = rounds > 1 ? rounds.ToString() : "";
        b.Clicked = use;
        b.TooltipText =
            $"{(rounds > 1 ? rounds + " x " : "")}{d.Name}\n{d.Description}\nBest against: {char.ToLowerInvariant(d.BestAgainst[0]) + d.BestAgainst[1..]}";
        return b;
    }

    /// <summary>Everything that at least one of the jets can carry, the cheapest load first.</summary>
    private void Loads(List<Entity> jets)
    {
        var data = _s.World.Data;
        if (jets.Count > 1)
            Heading($"{jets.Count} JETS: CHOOSE THE LOAD, THEN CLICK THE TARGET");
        var loads = jets.SelectMany(j => j.Def.Loads.Keys)
            .Distinct()
            .Select(id => data.Strikes[id])
            .Where(d => _s.World.Allowed(d.Group) && (d.Id != "sea" || _s.World.Map.HasSea))
            .Select(d => (Strike: d, Team: jets.Where(j => j.Def.Loads.ContainsKey(d.Id)).ToList()))
            .OrderBy(l => l.Team.Sum(j => StrategicSystem.PriceOf(j.Def, l.Strike)))
            .ToList();
        int columns = loads.Count > 8 ? 5 : Math.Clamp((loads.Count + 1) / 2, 3, 4);
        var grid = new GridContainer { Columns = columns, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        AddChild(grid);
        foreach (var (d, team) in loads)
        {
            int price = team.Sum(j => StrategicSystem.PriceOf(j.Def, d));
            int[] ids = [.. team.Select(j => j.Id)];
            IconButton b = null!;
            b = Arm(d, (Wide - 4 * (columns - 1)) / columns, 44, () => Take(d, ids), team.Sum(j => StrategicSystem.RoundsOf(j.Def, d)), price);
            _live.Add(() =>
            {
                bool known = _s.Player.Knows(data, d.Id);
                b.Locked = !known;
                b.Enabled = known && _s.Player.Money >= price && ids.Any(id => _s.World.Get(id) is { } j && AirSystem.Ready(j));
                b.CornerColor = _s.Player.Money < price ? Look.Bad : Look.Text;
                b.Active = _c.Tool == Tool.Strike && _c.Plan.Strike == d;
                b.Refresh();
            });
            grid.AddChild(b);
        }
    }

    private void Take(StrikeDef d, int[] jets)
    {
        if (!_s.Player.Knows(_s.World.Data, d.Id))
            Shortcut.Take(_s, _c, d.Id);
        else if (!jets.Any(id => _s.World.Get(id) is { } j && AirSystem.Ready(j)))
            _s.World.Notice(_s.Me, "not_available", _s.Player.Home, "Jets change their load at the base");
        else
            _c.StartStrike(d, 0, jets);
    }

    /// <summary>The missiles of a silo. Every launch takes some of the stock, and it fills up again by itself.</summary>
    private void Missiles(Entity e)
    {
        Heading("CHOOSE A MISSILE, THEN CLICK THE TARGET");
        var line = Look.Row(4);
        AddChild(line);
        var missiles = _c.Missiles(e).ToList();
        foreach (var d in missiles)
        {
            IconButton b = null!;
            b = Arm(
                d,
                MathF.Min(136, (Wide - 4 * (missiles.Count - 1)) / missiles.Count),
                66,
                () =>
                {
                    if (!_s.Player.Knows(_s.World.Data, d.Id))
                        Shortcut.Take(_s, _c, d.Id);
                    else
                        _c.AimWith(e, d);
                },
                d.Rounds,
                StrategicSystem.PriceOf(e.Def, d)
            );
            _live.Add(() =>
            {
                bool known = _s.Player.Knows(_s.World.Data, d.Id),
                    loaded = e.Super!.Can(d);
                b.Locked = !known;
                b.Enabled = known && loaded && _s.Player.Money >= StrategicSystem.PriceOf(e.Def, d);
                b.CornerColor = _s.Player.Money < StrategicSystem.PriceOf(e.Def, d) ? Look.Bad : Look.Text;
                b.Progress = !known || loaded ? -1 : e.Super.Charge / d.Charge;
                b.Active = _c.Tool == Tool.Strike && _c.Plan.Only == e.Id && _c.Plan.Strike == d;
                b.Refresh();
            });
            line.AddChild(b);
        }
        var stock = TopBar.Meter(Wide - 6, Fire);
        stock.TooltipText = "Missiles in stock";
        AddChild(stock);
        _live.Add(() => stock.Value = e.Super!.Charge);
    }
}
