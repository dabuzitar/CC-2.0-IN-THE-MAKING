using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>A building the player has seen before but cannot see right now.</summary>
public readonly record struct Ghost(string Def, int Owner, Vector2 Pos, float Facing, int Tick);

/// <summary>Money per minute by source, plus the reason why trade is below its potential.</summary>
public sealed class IncomeReport
{
    public float Materials,
        Oil,
        Cities,
        Trade,
        Domestic,
        Interest,
        Aid;

    /// <summary>What trade would bring with the route open and good relations.</summary>
    public float TradePotential;
    public string TradeProblem = "";
    public string TradeAdvice = "";

    /// <summary>Goods on the road at the moment.</summary>
    public float OnTheRoad;
    public float Total => Materials + Oil + Cities + Trade + Domestic + Interest + Aid;
    public float TradeLoss => MathF.Max(0, TradePotential - Trade);
}

public sealed class MatchStats
{
    public int UnitsBuilt,
        UnitsLost,
        UnitsKilled,
        BuildingsBuilt,
        BuildingsLost,
        BuildingsKilled,
        CiviliansHarmed,
        StrikesFlown,
        MissilesLaunched,
        MissilesStopped;
    public float MoneyEarned,
        MoneySpent;
}

public sealed class Player
{
    public int Id;
    public string Name = "";
    public CountryDef Country = null!;
    public bool IsNeutral,
        IsComputer;
    public int Team;
    public DifficultyDef? Difficulty;

    public float Money;
    public bool Defeated;
    public int DefeatedTick;
    public int PowerMade,
        PowerUsed;

    /// <summary>Not enough electricity: everything works more slowly.</summary>
    public bool LowPower => PowerUsed > PowerMade;

    /// <summary>1 = everything is supplied.</summary>
    public float PowerShare => PowerUsed <= 0 ? 1 : MathF.Min(1, PowerMade / (float)PowerUsed);

    /// <summary>So little electricity that defences, radars and silos are switched off.</summary>
    public bool Blackout;
    public int PowerWarnedTick = -9999;

    public float Opinion = 60;
    public float Morale = 1;
    public float Experience;
    public int Rank = 1;

    public byte[] Fog = [];
    public float[] Intel = [];
    public readonly Dictionary<int, Ghost> Known = [];

    /// <summary>Where enemy units were last seen.</summary>
    public readonly Dictionary<int, Ghost> Contacts = [];
    public readonly HashSet<string> Arsenal = [];
    public readonly HashSet<string> Upgrades = [];
    public readonly Dictionary<string, int> OperationReadyAt = [];
    public readonly Dictionary<string, int> StrikeReadyAt = [];
    public int NextConvoy;
    public readonly IncomeReport Income = new();
    public readonly MatchStats Stats = new();

    /// <summary>The project that is running, how far it is and what was paid for it.</summary>
    public string? Researching;
    public float ResearchProgress;
    public int ResearchPaid;

    /// <summary>Projects that follow, in this order. Each one is paid when it starts.</summary>
    public readonly List<string> ResearchList = [];

    public int DealUntil,
        RadarJammedUntil,
        GridDownUntil,
        ScanUntil,
        SatelliteJamUntil,
        CounterIntelUntil,
        OverdriveUntil;
    public Vector2 Home;
    public Vector2 LastAlarmPos;
    public int LastAlarmTick = -9999;

    // answers waiting for the player
    public BroadcastDef? OpenBroadcast;
    public int BroadcastDeadline;

    private readonly Dictionary<string, float> _bonuses = [];
    private readonly Dictionary<(string, string), float> _cache = [];

    public DoctrineDef Doctrine = new();
    public BonusDef Artillery = new();
    public IntelDef IntelSystem = new();
    public EconomyDef Economy = new();

    public void Setup(GameData data, CountryDef country)
    {
        Country = country;
        Name = country.Name;
        Doctrine = data.Doctrines.GetValueOrDefault(country.Doctrine) ?? new();
        Artillery = data.Artilleries.GetValueOrDefault(country.Artillery) ?? new();
        IntelSystem = data.IntelSystems.GetValueOrDefault(country.Intelligence) ?? new();
        Economy = data.Economies.GetValueOrDefault(country.Economy) ?? new();
        foreach (var set in new[] { Doctrine.Bonuses, Artillery.Bonuses, IntelSystem.Bonuses, Economy.Bonuses, country.Bonuses })
            AddBonuses(set);
        foreach (string id in country.Arsenal)
            Arsenal.Add(id);
    }

    public void AddBonuses(Dictionary<string, float> set)
    {
        foreach (var (key, value) in set)
            _bonuses[key] = _bonuses.GetValueOrDefault(key) + value;
        _cache.Clear();
    }

    /// <summary>Multiplier for a whole system, e.g. "economy.oil" or "operations.cost".</summary>
    public float Bonus(string key) => MathF.Max(0.2f, 1 + _bonuses.GetValueOrDefault(key));

    /// <summary>Multiplier for one unit figure, combining every group the unit belongs to.</summary>
    public float Bonus(EntityDef def, string stat)
    {
        if (_cache.TryGetValue((def.Id, stat), out float cached))
            return cached;
        float sum = 0;
        foreach (string group in GroupsOf(def))
            sum += _bonuses.GetValueOrDefault(group + "." + stat);
        return _cache[(def.Id, stat)] = MathF.Max(0.25f, 1 + sum);
    }

    private static IEnumerable<string> GroupsOf(EntityDef d)
    {
        yield return "all";
        yield return d.Id;
        yield return d.Kind.ToString().ToLowerInvariant();
        string role = d.Role.ToString();
        yield return char.ToLowerInvariant(role[0]) + role[1..];
        if (d.IsAir)
            yield return "air";
        if (d.IsNaval)
            yield return "navy";
        switch (d.Role)
        {
            case Role.Tank or Role.HeavyTank:
                yield return "armour";
                break;
            case Role.Artillery or Role.RocketArtillery or Role.MissileLauncher:
                yield return "guns";
                break;
            case Role.AntiAir or Role.Sam or Role.SamSite or Role.AntiAirInfantry or Role.InterceptorSite:
                yield return "airDefence";
                break;
            case Role.Scout or Role.Ifv:
                yield return "light";
                break;
        }
    }

    public int CostOf(EntityDef d) => (int)(d.Cost * Bonus(d, "cost") * (Opinion < 25 ? 1.15f : 1) / 5) * 5;

    public float BuildTimeOf(EntityDef d) => d.BuildTime * Bonus(d, "buildTime") / (Difficulty?.BuildSpeed ?? 1);

    public string NameOf(EntityDef d) => Country.Signature.Unit == d.Id ? Country.Signature.Name : d.Name;

    public bool Has(string upgrade) => Upgrades.Contains(upgrade);

    /// <summary>True when no research project is missing for this unit, building, strike or operation.</summary>
    public bool Knows(GameData data, string id) => !data.LockedBy.TryGetValue(id, out var u) || Upgrades.Contains(u.Id);

    public void Earn(float amount, bool count = true)
    {
        Money += amount;
        if (count)
            Stats.MoneyEarned += amount;
    }

    public bool Pay(float amount)
    {
        if (Money < amount)
            return false;
        Money -= amount;
        Stats.MoneySpent += amount;
        return true;
    }

    /// <summary>Intelligence level 0-4 on another player. See <see cref="VisionSystem"/>.</summary>
    public int IntelLevel(int other) =>
        other >= Intel.Length
            ? 0
            : Intel[other] switch
            {
                >= 85 => 4,
                >= 60 => 3,
                >= 35 => 2,
                >= 12 => 1,
                _ => 0,
            };
}
