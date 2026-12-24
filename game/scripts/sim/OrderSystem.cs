using System;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Turns orders ("attack that", "build this") into movement goals and actions.</summary>
public sealed class OrderSystem(World w)
{
    private const float Leash = 80;

    public void Begin(Entity e, Order o)
    {
        bool arrived = e.Order.Kind is OrderKind.Move or OrderKind.AttackMove && !e.HasGoal;
        e.Order = o;
        e.CaptureProgress = 0;
        e.Target = o.Kind == OrderKind.Attack ? o.Target : 0;
        if (e.Air != null)
        {
            w.Air.OnOrder(e, o);
            return;
        }
        switch (o.Kind)
        {
            case OrderKind.Idle or OrderKind.Hold:
                if (!arrived || e.Def.Move != MoveClass.Wing) // a drone goes on circling around its goal
                    e.Anchor = e.Pos;
                w.Movement.Halt(e);
                break;
            case OrderKind.Move or OrderKind.AttackMove or OrderKind.Guard:
                e.Anchor = o.Pos;
                w.Movement.GoTo(e, o.Pos, 1.2f, o.Id == "group" ? o.Pos2 : null);
                break;
            case OrderKind.Harvest:
                if (e.Harvest is { FieldId: 0 })
                    e.Harvest.Phase = HarvestPhase.FindField;
                break;
            default:
                w.Movement.Halt(e);
                break;
        }
    }

    public void Next(Entity e) => Begin(e, e.Queue.Count > 0 ? e.Queue.Dequeue() : Order.Idle);

    public void Step()
    {
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Def.IsBuilding || e.Contained || e.Air != null)
                continue;
            if (w.Tick < e.DisabledUntil)
            {
                if (e.HasGoal)
                    e.Speed = 0;
                continue;
            }
            Think(e);
        }
    }

    private void Think(Entity e)
    {
        switch (e.Order.Kind)
        {
            case OrderKind.Idle:
                WhenIdle(e);
                break;
            case OrderKind.Move:
                if (!e.HasGoal)
                    Next(e);
                break;
            case OrderKind.AttackMove:
                Advance(e);
                break;
            case OrderKind.Attack:
                Chase(e);
                break;
            case OrderKind.AttackGround:
                Bombard(e);
                break;
            case OrderKind.Guard:
                Guard(e);
                break;
            case OrderKind.Secure:
                w.Guards.Stand(e);
                break;
            case OrderKind.Build:
                Build(e);
                break;
            case OrderKind.Repair:
                Repair(e);
                break;
            case OrderKind.Capture:
                Capture(e);
                break;
            case OrderKind.Enter:
                Enter(e);
                break;
        }
    }

    private void WhenIdle(Entity e)
    {
        if (e.Queue.Count > 0)
        {
            Next(e);
            return;
        }
        if (e.Harvest != null)
        {
            if ((w.Tick + e.Id) % 40 == 0)
                Begin(e, new Order(OrderKind.Harvest));
            return;
        }
        if (e.Def.CanBuild)
        {
            if ((w.Tick + e.Id) % 20 == 0)
                FindBuilderWork(e);
            return;
        }
        if (!e.Armed)
            return;

        // step out a little to meet an enemy, then come back
        if (w.Get(e.Target) is { } t)
        {
            if (
                e.GapTo(t) > w.Combat.RangeAgainst(e, t) * 0.95f
                && Vector2.Distance(t.Pos, e.Anchor) < Leash
                && Vector2.Distance(e.Pos, e.Anchor) < Leash * 0.7f
            )
            {
                if (!e.HasGoal || (w.Tick + e.Id) % 20 == 0)
                    w.Movement.GoTo(e, t.Pos, w.Combat.RangeAgainst(e, t) * 0.8f);
            }
            else if (e.HasGoal)
                w.Movement.Halt(e);
        }
        else if (!e.HasGoal && Vector2.Distance(e.Pos, e.Anchor) > 16 && e.Def.Move != MoveClass.Wing && (w.Tick + e.Id) % 20 == 0)
            w.Movement.GoTo(e, e.Anchor, 4);
    }

    private void FindBuilderWork(Entity e)
    {
        Entity? best = null;
        float bestDist = 260;
        foreach (var o in w.Entities)
        {
            if (!o.Alive || o.Owner != e.Owner || !o.Def.IsBuilding)
                continue;
            bool work = o.Site != null ? w.Tick - o.Site.LastWorkTick > 60 : o.HealthShare < 0.98f && w.Tick - o.LastHitTick > 120;
            if (!work)
                continue;
            float d = Vector2.Distance(o.Pos, e.Pos);
            if (d < bestDist)
            {
                bestDist = d;
                best = o;
            }
        }
        if (best != null)
            Begin(e, new Order(best.Site != null ? OrderKind.Build : OrderKind.Repair, default, best.Id));
    }

    private void Advance(Entity e)
    {
        if (w.Get(e.Target) is { } t)
        {
            float range = w.Combat.RangeAgainst(e, t);
            if (range > 0 && e.GapTo(t) <= range * 0.92f)
            {
                if (e.HasGoal)
                    w.Movement.Halt(e);
            }
            else if (range > 0 && (!e.HasGoal || (w.Tick + e.Id) % 20 == 0))
                w.Movement.GoTo(e, t.Pos, range * 0.8f);
            return;
        }
        if (e.HasGoal && Vector2.DistanceSquared(e.Goal, e.Order.Pos) < 4)
            return;
        // a circling drone stays over the place until it gets something else to do
        if (e.Def.Move == MoveClass.Wing && e.Queue.Count == 0)
            return;
        if (Vector2.Distance(e.Pos, e.Order.Pos) < 12)
        {
            Next(e);
            return;
        }
        if (!e.HasGoal || (w.Tick + e.Id) % 20 == 0)
        {
            if (!e.HasGoal && e.StuckTicks > 160)
            {
                Next(e);
                return;
            }
            w.Movement.GoTo(e, e.Order.Pos, 1.5f, e.Order.Id == "group" ? e.Order.Pos2 : null);
        }
    }

    private void Chase(Entity e)
    {
        var t = w.Get(e.Order.Target);
        if (t == null || (t.Contained && t.Owner != e.Owner) || (w.Hostile(e, t) && !w.Vision.CanSee(e.Owner, t) && !t.Def.IsBuilding))
        {
            Next(e);
            return;
        }
        e.Target = t.Id;
        float range = w.Combat.RangeAgainst(e, t);
        if (range <= 0)
        {
            Next(e);
            return;
        }
        float gap = e.GapTo(t),
            min = w.Combat.MinRangeOf(e);
        if (e.Def.Expendable)
        {
            w.Movement.GoTo(e, t.Pos, 0);
            return;
        }
        if (gap <= range * 0.95f && gap >= min)
        {
            if (e.HasGoal)
                w.Movement.Halt(e);
            return;
        }
        if (gap < min)
        {
            if (!e.HasGoal)
                w.Movement.GoTo(e, w.Map.Clamp(t.Pos + Geo.Normalize(e.Pos - t.Pos) * (min + 35)), 3);
            return;
        }
        if (!e.HasGoal || ((w.Tick + e.Id) % 12 == 0 && Vector2.DistanceSquared(e.Goal, t.Pos) > 16))
            w.Movement.GoTo(e, t.Pos, MathF.Max(1, range * 0.85f));
    }

    private void Bombard(Entity e)
    {
        if (e.Def.Expendable)
        {
            w.Movement.GoTo(e, e.Order.Pos, 0);
            return;
        }
        float range = w.Combat.LongestRange(e),
            dist = Vector2.Distance(e.Pos, e.Order.Pos),
            min = w.Combat.MinRangeOf(e);
        if (e.Order.Id != "")
        {
            // a planned strike: one launch with the named weapon, then done
            var s = e.Weapons.FirstOrDefault(x => x.Def.Id == e.Order.Id);
            if (s == null || (s.Cooldown > 0 && s.BurstLeft == 0))
            {
                Next(e);
                return;
            }
            range = w.Combat.RangeOf(e, s.Def);
            min = s.Def.MinRange;
        }
        if (dist < min)
        {
            if (!e.HasGoal)
                w.Movement.GoTo(e, w.Map.Clamp(e.Order.Pos + Geo.Normalize(e.Pos - e.Order.Pos) * (min + 30)), 3);
            return;
        }
        if (dist <= range * 0.96f)
        {
            if (e.HasGoal)
                w.Movement.Halt(e);
        }
        else if (!e.HasGoal)
            w.Movement.GoTo(e, e.Order.Pos, range * 0.9f);
        if (e.Weapons.All(s => !s.HasAmmo))
            Next(e);
    }

    private void Guard(Entity e)
    {
        if (w.Get(e.Order.Target) is { } friend)
            e.Anchor = friend.Pos;
        if (w.Get(e.Target) is { } t && Vector2.Distance(t.Pos, e.Anchor) < Leash * 1.3f)
        {
            float range = w.Combat.RangeAgainst(e, t);
            if (e.GapTo(t) <= range * 0.95f)
                w.Movement.Halt(e);
            else if (!e.HasGoal || (w.Tick + e.Id) % 20 == 0)
                w.Movement.GoTo(e, t.Pos, range * 0.8f);
        }
        else if (Vector2.Distance(e.Pos, e.Anchor) > 32 && (!e.HasGoal || (w.Tick + e.Id) % 30 == 0))
            w.Movement.GoTo(e, e.Anchor, 12);
    }

    private bool Reach(Entity e, Entity t, float gap)
    {
        // paths end in the middle of a cell, so a vehicle beside a wall can be up to one cell away from it
        float slack = t.Def.IsBuilding ? GameMap.Cell : 0;
        if (e.GapTo(t) - e.Def.Radius <= gap + slack)
        {
            if (e.HasGoal)
                w.Movement.Halt(e);
            return true;
        }
        if (!e.HasGoal || (w.Tick + e.Id) % 40 == 0)
            w.Movement.GoTo(e, t.Pos, 0.5f);
        return false;
    }

    private void Build(Entity e)
    {
        var t = w.Get(e.Order.Target);
        if (t?.Site == null)
        {
            Next(e);
            return;
        }
        if (!Reach(e, t, t.Span != null ? 16 : 3))
        {
            if (e.StuckTicks > 200)
                Next(e);
            return;
        }
        w.Production.Work(t, e);
    }

    private void Repair(Entity e)
    {
        var t = w.Get(e.Order.Target);
        if (t == null || t.Site != null || t.HealthShare >= 1 || w.Hostile(e, t))
        {
            Next(e);
            return;
        }
        if (!Reach(e, t, 3))
        {
            if (e.StuckTicks > 200)
                Next(e);
            return;
        }
        float share = w.Data.Rules.RepairPerSecond * (t.RepairTick == w.Tick ? 0.5f : 1);
        t.RepairTick = w.Tick;
        t.Health = MathF.Min(t.MaxHealth, t.Health + t.MaxHealth * share * World.Dt);
    }

    private void Capture(Entity e)
    {
        var t = w.Get(e.Order.Target);
        if (t == null || !t.Def.IsBuilding || t.Owner == e.Owner || t.Site != null)
        {
            Next(e);
            return;
        }
        if (!Reach(e, t, 2))
        {
            if (e.StuckTicks > 200)
                Next(e);
            return;
        }
        e.CaptureProgress += World.Dt / (t.Owner == w.NeutralId ? 8f : 16f);
        t.CapturingBy = e.Owner;
        if (e.CaptureProgress < 1)
            return;
        w.Production.ChangeOwner(t, e.Owner);
        Next(e);
    }

    private void Enter(Entity e)
    {
        var t = w.Get(e.Order.Target);
        if (t?.Cargo == null || t.Cargo.Count >= t.Def.Seats || t.Site != null || (t.Owner != e.Owner && t.Owner != w.NeutralId))
        {
            Next(e);
            return;
        }
        if (!Reach(e, t, 2.5f))
        {
            if (e.StuckTicks > 200)
                Next(e);
            return;
        }
        if (t.Owner == w.NeutralId && t.Cargo.Any(id => w.Get(id) is { } g && g.Owner != e.Owner))
        {
            Next(e);
            return;
        }
        t.Cargo.Add(e.Id);
        e.ContainerId = t.Id;
        e.Queue.Clear();
        e.Order = Order.Idle;
        w.Movement.Halt(e);
    }

    public void Unload(Entity e)
    {
        if (e.Cargo == null || e.Cargo.Count == 0)
            return;
        int k = 0;
        foreach (int id in e.Cargo.ToArray())
        {
            if (w.Get(id) is not { } u)
            {
                e.Cargo.Remove(id);
                continue;
            }
            Vector2 around = e.Pos + Geo.Dir(e.Facing + MathF.PI + (k++ - 2) * 0.6f) * (e.Def.Radius + 3);
            Vector2 spot = w.Movement.FreeSpotNear(around, u.Def.Move, 0);
            if (e.Def.IsNaval && Vector2.Distance(spot, e.Pos) > 70)
                return; // too far from the shore
            u.ContainerId = 0;
            u.Pos = u.PrevPos = spot;
            u.Alt = u.PrevAlt = w.Map.SurfaceAt(spot);
            e.Cargo.Remove(id);
            Begin(u, Order.Idle);
        }
    }
}
