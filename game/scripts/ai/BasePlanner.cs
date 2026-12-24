using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Meridian.Sim;

namespace Meridian.Ai;

/// <summary>Decides what to build next and where it fits.</summary>
public sealed class BasePlanner(ComputerPlayer ai)
{
    private readonly World _w = ai.W;
    private readonly Player _me = ai.Me;
    private readonly Dictionary<Role, int> _tryAgain = [];

    /// <summary>Price of the building the base is saving for, so the army leaves enough money.</summary>
    public int Saving { get; set; }
    private int _mendAt = 2400;

    public void Think()
    {
        Saving = 0;
        if (ai.Builders.Count == 0)
            return;
        MendRoads();
        int sites = ai.Buildings.Count(b => b.Site != null);
        if (sites >= Math.Max(1, ai.Builders.Count))
            return;

        foreach (var (role, want, reserve) in Plan())
        {
            if (ai.Have(role) >= want || (_tryAgain.TryGetValue(role, out int t) && _w.Tick < t))
                continue;
            var def = _w.FindDef(_me, role);
            if (def == null)
                continue;
            string why = _w.Production.WhyNot(_me, def);
            if (why != "" && why != "Not enough money")
                continue;
            int cost = _me.CostOf(def);
            if (!ai.CanSpend(cost, reserve))
            {
                Saving = cost + reserve;
                return;
            }
            if (FindSpot(def) is { } spot)
            {
                ai.Order(
                    new Command(CommandKind.Place, _me.Id)
                    {
                        Id = def.Id,
                        Pos = spot.Pos,
                        Angle = spot.Angle,
                    }
                );
                return;
            }
            _tryAgain[role] = _w.Tick + 500;
        }
    }

    // ----- the shopping list ----------------------------------------------

    private IEnumerable<(Role Role, int Want, int Reserve)> Plan()
    {
        float minutes = ai.Minutes;
        var level = ai.Level;
        bool rich = _me.Money > 6000;

        yield return (Role.Headquarters, 1, 0);
        int spare = ai.Buildings.Sum(b => b.Def.Power); // what the base makes and needs when nothing is switched off
        int power = ai.Have(Role.Power),
            reactors = ai.Have(Role.Reactor);
        // the next building must not switch off the lights
        if (power == 0 || spare < (ai.Minutes < 4 ? 3 : 9))
        {
            if (power >= 3 && _me.Arsenal.Contains("reactor") && _me.Knows(_w.Data, "reactor"))
                yield return (Role.Reactor, reactors + 1, 0);
            else
                yield return (Role.Power, power + 1, 0);
        }
        yield return (Role.Logistics, 1, 0);
        yield return (Role.Barracks, 1, 0);
        yield return (Role.Factory, 1, 0);
        yield return (Role.Derrick, 1, 0);
        yield return (Role.GunTurret, 1, 300);
        yield return (Role.Radar, 1, 400);
        if (level.Expands)
            yield return (Role.Derrick, 2, 300);
        yield return (Role.Airbase, 1, 600);
        yield return (Role.SamSite, 1, 500);
        yield return (Role.AntiTankTurret, 1, 500);
        yield return (Role.Research, 1, level.Aggression > 0.5f ? 300 : 700);
        bool sailor = ai.SeaValue > 0.5f && _me.Doctrine.Likes.Keys.Any(r => r is Role.Destroyer or Role.MissileBoat or Role.PatrolBoat);
        if (sailor)
            yield return (Role.Shipyard, 1, 700);
        if (level.MaxFactories >= 2)
            yield return (Role.Factory, 2, 900);
        if (level.Expands)
        {
            yield return (Role.Logistics, 2, 800);
            yield return (Role.Derrick, 4, 300);
        }
        yield return (Role.IntelCentre, 1, 900);
        yield return (Role.Trade, 1, 700);
        if (level.UsesOperations && minutes > 6)
            yield return (Role.MissileComplex, 1, 700);
        if (FoeHas(Role.MissileComplex) || FoeHas(Role.NuclearSilo) || FoeHas(Role.MissileLauncher))
            yield return (Role.InterceptorSite, 2, 600);
        int posts = (int)Math.Min(2 + minutes * 0.5f, 9);
        yield return (Role.GunTurret, 1 + posts / 3, 900);
        yield return (Role.AntiTankTurret, 1 + posts / 3, 900);
        yield return (Role.SamSite, 1 + posts / 3, 900);
        if (level.Expands)
            yield return (Role.Trade, 2, 900);
        if (minutes > 9 && _me.Doctrine.Likes.Keys.Any(r => r is Role.Fighter or Role.StealthFighter))
            yield return (Role.Airbase, 2, 1200);
        if (level.UsesOperations && minutes > 7)
        {
            yield return (Role.SatelliteUplink, 1, 1000);
            yield return (Role.MissileComplex, 1, 1000);
            yield return (Role.NuclearSilo, 1, 1000);
        }
        if (level.Expands && rich)
            yield return (Role.Trade, 4, 1200);
        if (ai.SeaValue > 0.3f && rich)
            yield return (Role.Shipyard, 1, 1500);
        if (level.MaxFactories >= 3)
        {
            yield return (Role.Airbase, 2, 2000);
            yield return (Role.Factory, 3, 2500);
        }
        if (level.Expands)
            yield return (Role.InterceptorSite, 1, 2500);
    }

    private bool FoeHas(Role r) => ai.KnownBuildings().Any(k => k.Def.Role == r);

    // ----- choosing the spot ----------------------------------------------

    private (Vector2 Pos, float Angle)? FindSpot(EntityDef d)
    {
        if (d.Role == Role.Derrick)
            return FindWell();
        Vector2 home = ai.Buildings.FirstOrDefault(b => b.Def.Role == Role.Headquarters)?.Pos ?? _me.Home;
        Vector2 front = Geo.Normalize(ai.FoeBase - home);
        bool defence = d.Kind == EntityKind.Defence;
        Vector2 middle = d.Role == Role.Logistics ? BestFieldSpot(home) : home;
        float near = d.Role == Role.Logistics ? 50
            : d.Role == Role.Airbase ? 110
            : defence ? 90
            : 62,
            far = d.Role switch
            {
                Role.Shipyard => 800,
                Role.Logistics => 95,
                Role.Airbase => 420,
                _ => defence ? 330 : 300,
            };
        float turn = MathF.Round(Geo.Angle(front) / (MathF.PI / 2)) * (MathF.PI / 2);

        (Vector2, float)? best = null;
        float bestScore = float.MinValue;
        int tries = d.Role is Role.Shipyard or Role.Airbase or Role.Reactor ? 900 : 260;
        if (d.Role == Role.Shipyard && Harbour(home) is { } bay)
        {
            middle = bay;
            near = 8;
            far = 170;
        }
        for (int i = 0; i < tries; i++)
        {
            float r = near + (far - near) * MathF.Sqrt(i / (float)tries);
            Vector2 p = _w.Map.Clamp(middle + Geo.Dir(i * 2.399963f + ai.Rng.Range(0f, 0.6f)) * r, 40);
            float angle = turn + (ai.Rng.Chance(0.3f) ? MathF.PI / 2 : 0);
            if (_w.Production.CanPlace(_me, d, p, angle) != "" || !HasLane(d, p, angle))
                continue;
            float score = -Vector2.Distance(p, middle) * (d.Role == Role.Logistics ? 0.4f : 0.13f) + ai.Rng.Range(0f, 6f);
            if (defence)
            {
                score +=
                    Vector2.Dot(Geo.Normalize(p - home), front) * (d.Role is Role.SamSite or Role.InterceptorSite ? 4 : 16) + Vector2.Distance(p, home) * 0.11f;
                foreach (var b in ai.Buildings)
                    if (b.Def.Role == d.Role)
                        score += MathF.Min(Vector2.Distance(b.Pos, p), 140) * 0.1f;
            }
            else
                score -= Vector2.Dot(Geo.Normalize(p - home), front) * 5; // valuable buildings to the rear
            if (score > bestScore)
            {
                bestScore = score;
                best = (p, angle);
            }
            if (best != null && i > 60 && !defence)
                break;
        }
        return best;
    }

    /// <summary>Keeps two free cells around buildings so that vehicles can pass.</summary>
    private bool HasLane(EntityDef d, Vector2 pos, float angle)
    {
        if (d.Kind == EntityKind.Defence)
            return true;
        var (sw, sh) = World.Footprint(d, angle);
        int x0 = (int)MathF.Round(pos.X / GameMap.Cell - sw / 2f),
            y0 = (int)MathF.Round(pos.Y / GameMap.Cell - sh / 2f);
        for (int y = y0 - 2; y <= y0 + sh + 1; y++)
        for (int x = x0 - 2; x <= x0 + sw + 1; x++)
            if (_w.Map.Inside(x, y) && _w.Map.Occupant[_w.Map.Index(x, y)] != 0)
                return false;
        return true;
    }

    private Vector2? Harbour(Vector2 home)
    {
        Vector2? best = null;
        foreach (var h in _w.Map.Harbours)
            // of two bays at the same distance the first one: it lies on the same sea as the enemy's first one
            if (Vector2.Distance(h, home) < 950 && (best == null || Vector2.Distance(h, home) < Vector2.Distance(best.Value, home) - 20))
                best = h;
        return best;
    }

    /// <summary>A destroyed bridge that cuts the way to the enemy or to the trade route is rebuilt.</summary>
    private void MendRoads()
    {
        if (_w.Tick < _mendAt || ai.Builders.Count == 0)
            return;
        _mendAt = _w.Tick + 400;
        bool cut =
            !_w.Paths.Connected(_me.Home, ai.FoeBase, MoveClass.Tracked)
            || _w.Economy.Route is { } r && !_w.Paths.Connected(_me.Home, r.Pos, MoveClass.Tracked);
        if (!cut)
            return;
        Entity? best = null;
        foreach (var e in _w.Entities)
            if (
                e.Alive
                && e.Ruined
                && e.Span != null
                && !ai.Seen.Any(s => s.Armed && Vector2.Distance(s.Pos, e.Pos) < 300)
                && (best == null || Vector2.Distance(e.Pos, _me.Home) < Vector2.Distance(best.Pos, _me.Home))
            )
                best = e;
        if (best == null || !ai.CanSpend(best.Def.Cost, 200))
            return;
        var rig = ai.Builders.Where(b => b.Order.Kind == OrderKind.Idle).OrderBy(b => Vector2.Distance(b.Pos, best.Pos)).FirstOrDefault();
        if (rig != null)
            ai.Order(new Command(CommandKind.AssistBuild, _me.Id) { Units = [rig.Id], Target = best.Id });
    }

    private Vector2 BestFieldSpot(Vector2 home)
    {
        ResourceField? best = null;
        float score = float.MaxValue;
        foreach (var f in _w.Map.Fields)
        {
            if (f.Amount < 3000)
                continue;
            float d = Vector2.Distance(f.Pos, home);
            foreach (var b in ai.Buildings)
                if (b.Def.DropOff && b.Def.Role != Role.Headquarters && Vector2.Distance(b.Pos, f.Pos) < 125)
                    d += 700;
            if (Vector2.Distance(f.Pos, ai.FoeBase) < d)
                d += 600;
            if (d < score)
            {
                score = d;
                best = f;
            }
        }
        return best?.Pos ?? home;
    }

    private (Vector2, float)? FindWell()
    {
        Entity? best = null;
        float dist = _w.Map.SizeX * (ai.Level.Expands ? 0.5f : 0.3f);
        foreach (var e in _w.Entities)
        {
            if (!e.Alive || e.Def.Role != Role.OilWell || _w.Tick < e.BurningUntil)
                continue;
            float d = Vector2.Distance(e.Pos, _me.Home);
            if (d > dist || Vector2.Distance(e.Pos, ai.FoeBase) < d || ai.Seen.Any(s => Vector2.Distance(s.Pos, e.Pos) < 160))
                continue;
            dist = d;
            best = e;
        }
        return best == null ? null : (best.Pos, 0);
    }
}
