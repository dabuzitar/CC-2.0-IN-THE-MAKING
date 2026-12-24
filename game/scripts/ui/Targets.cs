using System.Collections.Generic;
using System.Linq;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>An enemy building worth a strike, as far as our intelligence knows it.</summary>
public readonly record struct Target(int Entity, EntityDef Def, V2 Pos, int Owner, float Worth, bool Live);

/// <summary>Suggests targets, so that nobody has to search an enemy base for its weak points.</summary>
public static class Targets
{
    /// <summary>Everything of the enemy we have seen or can see from orbit, the most rewarding targets first.</summary>
    public static List<Target> Known(BattleScene s)
    {
        var (w, p) = (s.World, s.Player);
        var list = new Dictionary<int, Target>();
        foreach (var (id, g) in p.Known)
            if (w.Hostile(p.Id, g.Owner) && w.Data.Entities.TryGetValue(g.Def, out var def))
                list[id] = new Target(id, def, g.Pos, g.Owner, Worth(def), false);
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.IsBuilding && w.Hostile(p.Id, e.Owner) && (s.Units.Shown(e) || w.Vision.SatelliteDetail(p.Id, e) >= 2))
                list[e.Id] = new Target(e.Id, e.Def, e.Pos, e.Owner, Worth(e.Def) + (e.Super is { } sup ? sup.Charge * 20 : 0), true);
        return [.. list.Values.Where(t => t.Worth > 0).OrderByDescending(t => t.Worth).ThenBy(t => t.Entity)];
    }

    private static float Worth(EntityDef d) =>
        d.Role switch
        {
            Role.NuclearSilo => 100,
            Role.MissileComplex => 92,
            Role.Headquarters => 80,
            Role.Reactor => 78,
            Role.Power => 70,
            Role.Airbase => 66,
            Role.InterceptorSite => 60,
            Role.SatelliteUplink => 58,
            Role.SamSite => 55,
            Role.Radar => 54,
            Role.Factory => 50,
            Role.Research => 46,
            Role.IntelCentre => 42,
            Role.Shipyard => 40,
            Role.Logistics => 38,
            Role.Trade => 34,
            Role.Barracks => 30,
            Role.Derrick => 24,
            _ => d.IsBuilding ? 10 : 0,
        };
}
