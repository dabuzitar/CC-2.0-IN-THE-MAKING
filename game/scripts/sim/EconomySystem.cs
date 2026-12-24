using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Trucks, oil, city taxes and world trade, including who holds the trade routes and cities.</summary>
public sealed class EconomySystem(World w)
{
    private float[] _materials = [];

    public void Step()
    {
        if (_materials.Length == 0)
        {
            _materials = new float[w.Players.Count];
            _delivered = new float[w.Players.Count];
        }
        foreach (var e in w.Entities)
            if (e.Alive && e.Harvest != null && !e.Contained && w.Tick >= e.DisabledUntil && e.Order.Kind == OrderKind.Harvest)
                Haul(e, e.Harvest);
        if (w.Tick % 10 == 0)
            foreach (var z in w.Map.Zones)
                UpdateZone(z);
        if (w.Tick % 20 == 0)
            foreach (var p in w.Fighters)
                if (!p.Defeated)
                    PayIncome(p);
        if (w.Tick % 20 == 10)
            foreach (var p in w.Fighters)
                if (!p.Defeated)
                    SendConvoy(p);
        foreach (var e in w.Entities)
            if (e.Alive && e.Convoy != null && w.Tick >= e.DisabledUntil)
                Trade(e, e.Convoy);
    }

    // ----- trade convoys --------------------------------------------------

    /// <summary>What the next convoy would carry, 0 while the route is closed to this player.</summary>
    public float ConvoyValue(Player p)
    {
        var route = Route;
        if (route == null || p.Economy.Trade <= 0)
            return 0;
        bool closed = route.Owner >= 0 && w.Players[route.Owner].Team != p.Team && w.Tick >= p.DealUntil;
        return closed ? 0 : TradePerSecond(p, route) * w.Data.Rules.ConvoySeconds * w.Data.Rules.ConvoyShare;
    }

    /// <summary>Lorries leave the base for the trade crossing, exchange their goods there and bring the money home.</summary>
    private void SendConvoy(Player p)
    {
        if (p.NextConvoy == 0)
            p.NextConvoy = w.Tick + 45 * World.TicksPerSecond;
        if (w.Tick < p.NextConvoy || Route is not { } route || !w.Data.Entities.TryGetValue("convoy_truck", out var def))
            return;
        p.NextConvoy = w.Tick + (int)(w.Data.Rules.ConvoySeconds * World.TicksPerSecond);
        float value = ConvoyValue(p);
        if (value <= 0)
            return;
        Entity? start = null;
        foreach (var b in w.Of(p.Id))
            if (b.Site == null && b.Def.Role is Role.Trade or Role.Logistics or Role.Headquarters && (start == null || Order(b) < Order(start)))
                start = b;
        if (start == null || !w.Paths.Connected(start.Pos, route.Pos, def.Move))
            return;
        int n = w.Data.Rules.ConvoyTrucks;
        Vector2 door = start.Pos + Geo.Normalize(route.Pos - start.Pos) * (start.Def.Radius + 7);
        for (int i = 0; i < n; i++)
        {
            var t = w.Create(def, p.Id, w.Movement.FreeSpotNear(door, def.Move, i * 5f), Geo.Angle(route.Pos - start.Pos));
            t.Convoy = new ConvoyPart { Value = value / n, Timer = i * 1.6f };
        }
        static int Order(Entity b) =>
            b.Def.Role switch
            {
                Role.Trade => 0,
                Role.Logistics => 1,
                _ => 2,
            };
    }

    private void Trade(Entity e, ConvoyPart c)
    {
        var route = Route;
        if (route == null)
            return;
        switch (c.Phase)
        {
            case ConvoyPhase.Out:
                if (c.Timer > 0)
                {
                    c.Timer -= World.Dt;
                    return;
                }
                if (Vector2.Distance(e.Pos, route.Pos) < 24)
                {
                    w.Movement.Halt(e);
                    c.Phase = ConvoyPhase.Trading;
                    c.Timer = 5;
                }
                else if (!e.HasGoal && (w.Tick + e.Id) % 10 == 0)
                    w.Movement.GoTo(e, route.Pos + Geo.Dir(e.Id * 2.1f) * 9, 3);
                break;
            case ConvoyPhase.Trading:
                if ((c.Timer -= World.Dt) <= 0)
                    c.Phase = ConvoyPhase.Back;
                break;
            case ConvoyPhase.Back:
            {
                var p = w.Players[e.Owner];
                var home = NearestDepot(e);
                Vector2 to = home?.Pos ?? p.Home;
                float reach = (home?.Def.Radius ?? 8) + 9;
                if (Vector2.Distance(e.Pos, to) > reach)
                {
                    if (!e.HasGoal && (w.Tick + e.Id) % 10 == 0)
                        w.Movement.GoTo(e, to, 2);
                    break;
                }
                p.Earn(c.Value);
                _delivered[p.Id] += c.Value;
                w.Politics.GiveExperience(p, w.Data.Rules.ExperiencePerConvoy / w.Data.Rules.ConvoyTrucks);
                w.Events.Add(new SimEvent(SimEventKind.ConvoyHome, p.Id, e.Id, e.Center, default, "", c.Value));
                w.Kill(e, quiet: true);
                break;
            }
        }
    }

    public void OnConvoyLost(Entity e, int byPlayer)
    {
        if (e.Convoy!.Phase == ConvoyPhase.Back && byPlayer < 0)
            return;
        if (byPlayer < 0 || !w.Hostile(byPlayer, e.Owner))
            return;
        float loot = e.Convoy.Value * w.Data.Rules.ConvoyLoot;
        w.Players[byPlayer].Earn(loot);
        w.Notice(byPlayer, "convoy_raided", e.Pos, ((int)loot).ToString());
        w.Notice(e.Owner, "convoy_lost", e.Pos, ((int)e.Convoy.Value).ToString());
    }

    private float[] _delivered = [];

    // ----- trucks ---------------------------------------------------------

    private void Haul(Entity e, HarvestPart h)
    {
        switch (h.Phase)
        {
            case HarvestPhase.FindField:
            {
                if ((w.Tick + e.Id) % 10 != 0)
                    return;
                var depot = NearestDepot(e);
                var field = NearestField(depot?.Pos ?? e.Pos, e);
                if (field == null || depot == null)
                {
                    if (e.HasGoal)
                        w.Movement.Halt(e);
                    return;
                }
                h.FieldId = field.Id;
                h.DepotId = depot.Id;
                h.Phase = HarvestPhase.ToField;
                break;
            }
            case HarvestPhase.ToField:
            {
                var f = Field(h.FieldId);
                if (f == null || f.Amount <= 0)
                {
                    h.Phase = HarvestPhase.FindField;
                    return;
                }
                var spot = LoadingSpot(e, h, f);
                bool near = Vector2.Distance(e.Pos, f.Pos) < 10;
                // at its own place, or as close as the other trucks let it come
                if (near && (Vector2.Distance(e.Pos, spot) < 2.5f || (h.Timer += World.Dt) > 2.5f))
                {
                    w.Movement.Halt(e);
                    h.Phase = HarvestPhase.Loading;
                    h.Timer = w.Data.Rules.HarvestLoadSeconds;
                }
                else if (!e.HasGoal)
                    w.Movement.GoTo(e, spot, 1.5f);
                break;
            }
            case HarvestPhase.Loading:
            {
                if ((h.Timer -= World.Dt) > 0)
                    return;
                var f = Field(h.FieldId);
                float take = MathF.Min(f?.Amount ?? 0, e.Def.Carry);
                if (f != null)
                    f.Amount -= take;
                h.Load = take;
                h.Phase = take > 0 ? HarvestPhase.ToDepot : HarvestPhase.FindField;
                break;
            }
            case HarvestPhase.ToDepot:
            {
                var d = w.Get(h.DepotId);
                if (d == null || d.Owner != e.Owner || d.Site != null)
                {
                    d = NearestDepot(e);
                    h.DepotId = d?.Id ?? 0;
                    if (d == null)
                        return;
                }
                float reach = MathF.Max(d.Def.SizeX, d.Def.SizeY) * GameMap.Cell * 0.5f + 5.5f;
                if (Vector2.Distance(e.Pos, d.Pos) < reach)
                {
                    w.Movement.Halt(e);
                    h.Phase = HarvestPhase.Unloading;
                    h.Timer = w.Data.Rules.HarvestUnloadSeconds;
                }
                else if (!e.HasGoal)
                    w.Movement.GoTo(e, d.Pos, 1);
                break;
            }
            case HarvestPhase.Unloading:
            {
                if ((h.Timer -= World.Dt) > 0)
                    return;
                var p = w.Players[e.Owner];
                float money = h.Load * p.Bonus("economy.harvest") * (p.Difficulty?.IncomeBonus ?? 1);
                p.Earn(money);
                _materials[p.Id] += money;
                h.Load = h.Timer = 0;
                h.Phase = Field(h.FieldId) is { Amount: > 0 } ? HarvestPhase.ToField : HarvestPhase.FindField;
                break;
            }
        }
    }

    /// <summary>Every truck has its own place at the edge of the field, on the side of its depot, so that they do not crowd together.</summary>
    private Vector2 LoadingSpot(Entity e, HarvestPart h, ResourceField f)
    {
        // counted per side, so that neither side gets better places: straight ahead, then one to the left, one to the right and so on
        int rank = 0;
        foreach (var o in w.Of(e.Owner))
            if (o.Id < e.Id && o.Harvest?.FieldId == f.Id)
                rank++;
        rank %= 7;
        Vector2 from = (w.Get(h.DepotId)?.Pos ?? e.Pos) - f.Pos;
        Vector2 spot = f.Pos + Geo.Dir(MathF.Atan2(from.Y, from.X) + (rank + 1) / 2 * (rank % 2 == 1 ? 0.72f : -0.72f)) * 7.2f;
        return w.Map.Passable(spot, e.Def.Move) ? spot : f.Pos + Geo.Normalize(e.Pos - f.Pos) * 4.5f;
    }

    private ResourceField? Field(int id)
    {
        foreach (var f in w.Map.Fields)
            if (f.Id == id)
                return f;
        return null;
    }

    private Entity? NearestDepot(Entity e)
    {
        Entity? best = null;
        float dist = float.MaxValue;
        foreach (var b in w.Of(e.Owner))
        {
            if (!b.Def.DropOff || b.Site != null)
                continue;
            float d = Vector2.Distance(b.Pos, e.Pos);
            if (d < dist)
            {
                dist = d;
                best = b;
            }
        }
        return best;
    }

    private ResourceField? NearestField(Vector2 from, Entity e)
    {
        ResourceField? best = null;
        float dist = float.MaxValue;
        foreach (var f in w.Map.Fields)
        {
            if (f.Amount <= 0 || !w.Paths.Connected(e.Pos, f.Pos, e.Def.Move))
                continue;
            int crowd = w.Entities.Count(o => o.Alive && o.Owner == e.Owner && o.Harvest != null && o.Harvest.FieldId == f.Id);
            float d = Vector2.Distance(f.Pos, from) + crowd * 9;
            if (d < dist)
            {
                dist = d;
                best = f;
            }
        }
        return best;
    }

    // ----- cities and routes ----------------------------------------------

    private void UpdateZone(Zone z)
    {
        int holder = -1;
        bool contested = false;
        float strength = 0;
        foreach (var e in w.Grid.Near(z.Pos, z.Radius))
        {
            if (!e.Alive || e.Def.IsBuilding && e.Def.Kind != EntityKind.Defence || e.Def.IsAir || w.Players[e.Owner].IsNeutral || !e.Armed || e.Site != null)
                continue;
            if (holder < 0)
                holder = e.Owner;
            else if (w.Players[holder].Team != w.Players[e.Owner].Team)
                contested = true;
            strength += e.Def.Kind == EntityKind.Infantry ? 0.5f : 1;
        }
        z.Contested = contested;
        if (contested || holder < 0 || holder == z.Owner)
        {
            if (!contested && z.Progress > 0 && holder == z.Owner)
                z.Progress = 0;
            return;
        }
        if (z.Claimant != holder)
        {
            z.Claimant = holder;
            z.Progress = 0;
        }
        z.Progress += 0.5f / w.Data.Rules.ZoneCaptureSeconds * Math.Clamp(strength, 0.7f, 2.2f);
        if (z.Progress < 1)
            return;
        int old = z.Owner;
        z.Owner = holder;
        z.Progress = 0;
        w.Events.Add(new SimEvent(SimEventKind.ZoneTaken, holder, z.Id, new Vector3(z.Pos.X, 0, z.Pos.Y), default, z.Name, old));
        w.Notice(holder, z.IsCity ? "city_taken" : "route_taken", z.Pos, z.Name);
        foreach (var p in w.Fighters)
            if (p.Id != holder && (z.IsRoute || p.Id == old))
                w.Notice(p.Id, z.IsCity ? "city_lost" : "route_lost", z.Pos, z.Name);
        w.Politics.OnZone(z, old);
    }

    public Zone? Route => w.Map.Zones.FirstOrDefault(z => z.IsRoute);

    // ----- money ----------------------------------------------------------

    private void PayIncome(Player p)
    {
        var r = w.Data.Rules;
        var eco = p.Economy;
        float boost = p.Difficulty?.IncomeBonus ?? 1;

        float oil = 0,
            buildings = 0;
        int posts = 0;
        foreach (var b in w.Of(p.Id))
        {
            if (b.Site != null || w.Tick < b.DisabledUntil)
                continue;
            if (b.Def.Role == Role.Derrick)
                oil += b.Def.Income;
            else if (b.Def.Role == Role.Trade)
                posts++;
            else if (b.Def.Income > 0)
                buildings += b.Def.Income;
        }
        oil *= p.Bonus("economy.oil") * boost;

        float tax = 0;
        foreach (var z in w.Map.Zones)
            if (z.IsCity && z.Owner == p.Id && !z.Contested)
                tax += z.Population / 1000f * r.CityTaxPerThousand * (z.Ruined ? 0.6f : 1);
        tax *= p.Bonus("economy.cityTax") * p.Morale * boost;

        var route = Route;
        _posts[p.Id] = posts;
        float mood = Mood(p),
            potential = Potential(p);
        // one part arrives by itself, the other part comes home with the convoys
        float trade = TradePerSecond(p, route) * (1 - r.ConvoyShare);
        ref float delivered = ref _delivered[p.Id];

        float interest = MathF.Min(p.Money * eco.InterestPerMinute / 60, 14);
        float aid =
            p.Opinion >= 70 ? (6 - p.Country.Power) * 0.9f
            : p.Country.Power <= 2 && p.Opinion >= 40 ? (3 - p.Country.Power) * 2.2f
            : 0;
        float domestic = (eco.Domestic + MathF.Max(0, p.Country.Power - 2) * r.IncomePerPower) * boost + buildings;

        p.Earn(oil + tax + trade + domestic + interest + aid);
        ref float hauled = ref _materials[p.Id];

        var i = p.Income;
        i.Materials += (hauled * 60 - i.Materials) * 0.04f;
        hauled = 0;
        i.OnTheRoad = 0;
        foreach (var e in w.Entities)
            if (e.Alive && e.Convoy != null && e.Owner == p.Id)
                i.OnTheRoad += e.Convoy.Value;
        _convoys[p.Id] += (delivered * 60 - _convoys[p.Id]) * 0.012f;
        delivered = 0;
        i.Oil = oil * 60;
        i.Cities = tax * 60;
        i.Trade = trade * 60 + _convoys[p.Id];
        i.Domestic = domestic * 60;
        i.Interest = interest * 60;
        i.Aid = aid * 60;
        i.TradePotential = potential * MathF.Max(mood, 0.98f) * (1 - eco.RouteDependence + eco.RouteDependence * r.RouteHeld) * 60;
        Explain(p, i, route, mood);
    }

    private readonly int[] _posts = new int[w.Settings.Players.Count + 1];
    private readonly float[] _convoys = new float[w.Settings.Players.Count + 1];

    private float Potential(Player p) => p.Economy.Trade * (1 + 0.6f * Math.Min(_posts[p.Id], 4)) * p.Bonus("economy.trade") * (p.Difficulty?.IncomeBonus ?? 1);

    private static float Mood(Player p) => Math.Clamp(0.35f + p.Opinion / 100f * 1.05f, 0.35f, 1.3f);

    private float TradePerSecond(Player p, Zone? route)
    {
        var r = w.Data.Rules;
        float state =
            route == null ? 1
            : route.Owner == p.Id ? r.RouteHeld
            : w.Tick < p.DealUntil ? r.RouteDeal
            : route.Owner < 0 ? r.RouteNeutral
            : w.Players[route.Owner].Team == p.Team ? 1
            : r.RouteBlocked;
        if (route is { Ruined: true })
            state *= 0.6f;
        float depends = p.Economy.RouteDependence;
        return Potential(p) * Mood(p) * (1 - depends + depends * state);
    }

    // ----- what something would earn, in money per minute -------------------

    /// <summary>What holding the trade route is worth compared with leaving it alone or to the enemy.</summary>
    public float RouteGain(Player p)
    {
        if (Route is not { } route)
            return 0;
        var r = w.Data.Rules;
        float depends = p.Economy.RouteDependence;
        float Share(float state) => 1 - depends + depends * state;
        float held = Share(r.RouteHeld),
            other = route.Owner == p.Id || route.Owner < 0 ? Share(r.RouteNeutral)
            : w.Tick < p.DealUntil ? Share(r.RouteDeal)
            : Share(r.RouteBlocked);
        return MathF.Max(0, Potential(p) * Mood(p) * (held - other) * 60);
    }

    public float CityGain(Player p, Zone z) =>
        z.Population
        / 1000f
        * w.Data.Rules.CityTaxPerThousand
        * (z.Ruined ? 0.6f : 1)
        * p.Bonus("economy.cityTax")
        * p.Morale
        * (p.Difficulty?.IncomeBonus ?? 1)
        * 60;

    public float OilGain(Player p) => (w.FindDef(p, Role.Derrick)?.Income ?? 0) * p.Bonus("economy.oil") * (p.Difficulty?.IncomeBonus ?? 1) * 60;

    /// <summary>Tells the player in plain words what holds the economy back and how to fix it.</summary>
    private void Explain(Player p, IncomeReport i, Zone? route, float mood)
    {
        i.TradeProblem = i.TradeAdvice = "";
        if (route != null && route.Owner != p.Id && p.Economy.RouteDependence > 0.05f)
        {
            if (w.Tick < p.DealUntil)
            {
                i.TradeProblem = $"You pay for safe passage at {route.Name}.";
                i.TradeAdvice = $"The deal ends in {(p.DealUntil - w.Tick) / World.TicksPerSecond} s. Take {route.Name} to stop paying.";
            }
            else if (route.Owner >= 0 && w.Players[route.Owner].Team != p.Team)
            {
                i.TradeProblem = $"{w.Players[route.Owner].Name} holds {route.Name} and blocks your trade.";
                i.TradeAdvice = $"Drive them away from {route.Name}, or pay for a transit deal in the Economy section.";
            }
            else if (route.Owner < 0)
            {
                i.TradeProblem = $"Nobody protects {route.Name}, so many ships and trucks stay away.";
                i.TradeAdvice = $"Station troops at {route.Name} to open it fully.";
            }
        }
        if (i.TradeProblem == "" && route is { Ruined: true })
        {
            i.TradeProblem = $"{route.Name} lies in ruins.";
            i.TradeAdvice = "Send a construction rig: click it, then click the ruins.";
        }
        if (mood < 0.75f && i.TradeProblem == "")
        {
            i.TradeProblem = "Other nations avoid trading with you.";
            i.TradeAdvice = "Avoid harming civilians, and answer the press well to win back trust.";
        }
    }
}
