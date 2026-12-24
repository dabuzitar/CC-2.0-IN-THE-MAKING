using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Trees, rocks, grass and raw materials.</summary>
public partial class SceneryView : Node3D
{
    private const float Tile = 96;

    private sealed class Plant
    {
        public V2 Pos;
        public Transform3D At;
        public float Radius,
            Fall,
            Seed,
            Burn;
        public Vector3 Axis;
        public bool Down,
            Gone,
            IsTree;
        public readonly List<(MultiMesh Multi, int Index, Transform3D Local, bool Leaves)> Parts = [];
    }

    private World _w = null!;
    private Materials _paint = null!;
    private readonly List<Plant> _plants = [],
        _falling = [];
    private readonly Dictionary<(int, int), List<Plant>> _grid = [];
    private readonly List<(ResourceField Field, MultiMesh[] Parts, int Total)> _fields = [];
    private GrassView _grass = null!;
    private readonly Dictionary<string, ShaderMaterial> _leaves = [];

    public void Setup(World w, Materials paint, TerrainView ground, Quality q)
    {
        _w = w;
        _paint = paint;
        Plants(q);
        AddChild(_grass = new GrassView { Name = "Grass" });
        _grass.Setup(w, paint, ground, q);
        Materials();
    }

    // ----- trees and rocks --------------------------------------------------

    private static string[] TreeModels(string kind) =>
        kind switch
        {
            "broadleaf" => ["tree_broadleaf", "tree_broadleaf_b", "tree_broadleaf"],
            "cypress" => ["tree_cypress", "tree_cypress", "tree_broadleaf_b"],
            "palm" => ["tree_palm"],
            "palm_jungle" => ["tree_palm_jungle", "tree_broadleaf_b", "tree_palm"],
            "acacia" => ["tree_acacia"],
            "shrub" => ["tree_shrub", "tree_shrub", "tree_broadleaf_b"],
            "snow_pine" => ["tree_snow_pine"],
            _ => ["tree_pine"],
        };

    private ShaderMaterial LeafMaterial(string model)
    {
        if (_leaves.TryGetValue(model, out var m))
            return m;
        m = _paint.Make("leaves");
        m.SetShaderParameter("leaf_tex", Content.Texture("textures/leaves")!);
        m.SetShaderParameter("mid_height", ModelLibrary.Get(model).Bounds.End.Y);
        return _leaves[model] = m;
    }

    private static float Hash(V2 p)
    {
        float v = MathF.Sin(p.X * 12.9898f + p.Y * 78.233f) * 43758.547f;
        return v - MathF.Floor(v);
    }

    private void Plants(Quality q)
    {
        var biome = _w.Data.Biomes[_w.Location.Biome];
        string[] trees = TreeModels(biome.TreeKind),
            rocks = ["rock_a", "rock_b", "rock_c"];
        var groups = new Dictionary<(int, Mesh, Material), List<(Plant, Transform3D)>>();
        int across = (int)(_w.Map.SizeX / Tile) + 1;
        foreach (var prop in _w.Map.Props)
        {
            float h = Hash(prop.Pos),
                h2 = Hash(prop.Pos * 1.7f);
            var kind = (PropKind)prop.Kind;
            if (kind is not (PropKind.Tree or PropKind.Bush or PropKind.Rock) || (kind != PropKind.Rock && h > q.Trees))
                continue;
            string id = kind switch
            {
                PropKind.Tree => trees[(int)(h2 * trees.Length)],
                PropKind.Bush => "bush",
                _ => rocks[(int)(h2 * 3)],
            };
            var model = ModelLibrary.Get(id);
            var basis = Convert.Facing(prop.Angle).Scaled(new Vector3(1, 0.92f + h2 * 0.2f, 1) * prop.Scale);
            var plant = new Plant
            {
                Pos = prop.Pos,
                At = new Transform3D(basis, prop.Pos.To3(_w.Map.HeightAt(prop.Pos) - 0.08f)),
                Radius = kind == PropKind.Tree ? 1.3f * prop.Scale : 0.8f,
                Seed = h2,
                IsTree = kind != PropKind.Rock,
            };
            _plants.Add(plant);
            int tile = (int)(prop.Pos.Y / Tile) * across + (int)(prop.Pos.X / Tile);
            foreach (var part in model.Parts)
            {
                Material mat = part.Own ?? (part.Name == "leaves" ? LeafMaterial(id) : _paint.Model);
                var mesh = q.SimpleShaders ? part.Simple! : part.Mesh!;
                if (!groups.TryGetValue((tile, mesh, mat), out var list))
                    groups[(tile, mesh, mat)] = list = [];
                list.Add((plant, part.Rest));
            }
            var cell = Cell(prop.Pos);
            if (!_grid.TryGetValue(cell, out var near))
                _grid[cell] = near = [];
            near.Add(plant);
        }
        float reach = 210 + 60 * q.Level;
        foreach (var ((_, mesh, mat), list) in groups)
        {
            // far away a few large leaves are enough, and trunks are too thin to be seen
            var small = ModelLibrary.Tiny(mesh);
            foreach (bool near in small == mesh ? new[] { true } : [true, false])
            {
                if (!near && small == null)
                    continue;
                var multi = Copies.Of(near ? mesh : small, list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    var (plant, rest) = list[i];
                    plant.Parts.Add((multi, i, rest, ReferenceEquals(mat, _paint.Model) ? false : plant.IsTree));
                    Write(plant, multi, i, rest, plant.Parts[^1].Leaves);
                }
                var node = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = mat };
                if (small != mesh)
                {
                    if (near)
                        node.VisibilityRangeEnd = reach;
                    else
                    {
                        node.VisibilityRangeBegin = reach;
                        node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    }
                }
                AddChild(node);
            }
        }
    }

    private static (int, int) Cell(V2 p) => ((int)(p.X / 8), (int)(p.Y / 8));

    private static void Write(Plant p, MultiMesh multi, int i, Transform3D rest, bool leaves)
    {
        var at = p.At;
        if (p.Gone)
            at = new Transform3D(Basis.Identity.Scaled(Vector3.Zero), p.At.Origin);
        else if (p.Fall > 0)
            at.Basis = new Basis(p.Axis, p.Fall * 1.45f) * at.Basis;
        multi.SetInstanceTransform(i, at * rest);
        // trunk and rocks read this as player, damage, clip height; leaves as shake, burnt, tint
        multi.SetInstanceCustomData(i, leaves ? new Color(p.Fall, p.Burn, p.Seed, p.Seed) : new Color(9, p.Burn * 0.85f, 1000, p.Seed));
    }

    private static void Refresh(Plant p)
    {
        foreach (var (m, i, rest, leaves) in p.Parts)
            Write(p, m, i, rest, leaves);
    }

    private IEnumerable<Plant> Near(V2 pos, float radius)
    {
        var (x0, y0) = Cell(pos - new V2(radius));
        var (x1, y1) = Cell(pos + new V2(radius));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            if (_grid.TryGetValue((x, y), out var list))
                foreach (var p in list)
                    if (!p.Gone && V2.Distance(p.Pos, pos) < radius + p.Radius * 0.6f)
                        yield return p;
    }

    /// <summary>A heavy vehicle or a shock wave knocks trees over.</summary>
    public void Knock(V2 pos, float radius, V2 dir)
    {
        foreach (var p in Near(pos, radius))
        {
            if (p.Down || !p.IsTree)
                continue;
            p.Down = true;
            V2 d = dir == V2.Zero ? Geo.Normalize(p.Pos - pos) : dir;
            p.Axis = new Vector3(d.Y, 0, -d.X).Normalized();
            if (!p.Axis.IsFinite() || p.Axis.LengthSquared() < 0.5f)
                p.Axis = Vector3.Right;
            _falling.Add(p);
        }
    }

    public void Burn(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius))
        {
            if (p.Burn > 0.5f)
                continue;
            p.Burn = 1;
            Refresh(p);
        }
        Knock(pos, radius * 0.72f, V2.Zero);
    }

    /// <summary>Puts plants back on the ground after its height has changed.</summary>
    public void Settle(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius))
        {
            p.At.Origin.Y = _w.Map.HeightAt(p.Pos) - 0.08f;
            Refresh(p);
        }
    }

    /// <summary>Removes all plants around a place.</summary>
    public void Clear(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius).ToList())
        {
            p.Gone = true;
            Refresh(p);
        }
        Mow(pos, radius, s => V2.Distance(s, pos) < radius);
    }

    /// <summary>Clears the whole yard of a building.</summary>
    public void Clear(Entity house)
    {
        var (w, h) = World.Footprint(house.Def, house.Facing);
        V2 half = new V2(w, h) * GameMap.Cell / 2;
        bool Inside(V2 p, float margin) => MathF.Abs(p.X - house.Pos.X) < half.X + margin && MathF.Abs(p.Y - house.Pos.Y) < half.Y + margin;
        foreach (var p in Near(house.Pos, half.Length() + 1).ToList())
            if (Inside(p.Pos, 0.6f + p.Radius * 0.6f))
            {
                p.Gone = true;
                Refresh(p);
            }
        Mow(house.Pos, half.Length() + 1, p => Inside(p, 0.8f));
    }

    /// <summary>Takes away tufts of grass, for a building or after a blast.</summary>
    public void Mow(V2 pos, float reach, Func<V2, bool> inside) => _grass.Mow(pos, reach, inside);

    // ----- raw materials --------------------------------------------------------

    private void Materials()
    {
        string[] kinds = ["material_ore", "material_crate", "material_scrap"];
        var rng = new Random(9);
        foreach (var f in _w.Map.Fields)
        {
            var model = ModelLibrary.Get(kinds[(f.Id + _w.Settings.Seed) / 2 % 3]);
            const int total = 17;
            var multis = model.Parts.Select(p => Copies.Of(p.Mesh, total)).ToArray();
            for (int i = 0; i < total; i++)
            {
                // the pieces taken last stand in the middle
                float r = i == 0 ? 0 : 1.4f + 5.6f * MathF.Sqrt(i / (float)total),
                    a = i * 2.4f + rng.NextSingle();
                V2 p = f.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r;
                var at = new Transform3D(
                    new Basis(Vector3.Up, rng.NextSingle() * Mathf.Tau).Scaled(Vector3.One * (0.75f + 0.6f * rng.NextSingle())),
                    p.To3(_w.Map.HeightAt(p) - 0.05f)
                );
                for (int k = 0; k < multis.Length; k++)
                {
                    multis[k].SetInstanceTransform(i, at * model.Parts[k].Rest);
                    multis[k].SetInstanceCustomData(i, new Color(9, 0, 1000, rng.NextSingle()));
                }
            }
            foreach (var m in multis)
                AddChild(new MultiMeshInstance3D { Multimesh = m, MaterialOverride = _paint.Model });
            _fields.Add((f, multis, total));
        }
    }

    // ----- every frame --------------------------------------------------------------

    private double _slow;

    public void Update(float dt, Vector3 eye)
    {
        _grass.Update(eye);
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var p = _falling[i];
            p.Fall = MathF.Min(1, p.Fall + dt * (0.5f + p.Fall * 4));
            Refresh(p);
            if (p.Fall >= 1)
                _falling.RemoveAt(i);
        }
        if ((_slow += dt) < 0.5)
            return;
        _slow = 0;
        foreach (var (f, parts, total) in _fields)
        {
            int left = f.Amount <= 0 ? 0 : Math.Max(1, (int)MathF.Ceiling(total * f.Amount / f.StartAmount));
            foreach (var m in parts)
                if (m.VisibleInstanceCount != left)
                    m.VisibleInstanceCount = left;
        }
    }
}
