using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Distance map towards one destination. A whole group can follow the same field,
/// so ordering fifty tanks costs the same as ordering one.
/// </summary>
public sealed class FlowField
{
    public int Target;
    public MoveClass Move;
    public int Version;
    public int LastUsed;
    public float[] Distance = [];
}

public sealed class Pathfinder
{
    private readonly GameMap _map;
    private readonly float[] _cost;
    private readonly int[] _from, _stamp;
    private readonly PriorityQueue<int, float> _open = new();
    private readonly Dictionary<(int, MoveClass), FlowField> _fields = [];
    private readonly Dictionary<MoveClass, (int Version, int[] Region)> _regions = [];
    private int _search;

    private static readonly (int X, int Y, float Len)[] Steps =
        [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f)];

    public Pathfinder(GameMap map)
    {
        _map = map;
        _cost = new float[map.W * map.H];
        _from = new int[map.W * map.H];
        _stamp = new int[map.W * map.H];
    }

    /// <summary>Extra cost next to walls keeps vehicles from scraping along buildings.</summary>
    private float EnterCost(int x, int y, MoveClass m)
    {
        int i = _map.Index(x, y);
        float c = _map.CostOf(i, m);
        if (m == MoveClass.Foot) return c;
        if ((x > 0 && !_map.Passable(i - 1, m)) || (x < _map.W - 1 && !_map.Passable(i + 1, m)) ||
            (y > 0 && !_map.Passable(i - _map.W, m)) || (y < _map.H - 1 && !_map.Passable(i + _map.W, m))) c += 0.9f;
        return c;
    }

    private bool CanStep(int x, int y, int dx, int dy, MoveClass m)
    {
        int nx = x + dx, ny = y + dy;
        if (!_map.Inside(nx, ny) || !_map.Passable(_map.Index(nx, ny), m)) return false;
        return dx == 0 || dy == 0 || (_map.Passable(_map.Index(nx, y), m) && _map.Passable(_map.Index(x, ny), m));
    }

    /// <summary>Route for a single unit. Returns the way to the closest reachable point if the goal is cut off.</summary>
    public List<Vector2>? FindPath(Vector2 from, Vector2 to, MoveClass m)
    {
        int start = _map.NearestPassable(from, m, 6), goal = _map.NearestPassable(to, m);
        if (start < 0 || goal < 0) return null;
        if (start == goal || _map.ClearLine(from, to, m)) return [_map.Passable(to, m) ? to : _map.Center(goal)];

        int w = _map.W, gx = goal % w, gy = goal / w, best = start;
        float bestH = float.MaxValue;
        _search++;
        _open.Clear();
        _cost[start] = 0; _from[start] = -1; _stamp[start] = _search;
        _open.Enqueue(start, 0);
        int budget = 26000;

        while (_open.TryDequeue(out int cur, out _) && budget-- > 0)
        {
            int cx = cur % w, cy = cur / w;
            if (cur == goal) { best = cur; break; }
            float g = _cost[cur];
            foreach (var (dx, dy, len) in Steps)
            {
                if (!CanStep(cx, cy, dx, dy, m)) continue;
                int nx = cx + dx, ny = cy + dy, n = ny * w + nx;
                float ng = g + len * EnterCost(nx, ny, m);
                if (_stamp[n] == _search && _cost[n] <= ng) continue;
                _stamp[n] = _search; _cost[n] = ng; _from[n] = cur;
                int ax = Math.Abs(nx - gx), ay = Math.Abs(ny - gy);
                float h = (Math.Max(ax, ay) + 0.4142f * Math.Min(ax, ay)) * 0.85f;
                if (h < bestH) { bestH = h; best = n; }
                _open.Enqueue(n, ng + h);
            }
        }

        var cells = new List<Vector2>();
        for (int c = best; c != -1; c = _from[c]) cells.Add(_map.Center(c));
        cells.Reverse();
        if (best == goal && _map.Passable(to, m)) cells[^1] = to;
        return Smooth(from, cells, m);
    }

    /// <summary>Drops corners that can be walked straight past.</summary>
    private List<Vector2> Smooth(Vector2 from, List<Vector2> cells, MoveClass m)
    {
        var path = new List<Vector2>();
        Vector2 at = from;
        int i = 0;
        while (i < cells.Count)
        {
            int far = i;
            for (int j = Math.Min(cells.Count - 1, i + 14); j > i; j--)
                if (_map.ClearLine(at, cells[j], m, m == MoveClass.Foot ? 0.8f : 2f)) { far = j; break; }
            at = cells[far];
            path.Add(at);
            i = far + 1;
        }
        return path;
    }

    public FlowField? GetField(Vector2 to, MoveClass m, int tick)
    {
        int goal = _map.NearestPassable(to, m);
        if (goal < 0) return null;
        if (_fields.TryGetValue((goal, m), out var f) && f.Version == _map.Version) { f.LastUsed = tick; return f; }

        if (_fields.Count > 40)
        {
            (int, MoveClass) oldest = default;
            int age = int.MaxValue;
            foreach (var (k, v) in _fields) if (v.LastUsed < age) { age = v.LastUsed; oldest = k; }
            _fields.Remove(oldest);
        }
        f = Build(goal, m, f?.Distance);
        f.LastUsed = tick;
        _fields[(goal, m)] = f;
        return f;
    }

    private FlowField Build(int goal, MoveClass m, float[]? reuse)
    {
        int w = _map.W;
        var dist = reuse ?? new float[_map.W * _map.H];
        Array.Fill(dist, float.MaxValue);
        _open.Clear();
        dist[goal] = 0;
        _open.Enqueue(goal, 0);
        while (_open.TryDequeue(out int cur, out float d))
        {
            if (d > dist[cur]) continue;
            int cx = cur % w, cy = cur / w;
            foreach (var (dx, dy, len) in Steps)
            {
                if (!CanStep(cx, cy, dx, dy, m)) continue;
                int nx = cx + dx, ny = cy + dy, n = ny * w + nx;
                float nd = d + len * EnterCost(nx, ny, m);
                if (nd >= dist[n]) continue;
                dist[n] = nd;
                _open.Enqueue(n, nd);
            }
        }
        return new FlowField { Target = goal, Move = m, Version = _map.Version, Distance = dist };
    }

    /// <summary>Direction to walk from this position, or zero when the field does not reach it.</summary>
    public Vector2 Follow(FlowField f, Vector2 pos)
    {
        var (x, y) = _map.CellOf(pos);
        int w = _map.W;
        float here = f.Distance[y * w + x], best = here;
        Vector2 dir = Vector2.Zero;
        foreach (var (dx, dy, _) in Steps)
        {
            int nx = x + dx, ny = y + dy;
            if (!_map.Inside(nx, ny)) continue;
            float d = f.Distance[ny * w + nx];
            if (d >= best || !(here == float.MaxValue || CanStep(x, y, dx, dy, f.Move))) continue;
            best = d;
            dir = _map.Center(nx, ny) - pos;
        }
        return Geo.Normalize(dir);
    }

    /// <summary>Connected areas; two points can reach each other when their region numbers match.</summary>
    public bool Connected(Vector2 a, Vector2 b, MoveClass m)
    {
        if (m is MoveClass.Hover or MoveClass.Jet) return true;
        int ia = _map.NearestPassable(a, m, 8), ib = _map.NearestPassable(b, m, 8);
        if (ia < 0 || ib < 0) return false;
        var r = Regions(m);
        return r[ia] == r[ib];
    }

    private int[] Regions(MoveClass m)
    {
        if (_regions.TryGetValue(m, out var cached) && cached.Version == _map.Version) return cached.Region;
        int n = _map.W * _map.H, w = _map.W, id = 0;
        var region = new int[n];
        var stack = new Stack<int>();
        for (int s = 0; s < n; s++)
        {
            if (region[s] != 0 || !_map.Passable(s, m)) continue;
            region[s] = ++id;
            stack.Push(s);
            while (stack.TryPop(out int c))
            {
                int cx = c % w, cy = c / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Steps[k].X, ny = cy + Steps[k].Y;
                    if (!_map.Inside(nx, ny)) continue;
                    int o = ny * w + nx;
                    if (region[o] == 0 && _map.Passable(o, m)) { region[o] = id; stack.Push(o); }
                }
            }
        }
        _regions[m] = (_map.Version, region);
        return region;
    }
}
