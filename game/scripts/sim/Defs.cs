using System.Collections.Generic;

namespace Meridian.Sim;

// ---------------------------------------------------------------------------
// Everything in this file mirrors the JSON files in game/data.
// To add or change content, edit the JSON. Code only needs to change when a
// completely new kind of behaviour is required.
// ---------------------------------------------------------------------------

public enum EntityKind
{
    Infantry,
    Vehicle,
    Jet,
    Helicopter,
    Drone,
    Ship,
    Submarine,
    Building,
    Defence,
}

public enum MoveClass
{
    None,
    Foot,
    Wheeled,
    Tracked,
    Ship,
    Hover,

    /// <summary>Needs an air base with a runway.</summary>
    Jet,

    /// <summary>Drones with wings: started by a catapult, need no runway, and never stand still in the air.</summary>
    Wing,
}

public enum ArmorClass
{
    Infantry,
    Light,
    Heavy,
    Air,
    Ship,
    Structure,
    Fortified,
}

public enum DamageType
{
    Bullet,
    Shell,
    Blast,
    AntiTank,
    AntiAir,
    Bomb,
    Fire,
    Nuclear,
    Radiation,
}

public enum ProjectileKind
{
    Bullet,
    Shell,
    Artillery,
    Rocket,
    Missile,
    Bomb,
    Cruise,
    Ballistic,
    Torpedo,
    Interceptor,

    /// <summary>Glides fast and low along the edge of the air; nothing can shoot it down.</summary>
    Glider,

    /// <summary>Falls straight out of orbit.</summary>
    Rod,
}

/// <summary>The five sections of the command bar.</summary>
public enum Section
{
    Economy,
    Defence,
    Offence,
    Intelligence,
    Satellite,
}

/// <summary>Weapon groups that can be switched off before a match.</summary>
public enum RuleGroup
{
    None,
    Nuclear,
    LongRange,
    Aircraft,
    Ships,
    Drones,
    Satellites,
}

public enum Role
{
    None,

    // ground units
    Builder,
    Harvester,
    Rifle,
    AntiTankInfantry,
    AntiAirInfantry,
    SpecialForces,
    Engineer,
    Scout,
    Ifv,
    Tank,
    HeavyTank,
    Artillery,
    RocketArtillery,
    AntiAir,
    Sam,
    Electronic,
    MissileLauncher,

    // air
    Fighter,
    StealthFighter,
    AttackJet,
    Bomber,
    AttackHeli,
    TransportHeli,
    ReconDrone,
    StrikeDrone,
    SwarmDrone,

    // sea
    PatrolBoat,
    MissileBoat,
    Destroyer,
    Submarine,
    Carrier,

    // special
    Secret,
    Convoy,

    // buildings
    Headquarters,
    Power,
    Logistics,
    Derrick,
    Trade,
    Barracks,
    Factory,
    Airbase,
    Shipyard,
    Research,
    Radar,
    IntelCentre,
    SatelliteUplink,
    MissileComplex,
    NuclearSilo,
    Reactor,
    GunTurret,
    AntiTankTurret,
    SamSite,
    InterceptorSite,
    CoastalBattery,
    Bunker,

    // neutral
    House,
    Apartment,
    Office,
    Tower,
    Hospital,
    School,
    PowerStation,
    Plant,
    OilWell,
    Landmark,
    Monument,
    Bridge,
}

/// <summary>Figures of an aircraft with wings, in SI units. See flight/FlightModel.cs for what they do.</summary>
public sealed class AirframeDef
{
    /// <summary>Kilograms with crew and fuel, without weapons.</summary>
    public float Mass { get; set; } = 12000;

    /// <summary>Kilograms of weapons it can lift.</summary>
    public float Payload { get; set; } = 5000;

    /// <summary>Wing area in square metres.</summary>
    public float Wing { get; set; } = 28;

    /// <summary>Kilonewtons of all engines together, without and with afterburner (0 = none).</summary>
    public float Thrust { get; set; } = 76;
    public float Burner { get; set; }

    /// <summary>Kilowatts of propeller engines; their thrust falls with speed. 0 = jet engines.</summary>
    public float Shaft { get; set; }

    /// <summary>Greatest lift coefficient of the wing.</summary>
    public float Lift { get; set; } = 1.5f;

    /// <summary>Drag coefficient without lift, the rise beyond the speed of sound, and the factor of the drag that lift causes.</summary>
    public float Drag { get; set; } = 0.021f;
    public float WaveDrag { get; set; } = 0.024f;
    public float Induced { get; set; } = 0.12f;

    /// <summary>Greatest load factor and roll rate in degrees per second.</summary>
    public float MaxG { get; set; } = 9;
    public float Roll { get; set; } = 220;

    /// <summary>Highest speed the airframe may reach near the ground, m/s.</summary>
    public float Limit { get; set; } = 405;
}

public sealed class WeaponDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public DamageType Damage { get; set; }
    public float Power { get; set; } = 10;
    public float Splash { get; set; }
    public float Range { get; set; } = 30;
    public float MinRange { get; set; }
    public float Reload { get; set; } = 1;
    public int Burst { get; set; } = 1;
    public float BurstDelay { get; set; } = 0.12f;
    public ProjectileKind Projectile { get; set; } = ProjectileKind.Bullet;
    public float Speed { get; set; } = 120;

    /// <summary>Landing error in metres at maximum range.</summary>
    public float Spread { get; set; }
    public bool HitsGround { get; set; } = true;
    public bool HitsAir { get; set; }
    public bool HitsSea { get; set; } = true;
    public bool HitsUnderwater { get; set; }
    public bool FireOnMove { get; set; } = true;

    /// <summary>Projectile kinds this weapon can shoot down.</summary>
    public ProjectileKind[] Intercepts { get; set; } = [];
    public float InterceptChance { get; set; } = 0.6f;

    /// <summary>Seconds that victims are switched off (electronic weapons).</summary>
    public float Disable { get; set; }

    /// <summary>Leaves a burning or radioactive area for this many seconds.</summary>
    public float HazardSeconds { get; set; }
    public float HazardDamage { get; set; }

    /// <summary>One direct hit destroys units with this armour, however strong they are.</summary>
    public ArmorClass[] Destroys { get; set; } = [];

    /// <summary>How hard this projectile is to shoot down (0 easy, 1 impossible).</summary>
    public float Evasion { get; set; }

    /// <summary>Only reaches its full range while a radar station of the same side works.</summary>
    public bool NeedsRadar { get; set; }

    /// <summary>Depth of the hole it leaves in open ground.</summary>
    public float Crater { get; set; }
    public string Effect { get; set; } = "";
    public string Sound { get; set; } = "";

    /// <summary>Entry of data/flights that says how it looks in the air: model, flame, smoke. Empty = the usual one for its kind.</summary>
    public string Flight { get; set; } = "";

    // ---- how it flies; 0 = the usual value for its kind (see ProjectileSystem) ----

    /// <summary>Kilograms of one round. Aircraft become heavier and slower with it.</summary>
    public float Mass { get; set; }

    /// <summary>Air drag in 1/m: it loses drag · speed² every second.</summary>
    public float Drag { get; set; }

    /// <summary>Sharpest turn in multiples of g. A bomb with a value above 0 steers itself to its target.</summary>
    public float Turn { get; set; }

    /// <summary>Acceleration of the engine in m/s², until the greatest speed is reached.</summary>
    public float Thrust { get; set; }

    /// <summary>Elevation of the barrel or launcher in degrees. The charge is chosen to fit the distance.</summary>
    public float Elevation { get; set; }

    /// <summary>Metres from its target at which it goes off.</summary>
    public float Fuse { get; set; }

    /// <summary>Metres that a bomb with wings glides for every metre of height at its best speed.</summary>
    public float Glide { get; set; }

    /// <summary>Drills into the ground or through concrete before it explodes: seconds of delay.</summary>
    public float Delay { get; set; }

    /// <summary>Metres above ground or water that a cruise missile keeps.</summary>
    public float Height { get; set; } = 28;

    /// <summary>One direct hit is enough for this target.</summary>
    public bool Ends(EntityDef t) => Destroys.Length > 0 && !t.IsBuilding && System.Array.IndexOf(Destroys, t.Armor) >= 0;
}

public sealed class MountDef
{
    public string Weapon { get; set; } = "";

    /// <summary>True when the weapon turns separately from the hull.</summary>
    public bool Turret { get; set; } = true;

    /// <summary>0 means unlimited. Aircraft and launchers use limited ammunition.</summary>
    public int Ammo { get; set; }

    /// <summary>Seconds to regain one round without returning to base (0 = needs a base).</summary>
    public float Regain { get; set; }

    /// <summary>Only fires when ordered to, never by itself (cruise and ballistic missiles).</summary>
    public bool StrikeOnly { get; set; }
}

public sealed class SuperWeaponDef
{
    /// <summary>The first missile of this silo.</summary>
    public string Strike { get; set; } = "";

    /// <summary>Stronger ones the player may choose once they are researched, the strongest first.</summary>
    public string[] Also { get; set; } = [];

    /// <summary>Seconds until an empty silo is full.</summary>
    public float ChargeSeconds { get; set; } = 240;

    public bool Fits(string strike) => Strike == strike || System.Array.IndexOf(Also, strike) >= 0;
}

public sealed class EntityDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public EntityKind Kind { get; set; }
    public Role Role { get; set; }
    public Section Section { get; set; } = Section.Offence;
    public RuleGroup Group { get; set; }

    /// <summary>File name in game/models without extension. Defaults to the id.</summary>
    public string Model { get; set; } = "";
    public float ModelScale { get; set; } = 1;

    public int Cost { get; set; }
    public float BuildTime { get; set; } = 5;
    public Role[] Requires { get; set; } = [];

    public float Health { get; set; } = 100;
    public ArmorClass Armor { get; set; }
    public float Vision { get; set; } = 40;
    public float Radius { get; set; } = 2;
    public float Height { get; set; } = 3;

    public MoveClass Move { get; set; }
    public float Speed { get; set; }
    public float TurnRate { get; set; } = 180;
    public float Acceleration { get; set; } = 12;
    public float Altitude { get; set; }

    /// <summary>Only aircraft with wings.</summary>
    public AirframeDef? Flight { get; set; }

    public MountDef[] Weapons { get; set; } = [];

    /// <summary>Strike types this vehicle or ship can carry out (see data/strikes). For aircraft it follows from the loads.</summary>
    public string[] Strikes { get; set; } = [];

    /// <summary>Aircraft: everything that fits under the wings or into the bomb bay, as strike id and number of rounds.</summary>
    public Dictionary<string, int> Loads { get; set; } = [];

    /// <summary>Chance that a guided missile misses this target.</summary>
    public float Evasion { get; set; }

    /// <summary>Seconds on the ground before an aircraft can fly again.</summary>
    public float RearmSeconds { get; set; } = 9;
    public bool Stealth { get; set; }
    public float DetectRange { get; set; }

    /// <summary>Range at which aircraft show up even without line of sight.</summary>
    public float RadarRange { get; set; }

    /// <summary>Shoots down guided missiles just before they hit, once in so many seconds. 0 = only after research.</summary>
    public float Protection { get; set; }

    /// <summary>Radius in which hostile guided weapons lose accuracy.</summary>
    public float JamRange { get; set; }

    public bool CanCapture { get; set; }
    public bool CanBuild { get; set; }
    public bool CanRepair { get; set; }
    public int Carry { get; set; }
    public int Seats { get; set; }
    public bool SeatsShoot { get; set; }
    public bool Expendable { get; set; }

    /// <summary>Stands an aircraft takes on an air base. Large bombers need two next to each other.</summary>
    public int Stands { get; set; } = 1;

    // ---- buildings ----
    public int SizeX { get; set; }
    public int SizeY { get; set; }
    public int Power { get; set; }

    /// <summary>Roles of the units this building can make.</summary>
    public Role[] Produces { get; set; } = [];
    public int AircraftSlots { get; set; }
    public bool DropOff { get; set; }
    public float Income { get; set; }
    public float IntelPerMinute { get; set; }
    public float RepairAura { get; set; }
    public int Limit { get; set; }
    public SuperWeaponDef? Super { get; set; }
    public int Population { get; set; }

    /// <summary>Units can drive under or over it.</summary>
    public bool Open { get; set; }

    /// <summary>Falls into ruins that any construction rig can rebuild.</summary>
    public bool Rebuildable { get; set; }

    /// <summary>Destroying it leaves radioactive ground for this many seconds.</summary>
    public float Fallout { get; set; }

    public bool IsBuilding => Kind is EntityKind.Building or EntityKind.Defence;
    public bool IsAir => Kind is EntityKind.Jet or EntityKind.Helicopter or EntityKind.Drone;
    public bool IsNaval => Kind is EntityKind.Ship or EntityKind.Submarine;

    /// <summary>Flies from a runway and must return to rearm.</summary>
    public bool NeedsAirbase => Move == MoveClass.Jet;
}

public enum StrikeMethod
{
    Aircraft,
    Launcher,
    Silo,
}

public enum StrikePattern
{
    /// <summary>The whole load on one target.</summary>
    Point,

    /// <summary>One bomb after the other along a line.</summary>
    Line,

    /// <summary>Warheads that need no exact target.</summary>
    Area,

    /// <summary>Every bomb takes its own target inside the circle.</summary>
    Spread,
}

public sealed class StrikeDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string BestAgainst { get; set; } = "";

    /// <summary>Short name for narrow buttons; empty = the full name.</summary>
    public string Short { get; set; } = "";
    public string Label => Short != "" ? Short : Name;
    public StrikeMethod Method { get; set; }
    public StrikePattern Pattern { get; set; }
    public RuleGroup Group { get; set; }
    public string Weapon { get; set; } = "";

    /// <summary>Rounds of one silo or launcher. Aircraft carry what their own list of loads says.</summary>
    public int Rounds { get; set; } = 2;
    public float Radius { get; set; } = 10;

    /// <summary>Greatest distance between two bombs of a row, in metres.</summary>
    public float Spacing { get; set; } = 16;

    /// <summary>Everyone on the map gets a warning when it is launched.</summary>
    public bool Alarm { get; set; }

    /// <summary>Price of one round.</summary>
    public int Cost { get; set; }

    /// <summary>Silos: share of the missiles in stock that one launch takes. 1 = everything.</summary>
    public float Charge { get; set; } = 1;

    /// <summary>Seconds before the same strike can be ordered again.</summary>
    public float Cooldown { get; set; }
}

public enum OperationTarget
{
    None,
    Point,
    Line,
}

public enum OperationEffect
{
    Reveal,

    /// <summary>Shows every enemy on the whole map for some seconds.</summary>
    Discover,
    StealMoney,
    StealPlans,
    Blackout,
    JamRadar,
    DisableArea,
    Paradrop,
    Barrage,
    AirRaid,
    DroneSwarm,
    RepairAll,
    Fortify,
    Conscript,
    WarBonds,
    TransitDeal,
    ForeignAid,
    CounterIntel,
    Smoke,
    Sabotage,
    SatelliteJam,
    Overdrive,

    /// <summary>Lightning over an area.</summary>
    Storm,

    /// <summary>Makes enemy crews change sides.</summary>
    Convert,
}

public sealed class OperationDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Section Section { get; set; }
    public OperationTarget Target { get; set; }
    public OperationEffect Effect { get; set; }
    public RuleGroup Group { get; set; }
    public int Cost { get; set; }
    public float Cooldown { get; set; } = 120;
    public int Rank { get; set; } = 1;
    public Role[] Requires { get; set; } = [];
    public float Radius { get; set; } = 30;
    public float Seconds { get; set; } = 20;
    public float Amount { get; set; }
    public string Payload { get; set; } = "";

    /// <summary>Only countries that list it as their special operation can use it.</summary>
    public bool Special { get; set; }
}

/// <summary>Named bundle of percentage bonuses, e.g. "tank.cost": -0.1.</summary>
public class BonusDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Dictionary<string, float> Bonuses { get; set; } = [];
}

/// <summary>A research project. Projects form a tree: some need others first, and many open new weapons.</summary>
public sealed class UpgradeDef : BonusDef
{
    public int Cost { get; set; } = 1000;
    public float Time { get; set; } = 30;
    public Section Section { get; set; } = Section.Offence;

    /// <summary>Row of the research tree: air, land, sea, missiles, defence, intelligence, economy or secret.</summary>
    public string Branch { get; set; } = "land";

    /// <summary>Column of the research tree, from 1.</summary>
    public int Tier { get; set; } = 1;

    /// <summary>Projects that must be finished before.</summary>
    public string[] Needs { get; set; } = [];

    /// <summary>Command rank that is needed.</summary>
    public int Rank { get; set; } = 1;

    /// <summary>Whose photograph it shows when it has none of its own.</summary>
    public string Photo { get; set; } = "";

    /// <summary>Ids of units, buildings, strikes and operations that only work after this project.</summary>
    public string[] Unlocks { get; set; } = [];
    public RuleGroup Group { get; set; }
}

public sealed class EconomyDef : BonusDef
{
    /// <summary>Money per second from world trade before modifiers.</summary>
    public float Trade { get; set; } = 6;

    /// <summary>How much trade depends on the contested route (0 none, 1 all).</summary>
    public float RouteDependence { get; set; } = 0.6f;

    /// <summary>Share of saved money earned per minute.</summary>
    public float InterestPerMinute { get; set; }

    /// <summary>Money per second that no blockade can stop.</summary>
    public float Domestic { get; set; }

    /// <summary>Share of a lost unit's price that is paid back.</summary>
    public float LossRefund { get; set; }

    /// <summary>Share of a destroyed enemy unit's price earned.</summary>
    public float Bounty { get; set; }
}

public sealed class IntelDef : BonusDef
{
    /// <summary>Intelligence points gained per minute with no buildings.</summary>
    public float Passive { get; set; } = 2;

    /// <summary>Operations that are cheaper and faster for this system.</summary>
    public string[] Favoured { get; set; } = [];
}

public sealed class DoctrineDef : BonusDef
{
    /// <summary>What the computer player likes to build, by role.</summary>
    public Dictionary<Role, float> Likes { get; set; } = [];
}

public sealed class LeaderDef
{
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public int Face { get; set; }
}

/// <summary>One unit that carries its own name in this country.</summary>
public sealed class SignatureDef
{
    public string Unit { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class CountryDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string People { get; set; } = "";
    public string Capital { get; set; } = "";
    public string Region { get; set; } = "";
    public string Biome { get; set; } = "temperate";
    public string Style { get; set; } = "western";
    public string Color { get; set; } = "#3f7fd0";
    public string Accent { get; set; } = "#ffffff";

    /// <summary>1 = tiny state, 5 = superpower. Smaller states get outside help.</summary>
    public int Power { get; set; } = 3;
    public LeaderDef Leader { get; set; } = new();
    public string Doctrine { get; set; } = "";
    public string Artillery { get; set; } = "";
    public string Intelligence { get; set; } = "";
    public string Economy { get; set; } = "";
    public string TradeRoute { get; set; } = "";
    public string Special { get; set; } = "";
    public SignatureDef Signature { get; set; } = new();
    public string Summary { get; set; } = "";

    /// <summary>Unit and building ids this country can build.</summary>
    public string[] Arsenal { get; set; } = [];
    public Dictionary<string, float> Bonuses { get; set; } = [];
    public string[] Cities { get; set; } = [];
    public bool Coastal { get; set; } = true;
}

public sealed class WeatherDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public float Vision { get; set; } = 1;
    public float GroundSpeed { get; set; } = 1;
    public float AirSpeed { get; set; } = 1;
    public float Accuracy { get; set; } = 1;
    public float SatelliteQuality { get; set; } = 1;
    public string[] Biomes { get; set; } = [];
}

public sealed class BiomeDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public float Hills { get; set; } = 6;
    public float Trees { get; set; } = 1;
    public float Rocks { get; set; } = 0.3f;
    public float GroundSpeed { get; set; } = 1;
    public string[] Layouts { get; set; } = ["river"];

    // look
    public string[] Ground { get; set; } = ["grass", "dirt", "rock", "sand"];
    public string TreeKind { get; set; } = "broadleaf";
    public string Tint { get; set; } = "#ffffff";

    /// <summary>How far the camera opens: green land swallows more light than sand or snow.</summary>
    public float Exposure { get; set; } = 1;
    public string WaterColor { get; set; } = "#1c5a78";
    public string MapColor { get; set; } = "#5a7a3a";

    /// <summary>Woods seen from far away.</summary>
    public string Wood { get; set; } = "#33481f";
    public FarmDef Farm { get; set; } = new();
}

/// <summary>What the fields around the cities of a landscape look like.</summary>
public sealed class FarmDef
{
    /// <summary>Metres along a field; 0 = nobody farms here.</summary>
    public float Size { get; set; }

    /// <summary>Round fields around a turning sprinkler, as in deserts.</summary>
    public bool Round { get; set; }

    /// <summary>Up to four colours of crops and ploughed earth.</summary>
    public string[] Colors { get; set; } = [];
}

public sealed class DifficultyDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public float ThinkSeconds { get; set; } = 1;
    public float IncomeBonus { get; set; } = 1;
    public float BuildSpeed { get; set; } = 1;
    public float AttackDelay { get; set; } = 240;
    public float AttackSize { get; set; } = 1;
    public int MaxHarvesters { get; set; } = 4;
    public int MaxFactories { get; set; } = 1;
    public float StrikeInterval { get; set; } = 120;
    public float Aggression { get; set; } = 0.5f;
    public bool UsesFocusFire { get; set; }
    public bool Retreats { get; set; }
    public bool UsesOperations { get; set; } = true;
    public bool Expands { get; set; } = true;
}

public sealed class BroadcastOption
{
    public string Text { get; set; } = "";
    public string Reply { get; set; } = "";
    public float Opinion { get; set; }
    public int Money { get; set; }
    public float Morale { get; set; }
    public float Intel { get; set; }
}

public sealed class BroadcastDef
{
    public string Id { get; set; } = "";

    /// <summary>civilian_losses, nuclear_used, blockade, city_taken, losing, winning, sanctions.</summary>
    public string Trigger { get; set; } = "";
    public string Show { get; set; } = "";
    public string Host { get; set; } = "";
    public string Question { get; set; } = "";
    public BroadcastOption[] Options { get; set; } = [];
}

public sealed class RulesDef
{
    public Dictionary<string, int> UnitCap { get; set; } =
        new()
        {
            ["small"] = 60,
            ["medium"] = 90,
            ["large"] = 130,
        };
    public float LowPowerProduction { get; set; } = 0.45f;
    public float SellRefund { get; set; } = 0.5f;
    public float ZoneCaptureSeconds { get; set; } = 14;
    public float RouteHeld { get; set; } = 1.35f;
    public float RouteNeutral { get; set; } = 0.75f;
    public float RouteBlocked { get; set; } = 0.15f;
    public float RouteDeal { get; set; } = 0.85f;
    public float CityTaxPerThousand { get; set; } = 0.55f;

    /// <summary>Extra money per second for every level of national power above two.</summary>
    public float IncomePerPower { get; set; } = 2;
    public float HarvestLoadSeconds { get; set; } = 3.5f;
    public float HarvestUnloadSeconds { get; set; } = 1.5f;
    public float ExperiencePerKillValue { get; set; } = 0.01f;
    public int[] RankThresholds { get; set; } = [0, 40, 110, 220, 380];
    public float[] VeterancyThresholds { get; set; } = [1.5f, 4f, 9f];
    public float VeterancyBonus { get; set; } = 0.15f;
    public float OpinionStart { get; set; } = 60;
    public float OpinionPerCivilian { get; set; } = 0.045f;
    public float OpinionPerCivilianBuilding { get; set; } = 0.7f;
    public float OpinionNuclear { get; set; } = 22;
    public float OpinionRecoveryPerMinute { get; set; } = 1.6f;

    /// <summary>Names of the command ranks, lowest first.</summary>
    public string[] RankNames { get; set; } = ["Colonel", "Brigadier", "Major General", "Lieutenant General", "Marshal"];

    /// <summary>Experience for every dollar of a finished building.</summary>
    public float ExperiencePerBuildValue { get; set; } = 0.005f;
    public float ExperiencePerResearch { get; set; } = 12;
    public float ExperiencePerZone { get; set; } = 18;
    public float ExperiencePerConvoy { get; set; } = 4;

    /// <summary>Below this share of the needed electricity, defences, radars and silos switch off.</summary>
    public float BlackoutShare { get; set; } = 0.75f;

    /// <summary>Seconds between two trade convoys, and the part of world trade they carry.</summary>
    public float ConvoySeconds { get; set; } = 75;
    public float ConvoyShare { get; set; } = 0.5f;
    public int ConvoyTrucks { get; set; } = 3;

    /// <summary>Part of a destroyed convoy's goods that the attacker keeps.</summary>
    public float ConvoyLoot { get; set; } = 0.5f;

    /// <summary>A stealth aircraft is noticed after flying this many metres close above enemy forces: one attack run is safe, circling is not.</summary>
    public float StealthMetres { get; set; } = 650;

    /// <summary>How close is close, in metres.</summary>
    public float StealthDistance { get; set; } = 62;

    /// <summary>Share of its health a building gets back every second while a vehicle repairs it. Every further vehicle adds half as much.</summary>
    public float RepairPerSecond { get; set; } = 0.005f;

    /// <summary>Seconds a noticed aircraft can be seen and attacked like any other.</summary>
    public float NoticedSeconds { get; set; } = 12;

    /// <summary>Reach of interceptors and long-range air defence without a working radar station.</summary>
    public float RangeWithoutRadar { get; set; } = 0.5f;

    /// <summary>Seconds an oil well burns after a hit before it can be used again.</summary>
    public float WellFireSeconds { get; set; } = 75;
    public Dictionary<DamageType, Dictionary<ArmorClass, float>> DamageTable { get; set; } = [];
}
