using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Construction, unit training, research, selling and changing owners.</summary>
public sealed class ProductionSystem(World w)
{
    public const int QueueLimit = 9;
    public int UnitCap => w.Data.Rules.UnitCap.GetValueOrDefault(w.Settings.MapSize, 90);
    private readonly int[] _units = new int[w.Settings.Players.Count + 1];

    // ----- questions the interface asks ------------------------------------

    public bool Unlocked(Player p, EntityDef d) => d.Requires.All(r => w.Owns(p.Id, r));

    /// <summary>Empty when the player can buy this now, otherwise the reason in plain words.</summary>
    public string WhyNot(Player p, EntityDef d)
    {
        if (!p.Arsenal.Contains(d.Id)) return "Not part of your arsenal";
        if (!w.Allowed(d.Group)) return "Switched off in this match";
        foreach (var r in d.Requires) if (!w.Owns(p.Id, r)) return "Needs " + (w.FindDef(p, r)?.Name ?? r.ToString());
        if (d.Limit > 0 && w.Count(p.Id, d.Role, true) >= d.Limit) return $"Limit of {d.Limit} reached";
        if (!d.IsBuilding)
        {
            if (!Makers(p, d).Any()) return "Needs " + (MakerName(p, d) ?? "another building");
            if (d.NeedsAirbase && w.Air.FreeSlots(p.Id) - Queued(p, true) <= 0) return "No free aircraft stand";
            if (UnitsOf(p) >= UnitCap) return "Unit limit reached";
        }
        return p.Money < p.CostOf(d) ? "Not enough money" : "";
    }

    private string? MakerName(Player p, EntityDef d) =>
        p.Arsenal.Select(id => w.Data.Entities[id]).FirstOrDefault(b => b.Produces.Contains(d.Role))?.Name;

    public IEnumerable<Entity> Makers(Player p, EntityDef d) =>
        w.Of(p.Id).Where(b => b.Factory != null && b.Site == null && b.Def.Produces.Contains(d.Role));

    private int Queued(Player p, bool jets) => w.Of(p.Id).Where(b => b.Factory != null).Sum(b => b.Factory!.Queue.Count(q => q.Def.NeedsAirbase == jets && jets));

    public int UnitsOf(Player p) => _units[p.Id];

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        if (w.Tick % 10 == 0 || w.Tick <= 1) Count();
        foreach (var e in w.Entities)
            if (e.Alive && e.Factory is { Queue.Count: > 0 } && e.Site == null && w.Tick >= e.DisabledUntil) Produce(e, e.Factory);

        foreach (var p in w.Players)
        {
            if (p.Researching == null) continue;
            var u = w.Data.Upgrades[p.Researching];
            if (!w.Owns(p.Id, Role.Research)) continue;
            p.ResearchProgress += World.Dt / u.Time * (p.LowPower ? w.Data.Rules.LowPowerProduction : 1);
            if (p.ResearchProgress < 1) continue;
            p.Researching = null;
            p.Upgrades.Add(u.Id);
            p.AddBonuses(u.Bonuses);
            foreach (var e in w.Of(p.Id)) w.ApplyBonuses(e, p);
            w.Notice(p.Id, "research_done", p.Home, u.Name);
        }
        if (w.Tick % 20 == 0) RepairAuras();
    }

    private void Count()
    {
        Array.Clear(_units);
        foreach (var p in w.Players) { p.PowerMade = 0; p.PowerUsed = 0; }
        foreach (var e in w.Entities)
        {
            if (!e.Alive) continue;
            if (!e.Def.IsBuilding) { if (!e.Def.Expendable) _units[e.Owner]++; continue; }
            if (e.Site != null || w.Tick < e.DisabledUntil) continue;
            var p = w.Players[e.Owner];
            if (e.Def.Power > 0) p.PowerMade += (int)(e.Def.Power * p.Bonus("economy.power") * (0.4f + 0.6f * e.HealthShare));
            else p.PowerUsed -= e.Def.Power;
        }
    }

    private void Produce(Entity b, FactoryPart f)
    {
        var p = w.Players[b.Owner];
        var item = f.Queue[0];
        float speed = (p.LowPower ? w.Data.Rules.LowPowerProduction : 1) * (w.Tick < p.OverdriveUntil ? 1.6f : 1);
        if (item.Progress < 1) item.Progress += World.Dt / MathF.Max(0.5f, p.BuildTimeOf(item.Def)) * speed;
        if (item.Progress < 1) return;

        f.Blocked = UnitsOf(p) >= UnitCap || (item.Def.NeedsAirbase && w.Air.BaseWithRoom(p.Id, b.Pos) == null);
        if (f.Blocked) return;
        f.Queue.RemoveAt(0);
        Deliver(b, item.Def, p);
    }

    private void Deliver(Entity b, EntityDef d, Player p)
    {
        Vector2 door = b.Pos + b.Forward * (b.Def.IsBuilding ? b.Def.SizeX * GameMap.Cell / 2 + 3 : b.Def.Radius + 3);
        Vector2 spot = d.IsNaval
            ? w.Map.Center(Math.Max(0, w.Map.NearestPassable(door, MoveClass.Ship, 12)))
            : w.Movement.FreeSpotNear(door, d.Move, 0);
        var u = w.Create(d, p.Id, spot, b.Facing);
        _units[p.Id]++;
        p.Stats.UnitsBuilt++;
        if (d.NeedsAirbase)
        {
            if (w.Air.BaseWithRoom(p.Id, b.Pos) is { } home) w.Air.Park(u, b.Slots != null && Array.IndexOf(b.Slots, 0) >= 0 ? b : home);
        }
        else if (u.Harvest != null) w.Commander.Give(u, new Order(OrderKind.Harvest), false);
        else
        {
            if (d.Move == MoveClass.Hover) u.Alt = u.PrevAlt = b.Alt + 2;
            Vector2 rally = b.Factory!.Rally ?? w.Map.Clamp(door + b.Forward * 12);
            w.Commander.Give(u, new Order(OrderKind.Move, Muster(rally, u)), false);
        }
        w.Notice(p.Id, "unit_ready", u.Pos, d.Name);
    }

    /// <summary>The next free place around a gathering point, so that new units line up instead of piling up.</summary>
    private Vector2 Muster(Vector2 rally, Entity u)
    {
        for (int i = 0; i < 90; i++)
        {
            Vector2 p = w.Map.Clamp(rally + Geo.Dir(i * 2.399963f) * MathF.Sqrt(i) * 4.6f);
            if (!w.Map.Passable(p, u.Def.Move)) continue;
            bool taken = false;
            foreach (var o in w.Entities)
                if (o != u && o.Alive && o.Owner == u.Owner && !o.Def.IsBuilding && !o.Contained && o.Air == null && Vector2.Distance(o.HasGoal ? o.Goal : o.Pos, p) < o.Def.Radius + u.Def.Radius + 0.8f) { taken = true; break; }
            if (!taken) return p;
        }
        return rally;
    }

    private void RepairAuras()
    {
        foreach (var b in w.Entities)
        {
            if (!b.Alive || b.Def.RepairAura <= 0 || b.Site != null || w.Players[b.Owner].LowPower) continue;
            foreach (var u in w.Grid.Near(b.Pos, b.Def.RepairAura))
                if (u.Alive && u.Owner == b.Owner && !u.Def.IsBuilding && u.HealthShare < 1 && u.Air == null && w.Tick - u.LastHitTick > 60)
                    u.Health = MathF.Min(u.MaxHealth, u.Health + u.MaxHealth * 0.04f);
        }
    }

    // ----- training -------------------------------------------------------

    public void Train(Player p, string id, int factoryId)
    {
        if (!w.Data.Entities.TryGetValue(id, out var d) || d.IsBuilding) return;
        string why = WhyNot(p, d);
        if (why != "") { w.Notice(p.Id, why == "Not enough money" ? "no_money" : "not_available", p.Home, why); return; }
        var chosen = w.Get(factoryId);
        if (chosen?.Factory == null || chosen.Owner != p.Id || chosen.Site != null || !chosen.Def.Produces.Contains(d.Role))
            chosen = Makers(p, d).OrderBy(b => b.Factory!.Queue.Count - (b.Factory.Primary ? 0.5f : 0)).FirstOrDefault();
        if (chosen == null || chosen.Factory!.Queue.Count >= QueueLimit) return;
        int cost = p.CostOf(d);
        if (p.Pay(cost)) chosen.Factory.Queue.Add(new QueueItem(d, cost));
    }

    public void Cancel(Player p, int factoryId, int index)
    {
        if (w.Get(factoryId) is not { Factory: { } f } b || b.Owner != p.Id || index < 0 || index >= f.Queue.Count) return;
        p.Money += f.Queue[index].Paid;
        p.Stats.MoneySpent -= f.Queue[index].Paid;
        f.Queue.RemoveAt(index);
    }

    public void Research(Player p, string id)
    {
        if (!w.Data.Upgrades.TryGetValue(id, out var u) || p.Upgrades.Contains(id) || p.Researching != null) return;
        if (!w.Owns(p.Id, Role.Research)) { w.Notice(p.Id, "not_available", p.Home, "Needs a research centre"); return; }
        if (!p.Pay(u.Cost)) { w.Notice(p.Id, "no_money", p.Home); return; }
        p.Researching = id;
        p.ResearchProgress = 0;
    }

    // ----- construction ---------------------------------------------------

    /// <summary>Empty when the building fits here, otherwise the reason.</summary>
    public string CanPlace(Player p, EntityDef d, Vector2 pos, float angle)
    {
        var (sw, sh) = World.Footprint(d, angle);
        int x0 = (int)MathF.Round(pos.X / GameMap.Cell - sw / 2f), y0 = (int)MathF.Round(pos.Y / GameMap.Cell - sh / 2f);
        if (d.Role == Role.Derrick) return WellAt(pos) == null ? "Must stand on an oil well" : "";

        bool navy = d.Role == Role.Shipyard, nearWater = false;
        float low = float.MaxValue, high = float.MinValue;
        for (int y = y0 - 1; y <= y0 + sh; y++)
            for (int x = x0 - 1; x <= x0 + sw; x++)
            {
                if (!w.Map.Inside(x, y)) return "Outside the map";
                int i = w.Map.Index(x, y);
                bool inside = x >= x0 && y >= y0 && x < x0 + sw && y < y0 + sh;
                if (w.Map.Occupant[i] != 0) return inside ? "Something is in the way" : "Too close to another building";
                var g = w.Map.Kind[i];
                if (!inside) continue;
                if (p.Fog[i] == 0) return "Unexplored ground";
                if (navy ? g is Ground.Cliff or Ground.Bridge : g is Ground.Water or Ground.Shallow or Ground.Cliff or Ground.Bridge) return "Bad ground";
                float h = w.Map.HeightAt(w.Map.Center(x, y));
                low = MathF.Min(low, h); high = MathF.Max(high, h);
            }
        if (high - low > (navy ? 6 : 3.4f)) return "Ground is too steep";
        if (navy)
        {
            for (int y = y0 - 3; y <= y0 + sh + 2 && !nearWater; y++)
                for (int x = x0 - 3; x <= x0 + sw + 2 && !nearWater; x++)
                    nearWater = w.Map.Inside(x, y) && w.Map.Kind[w.Map.Index(x, y)] == Ground.Water;
            if (!nearWater) return "Must be built at the coast";
        }
        foreach (var f in w.Map.Fields) if (f.Amount > 0 && Vector2.Distance(f.Pos, pos) < MathF.Max(sw, sh) * 2 + 7) return "Too close to raw materials";
        foreach (var e in w.Grid.Near(pos, MathF.Max(sw, sh) * 2 + 2))
            if (w.Hostile(p.Id, e.Owner) && !e.IsAirborne) return "Enemy forces are too close";
        return "";
    }

    public Entity? WellAt(Vector2 pos)
    {
        foreach (var e in w.Entities) if (e.Alive && e.Def.Role == Role.OilWell && Vector2.Distance(e.Pos, pos) < 9) return e;
        return null;
    }

    public void Place(Player p, Command c)
    {
        if (!w.Data.Entities.TryGetValue(c.Id, out var d) || !d.IsBuilding) return;
        string why = WhyNot(p, d);
        if (why == "") why = CanPlace(p, d, c.Pos, c.Angle);
        var builder = c.Units.Select(w.Get).FirstOrDefault(b => b is { Def.CanBuild: true } && b.Owner == p.Id) ?? BestBuilder(p, c.Pos);
        if (why == "" && builder == null) why = "Needs a builder vehicle";
        if (why != "") { w.Notice(p.Id, why == "Not enough money" ? "no_money" : "cannot_build", c.Pos, why); return; }

        int cost = p.CostOf(d);
        if (!p.Pay(cost)) return;
        Vector2 pos = c.Pos;
        if (d.Role == Role.Derrick && WellAt(c.Pos) is { } well) { pos = well.Pos; w.Map.Free(well.Id); well.Alive = false; }
        var site = w.Create(d, p.Id, pos, c.Angle, false);
        site.Site!.Paid = cost;
        PushUnitsAway(site);
        bool busy = builder!.Order.Kind == OrderKind.Build;
        w.Commander.Give(builder, new Order(OrderKind.Build, default, site.Id), busy);
        foreach (int id in c.Units)
            if (id != builder.Id && w.Get(id) is { Def.CanBuild: true } extra && extra.Owner == p.Id) w.Commander.Give(extra, new Order(OrderKind.Build, default, site.Id), false);
    }

    private Entity? BestBuilder(Player p, Vector2 pos) =>
        w.Of(p.Id).Where(b => b.Def.CanBuild && !b.Contained)
            .OrderBy(b => Vector2.Distance(b.Pos, pos) + (b.Order.Kind == OrderKind.Build ? 160 + b.Queue.Count * 120 : 0)).FirstOrDefault();

    private void PushUnitsAway(Entity site)
    {
        foreach (var u in w.Grid.Near(site.Pos, site.Def.Radius + 6))
            if (u.Alive && !u.Def.IsBuilding && !u.Def.IsAir && !w.Map.Passable(u.Pos, u.Def.Move) && !u.Contained)
                u.Pos = w.Movement.FreeSpotNear(site.Pos + Geo.Normalize(u.Pos - site.Pos) * (site.Def.Radius + 4), u.Def.Move, 0);
    }

    public void Work(Entity site, Entity builder)
    {
        var s = site.Site!;
        var p = w.Players[site.Owner];
        float step = World.Dt / MathF.Max(0.5f, p.BuildTimeOf(site.Def)) * p.Bonus(builder.Def, "work");
        s.Progress += step;
        s.LastWorkTick = w.Tick;
        site.Health = MathF.Min(site.MaxHealth, site.Health + site.MaxHealth * 0.88f * step);
        if (s.Progress < 1) return;
        site.Site = null;
        p.Stats.BuildingsBuilt++;
        w.Events.Add(new SimEvent(SimEventKind.BuildingFinished, p.Id, site.Id, site.Center, default, site.Def.Id, site.Def.Radius));
        w.Notice(p.Id, "building_ready", site.Pos, site.Def.Name);
        if (site.Def.Super != null) w.Notice(-1, "super_detected", site.Pos, p.Name + ": " + site.Def.Name);
        // a new depot brings its first truck
        if (site.Def.DropOff && site.Def.Role != Role.Headquarters && w.FindDef(p, Role.Harvester) is { } truck && site.Factory != null) Deliver(site, truck, p);
    }

    public void Sell(Entity b)
    {
        if (!b.Def.IsBuilding) return;
        var p = w.Players[b.Owner];
        p.Money += (b.Site?.Paid ?? b.Def.Cost) * w.Data.Rules.SellRefund * MathF.Max(0.3f, b.HealthShare);
        if (b.Factory != null) foreach (var q in b.Factory.Queue) p.Money += q.Paid;
        w.Events.Add(new SimEvent(SimEventKind.Sold, p.Id, b.Id, b.Center, default, b.Def.Id, b.Def.Radius));
        p.Stats.BuildingsLost--;
        w.Kill(b, quiet: true);
        if (b.Def.Role == Role.Derrick) RestoreWell(b.Pos);
    }

    public void RestoreWell(Vector2 pos)
    {
        if (w.Data.Entities.TryGetValue("oil_well", out var d)) w.Create(d, w.NeutralId, pos, 0);
    }

    public void ChangeOwner(Entity b, int player)
    {
        int old = b.Owner;
        if (b.Factory != null) b.Factory.Queue.Clear();
        if (b.Slots != null)
            foreach (int id in b.Slots) if (w.Get(id) is { } jet && jet.Air!.Phase == AirPhase.Parked) jet.Owner = player;
        b.Owner = player;
        b.Target = 0;
        b.CapturingBy = -1;
        w.ApplyBonuses(b, w.Players[player]);
        w.Players[player].Stats.BuildingsBuilt++;
        w.Events.Add(new SimEvent(SimEventKind.Captured, player, b.Id, b.Center, default, b.Def.Id, old));
        w.Notice(player, "captured", b.Pos, b.Def.Name);
        if (old != w.NeutralId) w.Notice(old, "lost_building", b.Pos, b.Def.Name);
    }
}
