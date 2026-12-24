using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

public sealed class PlayerSetup
{
    public string Country = "";
    public bool Computer = true;
    public string Difficulty = "medium";

    /// <summary>Players with the same number fight together. 0 = everyone alone.</summary>
    public int Team;
}

public sealed class MatchSettings
{
    /// <summary>Country whose land is used for the battlefield.</summary>
    public string Location = "";
    public string MapSize = "medium";
    public string Weather = "clear";

    /// <summary>dawn, day, dusk or night.</summary>
    public string Time = "day";
    public int Seed = 1;
    public int StartMoney = 10000;
    public HashSet<RuleGroup> Disabled = [];

    /// <summary>Television interviews with the leader during the match.</summary>
    public bool Broadcasts = true;
    public List<PlayerSetup> Players = [];
}

/// <summary>Anything that gives orders by itself, such as the computer opponent.</summary>
public interface IBrain
{
    void Step();
}

/// <summary>
/// The whole state of a match. It knows nothing about graphics, so it can also run
/// without a window at many times normal speed for testing.
/// </summary>
public sealed class World
{
    public const int TicksPerSecond = 20;
    public const float Dt = 1f / TicksPerSecond;

    public readonly GameData Data;
    public readonly MatchSettings Settings;
    public readonly GameMap Map;
    public readonly Pathfinder Paths;
    public readonly Rng Rng;
    public readonly SpatialGrid Grid;
    public readonly WeatherDef Weather;
    public readonly CountryDef Location;

    public readonly List<Player> Players = [];
    public readonly List<Entity> Entities = [];
    public readonly List<Projectile> Projectiles = [];
    public readonly List<Hazard> Hazards = [];
    public readonly List<SimEvent> Events = [];
    public readonly Queue<Command> Commands = new();
    public readonly List<IBrain> Brains = [];

    public readonly CommandSystem Commander;
    public readonly OrderSystem Orders;
    public readonly MovementSystem Movement;
    public readonly CombatSystem Combat;
    public readonly ProjectileSystem Shots;
    public readonly AirSystem Air;
    public readonly ProductionSystem Production;
    public readonly EconomySystem Economy;
    public readonly VisionSystem Vision;
    public readonly StrategicSystem Strategic;
    public readonly WatchSystem Watches;
    public readonly GuardSystem Guards;
    public readonly CitySystem City;
    public readonly PoliticsSystem Politics;

    private readonly Dictionary<int, Entity> _byId = [];
    private readonly List<Entity> _born = [];
    private int _nextId = 1;

    public int Tick { get; private set; }
    public float Time => Tick * Dt;
    public bool Over { get; private set; }
    public int WinnerTeam { get; private set; } = -1;
    public int NeutralId => Players.Count - 1;
    public Player Neutral => Players[^1];

    /// <summary>How far everyone sees in this weather and light.</summary>
    public float Sight => MathF.Max(0.45f, Weather.Vision * (Settings.Time == "night" ? 0.88f : 1));

    /// <summary>All players without the neutral one.</summary>
    public Player[] Fighters { get; private set; } = [];

    public World(GameData data, MatchSettings settings)
    {
        Data = data;
        Settings = settings;
        Rng = new Rng(settings.Seed * 31 + 7);
        Location = data.Countries.GetValueOrDefault(settings.Location) ?? data.Countries.Values.First();
        Weather = data.Weathers.GetValueOrDefault(settings.Weather) ?? new WeatherDef { Id = "clear" };
        Map = MapGenerator.Create(Location, data.Biomes[Location.Biome], settings.MapSize, settings.Players.Count, settings.Seed);
        // a gate over the road leaves the way free between its posts
        foreach (var z in Map.Zones)
            if (z.Gate)
                foreach (var p in z.Posts)
                    Map.Occupy(Map.CellOf(p).X, Map.CellOf(p).Y, 1, 1, -1);
        Paths = new Pathfinder(Map);
        Grid = new SpatialGrid(Map.SizeX, Map.SizeY);

        Commander = new CommandSystem(this);
        Orders = new OrderSystem(this);
        Movement = new MovementSystem(this);
        Combat = new CombatSystem(this);
        Shots = new ProjectileSystem(this);
        Air = new AirSystem(this);
        Production = new ProductionSystem(this);
        Economy = new EconomySystem(this);
        Vision = new VisionSystem(this);
        Strategic = new StrategicSystem(this);
        Watches = new WatchSystem(this);
        Guards = new GuardSystem(this);
        City = new CitySystem(this);
        Politics = new PoliticsSystem(this);

        CreatePlayers();
        CreateNeutrals();
        CreateBases();
        AddNewEntities();
        Grid.Rebuild(Entities);
        Production.Step();
        Vision.Refresh();
        City.Populate();
    }

    // ----- setup ----------------------------------------------------------

    private void CreatePlayers()
    {
        for (int i = 0; i < Settings.Players.Count; i++)
        {
            var s = Settings.Players[i];
            var p = new Player
            {
                Id = i,
                IsComputer = s.Computer,
                Team = s.Team == 0 ? i + 1 : s.Team,
                Money = Settings.StartMoney,
                Opinion = Data.Rules.OpinionStart,
            };
            p.Setup(Data, Data.Countries[s.Country]);
            if (s.Computer)
                p.Difficulty = Data.Difficulties.GetValueOrDefault(s.Difficulty) ?? new DifficultyDef();
            Players.Add(p);
        }
        Players.Add(
            new Player
            {
                Id = Players.Count,
                Name = "Civilian",
                IsNeutral = true,
                Team = 0,
                Country = new CountryDef { Id = "neutral", Color = "#c9c4b4" },
            }
        );
        foreach (var p in Players)
        {
            // everybody has a map of the land; what stands and drives there has to be seen
            p.Fog = new byte[Map.W * Map.H];
            Array.Fill(p.Fog, (byte)1);
            p.Intel = new float[Players.Count];
        }
        Fighters = [.. Players.Where(p => !p.IsNeutral)];
    }

    private void CreateNeutrals()
    {
        foreach (var (def, pos, angle) in Map.CityBuildings)
            if (Data.Entities.TryGetValue(def, out var d))
                Create(d, NeutralId, pos, angle);
        if (Data.Entities.TryGetValue("oil_well", out var well))
            foreach (var pos in Map.OilWells)
                Create(well, NeutralId, pos, 0);
        // the monument that marks a city or trade route, and every piece of a bridge, can be destroyed and rebuilt
        foreach (var z in Map.Zones)
            if (
                Data.Entities.TryGetValue(
                    "monument_" + (z.Kind == ZoneKind.Strait && !Map.HasSea ? ZoneKind.Canal : z.Kind).ToString().ToLowerInvariant() + (z.Gate ? "_gate" : ""),
                    out var m
                )
            )
                z.LandmarkId = Create(m, NeutralId, z.Landmark, 0).Id;
        if (Data.Entities.TryGetValue("bridge_section", out var piece))
            foreach (var b in Map.Bridges)
            {
                var e = Create(piece, NeutralId, b.Pos, Geo.Angle(b.Dir));
                e.Span = b;
                b.EntityId = e.Id;
            }
    }

    private void CreateBases()
    {
        foreach (var p in Fighters)
        {
            Vector2 start = Map.Starts[p.Id];
            p.Home = start;
            Vector2 f = Map.Front(start),
                side = new(-f.Y, f.X);
            float face = Geo.Angle(f),
                gate = 0;
            if (FindDef(p, Role.Headquarters) is { } hq)
            {
                Create(hq, p.Id, start, face);
                gate = hq.SizeX * GameMap.Cell / 2;
            }
            // on both sides of the road that begins at the gate
            if (FindDef(p, Role.Builder) is { } builder)
                for (int i = 0; i < 2; i++)
                    Create(builder, p.Id, start + f * (gate + 12) + side * (i * 30 - 15), face);
            if (FindDef(p, Role.Rifle) is { } rifle)
                for (int i = 0; i < 4; i++)
                    Create(rifle, p.Id, start + f * (gate + 26) + side * (i < 2 ? i * 9 - 20 : i * 9 - 7), face);
        }
    }

    /// <summary>The unit or building a player's country uses for a role.</summary>
    public EntityDef? FindDef(Player p, Role role)
    {
        foreach (string id in p.Arsenal)
            if (Data.Entities.TryGetValue(id, out var d) && d.Role == role && Allowed(d.Group))
                return d;
        return null;
    }

    public bool Allowed(RuleGroup g) => g == RuleGroup.None || !Settings.Disabled.Contains(g);

    // ----- entities -------------------------------------------------------

    public Entity? Get(int id) => id != 0 && _byId.TryGetValue(id, out var e) && e.Alive ? e : null;

    public Entity Create(EntityDef def, int owner, Vector2 pos, float facing, bool finished = true)
    {
        var p = Players[owner];
        var e = new Entity
        {
            Id = _nextId++,
            Def = def,
            Owner = owner,
            Pos = pos,
            PrevPos = pos,
            Facing = facing,
            PrevFacing = facing,
            Turret = facing,
            PrevTurret = facing,
            Anchor = pos,
            SpottedUntil = new int[Players.Count],
        };
        ApplyBonuses(e, p);
        e.Health = e.MaxHealth;
        e.Weapons = def.Weapons.Select(m => new WeaponState(Data.Weapons[m.Weapon], m)).ToArray();

        if (def.IsBuilding)
        {
            if (!def.Open)
            {
                var (w, h) = Footprint(def, facing);
                e.CellX = (int)MathF.Round(pos.X / GameMap.Cell - w / 2f);
                e.CellY = (int)MathF.Round(pos.Y / GameMap.Cell - h / 2f);
                e.Pos = e.PrevPos = new Vector2(e.CellX + w / 2f, e.CellY + h / 2f) * GameMap.Cell;
                Map.Occupy(e.CellX, e.CellY, w, h, e.Id);
                if (def.Role is not (Role.Shipyard or Role.Monument))
                    Map.Level(e.CellX, e.CellY, w, h);
            }
            e.Alt = e.PrevAlt = MathF.Max(Map.HeightAt(e.Pos), 0.2f);
            if (def.Produces.Length > 0)
                e.Factory = new FactoryPart();
            if (def.AircraftSlots > 0)
                e.Slots = new int[def.AircraftSlots];
            if (def.Super != null)
                e.Super = new SuperPart();
            if (!finished)
            {
                e.Site = new SitePart();
                e.Health = e.MaxHealth * 0.12f;
            }
        }
        else
        {
            if (def.NeedsAirbase)
                e.Air = new AirPart();
            else if (def.AircraftSlots > 0)
            {
                e.Slots = new int[def.AircraftSlots];
                e.Factory = new FactoryPart();
            }
            if (def.Carry > 0)
                e.Harvest = new HarvestPart();
            e.Alt = e.PrevAlt = Map.SurfaceAt(Map.Clamp(pos)) + (def.Move is MoveClass.Hover or MoveClass.Wing ? def.Altitude : 0);
            if (def.IsAir)
            {
                e.Flight = new FlightPart { Mass = def.Flight?.Mass ?? 5000, Turn = e.Id % 2 == 0 ? 1 : -1 };
                e.Flying = !def.NeedsAirbase;
                if (def.Move == MoveClass.Wing)
                    e.Speed = FlightModel.StallSpeed(def.Flight!, e.Flight.Mass) * 1.3f; // a catapult gives it its first speed
            }
        }
        if (def.Seats > 0)
            e.Cargo = [];

        _byId[e.Id] = e;
        _born.Add(e);
        Events.Add(new SimEvent(SimEventKind.Created, owner, e.Id, e.Center, e.Center, def.Id, def.Radius));
        return e;
    }

    public void ApplyBonuses(Entity e, Player p)
    {
        float share = e.MaxHealth > 0 ? e.Health / e.MaxHealth : 1,
            vet = 1 + e.Rank * Data.Rules.VeterancyBonus;
        e.MaxHealth = e.Def.Health * p.Bonus(e.Def, "health") * vet;
        e.Health = e.MaxHealth * share;
        e.DamageMul = p.Bonus(e.Def, "damage") * vet;
        e.ReloadMul = 1 / (p.Bonus(e.Def, "fireRate") * (1 + e.Rank * 0.08f));
        e.RangeMul = p.Bonus(e.Def, "range");
        e.SpeedMul = p.Bonus(e.Def, "speed");
        e.VisionMul = p.Bonus(e.Def, "vision");
    }

    public static (int W, int H) Footprint(EntityDef def, float facing) =>
        (int)MathF.Round(facing / (MathF.PI / 2)) % 2 == 0 ? (def.SizeX, def.SizeY) : (def.SizeY, def.SizeX);

    private void AddNewEntities()
    {
        if (_born.Count == 0)
            return;
        Entities.AddRange(_born);
        _born.Clear();
    }

    /// <summary>Everything a player owns, including things created this very step.</summary>
    public IEnumerable<Entity> Of(int player)
    {
        foreach (var e in Entities)
            if (e.Alive && e.Owner == player)
                yield return e;
        foreach (var e in _born)
            if (e.Alive && e.Owner == player)
                yield return e;
    }

    public int Count(int player, Role role, bool includeSites = false)
    {
        int n = 0;
        foreach (var e in Entities)
            if (e.Alive && e.Owner == player && e.Def.Role == role && (includeSites || e.Site == null))
                n++;
        foreach (var e in _born)
            if (e.Alive && e.Owner == player && e.Def.Role == role && (includeSites || e.Site == null))
                n++;
        return n;
    }

    public bool Owns(int player, Role role) => Count(player, role) > 0;

    public bool Hostile(int a, int b)
    {
        if (a == b)
            return false;
        var pa = Players[a];
        var pb = Players[b];
        return !pa.IsNeutral && !pb.IsNeutral && pa.Team != pb.Team;
    }

    public bool Hostile(Entity a, Entity b) => Hostile(a.Owner, b.Owner);

    // ----- damage and death -----------------------------------------------

    public float DamageFactor(DamageType type, ArmorClass armor) =>
        Data.Rules.DamageTable.TryGetValue(type, out var row) && row.TryGetValue(armor, out float f) ? f : 1;

    public void Damage(Entity e, float amount, DamageType type, int byPlayer, int byEntity)
    {
        if (!e.Alive || amount <= 0 || e.Ruined || Tick < e.BurningUntil)
            return;
        amount *= DamageFactor(type, e.Def.Armor);
        if (Tick < e.FortifiedUntil)
            amount *= 0.55f;
        if (e.Site != null)
            amount *= 1.4f;
        e.Health -= amount;
        e.LastHitTick = Tick;
        if (byEntity != 0)
            e.LastHitBy = byEntity;
        if (Hostile(byPlayer, e.Owner))
        {
            Politics.OnAttacked(e);
            if (Get(byEntity) is { } attacker)
                Vision.GiveAway(attacker, e.Owner);
        }
        if (e.Owner == NeutralId)
            City.OnBuildingHit(e, byPlayer);
        if (e.Health <= 0)
            Kill(e, byPlayer, byEntity);
    }

    public void Kill(Entity e, int byPlayer = -1, int byEntity = 0, bool quiet = false)
    {
        if (!e.Alive)
            return;
        if (e.Def.Rebuildable && !quiet)
        {
            Ruin(e, byPlayer);
            return;
        }
        if (e.Def.Role == Role.OilWell && !quiet)
        {
            SetAlight(e);
            return;
        }
        e.Alive = false;
        e.Health = 0;
        var owner = Players[e.Owner];

        if (e.Def.IsBuilding)
        {
            if (!e.Def.Open)
            {
                var (fw, fh) = Footprint(e.Def, e.Facing);
                Map.Free(e.Id, e.CellX, e.CellY, fw, fh);
            }
            if (e.Site == null && !owner.IsNeutral)
                owner.Stats.BuildingsLost++;
        }
        else
            owner.Stats.UnitsLost++;
        if (e.Air != null)
            Air.Fields.Release(e);
        if (e.Slots != null)
            Air.Fields.OnBaseLost(e);
        if (e.Cargo != null)
            foreach (int id in e.Cargo.ToArray())
                if (Get(id) is { } inside)
                {
                    inside.ContainerId = 0;
                    if (e.IsAirborne || e.Def.IsNaval || Rng.Chance(0.4f))
                        Kill(inside, byPlayer, byEntity, true);
                    else
                    {
                        inside.Pos = Movement.FreeSpotNear(e.Pos, inside.Def.Move, e.Def.Radius + 2);
                        inside.Health *= 0.5f;
                    }
                }

        if (byPlayer >= 0 && Hostile(byPlayer, e.Owner))
        {
            var killer = Players[byPlayer];
            if (e.Def.IsBuilding)
                killer.Stats.BuildingsKilled++;
            else
                killer.Stats.UnitsKilled++;
            Politics.GiveExperience(killer, e.Def.Cost * Data.Rules.ExperiencePerKillValue);
            if (killer.Economy.Bounty > 0)
                killer.Earn(e.Def.Cost * killer.Economy.Bounty);
            if (Get(byEntity) is { } hero && !hero.Def.IsBuilding && hero.Owner == byPlayer)
                Politics.Promote(hero, e.Def.Cost);
        }
        if (!owner.IsNeutral && owner.Economy.LossRefund > 0 && !quiet && !e.Def.IsBuilding)
            owner.Earn(e.Def.Cost * owner.Economy.LossRefund);
        if (e.Owner == NeutralId)
            City.OnBuildingLost(e, byPlayer);
        if (e.Convoy != null)
            Economy.OnConvoyLost(e, byPlayer);
        if (e.Def.Role == Role.Derrick && !quiet)
            Production.RestoreWell(e.Pos, true);
        if (e.Def.Fallout > 0 && e.Site == null)
        {
            Hazards.Add(
                new Hazard
                {
                    Pos = e.Pos,
                    Radius = e.Def.Radius * 2.1f,
                    DamagePerSecond = 16,
                    Remaining = e.Def.Fallout,
                    Total = e.Def.Fallout,
                    Type = DamageType.Radiation,
                    Owner = e.Owner,
                }
            );
            Notice(-1, "reactor_leak", e.Pos, owner.Name);
        }

        Events.Add(new SimEvent(e.Def.IsBuilding ? SimEventKind.Collapse : SimEventKind.Death, e.Owner, e.Id, e.Center, e.Center, e.Def.Id, e.Def.Radius));
    }

    /// <summary>Bridges and monuments leave ruins that a construction rig can rebuild.</summary>
    private void Ruin(Entity e, int byPlayer)
    {
        if (e.Site != null)
            return;
        e.Health = e.MaxHealth * 0.1f;
        e.Site = new SitePart();
        e.IncomingDamage = 0;
        Events.Add(new SimEvent(SimEventKind.Collapse, e.Owner, e.Id, e.Center, e.Center, e.Def.Id, e.Def.Radius));
        if (e.Span != null)
        {
            Map.SetBridge(e.Span, false);
            foreach (var u in Grid.Near(e.Pos, e.Span.Length / 2 + 12))
                if (
                    u.Alive
                    && !u.Def.IsBuilding
                    && !u.Def.IsAir
                    && !u.Def.IsNaval
                    && !u.Contained
                    && !Map.Passable(u.Pos, u.Def.Move)
                    && u.Alt > -1
                    && Vector2.Distance(u.Pos, e.Pos) < e.Span.Length / 2 + 10
                )
                    Kill(u, byPlayer);
            Notice(-1, "bridge_down", e.Pos);
        }
        foreach (var z in Map.Zones)
            if (z.LandmarkId == e.Id)
            {
                z.Ruined = true;
                Notice(-1, "monument_down", e.Pos, z.Name);
            }
    }

    /// <summary>A builder has finished the ruin.</summary>
    public void Rebuilt(Entity e)
    {
        e.Site = null;
        e.Health = e.MaxHealth;
        if (e.Span != null)
            Map.SetBridge(e.Span, true);
        foreach (var z in Map.Zones)
            if (z.LandmarkId == e.Id)
                z.Ruined = false;
    }

    /// <summary>Oil keeps coming out of the ground, so a destroyed well burns for a while and is then free again.</summary>
    public void SetAlight(Entity well)
    {
        float seconds = Data.Rules.WellFireSeconds;
        well.BurningUntil = Tick + (int)(seconds * TicksPerSecond);
        well.Health = well.MaxHealth;
        Hazards.Add(
            new Hazard
            {
                Pos = well.Pos,
                Radius = 14,
                DamagePerSecond = 12,
                Remaining = seconds,
                Total = seconds,
                Type = DamageType.Fire,
                Owner = NeutralId,
            }
        );
        Events.Add(new SimEvent(SimEventKind.WellFire, well.Owner, well.Id, well.Center, well.Center, well.Def.Id, seconds));
    }

    /// <summary>Area damage that fades towards the edge.</summary>
    public void Blast(
        Vector2 pos,
        float height,
        float radius,
        float power,
        DamageType type,
        int byPlayer,
        int byEntity,
        int directHit = 0,
        bool friendlyFire = true
    )
    {
        foreach (var e in Grid.Near(pos, radius + 10))
        {
            if (!e.Alive || e.Contained || e.Id == directHit)
                continue;
            if (!friendlyFire && !Hostile(byPlayer, e.Owner) && e.Owner != NeutralId)
                continue;
            // the real distance in space, from the hull and not from its middle
            float flat = e.GapTo(pos),
                rise = MathF.Max(0, MathF.Max(e.Alt - height, height - e.Alt - e.Def.Height)),
                gap = MathF.Sqrt(flat * flat + rise * rise);
            if (gap > radius)
                continue;
            float fall = 1 - 0.75f * gap / radius;
            Damage(e, power * fall, type, byPlayer, byEntity);
        }
        City.OnBlast(pos, radius, power, byPlayer);
    }

    public void Notice(int player, string key, Vector2 pos, string text = "") =>
        Events.Add(new SimEvent(SimEventKind.Notice, player, 0, new Vector3(pos.X, 0, pos.Y), default, key, 0, text));

    // ----- main loop ------------------------------------------------------

    public void Step()
    {
        if (Over)
            return;
        Tick++;
        foreach (var e in Entities)
        {
            e.PrevPos = e.Pos;
            e.PrevAlt = e.Alt;
            e.PrevFacing = e.Facing;
            e.PrevTurret = e.Turret;
            e.Flight?.Remember();
        }

        foreach (var brain in Brains)
            brain.Step();
        while (Commands.TryDequeue(out var c))
            Commander.Execute(c);
        AddNewEntities();
        Grid.Rebuild(Entities);

        Production.Step();
        Economy.Step();
        Guards.Step();
        Orders.Step();
        Air.Step();
        Movement.Step();
        Combat.Step();
        Shots.Step();
        Watches.Step();
        Vision.Step();
        City.Step();
        Strategic.Step();
        Politics.Step();

        AddNewEntities();
        RemoveDead();
        if (Tick % 20 == 0)
            CheckVictory();
    }

    private void RemoveDead()
    {
        for (int i = Entities.Count - 1; i >= 0; i--)
        {
            if (Entities[i].Alive)
                continue;
            _byId.Remove(Entities[i].Id);
            Entities.RemoveAt(i);
        }
        Projectiles.RemoveAll(p => !p.Alive);
        Hazards.RemoveAll(h => h.Remaining <= 0);
    }

    private void CheckVictory()
    {
        foreach (var p in Fighters)
        {
            if (p.Defeated)
                continue;
            bool alive = Entities.Any(e =>
                e.Alive && e.Owner == p.Id && (e.Def.Role == Role.Builder || (e.Def.Kind == EntityKind.Building && e.Def.Role != Role.Derrick))
            );
            if (!alive)
                Defeat(p);
        }
        var teams = Fighters.Where(p => !p.Defeated).Select(p => p.Team).Distinct().ToList();
        if (teams.Count > 1)
            return;
        Over = true;
        WinnerTeam = teams.Count == 1 ? teams[0] : -1;
        Events.Add(new SimEvent(SimEventKind.MatchOver, WinnerTeam, 0, default, default, "", 0));
    }

    public void Defeat(Player p)
    {
        p.Defeated = true;
        p.DefeatedTick = Tick;
        foreach (var e in Entities.Where(e => e.Alive && e.Owner == p.Id).ToList())
            Kill(e, quiet: true);
        Notice(-1, "player_defeated", p.Home, p.Name);
    }
}

/// <summary>
/// Coarse grid that answers "who is near this point" quickly. Units are sorted in again every step;
/// buildings stand still, so they stay listed in every square they touch.
/// </summary>
public sealed class SpatialGrid
{
    private const float Size = 32;
    private readonly int _w,
        _h;
    private readonly List<Entity>?[] _units,
        _houses;
    private readonly List<int> _used = [];
    private readonly HashSet<int> _known = [];
    private readonly List<Entity> _standing = [];
    private readonly Stack<List<Entity>> _pool = new();
    private readonly List<List<Entity>> _lent = [];
    private readonly List<Entity> _everyone = [];
    private int _question;

    /// <summary>Everything in the air at the moment.</summary>
    public readonly List<Entity> Flying = [];

    public SpatialGrid(float sizeX, float sizeY)
    {
        _w = (int)(sizeX / Size) + 1;
        _h = (int)(sizeY / Size) + 1;
        _units = new List<Entity>?[_w * _h];
        _houses = new List<Entity>?[_w * _h];
    }

    private int Clamp(float v, int max) => Math.Clamp((int)(v / Size), 0, max - 1);

    public void Rebuild(List<Entity> all)
    {
        foreach (int i in _used)
            _units[i]!.Clear();
        _used.Clear();
        Flying.Clear();
        _everyone.Clear();
        for (int i = _standing.Count - 1; i >= 0; i--)
            if (!_standing[i].Alive)
            {
                Strike(_standing[i]);
                _known.Remove(_standing[i].Id);
                _standing.RemoveAt(i);
            }
        foreach (var e in all)
        {
            if (!e.Alive || e.Contained)
                continue;
            _everyone.Add(e);
            if (e.Def.IsBuilding)
            {
                if (_known.Add(e.Id))
                {
                    _standing.Add(e);
                    ForSquares(e, (list, house) => list.Add(house));
                }
                continue;
            }
            int at = Clamp(e.Pos.Y, _h) * _w + Clamp(e.Pos.X, _w);
            var bucket = _units[at] ??= [];
            if (bucket.Count == 0)
                _used.Add(at);
            bucket.Add(e);
            if (e.IsAirborne)
                Flying.Add(e);
        }
        foreach (var l in _lent)
            _pool.Push(l);
        _lent.Clear();
    }

    private void Strike(Entity house) => ForSquares(house, (list, gone) => list.Remove(gone));

    private void ForSquares(Entity house, Action<List<Entity>, Entity> act)
    {
        Vector2 half = house.HalfSize;
        for (int y = Clamp(house.Pos.Y - half.Y, _h); y <= Clamp(house.Pos.Y + half.Y, _h); y++)
        for (int x = Clamp(house.Pos.X - half.X, _w); x <= Clamp(house.Pos.X + half.X, _w); x++)
            act(_houses[y * _w + x] ??= [], house);
    }

    /// <summary>
    /// Units whose centre, and buildings whose outline, is within the radius.
    /// The list is only valid during the current step.
    /// </summary>
    public List<Entity> Near(Vector2 pos, float radius)
    {
        var result = _pool.Count > 0 ? _pool.Pop() : [];
        result.Clear();
        _lent.Add(result);
        int x0 = Clamp(pos.X - radius, _w),
            x1 = Clamp(pos.X + radius, _w),
            y0 = Clamp(pos.Y - radius, _h),
            y1 = Clamp(pos.Y + radius, _h);
        float r2 = radius * radius;
        _question++;
        // over very long distances it is quicker to look at everybody
        if ((x1 - x0) * (y1 - y0) > _everyone.Count * 3)
        {
            foreach (var e in _everyone)
                if (e.Def.IsBuilding ? e.GapTo(pos) <= radius : Vector2.DistanceSquared(e.Pos, pos) <= r2)
                    result.Add(e);
            return result;
        }
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            int at = y * _w + x;
            if (_units[at] is { Count: > 0 } units)
                foreach (var e in units)
                    if (Vector2.DistanceSquared(e.Pos, pos) <= r2)
                        result.Add(e);
            if (_houses[at] is { Count: > 0 } houses)
                foreach (var e in houses)
                {
                    if (e.Asked == _question)
                        continue; // already found in a neighbouring square
                    e.Asked = _question;
                    if (e.GapTo(pos) <= radius)
                        result.Add(e);
                }
        }
        return result;
    }
}
