using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Who sees what.
///
///   in sight    every unit and building looks around itself; radar adds aircraft that are far away
///   given away  whoever shoots or drops a bomb is shown to the side it attacks for a while, wherever it stands
///   lingering   nothing vanishes in the moment it leaves the edge of sight
///   from space  a working space centre makes the satellite view a live picture; a discovery scan shows
///               every enemy on the map for some seconds
///
/// Stealth aircraft and submarines are the exception: people may see them, but nothing can aim at them
/// until they are noticed.
///
/// The land itself is known to everybody. Intelligence on an opponent is a figure from 0 to 100:
///   level 1 (12+)  all enemy buildings are on the map, even without satellites
///   level 4 (85+)  money and production of the enemy are known as well
/// </summary>
public sealed class VisionSystem(World w)
{
    /// <summary>A circle, or a strip from A to B, that a player sees for a while without having anyone there.</summary>
    private sealed class Light
    {
        public int Player,
            Until;
        public Vector2 A,
            B;
        public float Radius;
    }

    private const float Linger = 5,
        AfterShot = 9,
        Glint = 45,
        SiteSight = 60;

    private readonly List<Light> _lights = [];
    private readonly List<(int Player, Vector2 Pos, float Radius)> _glints = [];
    private readonly List<(Entity Radar, float Reach)> _radars = [];

    public bool Visible(int player, Vector2 pos) => w.Players[player].IsNeutral || w.Players[player].Fog[w.Map.IndexOf(pos)] == 2;

    /// <summary>Can this side see the entity well enough to aim at it?</summary>
    public bool CanSee(int player, Entity e) => e.Owner == player || (e.SeenBy & (1u << player)) != 0;

    /// <summary>Is it in the picture at all? A stealth bomber above your head is, although no missile can follow it.</summary>
    public bool Shown(int player, Entity e) => e.Owner == player || (e.ShownTo & (1u << player)) != 0;

    public void RevealArea(int player, Vector2 pos, float radius, float seconds) => RevealWay(player, pos, pos, radius, seconds);

    /// <summary>Lights up everything within the radius of a line.</summary>
    public void RevealWay(int player, Vector2 a, Vector2 b, float radius, float seconds)
    {
        int until = w.Tick + (int)(seconds * World.TicksPerSecond);
        foreach (var l in _lights)
            if (l.Player == player && l.Radius >= radius * 0.9f && Vector2.Distance(l.A, a) < l.Radius * 0.25f && Vector2.Distance(l.B, b) < l.Radius * 0.25f)
            {
                l.Until = Math.Max(l.Until, until);
                return;
            }
        _lights.Add(
            new Light
            {
                Player = player,
                A = a,
                B = b,
                Radius = radius,
                Until = until,
            }
        );
    }

    /// <summary>Whoever attacks gives itself away: the side that is attacked sees it for some seconds, however far away it stands.</summary>
    public void GiveAway(Entity attacker, int victim)
    {
        if (w.Players[victim].IsNeutral || attacker.SpottedUntil.Length == 0)
            return;
        int until = w.Tick + (int)(AfterShot * World.TicksPerSecond);
        foreach (var p in w.Fighters)
            if (p.Team == w.Players[victim].Team)
                attacker.SpottedUntil[p.Id] = Math.Max(attacker.SpottedUntil[p.Id], until);
    }

    public void Step()
    {
        if (w.Tick % 5 == 0)
            Refresh();
        if (w.Tick % 20 == 0)
            foreach (var p in w.Fighters)
                if (!p.Defeated)
                    UpdateIntel(p);
    }

    public void Refresh()
    {
        _lights.RemoveAll(l => l.Until < w.Tick);
        foreach (var p in w.Fighters)
            Dim(p.Fog);
        _radars.Clear();
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Contained || w.Players[e.Owner] is not { IsNeutral: false } p)
                continue;
            if (e.Def.RadarRange > 0 && e.Site == null && w.Tick >= e.DisabledUntil)
                _radars.Add((e, e.Def.RadarRange * e.VisionMul * p.Bonus("radar.range")));
            float r = (e.Site != null ? SiteSight : e.Def.Vision * e.VisionMul) * w.Sight;
            foreach (var friend in w.Fighters)
                if (friend.Team == p.Team)
                    Stamp(friend.Fog, e.Pos, r);
        }
        foreach (var l in _lights)
            Stamp(w.Players[l.Player].Fog, l.A, l.B, l.Radius);
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.Stealth && e.Air != null)
                Expose(e);
        _glints.Clear();
        foreach (var e in w.Entities)
            if (e.Alive)
                Look(e);
        // the ground around somebody who is only known from its shots or from space is in the picture too
        foreach (var (player, pos, radius) in _glints)
            Stamp(w.Players[player].Fog, pos, radius);
        foreach (var p in w.Fighters)
            Remember(p);
    }

    /// <summary>Finds out who sees this entity at the moment.</summary>
    private void Look(Entity e)
    {
        int cell = w.Map.IndexOf(w.Map.Clamp(e.Pos)),
            team = w.Players[e.Owner].Team;
        bool jet = e.Air != null,
            hidden = (e.Def.Stealth || e.Def.Kind == EntityKind.Submarine) && w.Tick > e.RevealedUntil && (!jet || e.IsAirborne);
        uint seen = 0,
            shown = 0;
        foreach (var p in w.Fighters)
        {
            uint bit = 1u << p.Id;
            if (team == p.Team)
            {
                seen |= bit;
                shown |= bit;
                continue;
            }
            bool near = p.Fog[cell] == 2,
                found = hidden ? near && !jet && Detected(p, e.Pos) : near || w.Tick < p.ScanUntil || e.IsAirborne && OnRadar(p, e.Pos);
            if (found)
                e.SpottedUntil[p.Id] = Math.Max(e.SpottedUntil[p.Id], w.Tick + (int)(Linger * World.TicksPerSecond));
            bool known = found || w.Tick < e.SpottedUntil[p.Id];
            if (found || known && !hidden)
                seen |= bit;
            if (known || near && jet)
                shown |= bit;
            if (known && !near && !e.IsAirborne && e.Owner != w.NeutralId)
                _glints.Add((p.Id, e.Pos, Glint + e.Def.Radius));
        }
        e.SeenBy = seen;
        e.ShownTo = shown;
    }

    /// <summary>
    /// Radar never sees a stealth aircraft. Eyes and ears do, once it has stayed close above enemy forces for a while:
    /// then it is noticed and can be attacked like any other aircraft for a while.
    /// </summary>
    private void Expose(Entity e)
    {
        var r = w.Data.Rules;
        float step = 0.25f * MathF.Max(30, e.Speed); // metres since the last look
        bool near = false;
        if (e.IsAirborne)
            foreach (var o in w.Grid.Near(e.Pos, r.StealthDistance + 6))
                if (o.Alive && !o.Contained && o.Site == null && w.Hostile(e, o) && o.GapTo(e.Pos) < r.StealthDistance)
                {
                    near = true;
                    break;
                }
        bool noticed = w.Tick < e.RevealedUntil;
        e.Exposure = near ? e.Exposure + step : MathF.Max(0, e.Exposure - step * 0.6f);
        if (e.Exposure < r.StealthMetres)
            return;
        e.Exposure = r.StealthMetres * 0.7f;
        e.RevealedUntil = w.Tick + (int)(r.NoticedSeconds * World.TicksPerSecond);
        if (!noticed)
            w.Notice(e.Owner, "stealth_noticed", e.Pos, w.Players[e.Owner].NameOf(e.Def));
    }

    // ----- the picture of the ground --------------------------------------------

    /// <summary>What was in sight until now no longer is: 2 turns into 1, many fields at a time.</summary>
    private static void Dim(byte[] fog)
    {
        var one = Vector<byte>.One;
        int i = 0;
        for (; i <= fog.Length - Vector<byte>.Count; i += Vector<byte>.Count)
            Vector.Min(new Vector<byte>(fog, i), one).CopyTo(fog, i);
        for (; i < fog.Length; i++)
            fog[i] = Math.Min(fog[i], (byte)1);
    }

    private void Stamp(byte[] fog, Vector2 pos, float radius)
    {
        const float cell = GameMap.Cell;
        int wide = w.Map.W,
            high = w.Map.H;
        float cx = pos.X / cell,
            cy = pos.Y / cell,
            r = radius / cell;
        int y0 = Math.Max(0, (int)(cy - r)),
            y1 = Math.Min(high - 1, (int)(cy + r));
        for (int y = y0; y <= y1; y++)
        {
            float dy = y + 0.5f - cy,
                half = r * r - dy * dy;
            if (half <= 0)
                continue;
            half = MathF.Sqrt(half);
            int x0 = Math.Max(0, (int)(cx - half)),
                x1 = Math.Min(wide - 1, (int)(cx + half));
            if (x1 >= x0)
                Array.Fill(fog, (byte)2, y * wide + x0, x1 - x0 + 1);
        }
    }

    /// <summary>A strip with round ends.</summary>
    private void Stamp(byte[] fog, Vector2 a, Vector2 b, float radius)
    {
        int steps = (int)MathF.Ceiling(Vector2.Distance(a, b) / (radius * 0.6f));
        for (int i = 0; i <= steps; i++)
            Stamp(fog, steps == 0 ? a : Vector2.Lerp(a, b, i / (float)steps), radius);
    }

    // ----- radar and stations ---------------------------------------------------

    private bool OnRadar(Player p, Vector2 pos)
    {
        if (w.Tick < p.RadarJammedUntil || p.Blackout)
            return false;
        foreach (var (e, reach) in _radars)
            if (w.Players[e.Owner].Team == p.Team && Vector2.DistanceSquared(e.Pos, pos) < reach * reach)
                return true;
        return false;
    }

    private bool[] _radarWorks = [],
        _spaceWorks = [];
    private int _checked = -1;

    /// <summary>A working radar station of this side, which long-range air defence needs to see far.</summary>
    public bool RadarWorks(int player)
    {
        CheckStations();
        return _radarWorks[player];
    }

    /// <summary>A working space centre of this side: its satellites send live pictures.</summary>
    public bool SatellitesWork(int player)
    {
        CheckStations();
        return _spaceWorks[player] && w.Tick >= w.Players[player].SatelliteJamUntil;
    }

    private void CheckStations()
    {
        if (_checked == w.Tick / 10 && _radarWorks.Length > 0)
            return;
        _checked = w.Tick / 10;
        _radarWorks = new bool[w.Players.Count];
        _spaceWorks = new bool[w.Players.Count];
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Def.Role is not (Role.Radar or Role.SatelliteUplink) || e.Site != null || w.Tick < e.DisabledUntil)
                continue;
            var o = w.Players[e.Owner];
            if (o.Blackout || e.Def.Role == Role.Radar && w.Tick < o.RadarJammedUntil)
                continue;
            foreach (var q in w.Players)
                if (q.Team == o.Team)
                    (e.Def.Role == Role.Radar ? _radarWorks : _spaceWorks)[q.Id] = true;
        }
    }

    /// <summary>Finds submarines and hidden soldiers.</summary>
    private bool Detected(Player p, Vector2 pos)
    {
        foreach (var e in w.Grid.Near(pos, 200))
            if (
                e.Alive
                && w.Players[e.Owner].Team == p.Team
                && !w.Players[e.Owner].IsNeutral
                && e.Site == null
                && Vector2.Distance(e.Pos, pos) < MathF.Max(e.Def.DetectRange, 14)
            )
                return true;
        return false;
    }

    // ----- memory ---------------------------------------------------------------

    /// <summary>Seconds that the last known place of an enemy unit stays on the map.</summary>
    public const float ContactSeconds = 45;

    /// <summary>
    /// Buildings stay on the map as last seen, until the spot is seen again without them.
    /// Units leave a mark where they were last seen.
    /// </summary>
    private void Remember(Player p)
    {
        foreach (var e in w.Entities)
        {
            if (!e.Alive || !w.Hostile(p.Id, e.Owner))
                continue;
            bool seen = CanSee(p.Id, e);
            if (e.Def.IsBuilding && (seen || p.IntelLevel(e.Owner) >= 1))
                p.Known[e.Id] = new Ghost(e.Def.Id, e.Owner, e.Pos, e.Facing, w.Tick);
            else if (seen && !e.Contained)
                p.Contacts[e.Id] = new Ghost(e.Def.Id, e.Owner, e.Pos, e.Facing, w.Tick);
        }
        _gone.Clear();
        foreach (var (id, g) in p.Known)
            if (w.Get(id) == null && (Visible(p.Id, g.Pos) || p.IntelLevel(g.Owner) >= 2))
                _gone.Add(id);
        foreach (int id in _gone)
            p.Known.Remove(id);
        _gone.Clear();
        foreach (var (id, g) in p.Contacts)
            if (w.Tick - g.Tick > ContactSeconds * World.TicksPerSecond || w.Tick != g.Tick && Visible(p.Id, g.Pos))
                _gone.Add(id);
        foreach (int id in _gone)
            p.Contacts.Remove(id);
    }

    private readonly List<int> _gone = [];

    // ----- intelligence ---------------------------------------------------

    private void UpdateIntel(Player p)
    {
        float gain = p.IntelSystem.Passive;
        foreach (var e in w.Of(p.Id))
            if (e.Site == null && w.Tick >= e.DisabledUntil && !(e.Def.Power < 0 && p.Blackout))
                gain += e.Def.IntelPerMinute;
        gain *= p.Bonus("intel.gain");

        foreach (var o in w.Fighters)
        {
            if (o.Team == p.Team || o.Defeated)
                continue;
            float add = gain / 60;
            if (w.Tick < o.CounterIntelUntil)
                add = -0.35f;
            // seeing the enemy base with your own eyes teaches a lot
            int seen = 0;
            foreach (var e in w.Entities)
                if (e.Alive && e.Owner == o.Id && e.Def.IsBuilding && CanSee(p.Id, e))
                    seen++;
            add += MathF.Min(seen, 8) * 0.03f;
            float decay = p.Intel[o.Id] > 30 ? 0.045f / p.Bonus("intel.gain") : 0.01f;
            p.Intel[o.Id] = Math.Clamp(p.Intel[o.Id] + add - decay, 0, 100);
        }
    }

    public void AddIntel(Player p, float amount, int target = -1)
    {
        foreach (var o in w.Fighters)
            if (o.Team != p.Team && (target < 0 || o.Id == target))
                p.Intel[o.Id] = Math.Clamp(p.Intel[o.Id] + amount, 0, 100);
    }

    /// <summary>What the satellite view shows of an entity: 0 nothing, 1 as last seen, 2 a neutral building, 4 live.</summary>
    public int SatelliteDetail(int player, Entity e)
    {
        if (Shown(player, e))
            return 4;
        if (e.Owner == w.NeutralId)
            return 2;
        if (!SatellitesWork(player))
            return w.Players[player].Known.ContainsKey(e.Id) ? 1 : 0;
        // nobody can hide from a satellite, except below the water and in a stealth aircraft
        return e.IsAirborne && e.Def.Stealth || e.Def.Kind == EntityKind.Submarine ? 0 : 4;
    }
}
