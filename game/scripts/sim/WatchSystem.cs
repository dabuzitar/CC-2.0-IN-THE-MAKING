using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>A strike or operation that is under way.</summary>
public sealed class Watch
{
    public int Player;

    /// <summary>Id of the strike or operation.</summary>
    public string Id = "";
    public Vector2 From,
        To,
        End;

    /// <summary>Metres to both sides of the way, and around the target, that the player can see.</summary>
    public float Width,
        Radius;

    /// <summary>Aircraft, launchers or silos that take part.</summary>
    public int[] Units = [];
    public int Start,
        Until;

    /// <summary>Bombs or missiles have already been released.</summary>
    public bool Released;

    /// <summary>Is this spot on the way or near the target?</summary>
    public bool Covers(Vector2 p, float extra = 0) => Geo.SegmentDistance(p, From, To) < Width + extra || Geo.SegmentDistance(p, To, End) < Radius + extra;
}

/// <summary>
/// Whoever orders a strike can follow it: the whole way from the base to the target is in sight, with every enemy
/// on it, until the last bomb has gone off and the smoke has cleared a little.
/// </summary>
public sealed class WatchSystem(World w)
{
    public const float Width = 260,
        AtLeast = 420,
        Aftermath = 14,
        Longest = 420;

    public readonly List<Watch> All = [];

    public void Follow(int player, string id, Vector2 from, Vector2 to, Vector2 end, float radius, int[] units, float seconds = Aftermath)
    {
        All.RemoveAll(o => o.Player == player && o.Id == id && Vector2.Distance(o.To, to) < 30 && Vector2.Distance(o.From, from) < 60);
        All.Add(
            new Watch
            {
                Player = player,
                Id = id,
                From = from,
                To = to,
                End = end,
                Width = Width,
                Radius = MathF.Max(AtLeast, radius),
                Units = units,
                Start = w.Tick,
                Until = w.Tick + (int)(seconds * World.TicksPerSecond),
            }
        );
    }

    public void Step()
    {
        if (All.Count == 0 || w.Tick % 5 != 0)
            return;
        foreach (var o in All)
        {
            if (UnderWay(o) && w.Tick - o.Start < Longest * World.TicksPerSecond)
                o.Until = Math.Max(o.Until, w.Tick + (int)(Aftermath * World.TicksPerSecond));
            if (o.From != o.To)
                w.Vision.RevealWay(o.Player, o.From, o.To, o.Width, 0.4f);
            w.Vision.RevealWay(o.Player, o.To, o.End, o.Radius, 0.4f);
        }
        All.RemoveAll(o => o.Until < w.Tick);
    }

    private bool UnderWay(Watch o)
    {
        bool busy = false;
        foreach (int id in o.Units)
            busy |= w.Get(id) is { Order.Kind: OrderKind.Strike or OrderKind.AttackGround };
        foreach (var p in w.Projectiles)
            if (p.Alive && p.Owner == o.Player && p.Source != 0 && Array.IndexOf(o.Units, p.Source) >= 0)
                o.Released = busy = true;
        return busy;
    }
}
