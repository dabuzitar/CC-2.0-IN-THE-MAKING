using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Strikes from the first click to the launch, and the missiles of the silos.</summary>
public partial class Commander
{
    /// <param name="only">The silo that has to carry it out.</param>
    /// <param name="team">Aircraft the player has chosen for it.</param>
    public void StartStrike(StrikeDef s, int only = 0, int[]? team = null)
    {
        if (Tool != Tool.Strike)
            Use(Tool.Strike);
        Plan.Open(s, only, team);
        LineStart = null;
        _warned = -99;
        Changed?.Invoke();
    }

    /// <summary>The missiles that a silo can hold in this match, the simplest first.</summary>
    public IEnumerable<StrikeDef> Missiles(Entity silo) =>
        silo.Def.Super == null
            ? []
            : silo
                .Def.Super.Also.Prepend(silo.Def.Super.Strike)
                .Where(id => _w.Data.Strikes.TryGetValue(id, out var d) && _w.Allowed(d.Group))
                .Select(id => _w.Data.Strikes[id]);

    /// <summary>The missile a click on the silo aims: the one used last, otherwise the simplest one that is ready.</summary>
    private StrikeDef? Missile(Entity silo)
    {
        var ready = Missiles(silo).Where(d => Me.Knows(_w.Data, d.Id) && silo.Super!.Can(d)).ToList();
        return ready.Find(d => d.Id == _lastMissile) ?? ready.FirstOrDefault();
    }

    /// <summary>Points a silo at the enemy. With a working space centre the camera shows their base from above.</summary>
    public void AimWith(Entity e, StrikeDef? missile = null)
    {
        if ((missile ?? Missile(e) ?? Missiles(e).FirstOrDefault(d => Me.Knows(_w.Data, d.Id))) is not { } d)
            return;
        _lastMissile = d.Id;
        bool fresh = Tool != Tool.Strike;
        StartStrike(d, e.Id);
        if (fresh)
            LookAtEnemy();
    }

    private string _lastMissile = "";

    /// <summary>State of a silo in a few words, and whether at least one missile can fly.</summary>
    public (string Text, bool Ready) Stock(Entity silo)
    {
        var known = Missiles(silo).Where(d => Me.Knows(_w.Data, d.Id)).ToList();
        if (known.Any(silo.Super!.Can))
            return (silo.Super.Ready ? "Full: choose a missile" : "Ready: choose a missile", true);
        return (
            Me.Blackout ? "Blackout: nothing is loaded"
            : known.Count == 0 ? "No missile yet"
            : $"Loading: {Look.Clock(known.Min(d => _w.Strategic.LoadTime(silo, d)))}",
            false
        );
    }

    /// <summary>Shows the best known target, from orbit when our satellites work.</summary>
    public void LookAtEnemy()
    {
        var known = Targets.Known(_s);
        if (known.Count == 0)
            return;
        if (_w.Vision.SatellitesWork(_s.Me) && !_s.SatelliteView)
            _s.SetSatellite(true);
        _s.Rig.JumpTo(known[0].Pos, false);
    }

    private double _warned = -99;

    /// <summary>Launches the planned strike. Own troops inside the blast need a second click.</summary>
    public void LaunchStrike() => LaunchStrike(false);

    private void LaunchStrike(bool more)
    {
        string why = Plan.WhyNot();
        if (why != "")
        {
            Refuse(why);
            return;
        }
        double now = Time.GetTicksMsec() / 1000.0;
        if (now - _warned > 4 && Plan.OwnInside() is var own and > 0)
        {
            _warned = now;
            Refuse(
                own == 1
                    ? "One of our own is inside the circle. Click again to launch anyway."
                    : $"{own} of our own are inside the circle. Click again to launch anyway."
            );
            return;
        }
        _s.Order(Plan.ToCommand());
        Sound("launch_order");
        if (more)
            Plan.Reset();
        else
            Cancel();
    }

    /// <summary>The way of the strike that is being aimed, so that everything along it lights up.</summary>
    private StrikeWay? Planned()
    {
        if (Tool != Tool.Strike || Plan.Strike is not { } d)
            return null;
        var team = Plan.Able.Where(e => Plan.Chosen.Contains(e.Id)).ToList();
        V2 from = team.Count > 0 ? team[0].Pos : Me.Home,
            to = LineStart ?? (Plan.HasTarget ? Plan.Pos : _w.Get(Hovered)?.Pos ?? Ground),
            end = LineStart is { } a ? Plan.LineEnd(a, Ground)
            : Plan.HasTarget && Plan.End is { } b ? b
            : to;
        return new StrikeWay(from, to, end, Plan.Reach, d.Name, null);
    }

    /// <summary>The mouse pointer shows what a click would do.</summary>
}
