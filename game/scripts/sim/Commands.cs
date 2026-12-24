using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

public enum CommandKind
{
    Move,
    AttackMove,
    Attack,
    AttackGround,
    Stop,
    Hold,
    Harvest,
    Place,
    AssistBuild,
    Repair,
    Capture,
    Enter,
    Unload,
    Train,
    CancelTrain,
    Rally,
    Sell,
    Research,
    Operation,
    Strike,
    ReturnToBase,
    Scatter,
    Answer,
    Surrender,
    Guard,
    CancelResearch,

    /// <summary>Protects the circle around Pos with a radius of Number metres. Target: an existing area that gets these units, another place or size.</summary>
    Secure,

    /// <summary>Gives up the secured area Target.</summary>
    Release,
}

/// <summary>
/// Every action in the game, whether it comes from the mouse or from the computer opponent,
/// is one of these. That keeps both sides under exactly the same rules.
/// </summary>
public sealed record Command(CommandKind Kind, int Player)
{
    public int[] Units { get; init; } = [];
    public Vector2 Pos { get; init; }
    public Vector2 Pos2 { get; init; }
    public int Target { get; init; }
    public string Id { get; init; } = "";
    public float Angle { get; init; }
    public int Number { get; init; }
    public bool Queue { get; init; }
}

public sealed class CommandSystem(World w)
{
    public void Execute(Command c)
    {
        var p = w.Players[c.Player];
        if (p.Defeated)
            return;
        if (Moves(c.Kind))
            ForUnits(c, w.Guards.Leave);
        switch (c.Kind)
        {
            case CommandKind.Move or CommandKind.AttackMove:
                GroupMove(c);
                break;
            case CommandKind.Attack:
                ForUnits(c, e =>
                {
                    if (w.Get(c.Target) is { } t && t.Id != e.Id)
                        Give(e, new Order(OrderKind.Attack, t.Pos, t.Id), c.Queue);
                });
                break;
            case CommandKind.AttackGround:
                ForUnits(c, e =>
                {
                    if (e.Armed)
                        Give(e, new Order(OrderKind.AttackGround, c.Pos), c.Queue);
                });
                break;
            case CommandKind.Guard:
                ForUnits(c, e => Give(e, new Order(OrderKind.Guard, c.Pos, c.Target), c.Queue));
                break;
            case CommandKind.Stop:
                ForUnits(c, e =>
                {
                    e.Queue.Clear();
                    e.Target = 0;
                    Give(e, Order.Idle, false);
                });
                break;
            case CommandKind.Hold:
                ForUnits(c, e => Give(e, new Order(OrderKind.Hold, e.Pos), false));
                break;
            case CommandKind.Harvest:
                ForUnits(c, e =>
                {
                    if (e.Harvest != null)
                    {
                        e.Harvest.FieldId = c.Target;
                        e.Harvest.Phase = HarvestPhase.ToField;
                        Give(e, new Order(OrderKind.Harvest), false);
                    }
                });
                break;
            case CommandKind.Place:
                w.Production.Place(p, c);
                break;
            case CommandKind.AssistBuild:
                ForUnits(c, e =>
                {
                    if (e.Def.CanBuild)
                        Give(e, new Order(OrderKind.Build, default, c.Target), c.Queue);
                });
                break;
            case CommandKind.Repair:
                ForUnits(c, e =>
                {
                    if (e.Def.CanRepair)
                        Give(e, new Order(OrderKind.Repair, default, c.Target), c.Queue);
                });
                break;
            case CommandKind.Capture:
                ForUnits(c, e =>
                {
                    if (e.Def.CanCapture)
                        Give(e, new Order(OrderKind.Capture, default, c.Target), c.Queue);
                });
                break;
            case CommandKind.Enter:
                ForUnits(c, e =>
                {
                    if (e.Def.Kind == EntityKind.Infantry)
                        Give(e, new Order(OrderKind.Enter, default, c.Target), c.Queue);
                });
                break;
            case CommandKind.Unload:
                ForUnits(c, w.Orders.Unload);
                break;
            case CommandKind.Train:
                w.Production.Train(p, c.Id, c.Target);
                break;
            case CommandKind.CancelTrain:
                w.Production.Cancel(p, c.Target, c.Number);
                break;
            case CommandKind.Rally:
                ForUnits(c, e =>
                {
                    if (e.Factory != null)
                        e.Factory.Rally = c.Pos;
                });
                break;
            case CommandKind.Sell:
                ForUnits(c, w.Production.Sell);
                break;
            case CommandKind.Research:
                w.Production.Research(p, c.Id);
                break;
            case CommandKind.CancelResearch:
                w.Production.CancelResearch(p, c.Id);
                break;
            case CommandKind.Operation:
                w.Strategic.RunOperation(p, c.Id, c.Pos, c.Pos2);
                break;
            case CommandKind.Strike:
                w.Strategic.LaunchStrike(p, c.Id, c.Units, c.Pos, c.Pos2, c.Target);
                break;
            case CommandKind.ReturnToBase:
                ForUnits(c, e =>
                {
                    if (e.Air != null)
                        Give(e, new Order(OrderKind.ReturnToBase), false);
                });
                break;
            case CommandKind.Scatter:
                ForUnits(c, e =>
                {
                    if (!e.Def.IsBuilding && !e.Def.NeedsAirbase)
                        Give(e, new Order(OrderKind.Move, w.Map.Clamp(e.Pos + w.Rng.InCircle(16))), false);
                });
                break;
            case CommandKind.Secure:
                w.Guards.Secure(c.Player, c.Target, c.Units, c.Pos, c.Number);
                break;
            case CommandKind.Release:
                w.Guards.Release(c.Player, c.Target);
                break;
            case CommandKind.Answer:
                w.Politics.Answer(p, c.Number);
                break;
            case CommandKind.Surrender:
                w.Defeat(p);
                break;
        }
    }

    /// <summary>Orders that take a unit away from the area it secures.</summary>
    private static bool Moves(CommandKind k) =>
        k
            is CommandKind.Move
                or CommandKind.AttackMove
                or CommandKind.Attack
                or CommandKind.AttackGround
                or CommandKind.Guard
                or CommandKind.Stop
                or CommandKind.Hold
                or CommandKind.Harvest
                or CommandKind.AssistBuild
                or CommandKind.Repair
                or CommandKind.Capture
                or CommandKind.Enter
                or CommandKind.ReturnToBase
                or CommandKind.Scatter;

    private void ForUnits(Command c, Action<Entity> act)
    {
        foreach (int id in c.Units)
            if (w.Get(id) is { } e && e.Owner == c.Player && !e.Contained && e.Convoy == null)
                act(e);
    }

    public void Give(Entity e, Order o, bool queue)
    {
        if (e.Def.IsBuilding && o.Kind is not (OrderKind.Attack or OrderKind.AttackGround or OrderKind.Idle))
            return;
        if (queue && e.Order.Kind != OrderKind.Idle)
        {
            e.Queue.Enqueue(o);
            return;
        }
        if (!queue)
            e.Queue.Clear();
        w.Orders.Begin(e, o);
    }

    /// <summary>Spreads a group over a block formation with armour in front and artillery behind.</summary>
    private void GroupMove(Command c)
    {
        var units = new List<Entity>();
        ForUnits(c, e =>
        {
            if (!e.Def.IsBuilding)
                units.Add(e);
        });
        if (units.Count == 0)
            return;
        var kind = c.Kind == CommandKind.AttackMove ? OrderKind.AttackMove : OrderKind.Move;

        foreach (var jet in units.Where(u => u.Air != null))
            Give(jet, new Order(kind == OrderKind.AttackMove ? OrderKind.AttackMove : OrderKind.Move, c.Pos), c.Queue);
        units.RemoveAll(u => u.Air != null);
        if (units.Count == 0)
            return;
        if (units.Count == 1)
        {
            Give(units[0], new Order(kind, w.Map.Clamp(c.Pos)), c.Queue);
            return;
        }

        // whoever expects a fight on the way arrives together: nobody drives much faster than the slowest vehicle
        float pace =
            kind == OrderKind.AttackMove
                ? units.Where(u => u.Def.Kind != EntityKind.Infantry && !u.Def.IsAir).Select(u => u.Def.Speed * u.SpeedMul * 1.12f).DefaultIfEmpty(0).Min()
                : 0;
        Vector2 mean = Vector2.Zero;
        foreach (var u in units)
            mean += u.Pos;
        mean /= units.Count;
        Vector2 dir = Geo.Normalize(c.Pos - mean);
        if (dir == Vector2.Zero)
            dir = new Vector2(1, 0);
        Vector2 side = new(-dir.Y, dir.X);

        var ordered = units.OrderBy(u => RowOf(u.Def)).ThenBy(u => Vector2.Dot(u.Pos - mean, side)).ToList();
        int columns = Math.Max(2, (int)MathF.Ceiling(MathF.Sqrt(units.Count) * 1.25f));
        float back = 0;
        for (int i = 0; i < ordered.Count; i += columns)
        {
            var row = ordered.Skip(i).Take(columns).OrderBy(u => Vector2.Dot(u.Pos - mean, side)).ToList();
            float gap = row.Max(u => u.Def.Radius) * 2.3f + 0.8f;
            for (int k = 0; k < row.Count; k++)
            {
                Vector2 slot = c.Pos + side * ((k - (row.Count - 1) / 2f) * gap) - dir * back;
                Give(row[k], new Order(kind, w.Map.Clamp(slot), 0, units.Count >= 4 ? "group" : "", c.Pos, pace), c.Queue);
            }
            back += gap;
        }
    }

    private static int RowOf(EntityDef d) =>
        d.Role switch
        {
            Role.HeavyTank => 0,
            Role.Tank => 1,
            Role.Ifv or Role.Scout => 2,
            Role.AntiAir => 4,
            Role.Artillery or Role.RocketArtillery or Role.MissileLauncher or Role.Sam or Role.Electronic => 6,
            _ => d.Kind == EntityKind.Infantry ? 3 : 5,
        };
}
