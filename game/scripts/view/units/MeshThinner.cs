using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Meridian.View;

/// <summary>
/// Shapes for the distance. Our models are put together from many separate pieces: the walls of a hall, a pipe, a railing.
/// Only pieces too small to be seen are left out. Blocks lose their rounded edges and become plain boxes, round things get
/// fewer sides, and everything else stays exactly as it is. So nothing loses its walls, its wings or its outline.
/// </summary>
public static class MeshThinner
{
    /// <summary>A piece that fills this share of the box around it is a block.</summary>
    private const float Block = 0.88f;

    private static readonly Vector3[] Sides = [Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward];

    private sealed class Piece
    {
        public readonly List<int> Corners = [];
        public float Area;
        public bool Painted;
    }

    /// <param name="smallest">Pieces whose surface is a smaller share of the whole box around the model are left out.</param>
    /// <param name="round">Pieces with more triangles than this are made coarser.</param>
    public static Mesh Thin(Mesh mesh, float smallest, int round)
    {
        if (mesh is not ArrayMesh source || mesh.GetSurfaceCount() != 1)
            return mesh;
        var arrays = source.SurfaceGetArrays(0);
        var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (index.Length < 900)
            return mesh;
        var pieces = Pieces(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), arrays[(int)Mesh.ArrayType.Color].AsColorArray(), index);
        Vector3 box = mesh.GetAabb().Size;
        float whole = 2 * (box.X * box.Y + box.Y * box.Z + box.Z * box.X);
        var shape = new Shape(arrays);
        var smooth = new List<int>();
        foreach (var p in pieces)
        {
            // panels in the colour of the owner always stay: they show from far away whose unit it is
            if (!p.Painted && p.Area < whole * smallest)
                continue;
            if (p.Corners.Count > 36 && shape.AddBlock(p))
                continue;
            if (p.Corners.Count > round * 3)
                smooth.AddRange(p.Corners);
            else
                shape.Add(p.Corners);
        }
        if (smooth.Count > 0)
            shape.Add(Coarser(arrays, smooth, 0.45f));
        if (shape.Count == 0 || shape.Count > index.Length * 0.93f)
            return mesh;
        return shape.Build(mesh.SurfaceGetMaterial(0));
    }

    /// <summary>The new mesh. It only holds the corners that are really used, which saves memory on small graphics cards.</summary>
    private sealed class Shape(Godot.Collections.Array from)
    {
        private readonly Vector3[] _at = from[(int)Mesh.ArrayType.Vertex].AsVector3Array(),
            _normal = from[(int)Mesh.ArrayType.Normal].AsVector3Array();
        private readonly Color[] _paint = from[(int)Mesh.ArrayType.Color].AsColorArray();
        private readonly Vector2[] _uv = from[(int)Mesh.ArrayType.TexUV].AsVector2Array(),
            _shade = from[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        private readonly Dictionary<int, int> _known = [];
        private readonly List<Vector3> _places = [],
            _normals = [];
        private readonly List<Color> _paints = [];
        private readonly List<Vector2> _uvs = [],
            _shades = [];
        private readonly List<int> _index = [];

        public int Count => _index.Count;

        private int Corner(int like, Vector3 at, Vector3 normal)
        {
            _places.Add(at);
            _normals.Add(normal);
            if (_paint.Length > 0)
                _paints.Add(_paint[like]);
            if (_uv.Length > 0)
                _uvs.Add(_uv[like]);
            if (_shade.Length > 0)
                _shades.Add(_shade[like]);
            return _places.Count - 1;
        }

        public void Add(IEnumerable<int> corners)
        {
            foreach (int i in corners)
            {
                if (!_known.TryGetValue(i, out int k))
                    _known[i] = k = Corner(i, _at[i], _normal[i]);
                _index.Add(k);
            }
        }

        /// <summary>Puts a plain box in place of a block; every side keeps its own paint. False if the piece has another shape.</summary>
        public bool AddBlock(Piece p)
        {
            Vector3 low = _at[p.Corners[0]],
                high = low;
            foreach (int i in p.Corners)
                (low, high) = (low.Min(_at[i]), high.Max(_at[i]));
            Vector3 size = high - low;
            float box = 2 * (size.X * size.Y + size.Y * size.Z + size.Z * size.X);
            if (MathF.Min(size.X, MathF.Min(size.Y, size.Z)) < 0.02f || p.Area < box * Block)
                return false;
            foreach (Vector3 side in Sides)
            {
                // the largest triangle on this side shows its paint; an open side stays open
                (int like, float most) = (-1, 0);
                for (int i = 0; i + 2 < p.Corners.Count; i += 3)
                {
                    Vector3 cross = (_at[p.Corners[i + 1]] - _at[p.Corners[i]]).Cross(_at[p.Corners[i + 2]] - _at[p.Corners[i]]);
                    float area = MathF.Abs(cross.Dot(side));
                    if (_normal[p.Corners[i]].Dot(side) > 0.9f && area > most && area > cross.Length() * 0.9f)
                        (like, most) = (p.Corners[i], area);
                }
                if (like < 0)
                    continue;
                Vector3 middle = (low + high) / 2 + side * size / 2,
                    u = (side.Y != 0 ? Vector3.Right : Vector3.Up) * size / 2,
                    v = side.Cross(u.Normalized()) * size / 2;
                int a = Corner(like, middle - u - v, side),
                    b = Corner(like, middle + u - v, side),
                    c = Corner(like, middle + u + v, side),
                    d = Corner(like, middle - u + v, side);
                // the front of a triangle is clockwise
                _index.AddRange([a, c, b, a, d, c]);
            }
            return true;
        }

        public Mesh Build(Material material)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _places.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            if (_paints.Count > 0)
                arrays[(int)Mesh.ArrayType.Color] = _paints.ToArray();
            if (_uvs.Count > 0)
                arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
            if (_shades.Count > 0)
                arrays[(int)Mesh.ArrayType.TexUV2] = _shades.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _index.ToArray();
            var result = new ArrayMesh();
            result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            result.SurfaceSetMaterial(0, material);
            return result;
        }
    }

    /// <summary>Triangles that touch each other belong to one piece.</summary>
    private static List<Piece> Pieces(Vector3[] at, Color[] paint, int[] index)
    {
        // corners at the same place count as one, although they have different normals
        var same = new Dictionary<Vector3I, int>(at.Length);
        var spot = new int[at.Length];
        for (int i = 0; i < at.Length; i++)
        {
            var key = (Vector3I)(at[i] * 500).Round();
            if (!same.TryGetValue(key, out int first))
                same[key] = first = i;
            spot[i] = first;
        }
        var root = Enumerable.Range(0, at.Length).ToArray();
        int Root(int i)
        {
            while (root[i] != i)
                i = root[i] = root[root[i]];
            return i;
        }
        for (int i = 0; i + 2 < index.Length; i += 3)
        {
            int a = Root(spot[index[i]]);
            root[Root(spot[index[i + 1]])] = a;
            root[Root(spot[index[i + 2]])] = a;
        }
        var pieces = new Dictionary<int, Piece>();
        for (int i = 0; i + 2 < index.Length; i += 3)
        {
            int r = Root(spot[index[i]]);
            if (!pieces.TryGetValue(r, out var p))
                pieces[r] = p = new Piece();
            p.Corners.AddRange([index[i], index[i + 1], index[i + 2]]);
            p.Area += (at[index[i + 1]] - at[index[i]]).Cross(at[index[i + 2]] - at[index[i]]).Length() / 2;
            p.Painted |= paint.Length > 0 && paint[index[i]].A > 0.87f;
        }
        return [.. pieces.Values];
    }

    /// <summary>Fewer triangles for one smooth shape such as a fuselage or a dome.</summary>
    private static int[] Coarser(Godot.Collections.Array arrays, List<int> corners, float share)
    {
        arrays = arrays.Duplicate();
        arrays[(int)Mesh.ArrayType.Index] = corners.ToArray();
        var importer = new ImporterMesh();
        importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
        importer.GenerateLods(60, 25, []);
        int[] best = [.. corners];
        for (int i = 0; i < importer.GetSurfaceLodCount(0); i++)
        {
            var idx = importer.GetSurfaceLodIndices(0, i);
            if (idx.Length < corners.Count * share * 0.6f)
                break;
            best = idx;
        }
        return best;
    }
}
