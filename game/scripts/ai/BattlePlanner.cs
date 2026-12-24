using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Meridian.Sim;

namespace Meridian.Ai;

/// <summary>Moves the army: defends the base, holds the trade route and cities, and attacks in waves.</summary>
public sealed class BattlePlanner(ComputerPlayer ai)
{
    private enum Phase
    {
        Gather,
        March,
        Assault,
    }

    private readonly World _w = ai.W;
    private readonly Player _me = ai.Me;
    private readonly HashSet<int> _wave = [],
        _route = [],
        _towns = [];
    private Phase _phase = Phase.Gather;
    private Vector2 _target,
        _stage,
        _front;
    private bool _forRoute;
    private float _startStrength;
    private int _waves,
        _phaseTick,
        _lastDefence = -9999,
        _nextOrder,
        _marchTicks = 1300,
        _nextRaid = 3000;

    private Vector2 Rally => _w.Map.Clamp(_me.Home + Geo.Normalize(ai.FoeBase - _me.Home) * 300, 24);

    private List<Entity> Members(HashSet<int> set)
    {
        set.RemoveWhere(id => _w.Get(id) == null);
        return ai.Fighters.Where(f => set.Contains(f.Id)).ToList();
    }

    public void Think()
    {
        foreach (var b in ai.Buildings)
            if (b.Factory is { Rally: null } && !b.Def.IsNaval && b.Def.Role is Role.Barracks or Role.Factory or Role.Airbase)
                ai.Order(new Command(CommandKind.Rally, _me.Id) { Units = [b.Id], Pos = Rally });

        var wave = Members(_wave);
        var route = Members(_route);
        var towns = Members(_towns);
        var reserve = ai
            .Fighters.Where(f =>
                !_wave.Contains(f.Id) && !_route.Contains(f.Id) && !_towns.Contains(f.Id) && f.Def.Role is not (Role.MissileLauncher or Role.ReconDrone)
            )
            .ToList();

        Defend(reserve, wave);
        Fleet();
        if (_w.Tick < _nextOrder)
            return;
        _nextOrder = _w.Tick + 30;
        HoldPlaces(reserve, route, towns);
        Attack(reserve, wave);
        Raid(reserve);
        Scout();
    }

    /// <summary>Helicopters and drones hunt the enemy's trade lorries and haulers, away from his guns.</summary>
    private void Raid(List<Entity> reserve)
    {
        if (_w.Tick < _nextRaid || !ai.Level.Expands)
            return;
        _nextRaid = _w.Tick + 400;
        var hunters = reserve.Where(u => u.Def.Role is Role.AttackHeli or Role.StrikeDrone or Role.Secret && u.HealthShare > 0.5f).ToList();
        if (hunters.Count == 0)
            return;
        Vector2 from = ComputerPlayer.Center(hunters);
        var guns = ai.KnownBuildings().Where(k => k.Def.Role is Role.SamSite or Role.GunTurret).Select(k => k.G.Pos).ToList();
        var prey = ai
            .Seen.Where(s => (s.Convoy != null || s.Harvest != null) && guns.All(g => Vector2.Distance(g, s.Pos) > 260))
            .OrderBy(s => Vector2.Distance(s.Pos, from))
            .FirstOrDefault();
        if (prey != null)
            ai.Order(new Command(CommandKind.Attack, _me.Id) { Units = ComputerPlayer.Ids(hunters), Target = prey.Id });
        else if (_w.Economy.Route is { } r && _w.Settings.Seed % 2 == _me.Id % 2)
            ai.Order(new Command(CommandKind.AttackMove, _me.Id) { Units = ComputerPlayer.Ids(hunters), Pos = Vector2.Lerp(r.Pos, ai.FoeBase, 0.35f) });
    }

    // ----- defence --------------------------------------------------------

    private void Defend(List<Entity> reserve, List<Entity> wave)
    {
        Entity? worst = null;
        float danger = 0;
        foreach (var s in ai.Seen)
        {
            if (!s.Armed || s.Def.IsBuilding || s.Air != null)
                continue;
            float near = float.MaxValue;
            foreach (var b in ai.Buildings)
                near = MathF.Min(near, Vector2.Distance(b.Pos, s.Pos));
            if (near > 320)
                continue;
            danger += ComputerPlayer.Worth(s);
            if (worst == null || near < Vector2.Distance(worst.Pos, _me.Home))
                worst = s;
        }
        if (worst == null || _w.Tick - _lastDefence < 50)
            return;
        _lastDefence = _w.Tick;
        var defenders = reserve.Where(r => r.Order.Kind != OrderKind.Attack).ToList();
        bool serious = danger > defenders.Sum(ComputerPlayer.Worth) * 0.8f;
        if (serious && _phase != Phase.Assault)
            defenders.AddRange(wave);
        if (defenders.Count > 0)
            ai.Order(new Command(CommandKind.AttackMove, _me.Id) { Units = ComputerPlayer.Ids(defenders), Pos = worst.Pos });
    }

    // ----- trade route and cities -----------------------------------------

    private void HoldPlaces(List<Entity> reserve, List<Entity> route, List<Entity> towns)
    {
        if (_w.Economy.Route is { } r)
        {
            var idle = route.Where(u => u.Order.Kind == OrderKind.Idle && Vector2.Distance(u.Pos, r.Pos) > r.Radius * 0.8f).ToList();
            Send(idle, r.Pos, CommandKind.AttackMove);
        }

        // two teams of soldiers settle in each city on our side of the map
        if (ai.Minutes < 1.5f)
            return;
        foreach (var z in _w.Map.Zones)
        {
            if (
                !z.IsCity
                || z.Owner == _me.Id
                || Vector2.Distance(z.Pos, _me.Home) > Vector2.Distance(z.Pos, ai.FoeBase) + (ai.Level.Aggression > 0.6f ? 260 : 0)
            )
                continue;
            if (towns.Any(t => Vector2.Distance(t.Order.Kind == OrderKind.AttackMove ? t.Order.Pos : t.Pos, z.Pos) < z.Radius))
                continue;
            var team = towns
                .Where(t =>
                    t.Order.Kind == OrderKind.Idle && _w.Map.Zones.All(o => !o.IsCity || Vector2.Distance(o.Pos, t.Pos) > o.Radius || o.Owner == _me.Id)
                )
                .Take(2)
                .ToList();
            if (team.Count == 0)
                team = reserve.Where(u => u.Def.Kind == EntityKind.Infantry).Take(2).ToList();
            if (team.Count == 0)
                return;
            foreach (var u in team)
            {
                _towns.Add(u.Id);
                reserve.Remove(u);
            }
            ai.Order(new Command(CommandKind.AttackMove, _me.Id) { Units = ComputerPlayer.Ids(team), Pos = z.Pos });
            return;
        }
    }

    // ----- attack waves ---------------------------------------------------

    /// <summary>
    /// Gather at the front, march together, assault. The first goal is the trade route; once it is held,
    /// the front moves there and the next attack starts from it.
    /// </summary>
    private void Attack(List<Entity> reserve, List<Entity> wave)
    {
        if (_front == default)
            _front = Rally;
        float strength = wave.Sum(ComputerPlayer.Worth);
        float need = MathF.Min(3200 + _waves * 900 + ai.Minutes * 170, 11000) * ai.Level.AttackSize;
        var route = _w.Economy.Route;
        switch (_phase)
        {
            case Phase.Gather:
            {
                var near = reserve.Where(u => Vector2.Distance(u.Pos, _front) < 200).ToList();
                foreach (var u in near)
                    _wave.Add(u.Id);
                strength += near.Sum(ComputerPlayer.Worth);
                var far = reserve.Except(near).ToList();
                if (far.Sum(ComputerPlayer.Worth) > 1500 * ai.Level.AttackSize)
                    Send(far.Where(u => u.Order.Kind == OrderKind.Idle).ToList(), _front, CommandKind.AttackMove);

                // driven back: gather at home again
                if (_front != Rally && strength < 900 && ai.Seen.Any(s => s.Armed && Vector2.Distance(s.Pos, _front) < 240))
                    _front = Rally;

                bool full = _w.Production.UnitsOf(_me) >= _w.Production.UnitCap - 6;
                float early = ai.Level.Expands && route != null && route.Owner != _me.Id ? 0.5f : 1;
                if (_w.Time < ai.Level.AttackDelay * early || (strength < need * early && !(full && strength > need * 0.4f)))
                    return;
                wave = Members(_wave);
                _startStrength = strength;
                _forRoute = ai.Level.Expands && route != null && route.Owner != _me.Id && Vector2.Distance(_front, route.Pos) > 80;
                if (_forRoute)
                    SetTarget(route!.Pos);
                else
                {
                    ChooseTarget(ComputerPlayer.Center(wave));
                    _waves++;
                }
                Send(wave, _stage, CommandKind.AttackMove);
                Enter(Phase.March);
                break;
            }
            case Phase.March:
            {
                if (wave.Count == 0)
                {
                    FallBack();
                    return;
                }
                int there = wave.Count(u => Vector2.Distance(u.Pos, _stage) < 140);
                if (there >= wave.Count * 0.75f || _w.Tick - _phaseTick > _marchTicks)
                {
                    Send(wave, _target, CommandKind.AttackMove);
                    Enter(Phase.Assault);
                }
                else
                    Send(wave.Where(u => u.Order.Kind == OrderKind.Idle && Vector2.Distance(u.Pos, _stage) > 140).ToList(), _stage, CommandKind.AttackMove);
                break;
            }
            case Phase.Assault:
            {
                if (wave.Count == 0)
                {
                    FallBack();
                    return;
                }
                Vector2 center = ComputerPlayer.Center(wave);
                float against = ai.Seen.Where(s => s.Armed && Vector2.Distance(s.Pos, center) < 230).Sum(ComputerPlayer.Worth);
                if (ai.Level.Retreats && strength < _startStrength * 0.38f && against > strength * 1.25f)
                {
                    Send(wave, Rally, CommandKind.Move);
                    _wave.Clear();
                    FallBack();
                    return;
                }
                if (ai.Level.UsesFocusFire)
                    FocusFire(wave);
                bool clear =
                    !ai.Seen.Any(s => Vector2.Distance(s.Pos, _target) < 130) && wave.Count(u => Vector2.Distance(u.Pos, _target) < 150) > wave.Count / 3;
                if (_forRoute && clear && route!.Owner == _me.Id)
                {
                    // leave a guard, the rest waits here for the next push
                    float guard = 0;
                    foreach (
                        var u in wave.Where(u => u.Def.Role is not (Role.Artillery or Role.RocketArtillery)).OrderBy(u => Vector2.Distance(u.Pos, route.Pos))
                    )
                    {
                        if (guard > 900 + ai.Minutes * 90)
                            break;
                        guard += ComputerPlayer.Worth(u);
                        _wave.Remove(u.Id);
                        _route.Add(u.Id);
                    }
                    _front = route.Pos;
                    Enter(Phase.Gather);
                    return;
                }
                if ((clear && !_forRoute) || _w.Tick - _phaseTick > 3200 + (_forRoute ? 1600 : 0))
                {
                    _forRoute = false;
                    ChooseTarget(center);
                    Send(wave, _target, CommandKind.AttackMove);
                    _phaseTick = _w.Tick;
                }
                else
                    Send(wave.Where(u => u.Order.Kind == OrderKind.Idle).ToList(), _target, CommandKind.AttackMove);
                // fresh units join an attack that is going well
                float fresh = reserve.Sum(ComputerPlayer.Worth);
                if (fresh > 2600 * ai.Level.AttackSize && strength > _startStrength * 0.45f)
                {
                    foreach (var u in reserve)
                        _wave.Add(u.Id);
                    _startStrength += fresh;
                    Send(reserve, _target, CommandKind.AttackMove);
                }
                break;
            }
        }
    }

    private void FallBack()
    {
        _front = Rally;
        Enter(Phase.Gather);
    }

    private void Enter(Phase p)
    {
        _phase = p;
        _phaseTick = _w.Tick;
    }

    private void Send(List<Entity> units, Vector2 to, CommandKind kind)
    {
        if (units.Count > 0)
            ai.Order(new Command(kind, _me.Id) { Units = ComputerPlayer.Ids(units), Pos = to });
    }

    /// <summary>Prefers valuable buildings that are close and poorly defended.</summary>
    private void ChooseTarget(Vector2 from)
    {
        _target = ai.FoeBase;
        float best = float.MinValue;
        var known = ai.KnownBuildings().ToList();
        foreach (var (id, g, d) in known)
        {
            float score = -Vector2.Distance(g.Pos, from) * 0.022f + MathF.Min(d.Cost, 3000) * 0.004f;
            if (d.Role is Role.Derrick or Role.Logistics or Role.Trade or Role.Power)
                score += 6;
            if (d.Super != null)
                score += 9;
            if (ai.Level.Aggression > 0.4f)
                score -= known.Count(k => k.Def.Kind == EntityKind.Defence && Vector2.Distance(k.G.Pos, g.Pos) < 140) * 2.6f;
            score += ai.Rng.Range(0f, 4f);
            if (score > best)
            {
                best = score;
                _target = g.Pos;
            }
        }
        SetTarget(_target);
    }

    private void SetTarget(Vector2 target)
    {
        _target = target;
        var path = _w.Paths.FindPath(_front, _target, MoveClass.Tracked);
        _stage = _target;
        _marchTicks = (int)(Vector2.Distance(_front, _target) * 1.7f) + 900; // slow tanks make about 15 metres a second on the march
        if (path == null)
            return;
        // walk back along the road until we are outside the range of most defences
        const float safe = 400;
        for (int i = path.Count - 1; i > 0; i--)
        {
            float a = Vector2.Distance(path[i], _target),
                b = Vector2.Distance(path[i - 1], _target);
            if (b > safe)
            {
                _stage = Vector2.Lerp(path[i], path[i - 1], Math.Clamp((safe - a) / MathF.Max(1, b - a), 0, 1));
                return;
            }
        }
        _stage = _front;
    }

    /// <summary>Concentrates fire on one enemy at a time.</summary>
    private void FocusFire(List<Entity> wave)
    {
        var shooters = wave.Where(u => u.Target != 0 && u.Def.Role is Role.Tank or Role.HeavyTank or Role.Ifv or Role.AntiTankInfantry).ToList();
        if (shooters.Count < 3)
            return;
        Vector2 c = ComputerPlayer.Center(shooters);
        var prey = ai
            .Seen.Where(s => s.Armed && !s.IsAirborne && Vector2.Distance(s.Pos, c) < 130)
            .OrderBy(s => s.Health / (s.Def.Cost + 200f))
            .FirstOrDefault();
        if (prey == null)
            return;
        foreach (var u in shooters)
            if (_w.Combat.RangeAgainst(u, prey) >= u.GapTo(prey) && u.Target != prey.Id)
                u.Target = prey.Id;
    }

    // ----- sea and scouting -----------------------------------------------

    private void Fleet()
    {
        if (ai.Ships.Count == 0 || (_w.Tick / 10) % 12 != _me.Id)
            return;
        var idle = ai.Ships.Where(s => s.Order.Kind == OrderKind.Idle && s.Def.Role != Role.Carrier).ToList();
        if (idle.Count == 0)
            return;
        var prey = ai.Seen.Where(s => s.Def.IsNaval).OrderBy(s => Vector2.Distance(s.Pos, idle[0].Pos)).FirstOrDefault();
        bool ready = ai.Ships.Count >= (ai.Level.Aggression > 0.6f ? 2 : 3) && _w.Time > ai.Level.AttackDelay * 0.8f;
        Vector2 goal = prey?.Pos ?? (ready ? ai.FoeBase : new Vector2(_w.Map.SizeX, _w.Map.SizeY) / 2);
        int cell = _w.Map.NearestPassable(goal, MoveClass.Ship, 100);
        if (cell < 0)
            return;
        Vector2 at = _w.Map.Center(cell);
        var far = idle.Where(s => Vector2.Distance(s.Pos, at) > 70).ToList();
        Send(far, at, CommandKind.AttackMove);
    }

    private void Scout()
    {
        var drone = ai.Mine.FirstOrDefault(m => m.Def.Role == Role.ReconDrone && m.Order.Kind == OrderKind.Idle);
        if (drone == null)
            return;
        Vector2 to = ai.Rng.Chance(0.6f)
            ? ai.FoeBase + ai.Rng.InCircle(420)
            : new Vector2(ai.Rng.Range(0.15f, 0.85f) * _w.Map.SizeX, ai.Rng.Range(0.15f, 0.85f) * _w.Map.SizeY);
        ai.Order(new Command(CommandKind.Move, _me.Id) { Units = [drone.Id], Pos = _w.Map.Clamp(to, 40) });
    }
}
