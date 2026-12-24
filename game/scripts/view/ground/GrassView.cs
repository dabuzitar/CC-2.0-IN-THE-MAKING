using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Tufts of grass. They only exist around the camera and are planted while it moves, always at the same places.</summary>
public partial class GrassView : Node3D
{
    private const float Tile = 42;

    private sealed class Patch
    {
        public MultiMeshInstance3D? Node;
        public V2[] Spots = [];
        public int Seen;
    }

    private World _w = null!;
    private TerrainView _ground = null!;
    private readonly Dictionary<(int, int), Patch> _patches = [];
    private readonly List<(int, int)> _gone = [];
    private ShaderMaterial _paint = null!;
    private Mesh _tuft = null!;
    private float _amount,
        _reach;
    private int _round;

    public void Setup(World w, Materials paint, TerrainView ground, Quality q)
    {
        (_w, _ground) = (w, ground);
        var biome = w.Data.Biomes[w.Location.Biome];
        var (amount, tint, height) = biome.Ground[0] switch
        {
            "grass" => (1f, "#9caa68", 0.62f),
            "lush_grass" => (1f, "#85a656", 0.8f),
            "alpine_grass" => (0.75f, "#8f9f6c", 0.5f),
            "dry_grass" => (0.8f, "#d9c06f", 0.7f),
            "steppe_grass" => (0.7f, "#bfae70", 0.7f),
            "sand" => (0.03f, "#c9b377", 0.7f),
            _ => (0f, "#ffffff", 0.5f),
        };
        if (w.Weather.Id is "snow" or "blizzard")
            amount *= 0.35f;
        _amount = amount * q.Grass;
        _reach = 110 + 80 * q.Grass;
        _paint = paint.Make("leaves");
        _paint.SetShaderParameter("leaf_tex", Content.Texture("textures/leaves")!);
        _paint.SetShaderParameter("mid_height", -3f);
        _paint.SetShaderParameter("tint", Color.FromHtml(tint).Lightened(0.06f));
        _tuft = Tuft(height);
    }

    /// <summary>Plants the missing patches around the camera, nearest first, and removes those far behind.</summary>
    public void Update(Vector3 eye, int most = 2)
    {
        if (_amount <= 0)
            return;
        _round++;
        float height = eye.Y - _w.Map.HeightAt(_w.Map.Clamp(eye.ToSim(), 0)),
            across = _reach * _reach - height * height;
        if (across > 0)
        {
            float r = MathF.Sqrt(across);
            var missing = new List<(float Far, int X, int Y)>();
            for (int y = Math.Max(0, (int)((eye.Z - r) / Tile)); y <= (int)((eye.Z + r) / Tile); y++)
            for (int x = Math.Max(0, (int)((eye.X - r) / Tile)); x <= (int)((eye.X + r) / Tile); x++)
            {
                if (x * Tile >= _w.Map.SizeX || y * Tile >= _w.Map.SizeY)
                    continue;
                float far = V2.Distance(new V2((x + 0.5f) * Tile, (y + 0.5f) * Tile), eye.ToSim());
                if (far > r + Tile)
                    continue;
                if (_patches.TryGetValue((x, y), out var p))
                    p.Seen = _round;
                else
                    missing.Add((far, x, y));
            }
            foreach (var (_, x, y) in missing.OrderBy(m => m.Far).Take(most))
                _patches[(x, y)] = Plant(x, y);
        }
        if (_round % 90 != 0)
            return;
        foreach (var (key, p) in _patches)
            if (_round - p.Seen > 600)
            {
                p.Node?.QueueFree();
                _gone.Add(key);
            }
        foreach (var key in _gone)
            _patches.Remove(key);
        _gone.Clear();
    }

    private Patch Plant(int tx, int ty)
    {
        var map = _w.Map;
        var rng = new Random(tx * 7919 + ty * 104729 + 4);
        var corner = new V2(tx, ty) * Tile;
        var middle = corner + new V2(Tile / 2);
        var starts = map.Starts.Where(s => V2.Distance(s, middle) < 130).ToList();
        var fields = map.Fields.Where(f => V2.Distance(f.Pos, middle) < 56).ToList();
        var places = new List<(Transform3D At, float Shade)>();
        int tries = (int)(Tile * Tile * 0.42f * _amount);
        for (int i = 0; i < tries; i++)
        {
            var p = corner + new V2(rng.NextSingle(), rng.NextSingle()) * Tile;
            float clump = rng.NextSingle(),
                tall = rng.NextSingle(),
                turn = rng.NextSingle(),
                wide = rng.NextSingle(),
                shade = rng.NextSingle();
            if (!map.Inside(p))
                continue;
            // clumps look more natural than an even carpet
            if (MathF.Sin(p.X * 0.21f) * MathF.Cos(p.Y * 0.17f) + MathF.Sin(p.X * 0.053f + p.Y * 0.071f) + clump * 1.2f < 0.1f)
                continue;
            int c = map.IndexOf(p);
            if (map.Kind[c] != Ground.Land || map.Occupant[c] != 0)
                continue;
            float h = map.HeightAt(p);
            if (h < 1.7f || map.Slope(c % map.W, c / map.W) > 4.6f || _ground.RoadEdge(p) > -2 || _ground.Traces.Burnt(p) > 0.25f)
                continue;
            if (starts.Any(s => V2.Distance(s, p) < 90) || fields.Any(f => V2.Distance(f.Pos, p) < 18))
                continue;
            places.Add(
                (
                    new Transform3D(
                        new Basis(Vector3.Up, turn * Mathf.Tau).Scaled(new Vector3(1, 0.65f + tall * 0.75f, 1) * (0.8f + 0.4f * wide)),
                        p.To3(h - 0.03f)
                    ),
                    shade
                )
            );
        }
        var patch = new Patch { Seen = _round, Spots = [.. places.Select(l => new V2(l.At.Origin.X, l.At.Origin.Z))] };
        if (places.Count == 0)
            return patch;
        var multi = Copies.Of(_tuft, places.Count);
        for (int i = 0; i < places.Count; i++)
        {
            multi.SetInstanceTransform(i, places[i].At);
            multi.SetInstanceCustomData(i, new Color(0, 0, places[i].Shade, places[i].Shade));
        }
        patch.Node = new MultiMeshInstance3D
        {
            Multimesh = multi,
            MaterialOverride = _paint,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = _reach,
            VisibilityRangeEndMargin = 12,
        };
        AddChild(patch.Node);
        return patch;
    }

    /// <summary>Takes away tufts, for a building or after a blast.</summary>
    public void Mow(V2 pos, float reach, Func<V2, bool> inside)
    {
        for (int y = (int)((pos.Y - reach) / Tile); y <= (int)((pos.Y + reach) / Tile); y++)
        for (int x = (int)((pos.X - reach) / Tile); x <= (int)((pos.X + reach) / Tile); x++)
        {
            if (!_patches.TryGetValue((x, y), out var p) || p.Node == null)
                continue;
            for (int i = 0; i < p.Spots.Length; i++)
            {
                if (p.Spots[i].X < 0 || !inside(p.Spots[i]))
                    continue;
                p.Node.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.001f), p.Spots[i].To3(-60)));
                p.Spots[i] = new V2(-1, -1);
            }
        }
    }

    private static ArrayMesh Tuft(float height)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // the cards lean outwards like a real clump, because the camera mostly looks down on them
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.Tau / 5 + 0.3f * (k % 2),
                w = height * 0.62f,
                lean = height * (0.62f + 0.16f * (k % 3)),
                top = height * (1 - 0.12f * (k % 2));
            Vector3 outward = new(MathF.Cos(a), 0, MathF.Sin(a)),
                side = new Vector3(-outward.Z, 0, outward.X) * w;
            void V(Vector3 p, float u, float v)
            {
                st.SetColor(Colors.White);
                st.SetNormal(Vector3.Up);
                st.SetUV(new Vector2(0.752f + u * 0.246f, 0.502f + v * 0.496f));
                st.SetUV2(new Vector2(1 - v, 0.72f + 0.28f * (1 - v)));
                st.AddVertex(p);
            }
            Vector3 foot = -outward * height * 0.12f,
                tip = outward * lean + Vector3.Up * top;
            V(foot - side, 0, 1);
            V(foot + side, 1, 1);
            V(tip + side * 1.25f, 1, 0);
            V(foot - side, 0, 1);
            V(tip + side * 1.25f, 1, 0);
            V(tip - side * 1.25f, 0, 0);
        }
        return st.Commit();
    }
}
