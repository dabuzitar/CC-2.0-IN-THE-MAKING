using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>A circle on the map that units protect together.</summary>
public sealed class SecuredArea
{
    public int Id,
        Owner;
    public Vector2 Pos;
    public float Radius;
    public readonly List<int> Units = [];

    /// <summary>Where every member stands while all is quiet.</summary>
    public readonly Dictionary<int, Vector2> Posts = [];

    /// <summary>Hostile units inside the circle or close to it, found at the last look.</summary>
    public readonly List<int> Intruders = [];

    /// <summary>When intruders were last seen.</summary>
    public int AlarmTick = -99999;

    /// <summary>When every jet last took off for this area, so that they take turns.</summary>
    public readonly Dictionary<int, int> Sorties = [];
}

/// <summary>
/// Units that secure an area: soldiers on the outer ring, tanks behind them, guns and air defence near the middle, jets in turns above.
/// Whoever comes in is attacked together; afterwards everyone goes back to his post.
/// </summary>
public sealed class GuardSystem(World w)
{
    public const float Smallest = 50,
        Largest = 450;
    private const int LookEvery = 5;
    private int _next = 1;
    public readonly List<SecuredArea> All = [];

    public SecuredArea? Get(int id) => id == 0 ? null : All.Find(a => a.Id == id);

    public SecuredArea? Of(Entity e) => Get(e.AreaId);

    /// <summary>A circle that suits this many units.</summary>
    public static float Suggested(int units) => Math.Clamp(70 + 17 * MathF.Sqrt(units), 90, 260);

    // ----- orders ---------------------------------------------------------

    /// <summary>Secures a new circle, or changes an existing one: more units, another place or another size.</summary>
    public SecuredArea? Secure(int owner, int area, IEnumerable<int> units, Vector2 pos, float radius)
    {
        var members = units.Select(w.Get).OfType<Entity>().Where(e => e.Owner == owner && Suitable(e)).ToList();
        var a = Get(area);
        if (a != null && a.Owner != owner)
            return null;
        if (a == null)
        {
            if (members.Count == 0)
                return null;
            All.Add(
                a = new SecuredArea
                {
                    Id = _next++,
                    Owner = owner,
                    Pos = w.Map.Clamp(pos, 20),
                }
            );
            a.Radius = Math.Clamp(radius > 0 ? radius : Suggested(members.Count), Smallest, Largest);
        }
        else if (radius > 0)
        {
            a.Pos = w.Map.Clamp(pos, 20);
            a.Radius = Math.Clamp(radius, Smallest, Largest);
        }
        foreach (var e in members)
        {
            Leave(e);
            e.AreaId = a.Id;
            a.Units.Add(e.Id);
            e.Queue.Clear();
            if (e.Air == null)
                e.Order = Order.Idle;
        }
        GivePosts(a);
        return a;
    }

    /// <summary>Gives up a circle. Everyone stays where he is.</summary>
    public void Release(int owner, int area)
    {
        if (Get(area) is not { } a || a.Owner != owner)
            return;
        foreach (int id in a.Units.ToArray())
            if (w.Get(id) is { } e)
                Dismiss(e);
        All.Remove(a);
    }

    /// <summary>A unit that gets another order no longer belongs to its area.</summary>
    public void Leave(Entity e)
    {
        if (Of(e) is { } a)
        {
            a.Units.Remove(e.Id);
            a.Posts.Remove(e.Id);
        }
        e.AreaId = 0;
    }

    private void Dismiss(Entity e)
    {
        Leave(e);
        if (e.Order.Kind == OrderKind.Secure || e.Air != null && e.Order.Kind == OrderKind.Guard)
            w.Orders.Begin(e, Order.Idle);
    }

    private static bool Suitable(Entity e) =>
        !e.Def.IsBuilding && e is { Harvest: null, Convoy: null } && !e.Def.Expendable && (e.Def.Speed > 0 || e.Air != null) && e.Def.Role != Role.Carrier;

    // ----- posts ----------------------------------------------------------

    /// <summary>Distance from the middle as a share of the radius.</summary>
    private static float RingOf(EntityDef d) =>
        d.Role switch
        {
            Role.Artillery or Role.RocketArtillery or Role.MissileLauncher or Role.Sam or Role.Electronic or Role.Builder or Role.Engineer => 0.24f,
            Role.AntiAir or Role.AntiAirInfantry => 0.45f,
            _ when d.Move == MoveClass.Hover => 0.58f,
            _ when d.Kind == EntityKind.Infantry => 0.92f,
            _ => 0.74f,
        };

    /// <summary>Those that leave their post to meet an intruder; guns and air defence reach far enough from where they stand.</summary>
    private static bool GoesOut(EntityDef d) => RingOf(d) > 0.5f;

    /// <summary>Spreads the members evenly over their rings, the first post of each ring facing the enemy.</summary>
    private void GivePosts(SecuredArea a)
    {
        a.Posts.Clear();
        float front = Geo.Angle(Front(a) - a.Pos);
        var units = a.Units.Select(w.Get).OfType<Entity>().Where(e => e.Air == null && e.Def.Move != MoveClass.Wing).ToList();
        foreach (var ring in units.GroupBy(e => (RingOf(e.Def), e.Def.IsNaval)))
        {
            int n = ring.Count();
            var free = new List<Vector2>();
            for (int i = 0; i < n; i++)
                free.Add(Geo.Dir(front + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * MathF.Tau / n));
            // missiles against tanks take the posts towards the enemy, everyone else the nearest one that is left
            foreach (var e in ring.OrderBy(e => e.Def.Role == Role.AntiTankInfantry ? 0 : 1).ThenBy(e => e.Id))
            {
                Vector2 dir =
                    e.Def.Role == Role.AntiTankInfantry ? free[0] : free.MinBy(d => Vector2.DistanceSquared(e.Pos, a.Pos + d * a.Radius * ring.Key.Item1));
                free.Remove(dir);
                a.Posts[e.Id] = Standing(e, a, dir, ring.Key.Item1);
            }
        }
    }

    /// <summary>The enemy base that is closest to an area.</summary>
    private Vector2 Front(SecuredArea a) =>
        w
            .Fighters.Where(p => w.Hostile(p.Id, a.Owner) && !p.Defeated)
            .Select(p => p.Home)
            .DefaultIfEmpty(a.Pos + Vector2.UnitX)
            .MinBy(h => Vector2.DistanceSquared(h, a.Pos));

    /// <summary>Firm ground on this side of the circle, as far out as wanted.</summary>
    private Vector2 Standing(Entity e, SecuredArea a, Vector2 dir, float share)
    {
        for (int k = 0; k < 24; k++)
        {
            // a little further in first, then to the sides
            float out_ = share * (1 - k % 4 * 0.13f),
                turn = (k / 4 + 1) / 2 * (k / 4 % 2 == 0 ? 1 : -1) * 0.2f;
            Vector2 p = w.Map.Clamp(a.Pos + Geo.Rotate(dir, turn) * a.Radius * out_, 8);
            if (e.Def.Move == MoveClass.Hover || w.Map.Passable(p, e.Def.Move) && w.Paths.Connected(e.Pos, p, e.Def.Move))
                return p;
        }
        return w.Movement.FreeSpotNear(a.Pos + dir * a.Radius * share, e.Def.Move, 0);
    }

    // ----- watch ----------------------------------------------------------

    public void Step()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var a = All[i];
            if ((w.Tick + a.Id) % LookEvery != 0)
                continue;
            int before = a.Units.Count;
            a.Units.RemoveAll(id => w.Get(id) is not { } e || e.AreaId != a.Id);
            if (a.Units.Count == 0 || w.Players[a.Owner].Defeated)
            {
                All.RemoveAt(i);
                continue;
            }
            if (a.Units.Count != before)
                GivePosts(a); // the others close the gap
            Look(a);
            int patrols = 0,
                jets = 0;
            foreach (int id in a.Units)
                if (w.Get(id) is { Air: not null } jet)
                {
                    jets++;
                    if (jet.Order.Kind == OrderKind.Guard)
                        patrols++;
                }
            foreach (int id in a.Units)
                if (w.Get(id) is { Air: null, Order.Kind: OrderKind.Idle } e)
                    w.Orders.Begin(e, new Order(OrderKind.Secure, a.Posts.GetValueOrDefault(e.Id, a.Pos), a.Id));
            if (jets > 0)
                TakeOff(a, jets, patrols);
        }
    }

    private void Look(SecuredArea a)
    {
        a.Intruders.Clear();
        bool close = false;
        foreach (var t in w.Entities)
        {
            if (!t.Alive || t.Contained || !w.Hostile(a.Owner, t.Owner) || t.Def.IsBuilding && !t.Armed)
                continue;
            float d = Vector2.Distance(t.Pos, a.Pos);
            if (d > (t.IsAirborne ? a.Radius + 1700 : Limit(a)) || !w.Vision.CanSee(a.Owner, t))
                continue;
            a.Intruders.Add(t.Id);
            close |= d < a.Radius + (t.IsAirborne ? 250 : 0);
        }
        if (!close)
            return;
        if (w.Tick - a.AlarmTick > 40 * World.TicksPerSecond)
            w.Notice(a.Owner, "area_alarm", a.Pos);
        a.AlarmTick = w.Tick;
    }

    /// <summary>How far from the middle the members go to meet an intruder.</summary>
    private static float Limit(SecuredArea a) => a.Radius * 1.15f + 60;

    /// <summary>One in three jets is always in the air above the area, and all of them when something comes that they can hit.</summary>
    private void TakeOff(SecuredArea a, int jets, int patrols)
    {
        var ready = a.Units.Select(w.Get).OfType<Entity>().Where(e => AirSystem.Ready(e) && e.Order.Kind == OrderKind.Idle && e.Queue.Count == 0).ToList();
        if (ready.Count == 0)
            return;
        bool Useful(Entity e) =>
            a.Intruders.Any(id => w.Get(id) is { } t && e.Weapons.Any(s => s.Mount.Ammo > 0 && s.Def.Power > 0 && CombatSystem.CanHit(s.Def, t)));
        int wanted = Math.Max(1, jets / 3) - patrols;
        foreach (var e in ready.OrderBy(e => a.Sorties.GetValueOrDefault(e.Id)))
        {
            if (!Useful(e) && wanted <= 0)
                continue;
            wanted--;
            a.Sorties[e.Id] = w.Tick;
            // the circle leads right across the area, so that everyone sees who is on guard
            Vector2 centre = w.Map.Clamp(a.Pos + Geo.Dir(e.Id * 2.4f) * AirSystem.PatrolRadius(e.Def), 200);
            w.Orders.Begin(e, new Order(OrderKind.Guard, a.Pos, 0, "area", centre));
        }
    }

    // ----- every member ---------------------------------------------------

    /// <summary>An intruder for a member that sees nothing by itself: the closest one that nobody has dealt with yet.</summary>
    public int Assign(Entity e)
    {
        if (Of(e) is not { } a || !GoesOut(e.Def))
            return 0;
        int best = 0;
        float least = float.MaxValue;
        foreach (int id in a.Intruders)
        {
            if (w.Get(id) is not { } t || t.IncomingDamage > t.Health || w.Combat.RangeAgainst(e, t) <= 0)
                continue;
            float d = Vector2.Distance(t.Pos, e.Pos) + Vector2.Distance(t.Pos, a.Pos) * 0.5f;
            if (d < least)
            {
                least = d;
                best = id;
            }
        }
        return best;
    }

    /// <summary>Stands guard, meets intruders and returns to the post.</summary>
    public void Stand(Entity e)
    {
        if (Of(e) is not { } a)
        {
            w.Orders.Begin(e, Order.Idle);
            return;
        }
        Vector2 post = a.Posts.GetValueOrDefault(e.Id, a.Pos);
        bool now = (w.Tick + e.Id) % 20 == 0;
        if (w.Get(e.Target) is { } t)
        {
            float range = w.Combat.RangeAgainst(e, t);
            if (range > 0 && e.GapTo(t) <= range * 0.95f)
            {
                if (e.HasGoal && Vector2.Distance(e.Pos, a.Pos) < Limit(a))
                    w.Movement.Halt(e);
                return;
            }
            if (range > 0 && GoesOut(e.Def) && Vector2.Distance(t.Pos, a.Pos) < Limit(a))
            {
                if (!e.HasGoal || now)
                    w.Movement.GoTo(e, t.Pos, range * 0.8f);
                return;
            }
        }
        if (now && e.Def.CanRepair && Broken(e, a) is { } hurt)
        {
            w.Orders.Begin(e, new Order(OrderKind.Repair, default, hurt.Id));
            return;
        }
        if (e.Def.Move == MoveClass.Wing)
        {
            // a drone circles above the middle
            if (Vector2.Distance(e.Anchor, a.Pos) > 5 && !e.HasGoal)
                w.Movement.GoTo(e, a.Pos, 3);
            return;
        }
        if (e.Def.Move == MoveClass.Hover && a.Intruders.Count == 0)
        {
            // helicopters fly their rounds
            if (!e.HasGoal && (w.Tick + e.Id * 37) % 160 == 0)
                w.Movement.GoTo(e, w.Map.Clamp(a.Pos + Geo.Rotate(Geo.Normalize(e.Pos - a.Pos), 0.8f) * a.Radius * RingOf(e.Def), 20), 6);
            else if (now && Vector2.Distance(e.Pos, a.Pos) > a.Radius)
                w.Movement.GoTo(e, post, 6);
            return;
        }
        if (Vector2.Distance(e.Pos, post) > 5 + e.Def.Radius)
        {
            if (!e.HasGoal || now && Vector2.DistanceSquared(e.Goal, post) > 4)
                w.Movement.GoTo(e, post, 1.5f);
        }
        else if (!e.HasGoal && e.Def.Move is MoveClass.Foot or MoveClass.Tracked)
            // at the post: looks outwards
            e.Facing = Geo.TurnTowards(e.Facing, Geo.Angle(e.Pos - a.Pos), MathF.Min(e.Def.TurnRate, 60) * (MathF.PI / 180) * World.Dt);
    }

    private Entity? Broken(Entity e, SecuredArea a)
    {
        Entity? best = null;
        float least = float.MaxValue;
        foreach (var o in w.Grid.Near(a.Pos, a.Radius))
        {
            if (!o.Alive || o.Owner != e.Owner || o == e || o.Site != null || o.HealthShare > 0.95f || o.IsAirborne || o.Contained)
                continue;
            float d = Vector2.Distance(o.Pos, e.Pos);
            if (d < least)
            {
                least = d;
                best = o;
            }
        }
        return best;
    }
}
