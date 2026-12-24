using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Meridian.Sim;

namespace Meridian.Ai;

/// <summary>Creates a match with its computer opponents.</summary>
public static class Match
{
    public static World Create(GameData data, MatchSettings settings)
    {
        var world = new World(data, settings);
        foreach (var p in world.Fighters)
            if (p.IsComputer)
                world.Brains.Add(new ComputerPlayer(world, p));
        return world;
    }
}

/// <summary>
/// The computer opponent. It only knows what its own units, radars and agents have seen, and it gives
/// the same commands a human player gives. Four planners share the work:
/// base (buildings), army (training), battle (fighting on land and sea) and strikes (air, missiles, operations).
/// </summary>
public sealed class ComputerPlayer : IBrain
{
    public readonly World W;
    public readonly Player Me;
    public readonly DifficultyDef Level;
    public readonly Rng Rng;
    public readonly BasePlanner Base;
    public readonly ArmyPlanner Army;
    public readonly BattlePlanner Battle;
    public readonly StrikePlanner Strikes;
    private int _nextThink;

    // the situation, refreshed before every decision
    public readonly List<Entity> Mine = [],
        Buildings = [],
        Fighters = [],
        Jets = [],
        Ships = [],
        Builders = [],
        Haulers = [],
        Seen = [];
    public Player Foe = null!;
    public Vector2 FoeBase;
    public float Minutes => W.Time / 60;

    /// <summary>How far apart the two bases are.</summary>
    public float Apart => MathF.Max(600, Vector2.Distance(Me.Home, FoeBase));

    /// <summary>0 = ships are useless here, 1 = they can fire on the enemy base from the sea.</summary>
    public float SeaValue { get; private set; }
    private Vector2 _seaFor = new(-1);

    public ComputerPlayer(World w, Player me)
    {
        W = w;
        Me = me;
        Level = me.Difficulty ?? new DifficultyDef();
        Rng = new Rng(w.Settings.Seed * 17 + me.Id * 131 + 5);
        Base = new BasePlanner(this);
        Army = new ArmyPlanner(this);
        Battle = new BattlePlanner(this);
        Strikes = new StrikePlanner(this);
        _nextThink = 5 + me.Id * 3;
    }

    public void Step()
    {
        if (Me.Defeated || W.Over || W.Tick < _nextThink)
            return;
        _nextThink = W.Tick + Math.Max(4, (int)(Level.ThinkSeconds * World.TicksPerSecond));
        Look();
        Base.Think();
        Strikes.Think();
        Army.Think();
        Battle.Think();
    }

    public void Order(Command c) => W.Commands.Enqueue(c);

    public static float Worth(Entity e) => e.Def.Cost * (0.25f + 0.75f * e.HealthShare);

    /// <summary>Money that may be spent on something of this price while keeping a reserve.</summary>
    public bool CanSpend(float cost, float reserve = 0) => Me.Money >= cost + reserve;

    private void Look()
    {
        foreach (var l in new[] { Mine, Buildings, Fighters, Jets, Ships, Builders, Haulers, Seen })
            l.Clear();
        foreach (var e in W.Entities)
        {
            if (!e.Alive)
                continue;
            if (e.Owner == Me.Id)
            {
                Mine.Add(e);
                if (e.Def.IsBuilding)
                    Buildings.Add(e);
                else if (e.Def.CanBuild)
                    Builders.Add(e);
                else if (e.Harvest != null)
                    Haulers.Add(e);
                else if (e.Air != null)
                    Jets.Add(e);
                else if (e.Def.IsNaval)
                    Ships.Add(e);
                else if (e.Armed && !e.Def.Expendable && e.Convoy == null)
                    Fighters.Add(e);
            }
            else if (W.Hostile(Me.Id, e.Owner) && W.Vision.CanSee(Me.Id, e))
                Seen.Add(e);
        }
        Player? best = null;
        float dist = float.MaxValue;
        foreach (var p in W.Fighters)
        {
            if (p.Defeated || p.Team == Me.Team)
                continue;
            float d = Vector2.Distance(p.Home, Me.Home) + (p == Foe ? -200 : 0);
            if (d < dist)
            {
                dist = d;
                best = p;
            }
        }
        Foe = best ?? Me;
        FoeBase = Foe.Home;
        if (_seaFor == FoeBase)
            return;
        _seaFor = FoeBase;
        int near = W.Map.HasSea ? W.Map.NearestPassable(FoeBase, MoveClass.Ship, 150) : -1;
        SeaValue = near < 0 ? 0 : Math.Clamp((1050 - Vector2.Distance(W.Map.Center(near), FoeBase)) / 450, 0.12f, 1);
    }

    public int Have(Role r, bool sites = true) => Buildings.Count(b => b.Def.Role == r && (sites || b.Site == null));

    /// <summary>Buildings of the main opponent that are known to this player.</summary>
    public IEnumerable<(int Id, Ghost G, EntityDef Def)> KnownBuildings() =>
        Me.Known.Where(k => !W.Players[k.Value.Owner].Defeated).Select(k => (k.Key, k.Value, W.Data.Entities[k.Value.Def]));

    public static Vector2 Center(List<Entity> group)
    {
        Vector2 sum = Vector2.Zero;
        foreach (var e in group)
            sum += e.Pos;
        return group.Count == 0 ? sum : sum / group.Count;
    }

    public static int[] Ids(IEnumerable<Entity> units) => units.Select(u => u.Id).ToArray();
}
