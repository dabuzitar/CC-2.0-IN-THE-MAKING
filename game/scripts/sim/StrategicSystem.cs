using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Planned strikes, missile silos and special operations.</summary>
public sealed class StrategicSystem(World w)
{
    private readonly record struct Pending(int Tick, Action Run);

    private readonly List<Pending> _later = [];

    private void After(float seconds, Action run) => _later.Add(new Pending(w.Tick + Math.Max(1, (int)(seconds * World.TicksPerSecond)), run));

    public void Step()
    {
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Super == null || e.Site != null || w.Tick < e.DisabledUntil)
                continue;
            var p = w.Players[e.Owner];
            if (e.Super.Ready || p.Blackout)
                continue;
            float before = e.Super.Charge;
            e.Super.Charge += World.Dt / e.Def.Super!.ChargeSeconds * p.Bonus("strategic.charge");
            if (e.Super.Ready)
                w.Notice(p.Id, "super_ready", e.Pos, e.Def.Name);
            else if (w.Data.Strikes[e.Def.Super.Strike].Charge is var first && before < first && e.Super.Charge >= first)
                w.Notice(p.Id, "missile_ready", e.Pos, e.Def.Name);
        }
        for (int i = _later.Count - 1; i >= 0; i--)
        {
            if (_later[i].Tick > w.Tick)
                continue;
            var run = _later[i].Run;
            _later.RemoveAt(i);
            run();
        }
    }

    // ----- strikes --------------------------------------------------------

    /// <summary>Bombs or missiles that this aircraft takes along for a strike.</summary>
    public static int RoundsOf(EntityDef d, StrikeDef s) => d.Loads.TryGetValue(s.Id, out int n) ? n : Math.Max(1, s.Rounds);

    /// <summary>What one flight costs: every bomb has its price.</summary>
    public static int PriceOf(EntityDef d, StrikeDef s) => s.Cost * RoundsOf(d, s);

    /// <summary>Longest row of bombs that one aircraft can lay.</summary>
    public static float RowOf(EntityDef d, StrikeDef s) => s.Spacing * RoundsOf(d, s);

    /// <summary>Everything of this player that could carry out the strike right now.</summary>
    public IEnumerable<Entity> Carriers(Player p, StrikeDef s)
    {
        if (!w.Allowed(s.Group) || !p.Knows(w.Data, s.Id))
            yield break;
        foreach (var e in w.Of(p.Id))
        {
            if (e.Site != null || w.Tick < e.DisabledUntil)
                continue;
            bool can = s.Method switch
            {
                StrikeMethod.Aircraft => e.Air != null && e.Def.Strikes.Contains(s.Id) && AirSystem.Ready(e) && e.Order.Kind == OrderKind.Idle,
                StrikeMethod.Launcher => e.Def.Strikes.Contains(s.Id)
                    && !e.Contained
                    && e.Weapons.Any(x => x.Def.Id == s.Weapon && x.HasAmmo && x.Cooldown <= 0),
                _ => e.Super != null && e.Super.Can(s) && e.Def.Super!.Fits(s.Id),
            };
            if (can)
                yield return e;
        }
    }

    public void LaunchStrike(Player p, string id, int[] units, Vector2 pos, Vector2 pos2, int target)
    {
        if (!w.Data.Strikes.TryGetValue(id, out var s))
            return;
        pos = w.Map.Clamp(pos);
        var able = Carriers(p, s).ToList();
        var chosen = units.Length == 0 ? able.Take(1).ToList() : able.Where(e => units.Contains(e.Id)).ToList();
        if (chosen.Count == 0)
        {
            w.Notice(p.Id, "not_available", pos, "Nothing is ready for this strike");
            return;
        }
        if (w.Tick < p.StrikeReadyAt.GetValueOrDefault(s.Id))
        {
            w.Notice(p.Id, "not_available", pos, WhyNot(p, s));
            return;
        }
        if (s.Cost > 0)
        {
            while (chosen.Count > 0 && p.Money < chosen.Sum(e => PriceOf(e.Def, s)))
                chosen.RemoveAt(chosen.Count - 1);
            if (chosen.Count == 0)
            {
                w.Notice(p.Id, "no_money", pos, "Not enough money");
                return;
            }
            p.Pay(chosen.Sum(e => PriceOf(e.Def, s)));
        }
        if (s.Cooldown > 0)
            p.StrikeReadyAt[s.Id] = w.Tick + (int)(s.Cooldown * World.TicksPerSecond);

        var weapon = w.Data.Weapons[s.Weapon];
        if (s.Alarm)
            w.Notice(-1, s.Group == RuleGroup.Nuclear ? "nuclear_launch" : "missile_launch", pos, p.Name);
        // a long line is shared: one aircraft continues where the other one stops, further ones fly beside them
        Vector2 dir = Geo.Normalize(pos2 - pos);
        if (dir == Vector2.Zero || pos2 == default)
            dir = Geo.Normalize(pos - chosen[0].Pos);
        float row = chosen.Max(e => RowOf(e.Def, s)),
            drawn = pos2 == default ? row : Vector2.Distance(pos, pos2);
        int parts = Math.Clamp((int)MathF.Ceiling(drawn / row - 0.05f), 1, chosen.Count);
        float part = Math.Clamp(drawn, row * 0.4f, row * parts) / parts;
        if (s.Pattern == StrikePattern.Line)
            pos2 = pos + dir * part * parts;

        int n = 0;
        foreach (var e in chosen)
        {
            Vector2 aim =
                chosen.Count > 1 && s.Pattern == StrikePattern.Area
                    ? w.Map.Clamp(pos + Geo.Dir(n * 2.4f) * s.Radius * 0.6f * MathF.Sqrt(n / (float)chosen.Count))
                    : pos;
            switch (s.Method)
            {
                case StrikeMethod.Aircraft:
                {
                    int t =
                        target != 0 ? target
                        : s.Pattern is StrikePattern.Point or StrikePattern.Spread ? PickNear(p, weapon, aim, s.Radius, n)
                        : 0;
                    int rounds = RoundsOf(e.Def, s);
                    e.Air!.Loadout = s.Id;
                    e.Air.StrikeWeapon = new WeaponState(
                        weapon,
                        new MountDef
                        {
                            Weapon = s.Weapon,
                            Turret = false,
                            Ammo = rounds,
                        }
                    );
                    e.Air.Spread = s.Pattern == StrikePattern.Spread ? s.Radius : 0;
                    e.Flight!.Mass = e.Def.Flight!.Mass + weapon.Mass * rounds;
                    Vector2 end = aim;
                    if (s.Pattern == StrikePattern.Line)
                    {
                        int lane = n / parts;
                        aim += dir * (part * (n % parts)) + new Vector2(-dir.Y, dir.X) * ((lane + 1) / 2 * (lane % 2 == 0 ? 28 : -28));
                        end = aim + dir * part;
                    }
                    w.Commander.Give(e, new Order(OrderKind.Strike, aim, t, s.Id, end), false);
                    p.Stats.StrikesFlown++;
                    break;
                }
                case StrikeMethod.Launcher:
                    w.Commander.Give(e, new Order(OrderKind.AttackGround, aim, 0, s.Weapon), false);
                    p.Stats.MissilesLaunched++;
                    break;
                case StrikeMethod.Silo:
                {
                    e.Super!.Charge = MathF.Max(0, e.Super.Charge - s.Charge);
                    float closed = w.Tick < e.Super.OpenUntil ? 0 : LidSeconds;
                    e.Super.OpenUntil = w.Tick + (int)((closed + s.Rounds * 1.3f + 4) * World.TicksPerSecond);
                    var prey = s.Pattern == StrikePattern.Point ? w.Get(target != 0 ? target : PickNear(p, weapon, aim, s.Radius, n)) : null;
                    for (int k = 0; k < Math.Max(1, s.Rounds); k++)
                    {
                        Vector2 spot = s.Rounds > 1 ? w.Map.Clamp(aim + w.Rng.InCircle(s.Radius)) : aim;
                        var silo = e;
                        After(closed + k * 1.3f + 0.1f, () =>
                        {
                            if (!silo.Alive)
                                return;
                            var from = new Vector3(silo.Pos.X, silo.Alt + 3, silo.Pos.Y);
                            w.Shots.Launch(weapon, p.Id, silo.Id, from, prey, prey?.Pos ?? spot, weapon.Power * p.Bonus("strategic.damage"), 100);
                            silo.Super!.EmptyUntil = w.Tick + (int)(RefillSeconds * World.TicksPerSecond);
                            w.Events.Add(new SimEvent(SimEventKind.Launch, p.Id, silo.Id, from, new Vector3(spot.X, 0, spot.Y), weapon.Id, weapon.Splash));
                        });
                    }
                    p.Stats.MissilesLaunched += Math.Max(1, s.Rounds);
                    break;
                }
            }
            n++;
        }
        w.Watches.Follow(
            p.Id,
            s.Id,
            chosen[0].Pos,
            pos,
            s.Pattern == StrikePattern.Line ? pos2 : pos,
            MathF.Max(s.Radius, weapon.Splash) * 1.6f + 60,
            [.. chosen.Select(e => e.Id)]
        );
        w.Events.Add(new SimEvent(SimEventKind.Operation, p.Id, chosen[0].Id, new Vector3(pos.X, 0, pos.Y), new Vector3(pos2.X, 0, pos2.Y), s.Id, s.Radius));
    }

    /// <summary>Empty when the strike itself may be ordered, otherwise the reason in plain words.</summary>
    public string WhyNot(Player p, StrikeDef s)
    {
        if (!w.Allowed(s.Group))
            return "Switched off in this match";
        if (!p.Knows(w.Data, s.Id))
            return "Needs research: " + w.Data.LockedBy[s.Id].Name;
        int ready = p.StrikeReadyAt.GetValueOrDefault(s.Id);
        if (ready > w.Tick)
            return $"Ready in {(ready - w.Tick) / World.TicksPerSecond + 1} s";
        if (s.Method == StrikeMethod.Silo && Silo(p, s) is { } silo && !silo.Super!.Can(s))
            return $"Loading: {(int)MathF.Ceiling(LoadTime(silo, s))} s";
        return p.Money < LeastPrice(p, s) ? "Not enough money" : "";
    }

    /// <summary>The cheapest way to carry out this strike: the smallest load that one of our aircraft takes along.</summary>
    public int LeastPrice(Player p, StrikeDef s) =>
        s.Method == StrikeMethod.Aircraft
            ? w.Of(p.Id).Where(e => e.Def.Loads.ContainsKey(s.Id)).Select(e => PriceOf(e.Def, s)).DefaultIfEmpty(s.Cost).Min()
            : s.Cost * Math.Max(1, s.Rounds);

    /// <summary>The silo of this player that has the most missiles of a kind in stock.</summary>
    public Entity? Silo(Player p, StrikeDef s) =>
        w.Of(p.Id).Where(e => e.Super != null && e.Site == null && e.Def.Super!.Fits(s.Id)).MaxBy(e => e.Super!.Charge);

    /// <summary>Seconds until a silo has enough in stock for a strike.</summary>
    public float LoadTime(Entity silo, StrikeDef s) =>
        MathF.Max(0, s.Charge - silo.Super!.Charge) * silo.Def.Super!.ChargeSeconds / w.Players[silo.Owner].Bonus("strategic.charge");

    /// <summary>Hands every aircraft its own target when several are sent to one area.</summary>
    private int PickNear(Player p, WeaponDef d, Vector2 pos, float radius, int index)
    {
        var near = w
            .Grid.Near(pos, radius)
            .Where(e =>
                e.Alive
                && !e.Contained
                && e.Owner != p.Id
                && !(w.Players[e.Owner].Team == p.Team)
                && CombatSystem.CanHit(d, e)
                && (w.Vision.CanSee(p.Id, e) || p.Known.ContainsKey(e.Id) || e.Owner == w.NeutralId)
            )
            .Where(e => w.Hostile(p.Id, e.Owner) || e.GapTo(pos) < 3)
            .OrderBy(e => e.GapTo(pos) - (e.Def.IsBuilding ? 8 : 0) + Vector2.Distance(e.Pos, pos) * 0.01f)
            .ToList();
        return near.Count == 0 ? 0 : near[index % near.Count].Id;
    }

    // ----- special operations ---------------------------------------------

    public string WhyNot(Player p, OperationDef o)
    {
        if (o.Special && p.Country.Special != o.Id)
            return "Only for certain countries";
        if (!w.Allowed(o.Group))
            return "Switched off in this match";
        if (!p.Knows(w.Data, o.Id))
            return "Needs research: " + w.Data.LockedBy[o.Id].Name;
        if (p.Rank < o.Rank)
            return $"Needs rank: {w.Politics.RankName(o.Rank)}";
        foreach (var r in o.Requires)
            if (!w.Owns(p.Id, r))
                return "Needs " + (w.FindDef(p, r)?.Name ?? r.ToString());
        int ready = p.OperationReadyAt.GetValueOrDefault(o.Id);
        if (ready > w.Tick)
            return $"Ready in {(ready - w.Tick) / World.TicksPerSecond + 1} s";
        return p.Money < CostOf(p, o) ? "Not enough money" : "";
    }

    public int CostOf(Player p, OperationDef o) => (int)(o.Cost * p.Bonus("operations.cost") * (p.IntelSystem.Favoured.Contains(o.Id) ? 0.7f : 1) / 10) * 10;

    public float CooldownOf(Player p, OperationDef o) => o.Cooldown * p.Bonus("operations.cooldown") * (p.IntelSystem.Favoured.Contains(o.Id) ? 0.75f : 1);

    public void RunOperation(Player p, string id, Vector2 pos, Vector2 pos2)
    {
        if (!w.Data.Operations.TryGetValue(id, out var o))
            return;
        string why = WhyNot(p, o);
        if (why != "")
        {
            w.Notice(p.Id, why == "Not enough money" ? "no_money" : "not_available", p.Home, why);
            return;
        }
        p.Pay(CostOf(p, o));
        p.OperationReadyAt[o.Id] = w.Tick + (int)(CooldownOf(p, o) * World.TicksPerSecond);
        pos = w.Map.Clamp(pos);
        int until = w.Tick + (int)(o.Seconds * World.TicksPerSecond);
        var foes = w.Fighters.Where(f => f.Team != p.Team && !f.Defeated).ToList();
        var foe = foes.OrderByDescending(f => p.Intel[f.Id]).FirstOrDefault();
        w.Events.Add(new SimEvent(SimEventKind.Operation, p.Id, 0, new Vector3(pos.X, 0, pos.Y), new Vector3(pos2.X, 0, pos2.Y), o.Id, o.Radius));
        // whoever sends something to a place wants to see what happens there
        if (o.Target != OperationTarget.None && o.Effect != OperationEffect.Reveal)
            w.Watches.Follow(p.Id, o.Id, pos, pos, o.Target == OperationTarget.Line ? pos2 : pos, o.Radius * 1.6f, [], o.Seconds + 28);

        switch (o.Effect)
        {
            case OperationEffect.Reveal:
                w.Vision.RevealArea(p.Id, pos, o.Radius * w.Weather.SatelliteQuality, o.Seconds);
                w.Vision.AddIntel(p, o.Amount);
                break;
            case OperationEffect.Discover:
                foreach (var f in w.Fighters)
                    if (f.Team == p.Team)
                        f.ScanUntil = until;
                w.Vision.AddIntel(p, o.Amount);
                break;
            case OperationEffect.StealPlans:
                w.Vision.AddIntel(p, o.Amount);
                break;
            case OperationEffect.StealMoney:
                if (foe == null)
                    break;
                float loot = MathF.Min(foe.Money * 0.25f, o.Amount);
                foe.Money -= loot;
                p.Earn(loot);
                w.Notice(foe.Id, "money_stolen", foe.Home, ((int)loot).ToString());
                w.Notice(p.Id, "money_gained", p.Home, ((int)loot).ToString());
                break;
            case OperationEffect.Blackout:
                foreach (var f in foes)
                {
                    f.GridDownUntil = until;
                    foreach (var e in w.Of(f.Id))
                        if (e.Def.Role is Role.Power or Role.Reactor)
                            e.DisabledUntil = Math.Max(e.DisabledUntil, until);
                    w.Notice(f.Id, "blackout", f.Home);
                }
                break;
            case OperationEffect.JamRadar:
                foreach (var f in foes)
                {
                    f.RadarJammedUntil = until;
                    w.Notice(f.Id, "radar_jammed", f.Home);
                }
                break;
            case OperationEffect.SatelliteJam:
                foreach (var f in foes)
                    f.SatelliteJamUntil = until;
                break;
            case OperationEffect.CounterIntel:
                p.CounterIntelUntil = until;
                foreach (var f in foes)
                    f.Intel[p.Id] = MathF.Max(0, f.Intel[p.Id] - o.Amount);
                break;
            case OperationEffect.DisableArea:
                foreach (var e in w.Grid.Near(pos, o.Radius + 10))
                    if (e.Alive && w.Hostile(p.Id, e.Owner) && e.Def.Kind != EntityKind.Infantry && e.GapTo(pos) <= o.Radius)
                        e.DisabledUntil = Math.Max(e.DisabledUntil, until);
                break;
            case OperationEffect.Sabotage:
                if (w.Grid.Near(pos, 24).Where(e => e.Def.IsBuilding && w.Hostile(p.Id, e.Owner)).OrderBy(e => e.GapTo(pos)).FirstOrDefault() is { } victim)
                    After(4, () =>
                    {
                        if (victim.Alive)
                        {
                            w.Shots.Detonate(w.Data.Weapons[o.Payload], victim.Pos, victim.Alt, p.Id, 0, victim, w.Data.Weapons[o.Payload].Power);
                        }
                    });
                break;
            case OperationEffect.Paradrop:
                Paradrop(p, o, pos);
                break;
            case OperationEffect.Barrage:
                Barrage(p, o, pos, (int)o.Amount, o.Radius, o.Seconds);
                break;
            case OperationEffect.AirRaid:
                Barrage(p, o, pos, (int)o.Amount, o.Radius, o.Seconds, pos2);
                break;
            case OperationEffect.DroneSwarm:
                Swarm(p, o, pos);
                break;
            case OperationEffect.RepairAll:
                foreach (var e in w.Of(p.Id))
                    if (o.Target == OperationTarget.None || Vector2.Distance(e.Pos, pos) < o.Radius)
                        e.Health = MathF.Min(e.MaxHealth, e.Health + e.MaxHealth * o.Amount);
                break;
            case OperationEffect.Fortify:
                foreach (var e in w.Of(p.Id))
                    if (e.Def.IsBuilding)
                        e.FortifiedUntil = until;
                break;
            case OperationEffect.Smoke:
                foreach (var e in w.Grid.Near(pos, o.Radius))
                    if (w.Players[e.Owner].Team == p.Team)
                        e.SmokeUntil = until;
                break;
            case OperationEffect.Conscript:
                Conscript(p, o);
                break;
            case OperationEffect.WarBonds:
                p.Earn(o.Amount);
                p.Opinion = MathF.Max(0, p.Opinion - 2);
                break;
            case OperationEffect.ForeignAid:
                p.Earn(o.Amount * (1 + (5 - p.Country.Power) * 0.15f));
                break;
            case OperationEffect.TransitDeal:
                p.DealUntil = until;
                if (w.Economy.Route is { Owner: >= 0 } z && z.Owner != p.Id)
                    w.Players[z.Owner].Earn(CostOf(p, o) * 0.6f);
                break;
            case OperationEffect.Storm:
                Barrage(p, o, pos, (int)o.Amount, o.Radius, o.Seconds);
                break;
            case OperationEffect.Convert:
                Convert(p, o, pos);
                break;
            case OperationEffect.Overdrive:
                p.OverdriveUntil = until;
                foreach (var e in w.Of(p.Id))
                    if (!e.Def.IsBuilding)
                        e.BoostUntil = until;
                break;
        }
    }

    private void Paradrop(Player p, OperationDef o, Vector2 pos)
    {
        var def = w.Data.Entities.GetValueOrDefault(o.Payload) ?? w.FindDef(p, Role.Rifle);
        if (def == null)
            return;
        for (int i = 0; i < (int)o.Amount; i++)
        {
            int k = i;
            After(DropLead + i * DropGap + DropHeight / Descent, () =>
            {
                Vector2 spot = w.Movement.FreeSpotNear(w.Map.Clamp(pos + Geo.Dir(k * 2.4f) * (8 + k * 2.6f)), def.Move, 0);
                w.Create(def, p.Id, spot, Geo.Angle(pos - p.Home));
                p.Stats.UnitsBuilt++;
            });
        }
    }

    private void Conscript(Player p, OperationDef o)
    {
        var def = w.FindDef(p, Role.Rifle);
        if (def == null)
            return;
        for (int i = 0; i < (int)o.Amount; i++)
        {
            w.Create(def, p.Id, w.Movement.FreeSpotNear(p.Home + Geo.Dir(i * 0.8f) * (62 + i / 8 * 9), def.Move, 0), 0);
            p.Stats.UnitsBuilt++;
        }
    }

    // Aircraft from abroad: height above the ground in metres, metres per second,
    // and the seconds they need from the edge of the picture to the target.
    /// <summary>So long the shaft of a silo is seen empty after its last missile left.</summary>
    private const float RefillSeconds = 25;

    private const float LidSeconds = 1.9f; // until the lids of a silo stand open

    public const float RaidHeight = 116,
        RaidSpeed = 200,
        RaidLead = 7,
        RaidLength = 460,
        DropHeight = 95,
        DropSpeed = 75,
        DropLead = 9,
        DropGap = 0.2f,
        Descent = 9.5f;

    /// <summary>How far ahead of its target a bomber has to let go of the bomb.</summary>
    public static float ThrowOf(WeaponDef d) => Ballistics.Impact(new Vector3(0, RaidHeight, 0), new Vector3(RaidSpeed, 0, 0), d.Drag, 0).Point.X;

    /// <summary>Direction in which the bombers of a raid fly: along the line that was drawn, or straight on from home.</summary>
    public static Vector2 RaidWay(Player p, Vector2 pos, Vector2 pos2) => Geo.Normalize(Vector2.Distance(pos, pos2) > 5 ? pos2 - pos : pos - p.Home);

    /// <summary>Shells or bombs from beyond the edge of the map.</summary>
    private void Barrage(Player p, OperationDef o, Vector2 pos, int rounds, float radius, float seconds, Vector2 pos2 = default)
    {
        var d = w.Data.Weapons[o.Payload];
        Vector2 behind = w.Map.Clamp(p.Home + Geo.Normalize(p.Home - pos) * 420),
            along = Geo.Normalize(pos2 - pos);
        float wait = 1.2f;
        if (o.Effect == OperationEffect.AirRaid)
        {
            // three bombers side by side; their speed decides how quickly the row of bombs grows
            float length = Math.Clamp(Vector2.Distance(pos, pos2), 120, RaidLength);
            along = RaidWay(p, pos, pos2);
            pos2 = pos + along * length;
            seconds = length / RaidSpeed;
            wait = RaidLead;
        }
        for (int i = 0; i < rounds; i++)
        {
            float share = rounds < 2 ? 0 : i / (rounds - 1f);
            Vector2 aim =
                o.Target == OperationTarget.Line
                    ? Vector2.Lerp(pos, pos2, share) + new Vector2(-along.Y, along.X) * ((i % 3 - 1) * 26) + w.Rng.InCircle(6)
                    : pos + w.Rng.InCircle(radius);
            After(wait + share * seconds, () =>
            {
                if (o.Effect == OperationEffect.Storm)
                {
                    w.Shots.Detonate(d, w.Map.Clamp(aim), MathF.Max(0, w.Map.SurfaceAt(w.Map.Clamp(aim))), p.Id, 0, null, d.Power);
                    return;
                }
                float ground = MathF.Max(0, w.Map.SurfaceAt(w.Map.Clamp(aim)));
                if (d.Projectile == ProjectileKind.Bomb)
                {
                    // released by a bomber that is already past the edge of the picture: the bomb brings the bomber's speed along
                    var speed = new Vector3(along.X, 0, along.Y) * RaidSpeed;
                    Vector2 at = aim - along * ThrowOf(d);
                    w.Shots.Launch(d, p.Id, 0, new Vector3(at.X, ground + RaidHeight, at.Y), null, aim, d.Power, 100, 1, speed);
                    return;
                }
                Vector3 from = d.Projectile == ProjectileKind.Rod ? new Vector3(aim.X - 280, 3300, aim.Y - 420) : new Vector3(behind.X, 24, behind.Y);
                w.Shots.Launch(d, p.Id, 0, from, null, aim, d.Power, 100);
            });
        }
    }

    /// <summary>A signal that enemy crews cannot resist: the closest ones change sides.</summary>
    private void Convert(Player p, OperationDef o, Vector2 pos)
    {
        int left = (int)o.Amount;
        foreach (
            var e in w
                .Grid.Near(pos, o.Radius)
                .Where(e => e.Alive && w.Hostile(p.Id, e.Owner) && !e.Def.IsBuilding && !e.Contained && e.Air == null && e.Convoy == null && !e.Def.IsNaval)
                .OrderBy(e => Vector2.Distance(e.Pos, pos))
                .ToList()
        )
        {
            if (left-- <= 0)
                break;
            int old = e.Owner;
            e.Owner = p.Id;
            e.Target = 0;
            if (e.Cargo != null)
                foreach (int id in e.Cargo)
                    if (w.Get(id) is { } inside)
                        inside.Owner = p.Id;
            w.ApplyBonuses(e, p);
            w.Orders.Begin(e, Order.Idle);
            w.Events.Add(new SimEvent(SimEventKind.Converted, p.Id, e.Id, e.Center, default, e.Def.Id, old));
        }
        foreach (var f in w.Fighters)
            if (f.Team != p.Team)
                w.Notice(f.Id, "ghost_signal", pos);
    }

    private void Swarm(Player p, OperationDef o, Vector2 pos)
    {
        var def = w.Data.Entities.GetValueOrDefault(o.Payload);
        if (def == null)
            return;
        // a transport aircraft lets them out on the way
        Vector2 edge = w.Map.Clamp(pos + Geo.Normalize(p.Home - pos) * MathF.Min(1300, Vector2.Distance(p.Home, pos)), 4);
        for (int i = 0; i < (int)o.Amount; i++)
            After(0.4f + i * 0.22f, () =>
            {
                var u = w.Create(def, p.Id, w.Map.Clamp(edge + w.Rng.InCircle(26), 3), Geo.Angle(pos - edge));
                u.Alt = u.PrevAlt = 150 + w.Rng.Range(0f, 30f);
                u.Flight!.Velocity = u.Forward * def.Speed;
                w.Commander.Give(u, new Order(OrderKind.AttackMove, w.Map.Clamp(pos + w.Rng.InCircle(o.Radius * 0.6f))), false);
            });
    }
}
