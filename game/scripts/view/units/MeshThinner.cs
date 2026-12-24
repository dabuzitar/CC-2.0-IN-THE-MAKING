using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Meridian.View;

/// <summary>
/// Shapes for the distance. Our models are put together from many separate pieces: the walls of a hall, a pipe, a railing.
/// Small pieces are left out, the large ones stay exactly as they are, so nothing loses its walls or its outline.
/// </summary>
public static class MeshThinner
{
    /// <summary>Round pieces with more triangles than this are made coarser as well.</summary>
    private const int Round = 260;

    private sealed class Piece
    {
        public readonly List<int> Corners = [];
        public float Area;
        public bool Painted;
    }

    /// <param name="smallest">Pieces whose surface is a smaller share of the whole box around the model are left out.</param>
    /// <param name="most">Share of the triangles that may remain; more small pieces go until this is reached.</param>
    public static Mesh Thin(Mesh mesh, float smallest, float most)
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
        var keep = new List<int>();
        var round = new List<int>();
        // panels in the colour of the owner always stay: they show from far away whose unit it is
        foreach (var p in pieces.OrderByDescending(p => p.Painted).ThenByDescending(p => p.Area))
        {
            if (!p.Painted && (p.Area < whole * smallest || keep.Count + round.Count > index.Length * most))
                continue;
            (p.Corners.Count > Round * 3 ? round : keep).AddRange(p.Corners);
        }
        if (round.Count > 0)
            keep.AddRange(Coarser(arrays, round, 0.45f));
        if (keep.Count == 0 || keep.Count > index.Length * 0.93f)
            return mesh;
        arrays[(int)Mesh.ArrayType.Index] = keep.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        result.SurfaceSetMaterial(0, mesh.SurfaceGetMaterial(0));
        return result;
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
