using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Fog of war plus the intelligence picture.
///
/// Intelligence on an opponent is a figure from 0 to 100. It decides what the satellite view shows:
///   level 1 (12+)  outlines of enemy buildings
///   level 2 (35+)  what each building is, and its power situation
///   level 3 (60+)  units and defences, refreshed every few seconds
///   level 4 (85+)  live picture, money and production queues
/// </summary>
public sealed class VisionSystem(World w)
{
    private readonly record struct Reveal(int Player, Vector2 Pos, float Radius, int Until);

    private readonly List<Reveal> _reveals = [];

    public bool Visible(int player, Vector2 pos) => w.Players[player].IsNeutral || w.Players[player].Fog[w.Map.IndexOf(pos)] == 2;

    public bool CanSee(int player, Entity e) => e.Owner == player || (e.SeenBy & (1u << player)) != 0;

    public void RevealArea(int player, Vector2 pos, float radius, float seconds) =>
        _reveals.Add(new Reveal(player, pos, radius, w.Tick + (int)(seconds * World.TicksPerSecond)));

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
        _reveals.RemoveAll(r => r.Until < w.Tick);
        foreach (var p in w.Fighters)
            Dim(p.Fog);
        _radars.Clear();
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.RadarRange > 0 && e.Site == null && w.Tick >= e.DisabledUntil)
                _radars.Add(e);
        foreach (var e in w.Entities)
        {
            if (!e.Alive || e.Contained)
                continue;
            var p = w.Players[e.Owner];
            if (p.IsNeutral)
                continue;
            float r = (e.Site != null ? 34 : e.Def.Vision * e.VisionMul) * w.Sight;
            foreach (var friend in w.Fighters)
                if (friend.Team == p.Team)
                    Stamp(friend.Fog, e.Pos, r);
        }
        foreach (var r in _reveals)
            Stamp(w.Players[r.Player].Fog, r.Pos, r.Radius);
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.Stealth && e.Air != null)
                Expose(e);
        foreach (var e in w.Entities)
            if (e.Alive)
                e.SeenBy = SeenMask(e);
        foreach (var p in w.Fighters)
            Remember(p);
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

    /// <summary>Everything seen until now becomes "seen before": 2 turns into 1, many fields at a time.</summary>
    private static void Dim(byte[] fog)
    {
        var one = Vector<byte>.One;
        int i = 0;
        for (; i <= fog.Length - Vector<byte>.Count; i += Vector<byte>.Count)
            Vector.Min(new Vector<byte>(fog, i), one).CopyTo(fog, i);
        for (; i < fog.Length; i++)
            fog[i] = Math.Min(fog[i], (byte)1);
    }

    private readonly List<Entity> _radars = [];

    private void Stamp(byte[] fog, Vector2 pos, float radius)
    {
        const float cell = GameMap.Cell;
        int w0 = w.Map.W,
            h0 = w.Map.H;
        float cx = pos.X / cell,
            cy = pos.Y / cell,
            r = radius / cell;
        int y0 = Math.Max(0, (int)(cy - r)),
            y1 = Math.Min(h0 - 1, (int)(cy + r));
        for (int y = y0; y <= y1; y++)
        {
            float dy = y + 0.5f - cy,
                half = r * r - dy * dy;
            if (half <= 0)
                continue;
            half = MathF.Sqrt(half);
            int x0 = Math.Max(0, (int)(cx - half)),
                x1 = Math.Min(w0 - 1, (int)(cx + half));
            for (int x = x0; x <= x1; x++)
                fog[y * w0 + x] = 2;
        }
    }

    private uint SeenMask(Entity e)
    {
        uint mask = 0;
        int cell = w.Map.IndexOf(w.Map.Clamp(e.Pos));
        bool jet = e.Air != null,
            hidden = (e.Def.Stealth || e.Def.Kind == EntityKind.Submarine) && w.Tick > e.RevealedUntil && (!jet || e.IsAirborne);
        foreach (var p in w.Fighters)
        {
            uint bit = 1u << p.Id;
            if (w.Players[e.Owner].Team == p.Team)
            {
                mask |= bit;
                continue;
            }
            bool seen = p.Fog[cell] == 2;
            // tall buildings and aircraft can be noticed at the edge of sight
            if (!seen && e.IsAirborne && !hidden)
                seen = OnRadar(p, e.Pos);
            if (seen && hidden)
                seen = !jet && Detected(p, e.Pos);
            if (seen)
                mask |= bit;
        }
        return mask;
    }

    private bool OnRadar(Player p, Vector2 pos)
    {
        if (w.Tick < p.RadarJammedUntil || p.Blackout)
            return false;
        foreach (var e in _radars)
            if (e.Alive && w.Players[e.Owner].Team == p.Team && Vector2.Distance(e.Pos, pos) < e.Def.RadarRange * e.VisionMul)
                return true;
        return false;
    }

    /// <summary>A working radar station of this side, which long-range air defence needs to see far.</summary>
    public bool RadarWorks(int player)
    {
        if (_radarTick != w.Tick / 10 || _radar.Length == 0)
        {
            _radarTick = w.Tick / 10;
            _radar = new bool[w.Players.Count];
            foreach (var e in w.Entities)
            {
                if (!e.Alive || e.Def.Role != Role.Radar || e.Site != null || w.Tick < e.DisabledUntil)
                    continue;
                var o = w.Players[e.Owner];
                if (o.Blackout || w.Tick < o.RadarJammedUntil)
                    continue;
                foreach (var q in w.Players)
                    if (q.Team == o.Team)
                        _radar[q.Id] = true;
            }
        }
        return _radar[player];
    }

    private bool[] _radar = [];
    private int _radarTick = -1;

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

    /// <summary>Buildings stay on the map as last seen, until the spot is seen again without them.</summary>
    private void Remember(Player p)
    {
        foreach (var e in w.Entities)
            if (e.Alive && e.Def.IsBuilding && w.Hostile(p.Id, e.Owner) && (CanSee(p.Id, e) || p.IntelLevel(e.Owner) >= 1))
                p.Known[e.Id] = new Ghost(e.Def.Id, e.Owner, e.Pos, e.Facing, w.Tick);
        List<int>? gone = null;
        foreach (var (id, g) in p.Known)
            if (w.Get(id) == null && (Visible(p.Id, g.Pos) || p.IntelLevel(g.Owner) >= 2))
                (gone ??= []).Add(id);
        if (gone != null)
            foreach (int id in gone)
                p.Known.Remove(id);
    }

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
            float ceiling = 100;
            float decay = p.Intel[o.Id] > 30 ? 0.045f / p.Bonus("intel.gain") : 0.01f;
            p.Intel[o.Id] = Math.Clamp(p.Intel[o.Id] + add - decay, 0, ceiling);
        }
    }

    public void AddIntel(Player p, float amount, int target = -1)
    {
        foreach (var o in w.Fighters)
            if (o.Team != p.Team && (target < 0 || o.Id == target))
                p.Intel[o.Id] = Math.Clamp(p.Intel[o.Id] + amount, 0, 100);
    }

    /// <summary>What the satellite view may show of an entity: 0 nothing, 1 outline, 2 building, 3 recent picture, 4 live.</summary>
    public int SatelliteDetail(int player, Entity e)
    {
        if (e.Owner == player || CanSee(player, e))
            return 4;
        var p = w.Players[player];
        if (w.Players[e.Owner].IsNeutral)
            return 2;
        if (!w.Owns(player, Role.SatelliteUplink) || w.Tick < p.SatelliteJamUntil || p.Blackout)
            return p.Known.ContainsKey(e.Id) ? 1 : 0;
        int level = w.Tick < p.LiveFeedUntil ? 4 : p.IntelLevel(e.Owner);
        if (e.Def.IsBuilding)
            return Math.Min(level, 4);
        return e.Def.Stealth ? 0
            : level >= 3 ? level
            : 0;
    }
}
