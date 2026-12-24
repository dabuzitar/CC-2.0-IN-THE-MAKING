using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;

namespace Meridian.View;

/// <summary>One movable piece of a model. Known names: body, turret, gun, spinner, rotor, propeller, gear, leg_l, leg_r, door_l, crane ...</summary>
public sealed class ModelPart
{
    public string Name = "";
    public int Parent = -1;

    /// <summary>Position relative to the parent part.</summary>
    public Transform3D Rest = Transform3D.Identity;
    public Mesh? Mesh;

    /// <summary>The same shape with far fewer triangles, for weak computers and distant views.</summary>
    public Mesh? Simple;

    /// <summary>Material that came with the file, when it was not made by our own pipeline.</summary>
    public Material? Own;
}

public sealed class ModelMark
{
    public string Name = "";
    public int Part;
    public Vector3 Pos;
}

public sealed class Model
{
    public string Id = "";
    public ModelPart[] Parts = [];
    public ModelMark[] Marks = [];
    public Aabb Bounds;

    public int Find(string part)
    {
        for (int i = 0; i < Parts.Length; i++)
            if (Parts[i].Name == part)
                return i;
        return -1;
    }

    public ModelMark? Mark(string name) => Marks.FirstOrDefault(m => m.Name == name);
}

/// <summary>Reads .glb files the first time they are needed.</summary>
public static class ModelLibrary
{
    private static readonly Dictionary<string, Model?> Known = [];

    public static bool Exists(string id) => Known.TryGetValue(id, out var m) ? m != null : Content.Find($"models/{id}.glb") != null;

    /// <summary>The model, or a plain box when the file is missing, so a typing mistake never stops the game.</summary>
    public static Model Get(string id) => Load(id) ?? Load("material_crate") ?? new Model { Id = id };

    public static Model? Load(string id)
    {
        if (Known.TryGetValue(id, out var known))
            return known;
        string? path = Content.Find($"models/{id}.glb");
        Model? model = null;
        if (path == null)
            GD.PushWarning($"No model file for '{id}'");
        else
        {
            var state = new GltfState();
            var doc = new GltfDocument();
            if (doc.AppendFromFile(path, state) == Error.Ok && doc.GenerateScene(state) is { } scene)
            {
                model = Read(id, scene);
                scene.Free();
            }
            else
                GD.PushWarning($"Could not read {path}");
        }
        return Known[id] = model;
    }

    private static Model Read(string id, Node scene)
    {
        var parts = new List<ModelPart>();
        var marks = new List<ModelMark>();
        Visit(scene, -1, Transform3D.Identity, parts, marks);
        var model = new Model
        {
            Id = id,
            Parts = [.. parts],
            Marks = [.. marks],
        };
        bool first = true;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Mesh is not { } mesh)
                continue;
            var box = Global(model, i) * mesh.GetAabb();
            model.Bounds = first ? box : model.Bounds.Merge(box);
            first = false;
        }
        return model;
    }

    private static Transform3D Global(Model m, int i)
    {
        var t = m.Parts[i].Rest;
        for (int p = m.Parts[i].Parent; p >= 0; p = m.Parts[p].Parent)
            t = m.Parts[p].Rest * t;
        return t;
    }

    private static void Visit(Node node, int parent, Transform3D offset, List<ModelPart> parts, List<ModelMark> marks)
    {
        int self = parent;
        var local = node is Node3D n3 ? offset * n3.Transform : offset;
        string name = CleanName(node.Name);
        Mesh? mesh = node switch
        {
            MeshInstance3D mi => mi.Mesh,
            ImporterMeshInstance3D im => im.Mesh?.GetMesh(),
            _ => null,
        };
        if (mesh != null)
        {
            var part = new ModelPart
            {
                Name = name,
                Parent = parent,
                Rest = local,
                Mesh = mesh,
                Simple = Simplify(mesh),
            };
            if (mesh.SurfaceGetMaterial(0) is { ResourceName: not "model" } own && own.ResourceName != "")
                part.Own = own;
            self = parts.Count;
            parts.Add(part);
            local = Transform3D.Identity;
        }
        else if (node.GetChildCount() == 0 && node is Node3D && node.GetParent() != null)
        {
            marks.Add(
                new ModelMark
                {
                    Name = name,
                    Part = parent,
                    Pos = local.Origin,
                }
            );
            return;
        }
        foreach (var child in node.GetChildren())
            Visit(child, self, local, parts, marks);
    }

    /// <summary>"muzzle_3" and "body_001" become "muzzle" and "body".</summary>
    private static string CleanName(string n)
    {
        int i = n.LastIndexOf('_');
        return i > 0 && i < n.Length - 1 && n[(i + 1)..].All(char.IsDigit) ? n[..i] : n;
    }

    private static readonly Dictionary<(ulong, bool), Mesh?> Small = [];

    /// <summary>
    /// The shape for far away: about every sixth leaf card, enlarged so that the crown stays dense, or a strongly simplified solid.
    /// Null when nothing worth drawing is left.
    /// </summary>
    /// <param name="farthest">Keeps only a handful of leaf cards, for the view from high above.</param>
    public static Mesh? Tiny(Mesh mesh, bool farthest = false)
    {
        var key = (mesh.GetInstanceId(), farthest);
        if (Small.TryGetValue(key, out var known))
            return known;
        return Small[key] = Shrink(mesh, farthest);
    }

    private static Mesh? Shrink(Mesh mesh, bool farthest)
    {
        if (mesh is not ArrayMesh source || mesh.GetSurfaceCount() != 1)
            return mesh;
        var arrays = source.SurfaceGetArrays(0);
        var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var pos = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (idx.Length < 90)
            return mesh;
        // leaf cards: every six numbers describe one separate square
        bool cards = idx.Length % 6 == 0;
        for (int i = 0; i < idx.Length && cards; i += 6)
            cards = idx.AsSpan(i, 6).ToArray().Distinct().Count() == 4;
        if (!cards)
        {
            var small = Simplify(Simplify(mesh));
            var size = mesh.GetAabb().Size;
            return MathF.Min(size.X, size.Z) < 1.4f && size.Y > 1.5f ? null : small;
        }
        int every = farthest ? Math.Max(6, idx.Length / 6 / 4) : 6;
        // fewer cards must be larger, so that they cover the same area
        float grow = 0.84f * MathF.Sqrt(every);
        var keep = new List<int>();
        for (int i = 0; i < idx.Length; i += 6 * every)
        {
            var quad = idx.AsSpan(i, 6).ToArray();
            var own = quad.Distinct().ToArray();
            Vector3 middle = own.Aggregate(Vector3.Zero, (sum, k) => sum + pos[k]) / own.Length;
            foreach (int k in own)
                pos[k] = middle + (pos[k] - middle) * grow;
            keep.AddRange(quad);
        }
        arrays[(int)Mesh.ArrayType.Vertex] = pos;
        arrays[(int)Mesh.ArrayType.Index] = keep.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        result.SurfaceSetMaterial(0, mesh.SurfaceGetMaterial(0));
        return result;
    }

    private static Mesh Simplify(Mesh mesh)
    {
        if (mesh is not ArrayMesh source || mesh.GetSurfaceCount() != 1)
            return mesh;
        var arrays = source.SurfaceGetArrays(0);
        var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (index.Length < 900)
            return mesh;
        // the panels in the colour of the owner stay as they are, a little raised, so that they can still be seen from far away
        var paint = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        List<int> panels = [],
            others = [];
        for (int i = 0; i + 2 < index.Length; i += 3)
            (paint.Length > 0 && paint[index[i]].A > 0.87f ? panels : others).AddRange([index[i], index[i + 1], index[i + 2]]);
        if (panels.Count > 0)
        {
            var (at, up) = (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), arrays[(int)Mesh.ArrayType.Normal].AsVector3Array());
            foreach (int v in panels.Distinct())
                at[v] += up[v] * 0.05f;
            arrays[(int)Mesh.ArrayType.Vertex] = at;
        }
        arrays[(int)Mesh.ArrayType.Index] = others.ToArray();
        if (others.Count < 900)
            return mesh;
        var importer = new ImporterMesh();
        importer.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
        importer.GenerateLods(60, 25, []);
        int[]? best = null;
        int full = arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length;
        for (int i = 0; i < importer.GetSurfaceLodCount(0); i++)
        {
            var idx = importer.GetSurfaceLodIndices(0, i);
            if (idx.Length < full * 0.1f && best != null)
                break;
            best = idx;
            if (idx.Length < full * 0.3f)
                break;
        }
        if (best == null)
            return mesh;
        arrays[(int)Mesh.ArrayType.Index] = (int[])[.. best, .. panels];
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        result.SurfaceSetMaterial(0, mesh.SurfaceGetMaterial(0));
        return result;
    }
}
