using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Choosing units: what lies under the mouse, boxes, all of a kind.</summary>
public partial class Commander
{
    public void Select(IEnumerable<int> ids, bool add = false)
    {
        Area = 0;
        if (!add)
            Selected.Clear();
        foreach (int id in ids)
            if (!Selected.Contains(id))
                Selected.Add(id);
        Changed?.Invoke();
        if (Selected.Count > 0)
        {
            Sound("select");
            Spoken?.Invoke(Audio.Radio.Mood.Select);
        }
    }

    public void ClearSelection()
    {
        Area = 0;
        Selected.Clear();
        Changed?.Invoke();
    }

    /// <summary>Whatever is under the mouse, units before buildings. With a reach in pixels, things close to the mouse count as well.</summary>
    /// <param name="remembered">Finds enemy buildings too that are not in sight and only stand on the map as last seen.</param>
    private Entity? Under(Vector2 mouse, Func<Entity, bool>? filter = null, float reach = 0, bool remembered = false)
    {
        var pro = new Projector(_s.Rig.Camera);
        var spot = _s.Rig.Pick(mouse);
        Entity? best = null;
        float score = 1;
        foreach (var e in _w.Entities)
        {
            if (!e.Alive || e.Contained || filter != null && !filter(e) || !pro.To(e.Center.To3(), out var c, out float k))
                continue;
            if (!_s.Units.Shown(e) && !(remembered && e.Def.IsBuilding && Me.Known.ContainsKey(e.Id)))
                continue;
            float s;
            if (e.Def.IsBuilding)
            {
                if (spot is not { } g)
                    continue;
                var (fw, fh) = World.Footprint(e.Def, e.Facing);
                V2 d = V2.Max(V2.Zero, V2.Abs(g - e.Pos) - new V2(fw, fh) * GameMap.Cell / 2);
                float gap = c.DistanceTo(mouse) < e.Def.Radius * 0.8f * k ? 0 : d.Length() * k;
                if (gap > 2 + reach)
                    continue;
                s = 0.88f + 0.1f * gap / (2 + reach);
            }
            else
                s = c.DistanceTo(mouse) / MathF.Max(17 + reach, e.Def.Radius * k * 1.15f + reach) * 0.85f;
            if (s < score)
            {
                score = s;
                best = e;
            }
        }
        return best;
    }

    private bool Foe(Entity e) => _w.Hostile(_s.Me, e.Owner);

    private bool Foreign(Entity e) => e.Owner != _s.Me && _w.Players[e.Owner].Team != Me.Team;

    /// <summary>The thing the player means to hit: exactly under the mouse, or an enemy close by.</summary>
    private Entity? Aimed(Vector2 mouse, float reach) => Under(mouse, Foe, 0, true) ?? Under(mouse, Foe, reach, true) ?? Under(mouse, Foreign);

    private void SelectAt(Vector2 mouse, bool add, bool same)
    {
        var e = Under(mouse);
        if (e == null)
        {
            if (!add)
                ClearSelection();
            return;
        }
        if (same && e.Owner == _s.Me && !e.Def.IsBuilding)
        {
            var pro = new Projector(_s.Rig.Camera);
            Select(_w.Of(_s.Me).Where(o => o.Def == e.Def && !o.Contained && pro.To(o.Center.To3(), out var p) && pro.OnScreen(p)).Select(o => o.Id), add);
            return;
        }
        if (add && Selected.Contains(e.Id))
        {
            Selected.Remove(e.Id);
            Changed?.Invoke();
            return;
        }
        // own units and foreign things do not mix
        Select([e.Id], add && e.Owner == _s.Me && !e.Def.IsBuilding && Units.All(o => o.Owner == _s.Me && !o.Def.IsBuilding));
        // a silo with a missile ready wants a target at once
        if (!add && e.Owner == _s.Me && e.Super != null && e.Site == null && Missile(e) != null)
            AimWith(e);
    }

    private void SelectBox(Rect2 box, bool add)
    {
        var pro = new Projector(_s.Rig.Camera);
        var inside = _w.Of(_s.Me).Where(e => !e.Contained && pro.To(e.Center.To3(), out var p) && box.HasPoint(p)).ToList();
        var units = inside.Where(e => !e.Def.IsBuilding).ToList();
        // a box over the army should not drag the workers into battle
        if (units.Any(e => e.Armed))
            units.RemoveAll(e => e.Harvest != null || e.Def.CanBuild);
        if (units.Count == 0)
            units = [.. inside.Take(1)];
        if (units.Count > 0)
            Select(units.Select(e => e.Id), add);
        else if (!add)
            ClearSelection();
    }

    private void SelectAll(Func<Entity, bool> want) => Select(_w.Of(_s.Me).Where(e => !e.Def.IsBuilding && !e.Contained && want(e)).Select(e => e.Id));
}
