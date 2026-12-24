using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Secured areas: draw a circle, and units protect everything inside.</summary>
public partial class Commander
{
    public void SelectArea(int area)
    {
        Selected.Clear();
        Area = area;
        Changed?.Invoke();
        Sound("select");
    }

    /// <summary>
    /// Puts the circle of the tool on the map. The chosen units protect it; if none are chosen, free ones nearby do.
    /// With a selected area the circle moves there. A click on one of our own things protects that thing alone.
    /// </summary>
    private void Secure(Vector2 mouse, V2 g, bool more)
    {
        if (!_dragged && Area == 0 && Mine && Under(mouse, e => e.Owner == _s.Me && !Selected.Contains(e.Id)) is { } friend)
        {
            Send(CommandKind.Guard, friend.Pos, friend.Id, Look.Good, more);
            if (!more)
                Cancel();
            return;
        }
        var (pos, radius) = Circle ?? (g, 0);
        int[] guards = OwnIds(e => !e.Def.IsBuilding);
        if (Area == 0 && guards.Length == 0)
            guards = Volunteers(pos);
        if (Area == 0 && guards.Length == 0)
        {
            Refuse("No free soldiers, vehicles or aircraft are near");
            return;
        }
        _s.Order(
            new Command(CommandKind.Secure, _s.Me)
            {
                Units = Area == 0 ? guards : [],
                Pos = pos,
                Number = (int)radius,
                Target = Area,
            }
        );
        if (Area == 0)
            _newArea = pos;
        Ordered?.Invoke(pos, Look.Good);
        Sound("order");
        Spoken?.Invoke(Audio.Radio.Mood.Move);
        Cancel();
    }

    /// <summary>Armed units that have nothing to do: the closest ones on the ground, and up to two jets.</summary>
    private int[] Volunteers(V2 pos)
    {
        var free = _w.Of(_s.Me)
            .Where(e => e is { Armed: true, Contained: false, AreaId: 0, Harvest: null, Order.Kind: OrderKind.Idle } && !e.Def.IsBuilding && !e.Def.IsNaval)
            .OrderBy(e => V2.DistanceSquared(e.Pos, pos))
            .ToList();
        return [.. free.Where(e => e.Air == null && V2.Distance(e.Pos, pos) < 1500).Take(16).Concat(free.Where(AirSystem.Ready).Take(2)).Select(e => e.Id)];
    }

    /// <summary>Changes the size of the selected area.</summary>
    public void ResizeArea(float factor)
    {
        if (_w.Guards.Get(Area) is not { } a)
            return;
        _s.Order(
            new Command(CommandKind.Secure, _s.Me)
            {
                Pos = a.Pos,
                Number = (int)Math.Clamp(a.Radius * factor, GuardSystem.Smallest, GuardSystem.Largest),
                Target = a.Id,
            }
        );
        Sound("order");
    }

    public void ReleaseArea()
    {
        _s.Order(new Command(CommandKind.Release, _s.Me) { Target = Area });
        Sound("order");
        ClearSelection();
    }
}
