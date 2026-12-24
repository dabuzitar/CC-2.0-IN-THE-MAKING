using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>A strike while it is being planned: which kind, which aircraft from which base, and where.</summary>
public sealed class StrikePlan(BattleScene s)
{
    public StrikeDef? Strike { get; private set; }
    public readonly List<int> Chosen = [];
    public bool HasTarget { get; private set; }
    public V2 Pos { get; private set; }
    public V2? End { get; private set; }
    public int Target { get; private set; }

    public float Reach => Strike is { } d ? Sights.ReachOf(s.World.Data, d) : 10;
    public List<Entity> Able => Strike == null ? [] : [.. s.World.Strategic.Carriers(s.Player, Strike)];

    /// <summary>What the chosen aircraft, silo or launcher use up.</summary>
    public int Price =>
        Strike is not { } d ? 0 : s.World.Strategic.Carriers(s.Player, d).Where(e => Chosen.Contains(e.Id)).Sum(e => StrategicSystem.PriceOf(e.Def, d));

    /// <param name="only">The silo that has to carry it out, 0 for a free choice.</param>
    /// <param name="team">Aircraft that the player has already chosen.</param>
    public void Open(StrikeDef d, int only = 0, int[]? team = null)
    {
        Strike = d;
        Only = only;
        _touched = false;
        if (d.Pattern == StrikePattern.Line)
            End = null;
        Suggest();
        if (team == null)
            return;
        var ready = Able.Select(e => e.Id).Intersect(team).ToList();
        if (ready.Count == 0)
            return;
        Chosen.Clear();
        Chosen.AddRange(ready);
        _touched = true;
    }

    /// <summary>The silo chosen with a click, or 0.</summary>
    public int Only { get; private set; }

    /// <summary>Ready for the next target after a launch.</summary>
    public void Reset()
    {
        HasTarget = false;
        End = null;
        Target = 0;
        Suggest();
    }

    /// <summary>How many of our own would be hit.</summary>
    public int OwnInside() =>
        Strike == null || End != null
            ? 0
            : s
                .World.Of(s.Me)
                .Count(e =>
                    e.Convoy == null && !e.Contained && e.Alt < 30 && V2.Distance(e.Pos, Pos) < Reach * 0.9f && !(e.Air is { Phase: not AirPhase.Parked })
                );

    private bool _touched;

    /// <summary>Sensible suggestion: two aircraft, or one launcher.</summary>
    private void Suggest()
    {
        var d = Strike!;
        Chosen.Clear();
        if (Only != 0)
        {
            if (Able.Any(e => e.Id == Only))
                Chosen.Add(Only);
            return;
        }
        Chosen.AddRange(
            Able.OrderBy(e => V2.Distance(e.Pos, HasTarget ? Pos : s.Player.Home)).Take(d.Method == StrikeMethod.Aircraft ? 2 : 1).Select(e => e.Id)
        );
    }

    public void Close()
    {
        Strike = null;
        Only = 0;
        HasTarget = false;
        End = null;
        Target = 0;
        Chosen.Clear();
    }

    /// <summary>Metres that the bombs of one of the chosen aircraft cover.</summary>
    public float Row =>
        Strike is not { } d
            ? 0
            : Able.Where(e => Chosen.Contains(e.Id))
                .DefaultIfEmpty(Able.FirstOrDefault())
                .Max(e => e == null ? d.Spacing * 6 : StrategicSystem.RowOf(e.Def, d));

    /// <summary>A row can be drawn as long as the bombs of all chosen aircraft together reach.</summary>
    public V2 LineEnd(V2 from, V2 to)
    {
        V2 dir = Geo.Normalize(to - from);
        if (dir == V2.Zero)
            dir = new V2(1, 0);
        float row = Row;
        return from + dir * Math.Clamp(V2.Distance(from, to), row * 0.4f, row * Math.Max(1, Chosen.Count));
    }

    public void Aim(V2 pos, V2? end, int target)
    {
        Pos = pos;
        Target = target;
        End = end is { } e ? LineEnd(pos, e) : null;
        HasTarget = Strike!.Pattern != StrikePattern.Line || end != null;
    }

    public void Add(string unit, int baseId, int change)
    {
        _touched = true;
        var free = Able.Where(e => e.Def.Id == unit && (e.Air?.BaseId ?? 0) == baseId).Select(e => e.Id).ToList();
        if (change > 0)
        {
            int next = free.FirstOrDefault(id => !Chosen.Contains(id));
            if (next != 0)
                Chosen.Add(next);
        }
        else
        {
            int last = Chosen.LastOrDefault(free.Contains);
            if (last != 0)
                Chosen.Remove(last);
        }
    }

    public string WhyNot()
    {
        if (Strike == null)
            return "Choose a strike first";
        string no = s.World.Strategic.WhyNot(s.Player, Strike);
        if (no != "")
            return no;
        var able = Able.Select(e => e.Id).ToHashSet();
        Chosen.RemoveAll(id => !able.Contains(id));
        if (Chosen.Count == 0 && !_touched)
            Suggest();
        if (able.Count == 0)
            return "Nothing is ready for this strike";
        if (Chosen.Count == 0)
            return "Choose at least one aircraft or launcher";
        return HasTarget ? ""
            : Strike.Pattern == StrikePattern.Line ? "Click where the run starts, then where it ends"
            : "Click a target on the map";
    }

    public Command ToCommand() =>
        new(CommandKind.Strike, s.Me)
        {
            Id = Strike!.Id,
            Units = [.. Chosen],
            Pos = Pos,
            Pos2 = End ?? Pos,
            Target = Target,
        };
}
