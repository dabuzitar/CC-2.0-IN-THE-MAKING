using System;
using System.Collections.Generic;
using System.Linq;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>The way of a strike from its base to the target, planned with the mouse or already flying.</summary>
/// <param name="End">End of the bomb run; the same as "To" when everything falls on one spot.</param>
/// <param name="Reach">Radius around the target that the strike destroys.</param>
/// <param name="Watch">The strike in the rules, or null while the player is still aiming.</param>
public sealed record StrikeWay(V2 From, V2 To, V2 End, float Reach, string Name, Watch? Watch)
{
    public const float Width = WatchSystem.Width;

    /// <summary>Is this spot on the way or near the target?</summary>
    public bool Covers(V2 p, float extra) =>
        Geo.SegmentDistance(p, From, To) < Width + extra || Geo.SegmentDistance(p, To, End) < MathF.Max(WatchSystem.AtLeast, Reach) + extra;

    /// <summary>Will this spot be hit?</summary>
    public bool Hits(V2 p, float extra) => Geo.SegmentDistance(p, To, End) < Reach + extra;
}

/// <summary>Something in the sights of a strike that has just been destroyed.</summary>
public readonly record struct Loss(V2 Pos, float Alt, string Name, double Since);

/// <summary>
/// Finds everything along the way of our strikes and at their targets. The models of these enemies glow, the interface
/// puts names and circles on them, and what is destroyed gets a mark of its own.
/// </summary>
public sealed class Sights
{
    /// <summary>Seconds that a destroyed target stays marked.</summary>
    public const float Remembered = 5;

    private readonly BattleScene _s;
    private readonly Dictionary<int, bool> _marked = [];
    private double _next;

    /// <summary>What the player is aiming at the moment; set by the strike planner.</summary>
    public StrikeWay? Planned;

    public IReadOnlyList<StrikeWay> Ways { get; private set; } = [];

    /// <summary>Enemies along the ways, known ones that are not in sight included, those at the target first.</summary>
    public IReadOnlyList<(int Id, EntityDef Def, V2 Pos, int Owner, bool Hit)> Enemies { get; private set; } = [];
    public readonly List<Loss> Losses = [];

    public Sights(BattleScene scene)
    {
        _s = scene;
        scene.Happened += OnEvent;
    }

    /// <summary>How the model shader paints an enemy: 6 = it will be hit, 7 = it stands along the way, otherwise the given state.</summary>
    public int StateOf(int entity, int otherwise) =>
        _marked.TryGetValue(entity, out bool hit)
            ? hit
                ? 6
                : 7
            : otherwise;

    public void Update(double delta)
    {
        Losses.RemoveAll(l => _s.Clock - l.Since > Remembered);
        if ((_next -= delta) > 0)
            return;
        _next = 0.15;
        var w = _s.World;
        var ways = w
            .Watches.All.Where(o => o.Player == _s.Me && w.Data.Strikes.ContainsKey(o.Id))
            .Select(o => new StrikeWay(o.From, o.To, o.End, ReachOf(w.Data, w.Data.Strikes[o.Id]), w.Data.Strikes[o.Id].Name, o))
            .ToList();
        if (Planned != null)
            ways.Add(Planned);
        Ways = ways;
        _marked.Clear();
        if (ways.Count == 0)
        {
            Enemies = [];
            return;
        }
        var found = new List<(int, EntityDef, V2, int, bool Hit)>();
        foreach (var e in w.Entities)
            if (e.Alive && !e.Contained && w.Hostile(_s.Me, e.Owner) && _s.Units.Shown(e))
                Add(e.Id, e.Def, e.Pos, e.Owner);
        foreach (var (id, g) in _s.Player.Known)
            if (!_marked.ContainsKey(id) && w.Data.Entities.TryGetValue(g.Def, out var def))
                Add(id, def, g.Pos, g.Owner);
        Enemies = [.. found.OrderByDescending(f => f.Hit)];

        void Add(int id, EntityDef def, V2 pos, int owner)
        {
            bool near = false,
                hit = false;
            foreach (var way in ways)
            {
                near |= way.Covers(pos, def.Radius);
                hit |= way.Hits(pos, def.Radius);
            }
            if (!near)
                return;
            _marked[id] = hit;
            found.Add((id, def, pos, owner, hit));
        }
    }

    /// <summary>Metres around the target within which a strike destroys something.</summary>
    public static float ReachOf(GameData data, StrikeDef d) => MathF.Max(d.Radius, data.Weapons[d.Weapon].Splash);

    private void OnEvent(SimEvent e)
    {
        if (e.Kind is not (SimEventKind.Death or SimEventKind.Collapse) || !_marked.Remove(e.Entity) || !_s.World.Data.Entities.TryGetValue(e.Id, out var def))
            return;
        Losses.Add(new Loss(new V2(e.From.X, e.From.Z), e.From.Y, def.Name, _s.Clock));
        if (Losses.Count > 24)
            Losses.RemoveAt(0);
    }
}
