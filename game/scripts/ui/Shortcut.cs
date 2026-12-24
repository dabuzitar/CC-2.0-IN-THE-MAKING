using System.Collections.Generic;
using System.Linq;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>
/// One click on something locked starts what is missing: the research that opens it, or the building it needs.
/// So nobody has to look for the way through the research tree.
/// </summary>
public static class Shortcut
{
    /// <summary>What a click on the locked thing would do, in a few words, or empty when there is no short way.</summary>
    public static string Offer(BattleScene s, string id)
    {
        var (w, p) = (s.World, s.Player);
        if (Project(s, id) is { } u)
        {
            if (ProductionSystem.Ordered(p, u.Id))
                return "Research is on its way";
            if (w.Production.WhyNot(p, u) == "")
                return $"Click to research {u.Name}: ${w.Production.Chain(p, u).Sum(x => x.Cost)}, {w.Production.Chain(p, u).Sum(x => x.Time):0} s";
        }
        if (Building(s, id) is not { } b)
            return "";
        return w.Count(p.Id, b.Role, true) > 0 ? $"{p.NameOf(b)} is under construction"
            : w.Production.WhyNot(p, b) == "" ? $"Click to build it: {p.NameOf(b)}, ${p.CostOf(b)}"
            : "";
    }

    /// <summary>Starts what is missing, or says in a message why that is not possible.</summary>
    /// <returns>False when nothing is missing that could be started like this.</returns>
    public static bool Take(BattleScene s, Commander c, string id)
    {
        var (w, p) = (s.World, s.Player);
        string why = "";
        if (Project(s, id) is { } u)
        {
            why = w.Production.WhyNot(p, u);
            if (why == "")
            {
                s.Order(new Command(CommandKind.Research, p.Id) { Id = u.Id });
                w.Notice(p.Id, "research_ordered", p.Home, u.Name);
                return true;
            }
        }
        if (Building(s, id) is { } b)
        {
            string no = w.Count(p.Id, b.Role, true) > 0 ? "Under construction" : w.Production.WhyNot(p, b);
            if (no == "")
            {
                c.StartPlacing(b);
                return true;
            }
            why = $"{p.NameOf(b)}: {char.ToLowerInvariant(no[0])}{no[1..]}";
        }
        if (why == "")
            return false;
        w.Notice(p.Id, "not_available", p.Home, why);
        return true;
    }

    /// <summary>The project that opens this, if it is not finished yet.</summary>
    private static UpgradeDef? Project(BattleScene s, string id) => s.Player.Knows(s.World.Data, id) ? null : s.World.Data.LockedBy.GetValueOrDefault(id);

    /// <summary>The first building that is missing on the way to this unit, building, strike or operation.</summary>
    private static EntityDef? Building(BattleScene s, string id)
    {
        var (w, p) = (s.World, s.Player);
        var needs = Needs(s, id);
        // what a missing building needs itself comes first
        for (int depth = 0; depth < 8; depth++)
        {
            if (needs.Where(r => !w.Owns(p.Id, r)).Select(r => w.FindDef(p, r)).FirstOrDefault(d => d is { IsBuilding: true }) is not { } b)
                return null;
            if (!p.Knows(w.Data, b.Id))
                return w.Owns(p.Id, Role.Research) ? null : w.FindDef(p, Role.Research);
            if (b.Requires.All(r => w.Owns(p.Id, r)))
                return b;
            needs = b.Requires;
        }
        return null;
    }

    private static Role[] Needs(BattleScene s, string id)
    {
        var data = s.World.Data;
        if (Project(s, id) != null)
            return [Role.Research];
        if (data.Operations.TryGetValue(id, out var o))
            return o.Requires;
        if (data.Entities.TryGetValue(id, out var e))
            return e.IsBuilding ? [e.Role]
                : s.Player.Arsenal.Select(a => data.Entities[a]).FirstOrDefault(b => b.Produces.Contains(e.Role)) is { } maker ? [.. e.Requires, maker.Role]
                : e.Requires;
        return
            data.Strikes.ContainsKey(id) && s.Player.Arsenal.Select(a => data.Entities[a]).FirstOrDefault(b => b.Super != null && b.Super.Fits(id)) is { } silo
            ? [silo.Role]
            : [];
    }
}
