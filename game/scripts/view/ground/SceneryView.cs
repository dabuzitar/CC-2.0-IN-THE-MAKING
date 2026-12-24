using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>
/// Trees, bushes and rocks. The map is cut into tiles; near the cameras a tile shows full trees,
/// further away light ones, and from high up only a few leaves per crown.
/// </summary>
public partial class SceneryView : Node3D
{
    private const float TileSize = 128;

    private sealed class Plant
    {
        public V2 Pos;
        public Transform3D At;
        public float Radius,
            Crown,
            Fall,
            Seed,
            Burn,
            Wait;
        public Vector3 Axis;
        public bool Down,
            Gone,
            IsTree;
        public Tile Home = null!;
    }

    /// <summary>One piece of a plant model with its shape for every level of detail (null = not drawn there).</summary>
    private sealed record Piece(Mesh?[] Shapes, Material Paint, Transform3D Rest, bool Leaves);

    private sealed class Tile
    {
        public Vector3 Middle;
        public readonly SortedDictionary<string, List<Plant>> Plants = [];
        public readonly List<(MultiMeshInstance3D Node, Piece Piece, List<Plant> Plants, float[] Buffer)> Shown = [];
        public int Level = -1,
            Wanted;
        public float Far;
        public bool Changed;
    }

    private World _w = null!;
    private Materials _paint = null!;
    private Quality _quality = null!;
    private readonly List<Plant> _falling = [];
    private readonly Dictionary<(int, int), List<Plant>> _grid = [];
    private readonly Dictionary<string, Piece[]> _pieces = [];
    private Tile?[] _tiles = [];
    private int _across;
    private readonly List<(ResourceField Field, MultiMesh[] Parts, int Total)> _fields = [];
    private GrassView _grass = null!;
    private readonly Dictionary<string, ShaderMaterial> _leaves = [];
    private float[] _reach = [];

    public void Setup(World w, Materials paint, TerrainView ground, Quality q)
    {
        (_w, _paint, _quality) = (w, paint, q);
        _reach = [120 + 70 * q.Level, q.Level >= 3 ? 1500 : 700, float.MaxValue];
        Plants();
        AddChild(_grass = new GrassView { Name = "Grass" });
        _grass.Setup(w, paint, ground, q);
        Materials();
    }

    // ----- what grows where -------------------------------------------------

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

    private void Plants()
    {
        string[] trees = TreeModels(_w.Data.Biomes[_w.Location.Biome].TreeKind),
            rocks = ["rock_a", "rock_b", "rock_c"];
        _across = (int)MathF.Ceiling(_w.Map.SizeX / TileSize);
        _tiles = new Tile?[_across * (int)MathF.Ceiling(_w.Map.SizeY / TileSize)];
        foreach (var prop in _w.Map.Props)
        {
            float h = Hash(prop.Pos),
                h2 = Hash(prop.Pos * 1.7f);
            var kind = (PropKind)prop.Kind;
            if (kind is not (PropKind.Tree or PropKind.Bush or PropKind.Rock) || (kind != PropKind.Rock && h > _quality.Trees))
                continue;
            string id = kind switch
            {
                PropKind.Tree => trees[(int)(h2 * trees.Length)],
                PropKind.Bush => "bush",
                _ => rocks[(int)(h2 * 3)],
            };
            int tx = Math.Clamp((int)(prop.Pos.X / TileSize), 0, _across - 1),
                ty = (int)(prop.Pos.Y / TileSize);
            float ground = _w.Map.HeightAt(prop.Pos);
            var tile = _tiles[ty * _across + tx] ??= new Tile { Middle = new Vector3((tx + 0.5f) * TileSize, ground, (ty + 0.5f) * TileSize) };
            var plant = new Plant
            {
                Pos = prop.Pos,
                At = new Transform3D(Convert.Facing(prop.Angle).Scaled(new Vector3(1, 0.92f + h2 * 0.2f, 1) * prop.Scale), prop.Pos.To3(ground - 0.08f)),
                Radius = kind == PropKind.Tree ? 0.9f * prop.Scale : 0.8f,
                Crown = kind == PropKind.Tree ? 4.2f * prop.Scale : 1f,
                Seed = h2,
                IsTree = kind != PropKind.Rock,
                Home = tile,
            };
            if (!tile.Plants.TryGetValue(id, out var alike))
                tile.Plants[id] = alike = [];
            alike.Add(plant);
            var cell = Cell(prop.Pos);
            if (!_grid.TryGetValue(cell, out var near))
                _grid[cell] = near = [];
            near.Add(plant);
        }
    }

    // ----- detail by distance -----------------------------------------------

    private Piece[] PiecesOf(string id)
    {
        if (_pieces.TryGetValue(id, out var known))
            return known;
        bool tree = id.StartsWith("tree_");
        return _pieces[id] = [
            .. ModelLibrary
                .Get(id)
                .Parts.Where(p => p.Mesh != null)
                .Select(p =>
                {
                    bool leaves = p.Name == "leaves";
                    var full = _quality.SimpleShaders ? p.Simple! : p.Mesh!;
                    return new Piece(
                        [full, ModelLibrary.Tiny(full), tree && leaves ? ModelLibrary.Tiny(full, true) : null],
                        p.Own ?? (leaves ? LeafMaterial(id) : _paint.Model),
                        p.Rest,
                        leaves || id == "bush"
                    );
                }),
        ];
    }

    private static float Distance(Tile t, Vector3 eye)
    {
        const float half = TileSize / 2;
        float x = MathF.Max(0, MathF.Abs(eye.X - t.Middle.X) - half),
            y = MathF.Max(0, eye.Y - t.Middle.Y),
            z = MathF.Max(0, MathF.Abs(eye.Z - t.Middle.Z) - half);
        return MathF.Sqrt(x * x + y * y + z * z);
    }

    private readonly List<Tile> _due = [];

    /// <summary>Exchanges the trees of tiles that came nearer or went away, the nearest first.</summary>
    private void Detail(Vector3 eye, Vector3? second, int most)
    {
        _due.Clear();
        foreach (var t in _tiles)
        {
            if (t == null)
                continue;
            t.Far = Distance(t, eye);
            if (second is { } s)
                t.Far = MathF.Min(t.Far, Distance(t, s));
            int want = 0;
            while (t.Far > _reach[want])
                want++;
            if (t.Level >= 0 && want > t.Level && t.Far < _reach[t.Level] * 1.12f)
                want = t.Level;
            t.Wanted = want;
            if (want != t.Level || t.Changed)
                _due.Add(t);
        }
        if (_due.Count > most)
            _due.Sort((a, b) => a.Far.CompareTo(b.Far));
        for (int i = 0; i < _due.Count && i < most; i++)
        {
            if (_due[i].Wanted != _due[i].Level)
                Build(_due[i], _due[i].Wanted);
            Fill(_due[i]);
        }
    }

    private void Build(Tile t, int level)
    {
        foreach (var (node, _, _, _) in t.Shown)
            node.QueueFree();
        t.Shown.Clear();
        t.Level = level;
        foreach (var (id, plants) in t.Plants)
        foreach (var piece in PiecesOf(id))
        {
            if (piece.Shapes[level] is not { } mesh)
                continue;
            var node = new MultiMeshInstance3D
            {
                Multimesh = Copies.Of(mesh),
                MaterialOverride = piece.Paint,
                CastShadow = level == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            node.Multimesh.InstanceCount = plants.Count;
            AddChild(node);
            t.Shown.Add((node, piece, plants, new float[plants.Count * Copies.Stride]));
        }
    }

    /// <summary>Writes where the plants of a tile stand and how they look now.</summary>
    private static void Fill(Tile t)
    {
        t.Changed = false;
        foreach (var (node, piece, plants, buffer) in t.Shown)
        {
            for (int i = 0; i < plants.Count; i++)
            {
                var p = plants[i];
                var at = p.At;
                if (p.Gone)
                    at.Basis = new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero);
                else if (p.Fall > 0)
                    at.Basis = new Basis(p.Axis, p.Fall * 1.45f) * at.Basis;
                int o = i * Copies.Stride;
                Copies.Place(buffer, o, at * piece.Rest);
                // trunk and rocks read this as player, damage, clip height; leaves as shake, burnt, tint
                if (piece.Leaves)
                    Copies.Numbers(buffer, o, p.Fall, p.Burn, p.Seed, p.Seed);
                else
                    Copies.Numbers(buffer, o, 9, p.Burn * 0.85f, 1000, p.Seed);
            }
            RenderingServer.MultimeshSetBuffer(node.Multimesh.GetRid(), buffer);
        }
    }

    // ----- what happens to plants -------------------------------------------

    private static (int, int) Cell(V2 p) => ((int)(p.X / 8), (int)(p.Y / 8));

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
    /// <param name="speed">Speed of the shock wave; 0 = everywhere at once.</param>
    public void Knock(V2 pos, float radius, V2 dir, float speed = 0)
    {
        foreach (var p in Near(pos, radius))
        {
            if (p.Down || !p.IsTree)
                continue;
            p.Down = true;
            p.Wait = speed > 0 ? V2.Distance(p.Pos, pos) / speed : 0;
            V2 d = dir == V2.Zero ? Geo.Normalize(p.Pos - pos) : dir;
            p.Axis = new Vector3(d.Y, 0, -d.X).Normalized();
            if (!p.Axis.IsFinite() || p.Axis.LengthSquared() < 0.5f)
                p.Axis = Vector3.Right;
            _falling.Add(p);
        }
    }

    public void Burn(V2 pos, float radius, float speed = 0)
    {
        foreach (var p in Near(pos, radius))
        {
            if (p.Burn > 0.5f)
                continue;
            p.Burn = 1;
            p.Home.Changed = true;
        }
        Knock(pos, radius * 0.72f, V2.Zero, speed);
    }

    /// <summary>Puts plants back on the ground after its height has changed.</summary>
    public void Settle(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius))
        {
            p.At.Origin.Y = _w.Map.HeightAt(p.Pos) - 0.08f;
            p.Home.Changed = true;
        }
    }

    private static void Remove(Plant p) => p.Gone = p.Home.Changed = true;

    /// <summary>Removes all plants around a place.</summary>
    public void Clear(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius).ToList())
            Remove(p);
        Mow(pos, radius, s => V2.Distance(s, pos) < radius);
    }

    /// <summary>Clears the whole yard of a building.</summary>
    public void Clear(Entity house)
    {
        var (w, h) = World.Footprint(house.Def, house.Facing);
        V2 half = new V2(w, h) * GameMap.Cell / 2;
        bool Inside(V2 p, float margin) => MathF.Abs(p.X - house.Pos.X) < half.X + margin && MathF.Abs(p.Y - house.Pos.Y) < half.Y + margin;
        foreach (var p in Near(house.Pos, half.Length() + 6).ToList())
            if (Inside(p.Pos, 0.6f + p.Crown * 0.75f))
                Remove(p);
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
            const int total = 30;
            var multis = model.Parts.Select(p => Copies.Of(p.Mesh, total)).ToArray();
            for (int i = 0; i < total; i++)
            {
                // the pieces taken last stand in the middle
                float r = i == 0 ? 0 : 2.2f + 8.8f * MathF.Sqrt(i / (float)total),
                    a = i * 2.4f + rng.NextSingle();
                V2 p = f.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r;
                var at = new Transform3D(
                    new Basis(Vector3.Up, rng.NextSingle() * Mathf.Tau).Scaled(Vector3.One * (1.1f + 0.9f * rng.NextSingle())),
                    p.To3(_w.Map.HeightAt(p) - 0.05f)
                );
                for (int k = 0; k < multis.Length; k++)
                {
                    multis[k].SetInstanceTransform(i, at * model.Parts[k].Rest);
                    multis[k].SetInstanceCustomData(i, new Color(9, 0, 1000, rng.NextSingle()));
                }
            }
            foreach (var m in multis)
                AddChild(
                    new MultiMeshInstance3D
                    {
                        Multimesh = m,
                        MaterialOverride = _paint.Model,
                        VisibilityRangeEnd = 2600,
                    }
                );
            _fields.Add((f, multis, total));
        }
    }

    // ----- every frame --------------------------------------------------------------

    private double _slow;

    /// <param name="all">Finishes everything at once, for example before the first picture.</param>
    public void Update(float dt, Vector3 eye, Vector3? second, bool all = false)
    {
        _grass.Update(eye, all ? 400 : 2);
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var p = _falling[i];
            if ((p.Wait -= dt) > 0)
                continue;
            p.Fall = MathF.Min(1, p.Fall + dt * (0.35f + p.Fall * 2.6f));
            p.Home.Changed = true;
            if (p.Fall >= 1)
                _falling.RemoveAt(i);
        }
        Detail(eye, second, all ? int.MaxValue : 24);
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
