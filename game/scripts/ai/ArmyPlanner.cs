using System;
using System.Collections.Generic;
using System.Linq;
using Meridian.Sim;

namespace Meridian.Ai;

/// <summary>Trains haulers, builders and a balanced army that fits the country and answers the enemy.</summary>
public sealed class ArmyPlanner(ComputerPlayer ai)
{
    private readonly World _w = ai.W;
    private readonly Player _me = ai.Me;

    private static readonly Dictionary<Role, float> Balanced = new()
    {
        [Role.Rifle] = 1.1f,
        [Role.AntiTankInfantry] = 1.1f,
        [Role.AntiAirInfantry] = 0.35f,
        [Role.SpecialForces] = 0.3f,
        [Role.Scout] = 0.35f,
        [Role.Ifv] = 0.9f,
        [Role.Tank] = 2.2f,
        [Role.HeavyTank] = 1.4f,
        [Role.Artillery] = 0.9f,
        [Role.RocketArtillery] = 0.8f,
        [Role.AntiAir] = 0.55f,
        [Role.Sam] = 0.4f,
        [Role.Electronic] = 0.15f,
        [Role.MissileLauncher] = 0.5f,
        [Role.Fighter] = 0.8f,
        [Role.StealthFighter] = 0.9f,
        [Role.AttackJet] = 0.8f,
        [Role.Bomber] = 0.7f,
        [Role.AttackHeli] = 0.8f,
        [Role.ReconDrone] = 0.1f,
        [Role.StrikeDrone] = 0.6f,
        [Role.PatrolBoat] = 0.35f,
        [Role.MissileBoat] = 0.6f,
        [Role.Destroyer] = 0.9f,
        [Role.Submarine] = 0.5f,
        [Role.Carrier] = 0.15f,
    };

    private static readonly Role[] Core = [Role.Rifle, Role.AntiTankInfantry, Role.Ifv, Role.Tank, Role.HeavyTank];
    private static readonly Role[] Air = [Role.Fighter, Role.StealthFighter, Role.AttackJet, Role.Bomber, Role.AttackHeli, Role.StrikeDrone];
    private static readonly Role[] Navy = [Role.PatrolBoat, Role.MissileBoat, Role.Destroyer, Role.Submarine, Role.Carrier];

    public void Think()
    {
        if (TrainWorkers())
            return;
        if (_w.Production.UnitsOf(_me) >= _w.Production.UnitCap - 2)
            return;

        if (ai.Minutes < 2.5f && ai.Have(Role.Factory) == 0 && ai.Fighters.Count >= 6)
            return;
        // an army that is too small has priority over new buildings and research
        float army = ai.Fighters.Sum(ComputerPlayer.Worth);
        int reserve = army < MathF.Min(1300 + ai.Minutes * 260 * ai.Level.AttackSize, 6000) ? 0 : ai.Base.Saving;

        var makers = ai.Buildings.Where(b => b.Factory != null && b.Site == null && b.Factory.Queue.Count < 2 && b.Def.Role != Role.Headquarters).ToList();
        if (makers.Count == 0)
            return;
        foreach (var (def, gap) in Wanted(makers).Take(4))
        {
            if (gap < 0 && _me.Money < 5000)
                return;
            int cost = _me.CostOf(def);
            if (ai.CanSpend(cost, reserve))
            {
                ai.Order(new Command(CommandKind.Train, _me.Id) { Id = def.Id });
                return;
            }
            if (cost < 2300)
                return; // save up for it
        }
    }

    private bool TrainWorkers()
    {
        int builders = ai.Builders.Count + Queued(Role.Builder);
        int want = ai.Level.Expands ? (ai.Minutes > 4 ? 3 : 2) : 2;
        if (builders < want && Train(Role.Builder, builders == 0 ? 0 : 500))
            return true;
        int hubs = ai.Buildings.Count(b => b.Def.Role == Role.Logistics && b.Site == null);
        int haulers = ai.Haulers.Count + Queued(Role.Harvester);
        return hubs > 0 && haulers < Math.Min(ai.Level.MaxHarvesters, 1 + hubs * 3) && Train(Role.Harvester, 200);
    }

    private int Queued(Role r) => ai.Buildings.Where(b => b.Factory != null).Sum(b => b.Factory!.Queue.Count(q => q.Def.Role == r));

    private bool Train(Role role, int reserve)
    {
        var def = _w.FindDef(_me, role);
        if (def == null || !ai.CanSpend(_me.CostOf(def), reserve) || _w.Production.WhyNot(_me, def) != "")
            return false;
        ai.Order(new Command(CommandKind.Train, _me.Id) { Id = def.Id });
        return true;
    }

    /// <summary>How much of the army each role should make up right now.</summary>
    private Dictionary<Role, float> Weights()
    {
        var weights = new Dictionary<Role, float>(Balanced);
        // a doctrine shapes the army, but no army lives on specialists alone
        foreach (var (role, like) in _me.Doctrine.Likes)
            weights[role] = weights.GetValueOrDefault(role, 0.4f) * (Array.IndexOf(Core, role) >= 0 ? like : MathF.Pow(like, 0.6f));

        float air = 0,
            armour = 0,
            men = 0;
        foreach (var e in ai.Seen)
        {
            if (e.Def.IsAir)
                air += e.Def.Cost;
            else if (e.Def.Armor == ArmorClass.Heavy)
                armour += e.Def.Cost;
            else if (e.Def.Kind == EntityKind.Infantry)
                men += e.Def.Cost;
        }
        if (ai.KnownBuildings().Any(k => k.Def.Role == Role.Airbase))
            air += 900;
        float all = 1500 + air + armour + men;
        // guns against aircraft are wasted money as long as nobody flies
        float sky = air > 0 ? 1 + 3.5f * air / all : Math.Clamp((ai.Minutes - 2) / 6, 0.05f, 0.7f);
        foreach (var r in new[] { Role.AntiAir, Role.Sam, Role.AntiAirInfantry, Role.Fighter })
            weights[r] *= sky;
        foreach (var r in new[] { Role.AntiTankInfantry, Role.AttackHeli, Role.AttackJet, Role.Tank })
            weights[r] *= 1 + 1.4f * armour / all;
        foreach (var r in new[] { Role.Ifv, Role.Artillery, Role.RocketArtillery })
            weights[r] *= 1 + 1.4f * men / all;
        // ships are only worth their money where their guns can reach the enemy
        foreach (var r in Navy)
            weights[r] *= ai.SeaValue;

        // soldiers and tanks first: expensive machines join later and never replace the ground army
        float m = ai.Minutes;
        Later(Air, Math.Clamp((m - 2.5f) / 5, 0.08f, 1), 0.34f);
        Later(Navy, Math.Clamp((m - 3) / 5, 0.12f, 1), 0.30f);
        Later([Role.SpecialForces], Math.Clamp((m - 2) / 5, 0.1f, 1), 0.13f);
        Later([Role.MissileLauncher], Math.Clamp((m - 5) / 6, 0, 1), 0.10f);
        Later([Role.HeavyTank], Math.Clamp((m - 1) / 4, 0.2f, 1), 0.40f);
        return weights;

        void Later(Role[] roles, float grown, float share)
        {
            float mine = 0,
                others = 0;
            foreach (var (r, v) in weights)
                if (Array.IndexOf(roles, r) >= 0)
                    mine += v * grown;
                else
                    others += v;
            float most = others * share / (1 - share);
            foreach (var r in roles)
                if (weights.ContainsKey(r))
                    weights[r] *= grown * (mine > most ? most / mine : 1);
        }
    }

    /// <summary>Units that can be made now, the role furthest below its share of the army first.</summary>
    private List<(EntityDef Def, float Gap)> Wanted(List<Entity> makers)
    {
        var weights = Weights();
        var have = new Dictionary<Role, float>();
        float total = 800;
        void Count(EntityDef d)
        {
            have[d.Role] = have.GetValueOrDefault(d.Role) + d.Cost;
            total += d.Cost;
        }
        foreach (var e in ai.Mine)
        {
            if (e.Factory != null)
                foreach (var q in e.Factory.Queue)
                    if (q.Def.Weapons.Length > 0)
                        Count(q.Def);
            if (!e.Def.IsBuilding && e.Armed && !e.Def.Expendable)
                Count(e.Def);
        }

        var open = new List<EntityDef>();
        foreach (string id in _me.Arsenal)
        {
            var d = _w.Data.Entities[id];
            if (d.IsBuilding || weights.GetValueOrDefault(d.Role) <= 0 || !makers.Any(m => m.Def.Produces.Contains(d.Role)))
                continue;
            if (d.Role == Role.ReconDrone && ai.Mine.Any(m => m.Def.Role == Role.ReconDrone))
                continue;
            string why = _w.Production.WhyNot(_me, d);
            if (why is "" or "Not enough money")
                open.Add(d);
        }
        float sum = open.Select(d => d.Role).Distinct().Sum(r => weights[r]);
        return open.Select(d =>
                (d, weights[d.Role] / sum - have.GetValueOrDefault(d.Role) / total + ai.Rng.Range(0f, 0.04f) + (_me.Country.Signature.Unit == d.Id ? 0.02f : 0))
            )
            .OrderByDescending(x => x.Item2)
            .ToList();
    }
}
