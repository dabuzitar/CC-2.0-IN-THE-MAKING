using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// People and cars in the cities. They walk the streets, run from explosions, and harming them costs
/// the responsible side its good name.
/// </summary>
public sealed class CitySystem(World w)
{
    public Civilian[] People = [];
    private readonly Dictionary<int, List<Vector2>> _streets = [];
    private readonly Dictionary<int, int> _alarmUntil = [];

    public void Populate()
    {
        var list = new List<Civilian>();
        foreach (var z in w.Map.Zones.Where(z => z.IsCity))
        {
            var streets = new List<Vector2>();
            var (cx, cy) = w.Map.CellOf(z.Pos);
            int r = (int)(z.Extent / GameMap.Cell),
                perCity = 30 + (int)(z.Extent * 0.5f);
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
                if (w.Map.Inside(x, y) && w.Map.Kind[w.Map.Index(x, y)] == Ground.Road && Vector2.Distance(w.Map.Center(x, y), z.Pos) < z.Extent)
                    streets.Add(w.Map.Center(x, y));
            _streets[z.Id] = streets;
            if (streets.Count < 8)
                continue;
            for (int i = 0; i < perCity; i++)
            {
                Vector2 p = w.Rng.Pick(streets) + w.Rng.InCircle(3);
                bool car = i % 4 == 0;
                list.Add(
                    new Civilian
                    {
                        Pos = p,
                        Prev = p,
                        Goal = p,
                        Zone = (short)z.Id,
                        Car = car,
                        Alive = true,
                        Speed = car ? 11 : w.Rng.Range(1.2f, 1.9f),
                        Look = (byte)w.Rng.Range(0, 256),
                    }
                );
            }
        }
        People = [.. list];
    }

    public void Step()
    {
        for (int i = 0; i < People.Length; i++)
        {
            ref var c = ref People[i];
            c.Prev = c.Pos;
            if (!c.Alive)
                continue;
            bool panic = w.Tick < c.PanicUntil;
            Vector2 to = c.Goal - c.Pos;
            float left = to.Length();
            if (left < 0.6f)
            {
                if ((w.Tick + i) % 4 != 0)
                    continue;
                NewGoal(ref c, panic);
                continue;
            }
            c.Facing = Geo.TurnTowards(c.Facing, Geo.Angle(to), (c.Car ? 2.6f : 8) * World.Dt);
            c.Pos += to / left * MathF.Min(left, c.Speed * (panic ? (c.Car ? 1.7f : 2.8f) : 1) * World.Dt);
        }
    }

    /// <summary>Next street cell in a straight line, so people follow the pavements.</summary>
    private void NewGoal(ref Civilian c, bool panic)
    {
        var (x, y) = w.Map.CellOf(c.Pos);
        Span<Vector2> options = stackalloc Vector2[4];
        int n = 0;
        int d = w.Rng.Range(0, 4);
        for (int k = 0; k < 4; k++)
        {
            var (dx, dy) = ((d + k) % 4) switch
            {
                0 => (1, 0),
                1 => (-1, 0),
                2 => (0, 1),
                _ => (0, -1),
            };
            int nx = x + dx,
                ny = y + dy;
            if (!w.Map.Inside(nx, ny))
                continue;
            int i = w.Map.Index(nx, ny);
            if (w.Map.Occupant[i] != 0 || w.Map.Kind[i] is not (Ground.Road or Ground.Urban))
                continue;
            // drives on the right half of the street, unless there is no other way
            if (c.Car && (w.Map.Kind[i] != Ground.Road || (k < 3 && !IsRoad(nx + dy, ny - dx) && IsRoad(nx - dy, ny + dx))))
                continue;
            options[n++] = w.Map.Center(nx, ny);
        }
        if (n == 0)
        {
            // cut off, for example by rubble: start again on another street
            if (_streets.TryGetValue(c.Zone, out var s) && s.Count > 0 && w.Rng.Chance(0.05f))
                c.Goal = c.Pos = c.Prev = w.Rng.Pick(s);
            return;
        }
        // mostly keep walking the same way
        Vector2 ahead = Geo.Dir(c.Facing),
            best = options[0];
        float score = float.MinValue;
        for (int k = 0; k < n; k++)
        {
            float v = Vector2.Dot(Geo.Normalize(options[k] - c.Pos), ahead) + w.Rng.Range(0f, panic ? 0.4f : 0.9f);
            if (v > score)
            {
                score = v;
                best = options[k];
            }
        }
        // a street is two cells wide: cars keep near its middle, people walk on the pavement at its edge
        Vector2 dir = Geo.Normalize(best - c.Pos);
        var (bx, by) = w.Map.CellOf(best);
        int lx = (int)MathF.Round(-dir.Y),
            ly = (int)MathF.Round(dir.X);
        float middle =
            IsRoad(bx + lx, by + ly) == IsRoad(bx - lx, by - ly) ? 0
            : IsRoad(bx + lx, by + ly) ? 1
            : -1;
        c.Goal = best + new Vector2(lx, ly) * (middle * (c.Car ? 1.2f : -2.7f));
    }

    private bool IsRoad(int x, int y) => w.Map.Inside(x, y) && w.Map.Kind[w.Map.Index(x, y)] == Ground.Road;

    // ----- war reaches the city -------------------------------------------

    public void OnBlast(Vector2 pos, float radius, float power, int byPlayer)
    {
        float fear = radius + 90;
        int harmed = 0;
        for (int i = 0; i < People.Length; i++)
        {
            ref var c = ref People[i];
            if (!c.Alive)
                continue;
            float d = Vector2.Distance(c.Pos, pos);
            if (d > fear)
                continue;
            c.PanicUntil = w.Tick + 160 + i % 60;
            if (d > radius || power < 5 || !w.Rng.Chance(0.75f))
                continue;
            c.Alive = false;
            harmed++;
            w.Events.Add(new SimEvent(SimEventKind.CivilianHit, byPlayer, i, new Vector3(c.Pos.X, 0, c.Pos.Y), default, c.Car ? "car" : "person", 0));
        }
        if (harmed > 0)
            Blame(byPlayer, harmed * 10, pos);
    }

    public void OnBuildingHit(Entity b, int byPlayer)
    {
        if (b.Def.Population <= 0)
            return;
        foreach (var z in w.Map.Zones)
            if (z.IsCity && Vector2.Distance(z.Pos, b.Pos) < z.Extent + 20)
                _alarmUntil[z.Id] = w.Tick + 600;
    }

    public void OnBuildingLost(Entity b, int byPlayer)
    {
        if (b.Def.Role == Role.OilWell || b.Def.Population <= 0)
            return;
        var zone = w.Map.Zones.FirstOrDefault(z => z.IsCity && Vector2.Distance(z.Pos, b.Pos) < z.Extent + 20);
        if (zone == null)
            return;
        zone.Population = Math.Max(0, zone.Population - b.Def.Population);
        // most people reach the shelters once the sirens are on
        bool warned = _alarmUntil.GetValueOrDefault(zone.Id) - w.Tick is > 0 and < 560;
        int harmed = (int)(b.Def.Population * w.Rng.Range(0.1f, 0.22f) * (warned ? 0.35f : 1));
        if (byPlayer >= 0 && !w.Players[byPlayer].IsNeutral)
        {
            float weight = b.Def.Role is Role.Hospital or Role.School ? 3.5f : 1;
            w.Players[byPlayer].Opinion = MathF.Max(0, w.Players[byPlayer].Opinion - w.Data.Rules.OpinionPerCivilianBuilding * weight);
        }
        Blame(byPlayer, harmed, b.Pos);
    }

    /// <summary>Sirens are on: something in this city was hit within the last half minute.</summary>
    public bool Alarmed(Zone z) => _alarmUntil.GetValueOrDefault(z.Id) > w.Tick;

    private void Blame(int byPlayer, int harmed, Vector2 pos)
    {
        if (byPlayer < 0 || byPlayer >= w.Players.Count || w.Players[byPlayer].IsNeutral || harmed <= 0)
            return;
        var p = w.Players[byPlayer];
        p.Stats.CiviliansHarmed += harmed;
        p.Opinion = MathF.Max(0, p.Opinion - harmed * w.Data.Rules.OpinionPerCivilian);
        w.Politics.OnCivilians(p, harmed, pos);
    }
}
