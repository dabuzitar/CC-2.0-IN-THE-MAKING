using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Lays country roads. They follow the easiest way across the land in long curves, run into roads and city streets
/// that are already there instead of lying beside them, and cross water only on bridges.
/// </summary>
public sealed class RoadBuilder
{
    /// <summary>Two lanes and hard shoulders.</summary>
    public const float Width = 10.5f;

    /// <summary>Metres between the points a new road is planned with.</summary>
    private const float Sample = 12;

    /// <summary>Closer than this to another road, both become one.</summary>
    private const float Joined = 16;

    /// <summary>A shorter stretch together with another road is a crossing.</summary>
    private const float Crossing = 60;

    /// <summary>A shorter link between two roads is not worth building.</summary>
    private const float Shortcut = 170;

    /// <summary>A new road is only worth building if the way along the existing ones is at least this many times as long.</summary>
    private const float Detour = 1.45f;

    /// <summary>Metres that a road goes straight on where another one ends.</summary>
    private const float Straight = 48;

    /// <summary>Radius of the tightest bend.</summary>
    private const float Bend = 90;

    /// <summary>Width of the cuttings and embankments on both sides.</summary>
    private const float Shoulder = 16;

    private readonly GameMap _map;
    private readonly bool[] _street;

    /// <summary>Every road cell the map has so far counts as a city street; the roads over bridges are already drawn, but not marked.</summary>
    public RoadBuilder(GameMap map)
    {
        _map = map;
        _street = [.. map.Kind.Select(k => k == Ground.Road)];
        foreach (var (a, b, _) in map.Roads)
            Paint(a, b);
    }

    /// <param name="ahead">Direction in which the road has to start, so that it goes on without a bend where another one ends.</param>
    public void Lay(Vector2 from, Vector2 to, Vector2 ahead = default)
    {
        _map.Touch(0, 0, _map.W, _map.H); // earlier roads make the next one cheaper, so that roads join
        Vector2 off = from + ahead * Straight;
        if (ahead != default && !_map.ClearLine(from, off, MoveClass.Wheeled))
            (off, ahead) = (from, default);
        var way = new Pathfinder(_map).FindPath(off, to, MoveClass.Wheeled);
        if (way == null)
            return;
        var points = Sampled(ahead == default ? [from, .. way] : [from, off, .. way]);
        int pinned = ahead == default ? 0 : (int)(Straight / Sample);
        var taken = points.Select(p => InTown(p) || OnDeck(p) || Nearest(p).Far < Joined).ToArray();
        // crossing another road does not interrupt this one
        for (int i = 0; i < points.Count; )
        {
            int end = i;
            while (end < points.Count && taken[end] == taken[i])
                end++;
            if (taken[i] && i > 0 && end < points.Count && (end - i) * Sample < Crossing && !points.GetRange(i, end - i).Any(p => InTown(p) || OnDeck(p)))
                Array.Fill(taken, false, i, end - i);
            i = end;
        }
        var stretches = new List<(List<Vector2> Line, int Pinned)>();
        for (int i = 0; i < points.Count; i++)
        {
            if (taken[i])
                continue;
            int end = i;
            while (end + 1 < points.Count && !taken[end + 1])
                end++;
            var line = points.GetRange(i, end - i + 1);
            if (i > 0)
                line.Insert(0, Joint(points[i - 1], points[i]));
            if (end + 1 < points.Count)
                line.Add(Joint(points[end + 1], points[end]));
            // nobody builds a shortcut of a few metres between two roads that meet anyway
            // or a second one beside a road that leads to the same place
            bool shortcut =
                i > 0
                && end + 1 < points.Count
                && (
                    !InTown(points[i - 1])
                        && !InTown(points[end + 1])
                        && Vector2.Distance(line[0], line[^1]) < Shortcut
                        && Along(line[0], line[^1], Shortcut * 8) < float.MaxValue
                    || Along(line[0], line[^1], (line.Count - 1) * Sample * Detour) < float.MaxValue
                );
            if (!shortcut)
                stretches.Add((line, Math.Max(0, pinned - i + (i > 0 ? 1 : 0))));
            i = end;
        }
        foreach (var (line, still) in stretches)
        {
            Relax(line, still);
            var road = Driven(line, still > 0 ? ahead : default);
            Level(road);
            Draw(Thinned(road));
        }
    }

    // ----- planning -----------------------------------------------------------------

    private static List<Vector2> Sampled(List<Vector2> way)
    {
        var points = new List<Vector2> { way[0] };
        for (int i = 1; i < way.Count; i++)
        {
            Vector2 a = way[i - 1],
                b = way[i];
            int n = Math.Max(1, (int)MathF.Round(Vector2.Distance(a, b) / Sample));
            for (int k = 1; k <= n; k++)
                points.Add(Vector2.Lerp(a, b, k / (float)n));
        }
        return points;
    }

    private bool InTown(Vector2 p) => _map.Inside(p) && _map.IndexOf(p) is var i && (_street[i] || _map.Kind[i] == Ground.Urban || _map.Parks.Contains(i));

    private bool OnDeck(Vector2 p) => _map.Kind[_map.IndexOf(_map.Clamp(p))] == Ground.Bridge;

    private (float Far, Vector2 At) Nearest(Vector2 p)
    {
        (float Far, Vector2 At) best = (float.MaxValue, p);
        foreach (var (a, b, _) in _map.Roads)
        {
            Vector2 along = b - a;
            float t = Math.Clamp(Vector2.Dot(p - a, along) / MathF.Max(0.01f, along.LengthSquared()), 0, 1);
            Vector2 at = a + along * t;
            float far = Vector2.Distance(at, p);
            if (far < best.Far)
                best = (far, at);
        }
        return best;
    }

    /// <summary>Where a new road meets what is there: on the middle line of a road, or a few metres into a city street.</summary>
    private Vector2 Joint(Vector2 there, Vector2 outside) => InTown(there) ? there + Geo.Normalize(there - outside) * 6 : Nearest(there).At;

    private bool Free(Vector2 p, float margin) =>
        _map.Passable(p, MoveClass.Wheeled)
        && _map.Passable(p + new Vector2(margin, 0), MoveClass.Wheeled)
        && _map.Passable(p - new Vector2(margin, 0), MoveClass.Wheeled)
        && _map.Passable(p + new Vector2(0, margin), MoveClass.Wheeled)
        && _map.Passable(p - new Vector2(0, margin), MoveClass.Wheeled);

    /// <summary>Pulls the line smooth like a rubber band, but not across water, cliffs or oil wells. The first points can be kept in place.</summary>
    private void Relax(List<Vector2> line, int still)
    {
        // first in long arcs, then ever finer
        foreach (var (reach, rounds, margin) in new[] { (9, 40, 13f), (4, 40, 13f), (1, 50, 13f), (1, 24, 7f) })
            for (int round = 0; round < rounds; round++)
            for (int i = 1 + still; i < line.Count - 1; i++)
            {
                int k = Math.Min(reach, Math.Min(i, line.Count - 1 - i));
                Vector2 p = line[i] * 0.4f + (line[i - k] + line[i + k]) * 0.3f;
                if (Free(p, margin))
                    line[i] = p;
            }
    }

    /// <summary>
    /// Follows the line like a vehicle that can only turn in a wide circle, so that every bend becomes an arc.
    /// Where there is no room for that, the line stays as it is.
    /// </summary>
    private List<Vector2> Driven(List<Vector2> line, Vector2 ahead)
    {
        const float step = 8,
            look = 56;
        if (line.Count < 6)
            return line;
        float heading = Geo.Angle(ahead != default ? ahead : line[Math.Min(4, line.Count - 1)] - line[0]);
        Vector2 p = line[0];
        var road = new List<Vector2> { p };
        int near = 0;
        for (int guard = line.Count * 4; guard > 0; guard--)
        {
            while (near + 1 < line.Count && Vector2.Distance(line[near + 1], p) <= Vector2.Distance(line[near], p) + 0.5f)
                near++;
            float left = Vector2.Distance(p, line[^1]);
            if (left < step * 1.6f)
            {
                road.Add(line[^1]);
                return road;
            }
            Vector2 goal = line[Math.Min(line.Count - 1, near + (int)(look / Sample))];
            heading = Geo.TurnTowards(heading, Geo.Angle(goal - p), step / Bend);
            p += Geo.Dir(heading) * step;
            if (!Free(p, 6) || _map.Kind[_map.IndexOf(p)] == Ground.Bridge)
                return line;
            road.Add(p);
        }
        return line;
    }

    /// <summary>
    /// Builds the bed of the road: level from side to side, without bumps along the way, in cuttings through hills
    /// and on embankments across streams.
    /// </summary>
    private void Level(List<Vector2> road)
    {
        var points = new List<Vector2>();
        for (int i = 1; i < road.Count; i++)
        {
            int n = Math.Max(1, (int)(Vector2.Distance(road[i - 1], road[i]) / 4));
            for (int k = 0; k < n; k++)
                points.Add(Vector2.Lerp(road[i - 1], road[i], k / (float)n));
        }
        points.Add(road[^1]);
        // the ends join roads that are there already, so they keep their height
        var high = points.Select(p => MathF.Max(1.9f, _map.HeightAt(_map.Clamp(p)))).ToArray();
        for (int round = 0; round < 60; round++)
        for (int i = 1; i < high.Length - 1; i++)
        {
            int k = Math.Min(4, Math.Min(i, high.Length - 1 - i));
            high[i] = high[i] * 0.4f + (high[i - k] + high[i + k]) * 0.3f;
        }
        const float half = Width / 2 + 2.5f,
            reach = half + Shoulder;
        var bed = new Dictionary<int, (float Far, float High)>();
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 p = points[i];
            for (int y = (int)((p.Y - reach) / GameMap.Step); y <= (int)((p.Y + reach) / GameMap.Step) + 1; y++)
            for (int x = (int)((p.X - reach) / GameMap.Step); x <= (int)((p.X + reach) / GameMap.Step) + 1; x++)
            {
                if (x < 0 || y < 0 || x >= _map.Row || y >= _map.Rows)
                    continue;
                float far = Vector2.Distance(new Vector2(x, y) * GameMap.Step, p);
                int at = y * _map.Row + x;
                if (far < reach && (!bed.TryGetValue(at, out var best) || far < best.Far))
                    bed[at] = (far, high[i]);
            }
        }
        var cells = new HashSet<int>();
        foreach (var (at, (far, h)) in bed)
        {
            int x = at % _map.Row / GameMap.Fine,
                y = at / _map.Row / GameMap.Fine;
            int cell = _map.Index(Math.Min(x, _map.W - 1), Math.Min(y, _map.H - 1));
            if (_map.Kind[cell] == Ground.Bridge)
                continue;
            float t = Math.Clamp((far - half) / Shoulder, 0, 1);
            _map.Heights[at] += (h - _map.Heights[at]) * (1 - t * t * (3 - 2 * t));
            cells.Add(cell);
        }
        foreach (int cell in cells)
        {
            int x = cell % _map.W,
                y = cell / _map.W;
            if (_map.Kind[cell] is not (Ground.Bridge or Ground.Road or Ground.Urban) && x > 0 && y > 0 && x < _map.W - 1 && y < _map.H - 1)
                _map.Kind[cell] = _map.NaturalKind(cell);
        }
    }

    /// <summary>Metres from one place to another along the roads that exist, or infinite if it is further than the limit.</summary>
    private float Along(Vector2 from, Vector2 to, float limit)
    {
        var far = new Dictionary<int, float>();
        var open = new PriorityQueue<int, float>();
        int goal = _map.IndexOf(_map.Clamp(to)),
            start = _map.IndexOf(_map.Clamp(from));
        far[start] = 0;
        open.Enqueue(start, 0);
        while (open.TryDequeue(out int cell, out float so))
        {
            if (so > far[cell])
                continue;
            int x = cell % _map.W,
                y = cell / _map.W;
            if (Vector2.Distance(_map.Center(x, y), to) < GameMap.Cell * 1.1f)
                return so;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx | dy) == 0 || !_map.Inside(x + dx, y + dy))
                    continue;
                int next = _map.Index(x + dx, y + dy);
                float then = so + GameMap.Cell * (dx != 0 && dy != 0 ? 1.4142f : 1);
                if (
                    then > limit
                    || next != goal && _map.Kind[next] is not (Ground.Road or Ground.Bridge)
                    || then >= far.GetValueOrDefault(next, float.MaxValue)
                )
                    continue;
                far[next] = then;
                open.Enqueue(next, then);
            }
        }
        return float.MaxValue;
    }

    /// <summary>Leaves out points on straight pieces.</summary>
    private static List<Vector2> Thinned(List<Vector2> line)
    {
        var result = new List<Vector2> { line[0] };
        int from = 0;
        for (int i = 2; i < line.Count; i++)
        {
            bool straight = i - from <= 12;
            for (int k = from + 1; k < i && straight; k++)
                straight = Geo.SegmentDistance(line[k], line[from], line[i]) < 0.35f;
            if (straight)
                continue;
            from = i - 1;
            result.Add(line[from]);
        }
        result.Add(line[^1]);
        return result;
    }

    // ----- building -----------------------------------------------------------------

    private void Draw(List<Vector2> line)
    {
        for (int i = 1; i < line.Count; i++)
        {
            _map.Roads.Add((line[i - 1], line[i], Width));
            Paint(line[i - 1], line[i]);
        }
    }

    /// <summary>Marks the cells under a road, where vehicles drive faster and nothing grows.</summary>
    private void Paint(Vector2 a, Vector2 b)
    {
        float len = Vector2.Distance(a, b);
        for (float t = 0; t <= len; t += 3)
        {
            Vector2 p = Vector2.Lerp(a, b, len < 0.01f ? 0 : t / len);
            var (cx, cy) = _map.CellOf(p);
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (_map.Inside(x, y) && Vector2.Distance(_map.Center(x, y), p) < 7.6f && _map.Kind[_map.Index(x, y)] is Ground.Land or Ground.Beach)
                    _map.Kind[_map.Index(x, y)] = Ground.Road;
        }
    }
}
