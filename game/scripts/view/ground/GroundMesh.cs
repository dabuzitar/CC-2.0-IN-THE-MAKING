using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>
/// The shape of the ground, cut into square pieces of 256 metres. Each piece is as fine as its distance to the
/// cameras asks for, and fine pieces are only made when a camera comes near, so that large maps cost no more than small ones.
/// </summary>
public partial class GroundMesh : Node3D
{
    /// <summary>Cells along one piece, and height points along it.</summary>
    private const int Span = 32,
        Points = Span * GameMap.Fine;

    /// <summary>Height points from one corner to the next, for every level of detail.</summary>
    private static readonly int[] Steps = [1, 2, 4, 8];

    /// <summary>The land behind the border of the map: rings that get coarser outwards. Width of the ring and size of its squares, in height points.</summary>
    private static readonly (int Wide, int Step)[] Rings = [(128, 4), (256, 8), (768, 16), (2048, 32)];

    private sealed class Piece
    {
        public required MeshInstance3D Node;
        public required int X,
            Y;
        public required Vector2 Middle;
        public readonly ArrayMesh?[] Shapes = new ArrayMesh?[Steps.Length];
        public int Shown = -1,
            Wanted;
        public float Far;
        public bool Changed;
    }

    private GameMap _map = null!;
    private readonly List<Piece> _pieces = [];
    private readonly float[] _reach = new float[Steps.Length];

    /// <param name="fine">Up to this distance the ground is drawn with every height point.</param>
    /// <param name="mountains">Height of the mountains on the horizon in metres, 0 for none.</param>
    public void Setup(GameMap map, Material soil, float fine, float mountains)
    {
        _map = map;
        _horizon = mountains;
        (_reach[0], _reach[1], _reach[2], _reach[3]) = (fine, fine * 2.6f, fine * 9, float.MaxValue);
        for (int y = 0; y < map.H; y += Span)
        for (int x = 0; x < map.W; x += Span)
        {
            var node = new MeshInstance3D { MaterialOverride = soil };
            AddChild(node);
            _pieces.Add(
                new Piece
                {
                    Node = node,
                    X = x * GameMap.Fine,
                    Y = y * GameMap.Fine,
                    Middle = new Vector2(x + Span / 2, y + Span / 2) * GameMap.Cell,
                }
            );
        }
        // the land behind the border: the map mirrored again and again, coarse and only to look at
        int from = 0;
        foreach (var (wide, step) in Rings)
        {
            Frame(-from, -from, map.Row - 1 + 2 * from, map.Rows - 1 + 2 * from, wide, step, soil);
            from += wide;
        }
    }

    /// <summary>Eight pieces of land around a rectangle.</summary>
    private void Frame(int x0, int y0, int w, int h, int wide, int step, Material soil)
    {
        foreach (int down in new[] { 0, 1, 2 })
        foreach (int right in new[] { 0, 1, 2 })
        {
            if (down == 1 && right == 1)
                continue;
            int x = right == 0 ? x0 - wide
                : right == 1 ? x0
                : x0 + w,
                y = down == 0 ? y0 - wide
                : down == 1 ? y0
                : y0 + h;
            AddChild(
                new MeshInstance3D
                {
                    Mesh = Shape(x, y, right == 1 ? w : wide, down == 1 ? h : wide, step),
                    MaterialOverride = soil,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                }
            );
        }
    }

    /// <summary>Metres of land that can be seen behind the border.</summary>
    public static float Rim => Rings.Sum(r => r.Wide) * GameMap.Step;

    /// <summary>Marks changed ground, for example a crater or the level ground under a new building.</summary>
    public void Reshape(int x0, int y0, int w, int h)
    {
        (x0, y0, w, h) = (x0 * GameMap.Fine, y0 * GameMap.Fine, w * GameMap.Fine, h * GameMap.Fine);
        foreach (var p in _pieces)
            if (x0 - 1 <= p.X + Points && x0 + w + 1 >= p.X && y0 - 1 <= p.Y + Points && y0 + h + 1 >= p.Y)
                p.Changed = true;
    }

    /// <summary>Chooses the detail of every piece and makes missing shapes, the nearest first.</summary>
    /// <param name="most">How many shapes may be made now.</param>
    public void Update(Vector3 eye, Vector3? second, int most)
    {
        foreach (var p in _pieces)
        {
            p.Far = Distance(p, eye);
            if (second is { } s)
                p.Far = MathF.Min(p.Far, Distance(p, s));
            int want = 0;
            while (p.Far > _reach[want])
                want++;
            // no flicker between two levels right at the limit
            if (p.Shown >= 0 && want > p.Shown && p.Far < _reach[p.Shown] * 1.15f)
                want = p.Shown;
            p.Wanted = want;
            if (p.Shapes[want] != null && !p.Changed)
                Show(p, want);
            // detail that has been left behind is given back
            if (p.Shapes[0] != null && p.Shown != 0 && p.Far > _reach[0] * 2.2f)
                p.Shapes[0] = null;
        }
        foreach (var p in _pieces.Where(p => p.Changed || p.Shapes[p.Wanted] == null).OrderBy(p => p.Far).Take(most).ToList())
        {
            if (p.Changed)
                Array.Clear(p.Shapes);
            p.Changed = false;
            p.Shapes[p.Wanted] = Shape(p.X, p.Y, Points, Points, Steps[p.Wanted]);
            Show(p, p.Wanted);
        }
    }

    private static void Show(Piece p, int level)
    {
        if (p.Node.Mesh == p.Shapes[level])
            return;
        p.Shown = level;
        p.Node.Mesh = p.Shapes[level];
        p.Node.CastShadow = level < 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
    }

    private float Distance(Piece p, Vector3 eye)
    {
        const float half = Span * GameMap.Cell / 2;
        float x = MathF.Max(0, MathF.Abs(eye.X - p.Middle.X) - half),
            y = MathF.Max(0, eye.Y - _map.Heights[(p.Y + Points / 2) * _map.Row + p.X + Points / 2]),
            z = MathF.Max(0, MathF.Abs(eye.Z - p.Middle.Y) - half);
        return MathF.Sqrt(x * x + y * y + z * z);
    }

    // ----- shapes -------------------------------------------------------------------

    /// <summary>Beyond the border the land is a mirror image of the map.</summary>
    private static int Mirror(int i, int last)
    {
        i = Math.Abs(i) % (2 * last);
        return i > last ? 2 * last - i : i;
    }

    /// <summary>Height of the ground, also far beyond the border: open sea where the border lies in the water, otherwise level land and then mountains.</summary>
    private float Corner(int x, int y)
    {
        float h = _map.Heights[Mirror(y, _map.Rows - 1) * _map.Row + Mirror(x, _map.Row - 1)];
        int ix = Math.Clamp(x, 0, _map.Row - 1),
            iy = Math.Clamp(y, 0, _map.Rows - 1);
        float out2 = (x - ix) * (float)(x - ix) + (y - iy) * (float)(y - iy);
        if (out2 <= 0)
            return h;
        float far = MathF.Sqrt(out2) * GameMap.Step;
        // the coast does not run on in a straight line
        int bend = (int)(MathF.Sin(far / 260) * MathF.Min(far * 0.22f, 190) / GameMap.Step);
        float border = _map.Heights[Math.Clamp(iy + bend, 0, _map.Rows - 1) * _map.Row + Math.Clamp(ix + bend, 0, _map.Row - 1)],
            sea = Math.Clamp((1.5f - border) / 6, 0, 1) * Math.Clamp(far / 60, 0, 1);
        if (_horizon > 0 && far > 1500)
        {
            float px = x * GameMap.Step,
                py = y * GameMap.Step,
                ridge = 1 - MathF.Abs(_rough.GetNoise2D(px, py)) * 2.2f;
            h += MathF.Max(0, ridge) * (0.55f + 0.45f * _rough.GetNoise2D(py * 3 + 900, px * 3)) * _horizon * Mathf.SmoothStep(1500, 4200, far);
        }
        return Mathf.Lerp(h, -16, sea);
    }

    private float _horizon;
    private readonly FastNoiseLite _rough = new()
    {
        Seed = 11,
        NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
        Frequency = 1f / 2600,
        FractalOctaves = 4,
    };

    /// <summary>
    /// Height for a shape with squares of this size. Far land has squares wider than a stream. There the ground stays
    /// below the water in every square that a stream touches, or the stream would break up into puddles.
    /// </summary>
    private float Corner(int x, int y, int step)
    {
        float h = Corner(x, y);
        if (step < 8)
            return h;
        float low = h;
        for (int dy = -step / 2; dy <= step / 2; dy += 2)
        for (int dx = -step / 2; dx <= step / 2; dx += 2)
            low = MathF.Min(low, Corner(x + dx, y + dy));
        return low < 0 ? low : h;
    }

    /// <summary>Like Corner, but where a ring of far land touches the next one it follows the straight edges of the coarser ring, so that no gap opens.</summary>
    private float Seam(int x, int y, int own)
    {
        int from = 0;
        for (int i = 0; i + 1 < Rings.Length; i++)
        {
            from += Rings[i].Wide;
            int step = Rings[i + 1].Step,
                right = _map.Row - 1 + from,
                down = _map.Rows - 1 + from;
            if ((x == -from || x == right) && y >= -from && y <= down)
                return Between(y, step, k => Corner(x, k, step));
            if ((y == -from || y == down) && x >= -from && x <= right)
                return Between(x, step, k => Corner(k, y, step));
        }
        return Corner(x, y, own);
        static float Between(int at, int step, Func<int, float> height)
        {
            int a = (int)MathF.Floor(at / (float)step) * step;
            return Mathf.Lerp(height(a), height(a + step), (at - a) / (float)step);
        }
    }

    /// <summary>A rectangle of ground. Around it hangs a short skirt that closes the gaps to coarser neighbours.</summary>
    private ArrayMesh Shape(int x0, int y0, int across, int down, int step)
    {
        int w = across / step,
            h = down / step,
            row = w + 1,
            rim = 2 * (w + h),
            own = row * (h + 1);
        var pos = new Vector3[own + rim];
        var nrm = new Vector3[own + rim];
        var idx = new int[(w * h + rim) * 6];
        for (int y = 0; y <= h; y++)
        for (int x = 0; x <= w; x++)
        {
            int gx = x0 + x * step,
                gy = y0 + y * step;
            pos[y * row + x] = new Vector3(gx * GameMap.Step, Seam(gx, gy, step), gy * GameMap.Step);
            nrm[y * row + x] = new Vector3(
                Corner(gx - step, gy) - Corner(gx + step, gy),
                GameMap.Step * 2 * step,
                Corner(gx, gy - step) - Corner(gx, gy + step)
            ).Normalized();
        }
        int k = 0;
        void Face(int a, int b, int c)
        {
            idx[k++] = a;
            idx[k++] = b;
            idx[k++] = c;
        }
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int a = y * row + x,
                b = a + 1,
                c = a + row,
                d = c + 1;
            // split every square along the shorter diagonal, so that ridges and craters do not look like saw teeth
            if (MathF.Abs(pos[a].Y - pos[d].Y) < MathF.Abs(pos[b].Y - pos[c].Y))
            {
                Face(a, b, d);
                Face(a, d, c);
            }
            else
            {
                Face(a, b, c);
                Face(b, d, c);
            }
        }
        // once around the outline, clockwise as seen from above
        int Outline(int i)
        {
            i %= rim;
            return i < w ? i
                : i < w + h ? (i - w) * row + w
                : i < 2 * w + h ? h * row + w - (i - w - h)
                : (h - (i - 2 * w - h)) * row;
        }
        float depth = step > Steps[^1] ? 1 : 1.5f + step * 2.2f;
        for (int i = 0; i < rim; i++)
        {
            int p = Outline(i),
                q = Outline(i + 1),
                p2 = own + i,
                q2 = own + (i + 1) % rim;
            pos[p2] = pos[p] - new Vector3(0, depth, 0);
            nrm[p2] = nrm[p];
            Face(q, p, p2);
            Face(q, p2, q2);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pos;
        arrays[(int)Mesh.ArrayType.Normal] = nrm;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
