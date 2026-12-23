using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Trees, rocks, grass, raw materials and the landmarks both sides fight for.</summary>
public partial class SceneryView : Node3D
{
    private const float Tile = 84;

    private sealed class Plant
    {
        public V2 Pos;
        public Transform3D At;
        public float Radius, Fall, Seed, Burn;
        public Vector3 Axis;
        public bool Down, Gone, IsTree;
        public readonly List<(MultiMesh Multi, int Index, Transform3D Local)> Parts = [];
    }

    private World _w = null!;
    private Materials _paint = null!;
    private readonly List<Plant> _plants = [], _falling = [];
    private readonly Dictionary<(int, int), List<Plant>> _grid = [];
    private readonly List<(ResourceField Field, MultiMesh[] Parts, int Total)> _fields = [];
    private readonly Dictionary<int, Still> _markers = [];
    private readonly Dictionary<string, ShaderMaterial> _leaves = [];

    public void Setup(World w, Materials paint, Quality q)
    {
        _w = w;
        _paint = paint;
        Plants(q);
        if (q.Grass > 0) Grass(q);
        Materials();
        Markers();
    }

    // ----- trees and rocks --------------------------------------------------

    private static string[] TreeModels(string kind) => kind switch
    {
        "broadleaf" => ["tree_broadleaf", "tree_broadleaf_b", "tree_broadleaf"], "cypress" => ["tree_cypress", "tree_cypress", "tree_broadleaf_b"], "palm" => ["tree_palm"],
        "palm_jungle" => ["tree_palm_jungle", "tree_broadleaf_b", "tree_palm"], "acacia" => ["tree_acacia"], "shrub" => ["tree_shrub", "tree_shrub", "tree_broadleaf_b"],
        "snow_pine" => ["tree_snow_pine"], _ => ["tree_pine"]
    };

    private ShaderMaterial LeafMaterial(string model)
    {
        if (_leaves.TryGetValue(model, out var m)) return m;
        m = _paint.Make("leaves");
        m.SetShaderParameter("leaf_tex", Content.Texture("textures/leaves")!);
        m.SetShaderParameter("mid_height", ModelLibrary.Get(model).Bounds.End.Y);
        return _leaves[model] = m;
    }

    private static float Hash(V2 p) { float v = MathF.Sin(p.X * 12.9898f + p.Y * 78.233f) * 43758.547f; return v - MathF.Floor(v); }

    private void Plants(Quality q)
    {
        var biome = _w.Data.Biomes[_w.Location.Biome];
        string[] trees = TreeModels(biome.TreeKind), rocks = ["rock_a", "rock_b", "rock_c"];
        var groups = new Dictionary<(int, Mesh, Material), List<(Plant, Transform3D)>>();
        int across = (int)(_w.Map.SizeX / Tile) + 1;
        foreach (var prop in _w.Map.Props)
        {
            float h = Hash(prop.Pos), h2 = Hash(prop.Pos * 1.7f);
            var kind = (PropKind)prop.Kind;
            if (kind is not (PropKind.Tree or PropKind.Bush or PropKind.Rock) || (kind != PropKind.Rock && h > q.Trees)) continue;
            string id = kind switch { PropKind.Tree => trees[(int)(h2 * trees.Length)], PropKind.Bush => "bush", _ => rocks[(int)(h2 * 3)] };
            var model = ModelLibrary.Get(id);
            var basis = Convert.Facing(prop.Angle).Scaled(new Vector3(1, 0.92f + h2 * 0.2f, 1) * prop.Scale);
            var plant = new Plant { Pos = prop.Pos, At = new Transform3D(basis, prop.Pos.To3(_w.Map.HeightAt(prop.Pos) - 0.08f)), Radius = kind == PropKind.Tree ? 1.3f * prop.Scale : 0.8f, Seed = h2, IsTree = kind != PropKind.Rock };
            _plants.Add(plant);
            int tile = (int)(prop.Pos.Y / Tile) * across + (int)(prop.Pos.X / Tile);
            foreach (var part in model.Parts)
            {
                Material mat = part.Own ?? (part.Name == "leaves" ? LeafMaterial(id) : _paint.Model);
                var mesh = q.SimpleShaders ? part.Simple! : part.Mesh!;
                if (!groups.TryGetValue((tile, mesh, mat), out var list)) groups[(tile, mesh, mat)] = list = [];
                list.Add((plant, part.Rest));
            }
            var cell = Cell(prop.Pos);
            if (!_grid.TryGetValue(cell, out var near)) _grid[cell] = near = [];
            near.Add(plant);
        }
        foreach (var ((_, mesh, mat), list) in groups)
        {
            var multi = Copies.Of(mesh, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var (plant, rest) = list[i];
                plant.Parts.Add((multi, i, rest));
                Write(plant, multi, i, rest);
            }
            AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = mat });
        }
    }

    private static (int, int) Cell(V2 p) => ((int)(p.X / 8), (int)(p.Y / 8));

    private static void Write(Plant p, MultiMesh multi, int i, Transform3D rest)
    {
        var at = p.At;
        if (p.Gone) at = new Transform3D(Basis.Identity.Scaled(Vector3.Zero), p.At.Origin);
        else if (p.Fall > 0) at.Basis = new Basis(p.Axis, p.Fall * 1.45f) * at.Basis;
        multi.SetInstanceTransform(i, at * rest);
        // trunk and rocks read this as player, damage, clip height; leaves as shake, burnt, tint
        bool leaves = p.IsTree && multi.Mesh is { } && p.Parts.Count > 1 && ReferenceEquals(p.Parts[^1].Multi, multi);
        multi.SetInstanceCustomData(i, leaves ? new Color(p.Fall, p.Burn, p.Seed, p.Seed) : new Color(9, p.Burn * 0.85f, 1000, p.Seed));
    }

    private static void Refresh(Plant p) { foreach (var (m, i, rest) in p.Parts) Write(p, m, i, rest); }

    private IEnumerable<Plant> Near(V2 pos, float radius)
    {
        var (x0, y0) = Cell(pos - new V2(radius)); var (x1, y1) = Cell(pos + new V2(radius));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (_grid.TryGetValue((x, y), out var list))
                    foreach (var p in list) if (!p.Gone && V2.Distance(p.Pos, pos) < radius + p.Radius * 0.6f) yield return p;
    }

    /// <summary>A heavy vehicle or a shock wave knocks trees over.</summary>
    public void Knock(V2 pos, float radius, V2 dir)
    {
        foreach (var p in Near(pos, radius))
        {
            if (p.Down || !p.IsTree) continue;
            p.Down = true;
            V2 d = dir == V2.Zero ? Geo.Normalize(p.Pos - pos) : dir;
            p.Axis = new Vector3(d.Y, 0, -d.X).Normalized();
            if (!p.Axis.IsFinite() || p.Axis.LengthSquared() < 0.5f) p.Axis = Vector3.Right;
            _falling.Add(p);
        }
    }

    public void Burn(V2 pos, float radius)
    {
        foreach (var p in Near(pos, radius)) { if (p.Burn > 0.5f) continue; p.Burn = 1; Refresh(p); }
        Knock(pos, radius * 0.72f, V2.Zero);
    }

    /// <summary>Removes all plants around a place.</summary>
    public void Clear(V2 pos, float radius) { foreach (var p in Near(pos, radius).ToList()) { p.Gone = true; Refresh(p); } Mow(pos, radius, s => V2.Distance(s, pos) < radius); }

    /// <summary>Clears the whole yard of a building.</summary>
    public void Clear(Entity house)
    {
        var (w, h) = World.Footprint(house.Def, house.Facing);
        V2 half = new V2(w, h) * GameMap.Cell / 2;
        bool Inside(V2 p, float margin) => MathF.Abs(p.X - house.Pos.X) < half.X + margin && MathF.Abs(p.Y - house.Pos.Y) < half.Y + margin;
        foreach (var p in Near(house.Pos, half.Length() + 1).ToList()) if (Inside(p.Pos, 0.6f + p.Radius * 0.6f)) { p.Gone = true; Refresh(p); }
        Mow(house.Pos, half.Length() + 1, p => Inside(p, 0.8f));
    }

    // ----- grass --------------------------------------------------------------

    private const float GrassTile = 42;
    private readonly List<(V2 Corner, MultiMesh Multi, V2[] Spots)> _grass = [];

    /// <summary>Takes away tufts of grass, for a building or after a blast.</summary>
    public void Mow(V2 pos, float reach, Func<V2, bool> inside)
    {
        foreach (var (corner, multi, spots) in _grass)
        {
            if (pos.X + reach < corner.X || pos.Y + reach < corner.Y || pos.X - reach > corner.X + GrassTile || pos.Y - reach > corner.Y + GrassTile) continue;
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i].X < 0 || !inside(spots[i])) continue;
                multi.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.001f), spots[i].To3(-60)));
                spots[i] = new V2(-1, -1);
            }
        }
    }

    private void Grass(Quality q)
    {
        var biome = _w.Data.Biomes[_w.Location.Biome];
        var (amount, tint, height) = biome.Ground[0] switch
        {
            "grass" => (1f, "#a3bd66", 0.62f), "lush_grass" => (1f, "#7fc04a", 0.8f), "alpine_grass" => (0.75f, "#93ab6a", 0.5f), "dry_grass" => (0.8f, "#d9c06f", 0.7f),
            "steppe_grass" => (0.7f, "#bfae70", 0.7f), "sand" => (0.03f, "#c9b377", 0.7f), _ => (0f, "#ffffff", 0.5f)
        };
        if (_w.Weather.Id is "snow" or "blizzard") amount *= 0.35f;
        if (amount <= 0) return;

        var mat = _paint.Make("leaves");
        mat.SetShaderParameter("leaf_tex", Content.Texture("textures/leaves")!);
        mat.SetShaderParameter("mid_height", -3f);
        mat.SetShaderParameter("tint", Color.FromHtml(tint).Lightened(0.06f));
        var mesh = Tuft(height);
        var rng = new Random(4);
        const float tile = GrassTile;
        for (float ty = 0; ty < _w.Map.SizeY; ty += tile)
            for (float tx = 0; tx < _w.Map.SizeX; tx += tile)
            {
                var list = new List<(Transform3D, float)>();
                int tries = (int)(tile * tile * 0.42f * q.Grass * amount);
                for (int i = 0; i < tries; i++)
                {
                    var p = new V2(tx + rng.NextSingle() * tile, ty + rng.NextSingle() * tile);
                    if (!_w.Map.Inside(p)) continue;
                    int c = _w.Map.IndexOf(p);
                    if (_w.Map.Kind[c] != Ground.Land || _w.Map.Occupant[c] != 0) continue;
                    float h = _w.Map.HeightAt(p);
                    if (h < 1.7f || _w.Map.Slope(c % _w.Map.W, c / _w.Map.W) > 2.4f) continue;
                    if (_w.Map.Roads.Any(r => Geo.SegmentDistance(p, r.A, r.B) < r.Width / 2 + 2)) continue;
                    if (_w.Map.Starts.Any(s => V2.Distance(s, p) < 40) || _w.Map.Fields.Any(f => V2.Distance(f.Pos, p) < 12)) continue;
                    // clumps look more natural than an even carpet
                    if (MathF.Sin(p.X * 0.21f) * MathF.Cos(p.Y * 0.17f) + MathF.Sin(p.X * 0.053f + p.Y * 0.071f) + rng.NextSingle() * 1.2f < 0.1f) continue;
                    float s2 = 0.65f + rng.NextSingle() * 0.75f;
                    list.Add((new Transform3D(new Basis(Vector3.Up, rng.NextSingle() * Mathf.Tau).Scaled(new Vector3(1, s2, 1) * (0.8f + 0.4f * rng.NextSingle())), p.To3(h - 0.03f)), rng.NextSingle()));
                }
                if (list.Count == 0) continue;
                var multi = Copies.Of(mesh, list.Count);
                for (int i = 0; i < list.Count; i++) { multi.SetInstanceTransform(i, list[i].Item1); multi.SetInstanceCustomData(i, new Color(0, 0, list[i].Item2, list[i].Item2)); }
                _grass.Add((new V2(tx, ty), multi, [.. list.Select(l => new V2(l.Item1.Origin.X, l.Item1.Origin.Z))]));
                AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 105 + 60 * q.Grass, VisibilityRangeEndMargin = 12 });
            }
    }

    private static ArrayMesh Tuft(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // the cards lean outwards like a real clump, because the camera mostly looks down on them
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.Tau / 5 + 0.3f * (k % 2), w = height * 0.62f, lean = height * (0.62f + 0.16f * (k % 3)), top = height * (1 - 0.12f * (k % 2));
            Vector3 outward = new(MathF.Cos(a), 0, MathF.Sin(a)), side = new Vector3(-outward.Z, 0, outward.X) * w;
            void V(Vector3 p, float u, float v) { st.SetColor(Colors.White); st.SetNormal(Vector3.Up); st.SetUV(new Vector2(0.752f + u * 0.246f, 0.502f + v * 0.496f)); st.SetUV2(new Vector2(1 - v, 0.72f + 0.28f * (1 - v))); st.AddVertex(p); }
            Vector3 foot = -outward * height * 0.12f, tip = outward * lean + Vector3.Up * top;
            V(foot - side, 0, 1); V(foot + side, 1, 1); V(tip + side * 1.25f, 1, 0); V(foot - side, 0, 1); V(tip + side * 1.25f, 1, 0); V(tip - side * 1.25f, 0, 0);
        }
        return st.Commit();
    }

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
                float r = i == 0 ? 0 : 1.4f + 5.6f * MathF.Sqrt(i / (float)total), a = i * 2.4f + rng.NextSingle();
                V2 p = f.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r;
                var at = new Transform3D(new Basis(Vector3.Up, rng.NextSingle() * Mathf.Tau).Scaled(Vector3.One * (0.75f + 0.6f * rng.NextSingle())), p.To3(_w.Map.HeightAt(p) - 0.05f));
                for (int k = 0; k < multis.Length; k++) { multis[k].SetInstanceTransform(i, at * model.Parts[k].Rest); multis[k].SetInstanceCustomData(i, new Color(9, 0, 1000, rng.NextSingle())); }
            }
            foreach (var m in multis) AddChild(new MultiMeshInstance3D { Multimesh = m, MaterialOverride = _paint.Model });
            _fields.Add((f, multis, total));
        }
    }

    // ----- landmarks --------------------------------------------------------------

    private void Markers()
    {
        foreach (var z in _w.Map.Zones)
        {
            string id = z.IsCity ? "control_point" : "route_" + z.Kind.ToString().ToLowerInvariant();
            if (!ModelLibrary.Exists(id)) id = "control_point";
            V2 at = z.Landmark;
            var s = Still.Create(this, _paint, id, at.To3(_w.Map.SurfaceAt(at)), z.IsCity ? 0.4f : z.Gate ? Mathf.Pi / 4 : -Mathf.Pi / 4);
            _markers[z.Id] = s;
        }
    }

    public void SetOwner(int zone, int player)
    {
        if (!_markers.TryGetValue(zone, out var s)) return;
        s.SetOwner(player);
        s.Raise(player < 0 || _w.Players[player].IsNeutral ? "" : _w.Players[player].Country.Id);
    }

    // ----- every frame --------------------------------------------------------------

    private double _slow;

    public void Update(float dt)
    {
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var p = _falling[i];
            p.Fall = MathF.Min(1, p.Fall + dt * (0.5f + p.Fall * 4));
            Refresh(p);
            if (p.Fall >= 1) _falling.RemoveAt(i);
        }
        if ((_slow += dt) < 0.5) return;
        _slow = 0;
        foreach (var (f, parts, total) in _fields)
        {
            int left = f.Amount <= 0 ? 0 : Math.Max(1, (int)MathF.Ceiling(total * f.Amount / f.StartAmount));
            foreach (var m in parts) if (m.VisibleInstanceCount != left) m.VisibleInstanceCount = left;
        }
    }
}
