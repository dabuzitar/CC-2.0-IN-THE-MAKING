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

    public bool Unlocked(Player p, EntityDef d) => d.Requires.All(r => w.Owns(p.Id, r)) && p.Knows(w.Data, d.Id);

    /// <summary>Production speed with the electricity at hand.</summary>
    public float Pace(Player p) => float.Lerp(w.Data.Rules.LowPowerProduction, 1, Math.Clamp((p.PowerShare - 0.5f) * 2, 0, 1));

    /// <summary>Empty when the player can buy this now, otherwise the reason in plain words.</summary>
    public string WhyNot(Player p, EntityDef d)
    {
        if (!p.Arsenal.Contains(d.Id))
            return "Not part of your arsenal";
        if (!w.Allowed(d.Group))
            return "Switched off in this match";
        if (!p.Knows(w.Data, d.Id))
            return "Needs research: " + w.Data.LockedBy[d.Id].Name;
        foreach (var r in d.Requires)
            if (!w.Owns(p.Id, r))
                return "Needs " + (w.FindDef(p, r)?.Name ?? r.ToString());
        if (d.Limit > 0 && w.Count(p.Id, d.Role, true) >= d.Limit)
            return $"Limit of {d.Limit} reached";
        if (!d.IsBuilding)
        {
            if (!Makers(p, d).Any())
                return "Needs " + (MakerName(p, d) ?? "another building");
            if (d.NeedsAirbase && w.Air.Fields.FreeSlots(p.Id) - StandsQueued(p) < d.Stands)
                return d.Stands > 1 ? $"Needs {d.Stands} free aircraft stands" : "No free aircraft stand";
            if (d.Stands > 1 && w.Air.Fields.BaseWithRoom(p.Id, default, d) == null)
                return $"Needs {d.Stands} free stands side by side on an air base";
            if (UnitsOf(p) >= UnitCap)
                return "Unit limit reached";
        }
        return p.Money < p.CostOf(d) ? "Not enough money" : "";
    }

    private string? MakerName(Player p, EntityDef d) => p.Arsenal.Select(id => w.Data.Entities[id]).FirstOrDefault(b => b.Produces.Contains(d.Role))?.Name;

    public IEnumerable<Entity> Makers(Player p, EntityDef d) => w.Of(p.Id).Where(b => b.Factory != null && b.Site == null && b.Def.Produces.Contains(d.Role));

    private int StandsQueued(Player p) => w.Of(p.Id).Where(b => b.Factory != null).Sum(b => b.Factory!.Queue.Sum(q => q.Def.NeedsAirbase ? q.Def.Stands : 0));

    public int UnitsOf(Player p) => _units[p.Id];

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        if (w.Tick % 10 == 0 || w.Tick <= 1)
            Count();
        foreach (var e in w.Entities)
            if (e.Alive && e.Factory is { Queue.Count: > 0 } && e.Site == null && w.Tick >= e.DisabledUntil)
                Produce(e, e.Factory);

        foreach (var p in w.Fighters)
            if (p.Researching != null || p.ResearchList.Count > 0)
                Study(p);
        if (w.Tick % 20 == 0)
            RepairAuras();
    }

    private void Count()
    {
        Array.Clear(_units);
        foreach (var p in w.Players)
        {
            p.PowerMade = 0;
            p.PowerUsed = 0;
        }
        foreach (var e in w.Entities)
        {
            if (!e.Alive)
                continue;
            if (!e.Def.IsBuilding)
            {
                if (!e.Def.Expendable && e.Convoy == null)
                    _units[e.Owner]++;
                continue;
            }
            if (e.Site != null || w.Tick < e.DisabledUntil)
                continue;
            var p = w.Players[e.Owner];
            if (e.Def.Power > 0)
                p.PowerMade += (int)(e.Def.Power * p.Bonus("economy.power") * (0.4f + 0.6f * e.HealthShare));
            else
                p.PowerUsed -= e.Def.Power;
        }
        foreach (var p in w.Fighters)
        {
            // a little slack in both directions, so that the lights do not flicker
            bool dark = w.Tick < p.GridDownUntil || p.PowerShare < w.Data.Rules.BlackoutShare + (p.Blackout ? 0.04f : 0);
            if (dark && !p.Blackout)
                w.Notice(p.Id, "power_blackout", p.Home);
            else if (p.LowPower && !p.Blackout && w.Tick - p.PowerWarnedTick > 1200)
            {
                p.PowerWarnedTick = w.Tick;
                w.Notice(p.Id, "power_low", p.Home);
            }
            p.Blackout = dark;
        }
    }

    private void Produce(Entity b, FactoryPart f)
    {
        var p = w.Players[b.Owner];
        var item = f.Queue[0];
        float speed = Pace(p) * (w.Tick < p.OverdriveUntil ? 1.6f : 1);
        if (item.Progress < 1)
            item.Progress += World.Dt / MathF.Max(0.5f, p.BuildTimeOf(item.Def)) * speed;
        if (item.Progress < 1)
            return;

        f.Blocked = UnitsOf(p) >= UnitCap || (item.Def.NeedsAirbase && w.Air.Fields.BaseWithRoom(p.Id, b.Pos, item.Def) == null);
        if (f.Blocked)
            return;
        f.Queue.RemoveAt(0);
        Deliver(b, item.Def, p);
    }

    private void Deliver(Entity b, EntityDef d, Player p)
    {
        Vector2 door =
            b.Def.Role == Role.Airbase ? Airfields.Helipad(b) : b.Pos + b.Forward * (b.Def.IsBuilding ? b.Def.SizeX * GameMap.Cell / 2 + 6 : b.Def.Radius + 4);
        Vector2 spot = d.IsNaval ? w.Map.Center(Math.Max(0, w.Map.NearestPassable(door, MoveClass.Ship, 12))) : w.Movement.FreeSpotNear(door, d.Move, 0);
        var u = w.Create(d, p.Id, spot, b.Facing);
        _units[p.Id]++;
        p.Stats.UnitsBuilt++;
        if (d.NeedsAirbase)
        {
            if (w.Air.Fields.BaseWithRoom(p.Id, b.Pos, d) is { } home)
                w.Air.Fields.Park(u, b.Slots != null && Airfields.FreeStand(b, d) >= 0 ? b : home);
        }
        else if (u.Harvest != null)
            w.Commander.Give(u, new Order(OrderKind.Harvest), false);
        else
        {
            if (d.IsAir)
                u.Alt = u.PrevAlt = b.Alt + (d.Move == MoveClass.Wing ? b.Def.Height * 0.6f : 1.5f);
            Vector2 rally = b.Factory!.Rally ?? w.Map.Clamp(door + (b.Def.Role == Role.Airbase ? new Vector2(-b.Forward.Y, b.Forward.X) * 75 : b.Forward * 30));
            w.Commander.Give(u, new Order(OrderKind.Move, Muster(rally, u)), false);
        }
        w.Notice(p.Id, "unit_ready", u.Pos, d.Name);
    }

    /// <summary>The next free place around a gathering point, so that new units line up instead of piling up.</summary>
    private Vector2 Muster(Vector2 rally, Entity u)
    {
        for (int i = 0; i < 90; i++)
        {
            Vector2 p = w.Map.Clamp(rally + Geo.Dir(i * 2.399963f) * MathF.Sqrt(i) * 6.4f);
            if (!w.Map.Passable(p, u.Def.Move))
                continue;
            bool taken = false;
            foreach (var o in w.Entities)
                if (
                    o != u
                    && o.Alive
                    && o.Owner == u.Owner
                    && !o.Def.IsBuilding
                    && !o.Contained
                    && o.Air == null
                    && Vector2.Distance(o.HasGoal ? o.Goal : o.Pos, p) < o.Def.Radius + u.Def.Radius + 1.6f
                )
                {
                    taken = true;
                    break;
                }
            if (!taken)
                return p;
        }
        return rally;
    }

    private void RepairAuras()
    {
        foreach (var b in w.Entities)
        {
            if (!b.Alive || b.Def.RepairAura <= 0 || b.Site != null || w.Players[b.Owner].Blackout)
                continue;
            foreach (var u in w.Grid.Near(b.Pos, b.Def.RepairAura))
                if (u.Alive && u.Owner == b.Owner && !u.Def.IsBuilding && u.HealthShare < 1 && u.Air == null && w.Tick - u.LastHitTick > 60)
                    u.Health = MathF.Min(u.MaxHealth, u.Health + u.MaxHealth * 0.04f);
        }
    }

    // ----- training -------------------------------------------------------

    public void Train(Player p, string id, int factoryId)
    {
        if (!w.Data.Entities.TryGetValue(id, out var d) || d.IsBuilding)
            return;
        string why = WhyNot(p, d);
        if (why != "")
        {
            w.Notice(p.Id, why == "Not enough money" ? "no_money" : "not_available", p.Home, why);
            return;
        }
        var chosen = w.Get(factoryId);
        if (chosen?.Factory == null || chosen.Owner != p.Id || chosen.Site != null || !chosen.Def.Produces.Contains(d.Role))
            chosen = Makers(p, d).OrderBy(b => b.Factory!.Queue.Count - (b.Factory.Primary ? 0.5f : 0)).FirstOrDefault();
        if (chosen == null || chosen.Factory!.Queue.Count >= QueueLimit)
            return;
        int cost = p.CostOf(d);
        if (p.Pay(cost))
            chosen.Factory.Queue.Add(new QueueItem(d, cost));
    }

    public void Cancel(Player p, int factoryId, int index)
    {
        if (w.Get(factoryId) is not { Factory: { } f } b || b.Owner != p.Id || index < 0 || index >= f.Queue.Count)
            return;
        p.Money += f.Queue[index].Paid;
        p.Stats.MoneySpent -= f.Queue[index].Paid;
        f.Queue.RemoveAt(index);
    }

    /// <summary>Projects that would give this country something: a bonus, or a weapon from its own arsenal.</summary>
    public bool Useful(Player p, UpgradeDef u) =>
        w.Allowed(u.Group)
        && (
            u.Bonuses.Count > 0
            || u.Unlocks.Length == 0
            || u.Unlocks.Any(id =>
                p.Arsenal.Contains(id)
                || w.Data.Operations.ContainsKey(id)
                || w.Data.Strikes.ContainsKey(id)
                    && p.Arsenal.Any(a => w.Data.Entities[a] is var d && (d.Strikes.Contains(id) || d.Super != null && d.Super.Fits(id)))
            )
        );

    /// <summary>Works on the running project; when it is finished, the next one of the list starts as soon as it can be paid.</summary>
    private void Study(Player p)
    {
        if (!w.Owns(p.Id, Role.Research))
            return;
        if (p.Researching == null)
        {
            var next = w.Data.Upgrades[p.ResearchList[0]];
            if (!p.Pay(next.Cost))
                return;
            p.ResearchList.RemoveAt(0);
            (p.Researching, p.ResearchProgress, p.ResearchPaid) = (next.Id, 0, next.Cost);
        }
        var u = w.Data.Upgrades[p.Researching];
        p.ResearchProgress += World.Dt / u.Time * Pace(p);
        if (p.ResearchProgress < 1)
            return;
        p.Researching = null;
        Learn(p, u);
        w.Politics.GiveExperience(p, w.Data.Rules.ExperiencePerResearch);
        w.Notice(p.Id, "research_done", p.Home, u.Name);
    }

    /// <summary>From now on the results of this project belong to the player.</summary>
    public void Learn(Player p, UpgradeDef u)
    {
        p.Upgrades.Add(u.Id);
        p.AddBonuses(u.Bonuses);
        foreach (var e in w.Of(p.Id))
            w.ApplyBonuses(e, p);
    }

    public static bool Ordered(Player p, string project) => p.Researching == project || p.ResearchList.Contains(project);

    /// <summary>A project and everything that has to be finished before it, in the right order. Leaves out what is done or already ordered.</summary>
    public List<UpgradeDef> Chain(Player p, UpgradeDef u)
    {
        var list = new List<UpgradeDef>();
        void Add(UpgradeDef x)
        {
            if (p.Upgrades.Contains(x.Id) || Ordered(p, x.Id) || list.Contains(x))
                return;
            foreach (string n in x.Needs)
                if (w.Data.Upgrades[n] is var need && Useful(p, need))
                    Add(need);
            list.Add(x);
        }
        Add(u);
        return list;
    }

    /// <summary>Empty when the project can be ordered now, otherwise the reason in plain words.</summary>
    public string WhyNot(Player p, UpgradeDef u)
    {
        if (p.Upgrades.Contains(u.Id))
            return "Already finished";
        if (Ordered(p, u.Id))
            return "Already ordered";
        if (!w.Allowed(u.Group))
            return "Switched off in this match";
        foreach (var x in Chain(p, u))
            if (p.Rank < x.Rank)
                return $"Needs rank: {w.Politics.RankName(x.Rank)}";
        return w.Owns(p.Id, Role.Research) ? "" : "Needs " + (w.FindDef(p, Role.Research)?.Name ?? "a research building");
    }

    /// <summary>Puts a project on the list, together with everything it needs.</summary>
    public void Research(Player p, string id)
    {
        if (!w.Data.Upgrades.TryGetValue(id, out var u))
            return;
        string why = WhyNot(p, u);
        if (why == "")
            p.ResearchList.AddRange(Chain(p, u).Select(x => x.Id));
        else
            w.Notice(p.Id, "not_available", p.Home, why);
    }

    /// <summary>Takes a project from the list, and with it everything that was waiting for it. Money comes back in full.</summary>
    public void CancelResearch(Player p, string id)
    {
        if (p.Researching == id)
        {
            p.Money += p.ResearchPaid;
            p.Stats.MoneySpent -= p.ResearchPaid;
            p.Researching = null;
        }
        else if (!p.ResearchList.Remove(id))
            return;
        while (
            p.ResearchList.FirstOrDefault(x => w.Data.Upgrades[x].Needs.Any(n => !p.Upgrades.Contains(n) && !Ordered(p, n) && Useful(p, w.Data.Upgrades[n])))
                is { } orphan
        )
            p.ResearchList.Remove(orphan);
    }

    // ----- construction ---------------------------------------------------

    /// <summary>Empty when the building fits here, otherwise the reason.</summary>
    public string CanPlace(Player p, EntityDef d, Vector2 pos, float angle)
    {
        var (sw, sh) = World.Footprint(d, angle);
        int x0 = (int)MathF.Round(pos.X / GameMap.Cell - sw / 2f),
            y0 = (int)MathF.Round(pos.Y / GameMap.Cell - sh / 2f);
        if (d.Role == Role.Derrick)
            return WellAt(pos) is not { } spot ? "Must stand on an oil well"
                : w.Tick < spot.BurningUntil ? "The well is burning"
                : "";

        bool navy = d.Role == Role.Shipyard,
            nearWater = false;
        float low = float.MaxValue,
            high = float.MinValue;
        for (int y = y0 - 1; y <= y0 + sh; y++)
        for (int x = x0 - 1; x <= x0 + sw; x++)
        {
            if (!w.Map.Inside(x, y))
                return "Outside the map";
            int i = w.Map.Index(x, y);
            bool inside = x >= x0 && y >= y0 && x < x0 + sw && y < y0 + sh;
            if (w.Map.Occupant[i] != 0)
                return inside ? "Something is in the way" : "Too close to another building";
            var g = w.Map.Kind[i];
            if (!inside)
                continue;
            if (navy ? g is Ground.Cliff or Ground.Bridge : g is Ground.Water or Ground.Shallow or Ground.Cliff or Ground.Bridge)
                return "Bad ground";
            float h = w.Map.HeightAt(w.Map.Center(x, y));
            low = MathF.Min(low, h);
            high = MathF.Max(high, h);
        }
        if (high - low > (navy ? 12 : 7.5f))
            return "Ground is too steep";
        if (navy)
        {
            for (int y = y0 - 2; y <= y0 + sh + 1 && !nearWater; y++)
            for (int x = x0 - 2; x <= x0 + sw + 1 && !nearWater; x++)
                nearWater = w.Map.Inside(x, y) && w.Map.Kind[w.Map.Index(x, y)] == Ground.Water;
            if (!nearWater)
                return "Must be built at the coast";
        }
        Vector2 half = new Vector2(sw, sh) * (GameMap.Cell / 2);
        float Gap(Vector2 at) => Vector2.Max(Vector2.Abs(at - pos) - half, Vector2.Zero).Length();
        foreach (var f in w.Map.Fields)
            if (f.Amount > 0 && Gap(f.Pos) < 21)
                return "Too close to raw materials";
        foreach (var e in w.Grid.Near(pos, half.Length() + 12))
            if (w.Hostile(p.Id, e.Owner) && !e.IsAirborne && Gap(e.Pos) < 12)
                return "Enemy forces are too close";
        return "";
    }

    public Entity? WellAt(Vector2 pos)
    {
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.Role == Role.OilWell && Vector2.Distance(e.Pos, pos) < 22)
                return e;
        return null;
    }

    public void Place(Player p, Command c)
    {
        if (!w.Data.Entities.TryGetValue(c.Id, out var d) || !d.IsBuilding)
            return;
        string why = WhyNot(p, d);
        if (why == "")
            why = CanPlace(p, d, c.Pos, c.Angle);
        var builder = c.Units.Select(w.Get).FirstOrDefault(b => b is { Def.CanBuild: true } && b.Owner == p.Id) ?? BestBuilder(p, c.Pos);
        if (why == "" && builder == null)
            why = "Needs a builder vehicle";
        if (why != "")
        {
            w.Notice(p.Id, why == "Not enough money" ? "no_money" : "cannot_build", c.Pos, why);
            return;
        }

        int cost = p.CostOf(d);
        if (!p.Pay(cost))
            return;
        Vector2 pos = c.Pos;
        if (d.Role == Role.Derrick && WellAt(c.Pos) is { } well)
        {
            pos = well.Pos;
            w.Map.Free(well.Id, well.CellX, well.CellY, well.Def.SizeX, well.Def.SizeY);
            well.Alive = false;
        }
        var site = w.Create(d, p.Id, pos, c.Angle, false);
        site.Site!.Paid = cost;
        PushUnitsAway(site);
        bool busy = builder!.Order.Kind == OrderKind.Build;
        w.Commander.Give(builder, new Order(OrderKind.Build, default, site.Id), busy);
        foreach (int id in c.Units)
            if (id != builder.Id && w.Get(id) is { Def.CanBuild: true } extra && extra.Owner == p.Id)
                w.Commander.Give(extra, new Order(OrderKind.Build, default, site.Id), false);
    }

    private Entity? BestBuilder(Player p, Vector2 pos) =>
        w.Of(p.Id)
            .Where(b => b.Def.CanBuild && !b.Contained)
            .OrderBy(b => Vector2.Distance(b.Pos, pos) + (b.Order.Kind == OrderKind.Build ? 420 + b.Queue.Count * 300 : 0))
            .FirstOrDefault();

    private void PushUnitsAway(Entity site)
    {
        Vector2 half = site.HalfSize;
        foreach (var u in w.Grid.Near(site.Pos, half.Length() + 6))
        {
            if (!u.Alive || u.Def.IsBuilding || u.Def.IsAir || u.Contained || w.Map.Passable(u.Pos, u.Def.Move))
                continue;
            // out over the nearest wall
            Vector2 off = u.Pos - site.Pos,
                room = half - Vector2.Abs(off);
            Vector2 edge = room.X < room.Y ? new Vector2(MathF.CopySign(half.X + 7, off.X), off.Y) : new Vector2(off.X, MathF.CopySign(half.Y + 7, off.Y));
            u.Pos = w.Movement.FreeSpotNear(site.Pos + edge, u.Def.Move, 0);
        }
    }

    public void Work(Entity site, Entity builder)
    {
        var s = site.Site!;
        if (site.Def.Rebuildable)
        {
            Restore(site, s, builder);
            return;
        }
        var p = w.Players[site.Owner];
        float step = World.Dt / MathF.Max(0.5f, p.BuildTimeOf(site.Def)) * p.Bonus(builder.Def, "work");
        s.Progress += step;
        s.LastWorkTick = w.Tick;
        site.Health = MathF.Min(site.MaxHealth, site.Health + site.MaxHealth * 0.88f * step);
        if (s.Progress < 1)
            return;
        site.Site = null;
        p.Stats.BuildingsBuilt++;
        w.Politics.GiveExperience(p, site.Def.Cost * w.Data.Rules.ExperiencePerBuildValue);
        w.Events.Add(new SimEvent(SimEventKind.BuildingFinished, p.Id, site.Id, site.Center, default, site.Def.Id, site.Def.Radius));
        w.Notice(p.Id, "building_ready", site.Pos, site.Def.Name);
        if (site.Def.Super != null)
            w.Notice(-1, "super_detected", site.Pos, p.Name + ": " + site.Def.Name);
        // a new depot brings its first truck
        if (site.Def.DropOff && site.Def.Role != Role.Headquarters && w.FindDef(p, Role.Harvester) is { } truck && site.Factory != null)
            Deliver(site, truck, p);
    }

    /// <summary>Whoever repairs a bridge or monument pays for it while working.</summary>
    private void Restore(Entity ruin, SitePart s, Entity builder)
    {
        var p = w.Players[builder.Owner];
        float step = World.Dt / MathF.Max(0.5f, ruin.Def.BuildTime) * p.Bonus(builder.Def, "work");
        if (!p.Pay(ruin.Def.Cost * step))
            return;
        s.Progress += step;
        s.LastWorkTick = w.Tick;
        ruin.Health = MathF.Min(ruin.MaxHealth, ruin.Health + ruin.MaxHealth * 0.9f * step);
        if (s.Progress < 1)
            return;
        w.Rebuilt(ruin);
        w.Events.Add(new SimEvent(SimEventKind.BuildingFinished, p.Id, ruin.Id, ruin.Center, default, ruin.Def.Id, ruin.Def.Radius));
        w.Notice(p.Id, "rebuilt", ruin.Pos, ruin.Def.Name);
    }

    public void Sell(Entity b)
    {
        if (!b.Def.IsBuilding)
            return;
        var p = w.Players[b.Owner];
        p.Money += (b.Site?.Paid ?? b.Def.Cost) * w.Data.Rules.SellRefund * MathF.Max(0.3f, b.HealthShare);
        if (b.Factory != null)
            foreach (var q in b.Factory.Queue)
                p.Money += q.Paid;
        w.Events.Add(new SimEvent(SimEventKind.Sold, p.Id, b.Id, b.Center, default, b.Def.Id, b.Def.Radius));
        p.Stats.BuildingsLost--;
        w.Kill(b, quiet: true);
        if (b.Def.Role == Role.Derrick)
            RestoreWell(b.Pos);
    }

    public void RestoreWell(Vector2 pos, bool burning = false)
    {
        if (!w.Data.Entities.TryGetValue("oil_well", out var d))
            return;
        var well = w.Create(d, w.NeutralId, pos, 0);
        if (burning)
            w.SetAlight(well);
    }

    public void ChangeOwner(Entity b, int player)
    {
        int old = b.Owner;
        if (b.Factory != null)
            b.Factory.Queue.Clear();
        if (b.Slots != null)
            foreach (int id in b.Slots)
                if (w.Get(id) is { } jet && jet.Air!.Phase == AirPhase.Parked)
                    jet.Owner = player;
        b.Owner = player;
        b.Target = 0;
        b.CapturingBy = -1;
        w.ApplyBonuses(b, w.Players[player]);
        w.Players[player].Stats.BuildingsBuilt++;
        w.Events.Add(new SimEvent(SimEventKind.Captured, player, b.Id, b.Center, default, b.Def.Id, old));
        w.Notice(player, "captured", b.Pos, b.Def.Name);
        if (old != w.NeutralId)
            w.Notice(old, "lost_building", b.Pos, b.Def.Name);
    }
}
