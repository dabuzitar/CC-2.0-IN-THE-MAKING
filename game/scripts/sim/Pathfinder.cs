using System;
using System.Collections.Generic;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>
/// Distance map towards one destination. A whole group can follow the same field, so ordering
/// fifty tanks costs the same as ordering one. It only covers the blocks along the way.
/// </summary>
public sealed class FlowField
{
    public int Target;
    public MoveClass Move;

    /// <summary>Map version it was calculated for.</summary>
    public int Stamp;
    public int LastUsed;

    /// <summary>Distances of the 64 cells of every block that belongs to the way; null elsewhere.</summary>
    public float[]?[] Tiles = [];
    public readonly List<int> Blocks = [];

    /// <summary>Blocks were added since the last calculation.</summary>
    public bool Dirty = true;

    /// <summary>For every area of the atlas the next one towards the destination.</summary>
    public int[] Next = [];
    private int _checked;
    private bool _stale;

    /// <summary>Something was built or destroyed on the way.</summary>
    public bool Stale(GameMap map)
    {
        if (_stale || _checked == map.Version)
            return _stale;
        _checked = map.Version;
        foreach (int b in Blocks)
            if (map.BlockStamp[b] > Stamp)
                return _stale = true;
        return false;
    }
}

/// <summary>
/// Finds routes. Long distances are first planned on an atlas of connected areas (blocks of 8 x 8 cells);
/// the exact way is then only searched inside the blocks along that plan. That keeps big maps cheap.
/// </summary>
public sealed class Pathfinder
{
    private const int B = GameMap.Block,
        Parts = 16;
    private readonly GameMap _map;
    private readonly float[] _cost;
    private readonly int[] _from,
        _stamp,
        _corridor;

    /// <summary>For every water cell the distance to the shore in cells, up to 6. Large ships keep away from it where they can.</summary>
    private readonly byte[] _shore;
    private readonly PriorityQueue<int, float> _open = new();
    private readonly Dictionary<(int, MoveClass), FlowField> _fields = [];
    private readonly Atlas _land,
        _sea;
    private readonly List<int> _chain = [],
        _way = [];
    private int _search,
        _mark;

    /// <summary>Cells looked at so far. Lets the caller spread expensive searches over several steps.</summary>
    public long Work { get; private set; }

    private static readonly (int X, int Y, float Len)[] Steps =
    [
        (1, 0, 1),
        (-1, 0, 1),
        (0, 1, 1),
        (0, -1, 1),
        (1, 1, 1.4142f),
        (1, -1, 1.4142f),
        (-1, 1, 1.4142f),
        (-1, -1, 1.4142f),
    ];

    public Pathfinder(GameMap map)
    {
        _map = map;
        _cost = new float[map.W * map.H];
        _from = new int[map.W * map.H];
        _stamp = new int[map.W * map.H];
        _corridor = new int[map.BlockStamp.Length];
        _shore = Shore(map);
        _land = new Atlas(map, MoveClass.Tracked);
        _sea = new Atlas(map, MoveClass.Ship);
    }

    private static byte[] Shore(GameMap map)
    {
        var d = new byte[map.W * map.H];
        if (!map.HasSea)
            return d;
        for (int i = 0; i < d.Length; i++)
            d[i] = map.Passable(i, MoveClass.Ship) ? (byte)6 : (byte)0;
        for (byte ring = 1; ring < 6; ring++)
        for (int y = 1; y < map.H - 1; y++)
        for (int x = 1; x < map.W - 1; x++)
        {
            int i = y * map.W + x;
            if (d[i] == 6 && (d[i - 1] == ring - 1 || d[i + 1] == ring - 1 || d[i - map.W] == ring - 1 || d[i + map.W] == ring - 1))
                d[i] = ring;
        }
        return d;
    }

    private Atlas For(MoveClass m)
    {
        var a = m == MoveClass.Ship ? _sea : _land;
        a.Refresh();
        return a;
    }

    /// <summary>Extra cost next to walls keeps vehicles from scraping along buildings.</summary>
    private float EnterCost(int x, int y, MoveClass m)
    {
        int i = _map.Index(x, y);
        float c = _map.CostOf(i, m);
        if (m == MoveClass.Foot)
            return c;
        if (m == MoveClass.Ship)
            return c + (6 - _shore[i]) * 0.7f;
        if (
            (x > 0 && !_map.Passable(i - 1, m))
            || (x < _map.W - 1 && !_map.Passable(i + 1, m))
            || (y > 0 && !_map.Passable(i - _map.W, m))
            || (y < _map.H - 1 && !_map.Passable(i + _map.W, m))
        )
            c += 0.9f;
        return c;
    }

    private bool CanStep(int x, int y, int dx, int dy, MoveClass m)
    {
        int nx = x + dx,
            ny = y + dy;
        if (!_map.Inside(nx, ny) || !_map.Passable(_map.Index(nx, ny), m))
            return false;
        return dx == 0 || dy == 0 || (_map.Passable(_map.Index(nx, y), m) && _map.Passable(_map.Index(x, ny), m));
    }

    private int BlockOf(int cell) => cell / _map.W / B * _map.BlocksX + cell % _map.W / B;

    // ----- single routes --------------------------------------------------

    /// <summary>Route for a single unit. Returns the way to the closest reachable point if the goal is cut off.</summary>
    public List<Vector2>? FindPath(Vector2 from, Vector2 to, MoveClass m)
    {
        int start = _map.NearestPassable(from, m, 6),
            goal = _map.NearestPassable(to, m);
        if (start < 0 || goal < 0)
            return null;
        if (start == goal || (Vector2.DistanceSquared(from, to) < 300 * 300 && _map.ClearLine(from, to, m)))
            return [_map.Passable(to, m) ? to : _map.Center(goal)];

        var atlas = For(m);
        int a = atlas.Node[start],
            z = atlas.Node[goal];
        if (a < 0)
            return null;
        bool cut = z < 0 || atlas.Area[a] != atlas.Area[z];
        if (cut)
        {
            goal = atlas.NearestCell(atlas.Area[a], to);
            if (goal < 0 || goal == start)
                return null;
            z = atlas.Node[goal];
        }
        if (!atlas.Plan(a, z, m, _chain))
            return null;
        Work += 200;
        Mark(_chain);

        int w = _map.W,
            gx = goal % w,
            gy = goal / w,
            best = start;
        float bestH = float.MaxValue;
        _search++;
        _open.Clear();
        _cost[start] = 0;
        _from[start] = -1;
        _stamp[start] = _search;
        _open.Enqueue(start, 0);
        while (_open.TryDequeue(out int cur, out _))
        {
            Work++;
            int cx = cur % w,
                cy = cur / w;
            if (cur == goal)
            {
                best = cur;
                break;
            }
            float g = _cost[cur];
            foreach (var (dx, dy, len) in Steps)
            {
                if (!CanStep(cx, cy, dx, dy, m))
                    continue;
                int nx = cx + dx,
                    ny = cy + dy,
                    n = ny * w + nx;
                if (_corridor[ny / B * _map.BlocksX + nx / B] != _mark)
                    continue;
                float ng = g + len * EnterCost(nx, ny, m);
                if (_stamp[n] == _search && _cost[n] <= ng)
                    continue;
                _stamp[n] = _search;
                _cost[n] = ng;
                _from[n] = cur;
                int ax = Math.Abs(nx - gx),
                    ay = Math.Abs(ny - gy);
                float h = (Math.Max(ax, ay) + 0.4142f * Math.Min(ax, ay)) * 0.85f;
                if (h < bestH)
                {
                    bestH = h;
                    best = n;
                }
                _open.Enqueue(n, ng + h);
            }
        }

        var cells = new List<Vector2>();
        for (int c = best; c != -1; c = _from[c])
            cells.Add(_map.Center(c));
        cells.Reverse();
        if (best == goal && !cut && _map.Passable(to, m))
            cells[^1] = to;
        return Smooth(from, cells, m);
    }

    /// <summary>Allows the blocks along a plan and those around them.</summary>
    private void Mark(List<int> chain)
    {
        _mark++;
        foreach (int node in chain)
        {
            int b = node / Parts,
                bx = b % _map.BlocksX,
                by = b / _map.BlocksX;
            for (int y = Math.Max(0, by - 1); y <= Math.Min(_map.BlocksY - 1, by + 1); y++)
            for (int x = Math.Max(0, bx - 1); x <= Math.Min(_map.BlocksX - 1, bx + 1); x++)
                _corridor[y * _map.BlocksX + x] = _mark;
        }
    }

    /// <summary>A straight line without obstacles, and without worse ground than that. Otherwise a short cut would leave the road or lead through a marsh.</summary>
    public bool Even(Vector2 a, Vector2 b, MoveClass m, float worst)
    {
        if (!_map.ClearLine(a, b, m, m == MoveClass.Foot ? 0.8f : 2f))
            return false;
        Vector2 d = b - a;
        int n = (int)(d.Length() / (GameMap.Cell * 0.6f)) + 1;
        for (int i = 1; i <= n; i++)
            if (_map.CostOf(_map.IndexOf(a + d * i / n), m) > worst + 0.12f)
                return false;
        return true;
    }

    /// <summary>Drops corners that can be walked straight past.</summary>
    private List<Vector2> Smooth(Vector2 from, List<Vector2> cells, MoveClass m)
    {
        var path = new List<Vector2>();
        Vector2 at = from;
        int i = 0;
        while (i < cells.Count)
        {
            int far = i,
                end = Math.Min(cells.Count - 1, i + 14);
            float worst = _map.CostOf(_map.IndexOf(at), m);
            for (int j = i; j <= end; j++)
                worst = MathF.Max(worst, _map.CostOf(_map.IndexOf(cells[j]), m));
            for (int j = end; j > i; j -= j - i > 6 ? 2 : 1)
                if (Even(at, cells[j], m, worst))
                {
                    far = j;
                    break;
                }
            at = cells[far];
            path.Add(at);
            i = far + 1;
        }
        return path;
    }

    // ----- shared routes for groups ---------------------------------------

    /// <summary>The field towards a place, widened so that it also covers the way from this position.</summary>
    public FlowField? GetField(Vector2 to, MoveClass m, int tick, Vector2 from)
    {
        int goal = _map.NearestPassable(to, m);
        if (goal < 0)
            return null;
        var atlas = For(m);
        if (!_fields.TryGetValue((goal, m), out var f) || f.Stale(_map))
        {
            if (_fields.Count > 24)
            {
                (int, MoveClass) oldest = default;
                int age = int.MaxValue;
                foreach (var (k, v) in _fields)
                    if (v.LastUsed < age)
                    {
                        age = v.LastUsed;
                        oldest = k;
                    }
                _fields.Remove(oldest);
            }
            if (atlas.Node[goal] < 0)
                return null;
            f = new FlowField
            {
                Target = goal,
                Move = m,
                Stamp = _map.Version,
                Tiles = new float[]?[_map.BlockStamp.Length],
                Next = atlas.Towards(atlas.Node[goal], m),
            };
            _fields[(goal, m)] = f;
        }
        f.LastUsed = tick;

        int start = _map.NearestPassable(from, m, 6),
            node = start < 0 ? -1 : atlas.Node[start];
        if (node < 0 || f.Next[node] < 0)
            return null;
        for (int guard = 0; node >= 0 && guard < 4000; guard++)
        {
            int b = node / Parts,
                bx = b % _map.BlocksX,
                by = b / _map.BlocksX;
            for (int y = Math.Max(0, by - 1); y <= Math.Min(_map.BlocksY - 1, by + 1); y++)
            for (int x = Math.Max(0, bx - 1); x <= Math.Min(_map.BlocksX - 1, bx + 1); x++)
            {
                int k = y * _map.BlocksX + x;
                if (f.Tiles[k] != null)
                    continue;
                f.Tiles[k] = new float[B * B];
                f.Blocks.Add(k);
                f.Dirty = true;
            }
            if (f.Next[node] == node)
                break;
            node = f.Next[node];
        }
        return f;
    }

    private static int InTile(int x, int y) => (y & (B - 1)) * B + (x & (B - 1));

    private void Fill(FlowField f)
    {
        f.Dirty = false;
        foreach (int b in f.Blocks)
            Array.Fill(f.Tiles[b]!, float.MaxValue);
        int w = _map.W,
            gx = f.Target % w,
            gy = f.Target / w;
        if (f.Tiles[BlockOf(f.Target)] is not { } first)
            return;
        _open.Clear();
        first[InTile(gx, gy)] = 0;
        _open.Enqueue(f.Target, 0);
        while (_open.TryDequeue(out int cur, out float d))
        {
            int cx = cur % w,
                cy = cur / w;
            if (d > f.Tiles[cy / B * _map.BlocksX + cx / B]![InTile(cx, cy)])
                continue;
            Work++;
            foreach (var (dx, dy, len) in Steps)
            {
                if (!CanStep(cx, cy, dx, dy, f.Move))
                    continue;
                int nx = cx + dx,
                    ny = cy + dy;
                if (f.Tiles[ny / B * _map.BlocksX + nx / B] is not { } tile)
                    continue;
                float nd = d + len * EnterCost(nx, ny, f.Move);
                ref float have = ref tile[InTile(nx, ny)];
                if (nd >= have)
                    continue;
                have = nd;
                _open.Enqueue(ny * w + nx, nd);
            }
        }
    }

    /// <summary>The furthest point on the way that can be reached in a straight line. False when the field does not cover this place.</summary>
    /// <param name="worst">Cost of the worst ground on the way to it.</param>
    public bool Ahead(FlowField f, Vector2 pos, out Vector2 aim, out float worst)
    {
        const int Far = 14; // cells
        aim = pos;
        worst = _map.CostOf(_map.IndexOf(pos), f.Move);
        if (f.Dirty)
            Fill(f);
        var (x, y) = _map.CellOf(pos);
        if (f.Tiles[y / B * _map.BlocksX + x / B] is not { } own)
            return false;
        float here = own[InTile(x, y)];
        _way.Clear();
        while (_way.Count < Far && here > 0)
        {
            float best = here;
            int bx = -1,
                by = -1;
            foreach (var (dx, dy, _) in Steps)
            {
                int nx = x + dx,
                    ny = y + dy;
                if (!_map.Inside(nx, ny) || f.Tiles[ny / B * _map.BlocksX + nx / B] is not { } tile)
                    continue;
                float d = tile[InTile(nx, ny)];
                if (d >= best || !(here == float.MaxValue || CanStep(x, y, dx, dy, f.Move)))
                    continue;
                best = d;
                (bx, by) = (nx, ny);
            }
            if (bx < 0)
                break;
            (x, y, here) = (bx, by, best);
            _way.Add(_map.Index(x, y));
            worst = MathF.Max(worst, _map.CostOf(_way[^1], f.Move));
        }
        if (_way.Count == 0)
            return false;
        for (int i = _way.Count - 1; i > 0; i -= i > 6 ? 2 : 1)
            if (Even(pos, _map.Center(_way[i]), f.Move, worst))
            {
                aim = _map.Center(_way[i]);
                return true;
            }
        aim = _map.Center(_way[0]);
        return true;
    }

    /// <summary>True when a place is clearly nearer to the destination of the field than another one.</summary>
    public bool Onwards(FlowField f, Vector2 from, Vector2 to) => Left(f, to) < Left(f, from) - 0.6f * Vector2.Distance(from, to) / GameMap.Cell;

    /// <summary>Cost of the way that is left from here.</summary>
    private float Left(FlowField f, Vector2 pos)
    {
        var (x, y) = _map.CellOf(pos);
        return f.Tiles[y / B * _map.BlocksX + x / B] is { } tile ? tile[InTile(x, y)] : float.MaxValue;
    }

    // ----- questions ------------------------------------------------------

    /// <summary>True when a unit can get from one point to the other.</summary>
    public bool Connected(Vector2 a, Vector2 b, MoveClass m)
    {
        if (m is MoveClass.Hover or MoveClass.Jet or MoveClass.Wing)
            return true;
        int ia = _map.NearestPassable(a, m, 8),
            ib = _map.NearestPassable(b, m, 8);
        if (ia < 0 || ib < 0)
            return false;
        var atlas = For(m);
        int na = atlas.Node[ia],
            nb = atlas.Node[ib];
        return na >= 0 && nb >= 0 && atlas.Area[na] == atlas.Area[nb];
    }

    /// <summary>Connected pieces of ground inside every block, and which of them touch each other.</summary>
    private sealed class Atlas(GameMap map, MoveClass sample)
    {
        /// <summary>Piece number of every cell (block * 16 + piece), -1 where nobody can go.</summary>
        public readonly int[] Node = new int[map.W * map.H];

        /// <summary>Pieces with the same number are connected with each other.</summary>
        public readonly int[] Area = new int[map.BlockStamp.Length * Parts];
        private readonly List<int>?[] _links = new List<int>?[map.BlockStamp.Length * Parts];
        private readonly Vector2[] _centre = new Vector2[map.BlockStamp.Length * Parts];
        private readonly float[] _wheels = new float[map.BlockStamp.Length * Parts],
            _tracks = new float[map.BlockStamp.Length * Parts];
        private readonly float[] _cost = new float[map.BlockStamp.Length * Parts];
        private readonly int[] _from = new int[map.BlockStamp.Length * Parts],
            _seen = new int[map.BlockStamp.Length * Parts];
        private readonly PriorityQueue<int, float> _open = new();
        private readonly Stack<int> _stack = new();
        private int _version = -1,
            _search;

        public void Refresh()
        {
            if (_version == map.Version)
                return;
            var dirty = new List<int>();
            for (int b = 0; b < map.BlockStamp.Length; b++)
                if (_version < 0 || map.BlockStamp[b] > _version)
                {
                    Split(b);
                    dirty.Add(b);
                }
            _version = map.Version;
            var relink = new HashSet<int>(dirty);
            foreach (int b in dirty)
            {
                int x = b % map.BlocksX,
                    y = b / map.BlocksX;
                if (x > 0)
                    relink.Add(b - 1);
                if (x < map.BlocksX - 1)
                    relink.Add(b + 1);
                if (y > 0)
                    relink.Add(b - map.BlocksX);
                if (y < map.BlocksY - 1)
                    relink.Add(b + map.BlocksX);
            }
            foreach (int b in relink)
                Link(b);
            Array.Clear(Area);
            int area = 0;
            for (int n = 0; n < Area.Length; n++)
            {
                if (_links[n] == null || Area[n] != 0)
                    continue;
                Area[n] = ++area;
                _stack.Push(n);
                while (_stack.TryPop(out int c))
                    foreach (int o in _links[c]!)
                        if (Area[o] == 0)
                        {
                            Area[o] = area;
                            _stack.Push(o);
                        }
            }
        }

        private void Split(int block)
        {
            int x0 = block % map.BlocksX * B,
                y0 = block / map.BlocksX * B,
                x1 = Math.Min(map.W, x0 + B),
                y1 = Math.Min(map.H, y0 + B),
                part = 0;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                Node[y * map.W + x] = -1;
            for (int k = 0; k < Parts; k++)
                _links[block * Parts + k] = null;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int s = y * map.W + x;
                if (Node[s] >= 0 || !map.Passable(s, sample) || part >= Parts)
                    continue;
                int id = block * Parts + part++,
                    count = 0;
                Vector2 sum = Vector2.Zero;
                float wheels = 0,
                    tracks = 0;
                Node[s] = id;
                _stack.Push(s);
                while (_stack.TryPop(out int c))
                {
                    int cx = c % map.W,
                        cy = c / map.W;
                    count++;
                    sum += map.Center(cx, cy);
                    wheels += map.CostOf(c, MoveClass.Wheeled);
                    tracks += map.CostOf(c, MoveClass.Tracked);
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = cx + Steps[k].X,
                            ny = cy + Steps[k].Y;
                        if (nx < x0 || ny < y0 || nx >= x1 || ny >= y1)
                            continue;
                        int o = ny * map.W + nx;
                        if (Node[o] < 0 && map.Passable(o, sample))
                        {
                            Node[o] = id;
                            _stack.Push(o);
                        }
                    }
                }
                _links[id] = [];
                _centre[id] = sum / count;
                _wheels[id] = wheels / count;
                _tracks[id] = tracks / count;
            }
        }

        private void Link(int block)
        {
            for (int k = 0; k < Parts; k++)
                _links[block * Parts + k]?.Clear();
            int x0 = block % map.BlocksX * B,
                y0 = block / map.BlocksX * B,
                x1 = Math.Min(map.W, x0 + B) - 1,
                y1 = Math.Min(map.H, y0 + B) - 1;
            for (int y = y0; y <= y1; y++)
            {
                Touching(x0, y, x0 - 1, y);
                Touching(x1, y, x1 + 1, y);
            }
            for (int x = x0; x <= x1; x++)
            {
                Touching(x, y0, x, y0 - 1);
                Touching(x, y1, x, y1 + 1);
            }
        }

        private void Touching(int x, int y, int ox, int oy)
        {
            if (!map.Inside(ox, oy))
                return;
            int a = Node[y * map.W + x],
                b = Node[oy * map.W + ox];
            if (a >= 0 && b >= 0 && _links[a] is { } l && !l.Contains(b))
                l.Add(b);
        }

        private float Between(int a, int b, MoveClass m)
        {
            var cost = m == MoveClass.Wheeled ? _wheels : _tracks;
            return Vector2.Distance(_centre[a], _centre[b]) * (cost[a] + cost[b]) * 0.5f;
        }

        /// <summary>Rough route from one piece to another.</summary>
        public bool Plan(int from, int to, MoveClass m, List<int> chain)
        {
            chain.Clear();
            _search++;
            _open.Clear();
            _cost[from] = 0;
            _from[from] = -1;
            _seen[from] = _search;
            _open.Enqueue(from, 0);
            bool found = false;
            while (_open.TryDequeue(out int cur, out _))
            {
                if (cur == to)
                {
                    found = true;
                    break;
                }
                foreach (int o in _links[cur]!)
                {
                    float c = _cost[cur] + Between(cur, o, m);
                    if (_seen[o] == _search && _cost[o] <= c)
                        continue;
                    _seen[o] = _search;
                    _cost[o] = c;
                    _from[o] = cur;
                    _open.Enqueue(o, c + Vector2.Distance(_centre[o], _centre[to]) * 0.85f);
                }
            }
            if (!found)
                return false;
            for (int n = to; n >= 0; n = _from[n])
                chain.Add(n);
            return true;
        }

        /// <summary>For every piece the next one on the way to the destination; the destination points at itself.</summary>
        public int[] Towards(int to, MoveClass m)
        {
            var next = new int[Area.Length];
            Array.Fill(next, -1);
            _search++;
            _open.Clear();
            _cost[to] = 0;
            _seen[to] = _search;
            next[to] = to;
            _open.Enqueue(to, 0);
            while (_open.TryDequeue(out int cur, out float d))
            {
                if (d > _cost[cur])
                    continue;
                foreach (int o in _links[cur]!)
                {
                    float c = d + Between(cur, o, m);
                    if (_seen[o] == _search && _cost[o] <= c)
                        continue;
                    _seen[o] = _search;
                    _cost[o] = c;
                    next[o] = cur;
                    _open.Enqueue(o, c);
                }
            }
            return next;
        }

        /// <summary>Cell of a connected area that is closest to a point outside of it.</summary>
        public int NearestCell(int area, Vector2 to)
        {
            int node = -1,
                best = -1;
            float dist = float.MaxValue;
            for (int n = 0; n < Area.Length; n++)
            {
                if (_links[n] == null || Area[n] != area)
                    continue;
                float d = Vector2.DistanceSquared(_centre[n], to);
                if (d < dist)
                {
                    dist = d;
                    node = n;
                }
            }
            if (node < 0)
                return -1;
            int x0 = node / Parts % map.BlocksX * B,
                y0 = node / Parts / map.BlocksX * B;
            dist = float.MaxValue;
            for (int y = y0; y < Math.Min(map.H, y0 + B); y++)
            for (int x = x0; x < Math.Min(map.W, x0 + B); x++)
            {
                int c = y * map.W + x;
                if (Node[c] != node)
                    continue;
                float d = Vector2.DistanceSquared(map.Center(c), to);
                if (d < dist)
                {
                    dist = d;
                    best = c;
                }
            }
            return best;
        }
    }
}
