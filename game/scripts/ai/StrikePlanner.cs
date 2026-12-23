using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Meridian.Sim;

namespace Meridian.Ai;

/// <summary>Uses jets, missiles, strategic weapons, special operations and research.</summary>
public sealed class StrikePlanner(ComputerPlayer ai)
{
    private readonly World _w = ai.W;
    private readonly Player _me = ai.Me;
    private int _nextStrike, _nextOperation, _siloReadySince;
    private string? _wanted;

    public void Think()
    {
        AirPatrol();
        if (_w.Tick >= _nextStrike && _w.Time > ai.Level.AttackDelay * 0.7f) PlanStrike();
        FireSilos();
        Research();
        if (_w.Tick >= _nextOperation) { _nextOperation = _w.Tick + (int)(ai.Level.ThinkSeconds * 60); Operations(); }
    }

    // ----- aircraft -------------------------------------------------------

    private void AirPatrol()
    {
        var intruder = ai.Seen.Where(s => s.IsAirborne).OrderBy(s => Vector2.Distance(s.Pos, _me.Home)).FirstOrDefault();
        if (intruder == null || Vector2.Distance(intruder.Pos, _me.Home) > 190) return;
        int up = ai.Jets.Count(j => j.Air!.Phase != AirPhase.Parked && j.Weapons.Any(w => w.Def.HitsAir));
        if (up >= 1 + ai.Seen.Count(s => s.IsAirborne)) return;
        var jet = ai.Jets.FirstOrDefault(j => AirSystem.Ready(j) && j.Order.Kind == OrderKind.Idle && j.Weapons.Any(w => w.Def.HitsAir && w.Def.Damage == DamageType.AntiAir));
        if (jet != null) ai.Order(new Command(CommandKind.Attack, _me.Id) { Units = [jet.Id], Target = intruder.Id });
    }

    private void PlanStrike()
    {
        var targets = ai.KnownBuildings().Select(k => (k.Id, k.G, k.Def, Value: ValueOf(k.Def))).ToList();
        if (targets.Count == 0) { _nextStrike = _w.Tick + 100; return; }
        // the more aircraft and launchers are ready, the more often they fly
        int crews = ai.Jets.Count(AirSystem.Ready) + ai.Mine.Count(m => m.Def.Role == Role.MissileLauncher);
        float pace = Math.Clamp(3f / (1 + crews), 0.3f, 1);
        _nextStrike = _w.Tick + (int)(ai.Level.StrikeInterval * pace * World.TicksPerSecond * ai.Rng.Range(0.7f, 1.2f));

        // mobile launchers and ships first: they cost nothing to use
        foreach (var s in _w.Data.Strikes.Values.Where(s => s.Method == StrikeMethod.Launcher))
        {
            var ready = _w.Strategic.Carriers(_me, s).ToList();
            if (ready.Count == 0) continue;
            var t = targets.OrderByDescending(t => t.Value + Cluster(targets, t.G.Pos, s.Radius) * 0.5f).First();
            ai.Order(new Command(CommandKind.Strike, _me.Id) { Id = s.Id, Units = ComputerPlayer.Ids(ready), Pos = t.G.Pos, Target = t.Id });
        }

        // jets: suppress air defence first, then go for the valuable buildings
        int sams = targets.Count(t => t.Def.Role == Role.SamSite);
        (StrikeDef S, List<Entity> Jets, int Id, Vector2 Pos)? best = null;
        float bestScore = 0;
        foreach (var s in _w.Data.Strikes.Values.Where(s => s.Method == StrikeMethod.Aircraft && s.Id != "sea"))
        {
            var jets = _w.Strategic.Carriers(_me, s).ToList();
            if (jets.Count == 0) continue;
            foreach (var t in targets)
            {
                float score = t.Value;
                int cover = targets.Count(o => o.Def.Role == Role.SamSite && Vector2.Distance(o.G.Pos, t.G.Pos) < 95);
                switch (s.Id)
                {
                    case "radar_hunt": score *= t.Def.Role is Role.SamSite or Role.Radar or Role.InterceptorSite ? 2.4f : 0.2f; break;
                    case "deep": score *= t.Def.Super != null || t.Def.Role is Role.Headquarters or Role.Research ? 1.9f : 0.9f; break;
                    case "carpet": score += Cluster(targets, t.G.Pos, 40) * 0.6f; break;
                    case "blackout": score *= sams > 1 && t.Def.Role == Role.SamSite ? 1.6f : 0.3f; break;
                    case "fire" or "scatter": score *= 0.6f; break;
                    case "standoff": score *= 1.3f; break;
                }
                score *= jets[0].Def.Stealth || s.Id is "standoff" or "radar_hunt" ? 1 : 1f / (1 + cover * 0.45f);
                score *= 0.6f + 0.4f * Math.Min(jets.Count, 4) * ai.Rng.Range(0.8f, 1.2f);
                if (score > bestScore) { bestScore = score; best = (s, jets, t.Id, t.G.Pos); }
            }
        }
        if (best is not { } b || (b.Jets.Count < 2 && ai.Level.Aggression < 0.6f && ai.Jets.Count > 2)) return;
        int send = Math.Min(b.Jets.Count, 2 + (int)(ai.Level.Aggression * 5));
        ai.Order(new Command(CommandKind.Strike, _me.Id)
        {
            Id = b.S.Id, Units = ComputerPlayer.Ids(b.Jets.Take(send)), Pos = b.Pos, Target = b.S.Pattern == StrikePattern.Point ? b.Id : 0,
            Pos2 = b.Pos + Geo.Normalize(b.Pos - _me.Home) * b.S.LineLength
        });
    }

    private static float ValueOf(EntityDef d) => d.Role switch
    {
        Role.NuclearSilo or Role.MissileComplex => 9, Role.SamSite => 5, Role.Power => 5, Role.Logistics => 5, Role.Factory => 5.5f, Role.Airbase => 6,
        Role.Trade => 4.5f, Role.Research => 5, Role.Headquarters => 4.5f, Role.Radar or Role.SatelliteUplink or Role.IntelCentre => 4, Role.Derrick => 3, _ => 2
    };

    private static float Cluster(List<(int Id, Ghost G, EntityDef Def, float Value)> targets, Vector2 at, float radius) =>
        targets.Sum(t => Vector2.Distance(t.G.Pos, at) < radius ? t.Value : 0);

    // ----- strategic weapons ----------------------------------------------

    private void FireSilos()
    {
        var silo = ai.Buildings.FirstOrDefault(b => b.Super is { Ready: true } && b.Site == null);
        if (silo == null) { _siloReadySince = 0; return; }
        if (_siloReadySince == 0) _siloReadySince = _w.Tick;
        if (_w.Tick - _siloReadySince < 200 * (1.5f - ai.Level.Aggression)) return;
        var strike = _w.Data.Strikes[silo.Def.Super!.Strike];
        var targets = ai.KnownBuildings().Select(k => (k.Id, k.G, k.Def, Value: ValueOf(k.Def))).ToList();
        if (targets.Count < 2) return;
        var t = targets.OrderByDescending(t => Cluster(targets, t.G.Pos, strike.Radius)).First();
        ai.Order(new Command(CommandKind.Strike, _me.Id) { Id = strike.Id, Units = [silo.Id], Pos = t.G.Pos });
    }

    // ----- research and special operations --------------------------------

    private void Research()
    {
        if (_me.Researching != null || ai.Have(Role.Research, false) == 0) return;
        if (_wanted == null || _me.Has(_wanted))
        {
            var free = _w.Data.Upgrades.Values.Where(u => !_me.Has(u.Id) && (u.Id != "ship_steel" || _w.Map.HasSea)).ToList();
            if (free.Count == 0) return;
            _wanted = ai.Rng.Pick(free).Id;
        }
        if (ai.Base.Saving > 0) return;
        int cost = _w.Data.Upgrades[_wanted].Cost;
        if (ai.CanSpend(cost, 300)) ai.Order(new Command(CommandKind.Research, _me.Id) { Id = _wanted });
        else ai.Base.Saving = cost + 300;
    }

    private void Operations()
    {
        foreach (var o in _w.Data.Operations.Values)
        {
            if (!ai.Level.UsesOperations && o.Effect is not (OperationEffect.WarBonds or OperationEffect.RepairAll)) continue;
            if (_w.Strategic.WhyNot(_me, o) != "" || !ai.CanSpend(_w.Strategic.CostOf(_me, o), 500)) continue;
            if (Decide(o) is not { } c) continue;
            ai.Order(c);
            return;
        }
    }

    /// <summary>Null when this is not a good moment for the operation.</summary>
    private Command? Decide(OperationDef o)
    {
        Command At(Vector2 pos, Vector2 pos2 = default) => new(CommandKind.Operation, _me.Id) { Id = o.Id, Pos = pos, Pos2 = pos2 };
        float intel = _me.Intel[ai.Foe.Id];
        bool rich = _me.Money > 3500;
        float damaged = ai.Mine.Count == 0 ? 0 : ai.Mine.Average(m => 1 - m.HealthShare);
        bool attacked = _w.Tick - _me.LastAlarmTick < 160 && ai.Seen.Count(s => s.Armed && Vector2.Distance(s.Pos, _me.Home) < 120) >= 4;

        switch (o.Effect)
        {
            case OperationEffect.WarBonds or OperationEffect.ForeignAid: return _me.Money < 5000 ? At(_me.Home) : null;
            case OperationEffect.StealPlans: return intel < 60 && rich ? At(_me.Home) : null;
            case OperationEffect.StealMoney: return ai.Rng.Chance(0.5f) ? At(_me.Home) : null;
            case OperationEffect.TransitDeal: return _me.Income.TradeProblem != "" && _w.Tick > _me.DealUntil && _me.Income.TradeLoss > 260 ? At(_me.Home) : null;
            case OperationEffect.RepairAll: return damaged > 0.2f ? At(_me.Home) : null;
            case OperationEffect.Fortify: return attacked ? At(_me.Home) : null;
            case OperationEffect.Conscript: return attacked || rich ? At(_me.Home) : null;
            case OperationEffect.LiveFeed or OperationEffect.JamRadar or OperationEffect.Blackout or OperationEffect.Overdrive: return rich && ai.Rng.Chance(0.12f) ? At(_me.Home) : null;
            case OperationEffect.Reveal: return ai.Rng.Chance(0.25f) ? At(_w.Map.Clamp(ai.FoeBase + ai.Rng.InCircle(70))) : null;
            case OperationEffect.Smoke or OperationEffect.Evacuate or OperationEffect.SatelliteJam or OperationEffect.CounterIntel: return null;
            case OperationEffect.Barrage or OperationEffect.DroneSwarm or OperationEffect.AirRaid or OperationEffect.DisableArea:
            {
                if (_w.Time < ai.Level.AttackDelay) return null;
                // a crowd of enemies in sight is the best target, otherwise a dense part of the base
                var crowd = ai.Seen.Where(s => !s.IsAirborne).OrderByDescending(s => ai.Seen.Count(x => Vector2.Distance(x.Pos, s.Pos) < o.Radius)).FirstOrDefault();
                if (crowd != null && ai.Seen.Count(x => Vector2.Distance(x.Pos, crowd.Pos) < o.Radius) >= 5) return At(crowd.Pos, crowd.Pos + ai.Rng.InCircle(40));
                if (!rich) return null;
                var known = ai.KnownBuildings().ToList();
                if (known.Count < 3) return null;
                var k = known.OrderByDescending(a => known.Count(b => Vector2.Distance(a.G.Pos, b.G.Pos) < o.Radius + 8)).First();
                return At(k.G.Pos, k.G.Pos + Geo.Normalize(k.G.Pos - _me.Home) * 70);
            }
            case OperationEffect.Sabotage:
            {
                var k = ai.KnownBuildings().OrderByDescending(k => ValueOf(k.Def)).FirstOrDefault();
                return k.Def != null && rich ? At(k.G.Pos) : null;
            }
            case OperationEffect.Paradrop:
            {
                if (_w.Time < ai.Level.AttackDelay || !rich) return null;
                if (_w.Economy.Route is { } r && r.Owner != _me.Id && _w.Vision.Visible(_me.Id, r.Pos)) return At(r.Pos);
                var weak = ai.KnownBuildings().Where(k => k.Def.Role is Role.Derrick or Role.Trade or Role.Logistics).Select(k => k.G.Pos).FirstOrDefault(p => _w.Vision.Visible(_me.Id, p));
                return weak != default ? At(weak) : null;
            }
        }
        return null;
    }
}
