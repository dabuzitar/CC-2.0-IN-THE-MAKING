using System;
using System.Collections.Generic;
using Godot;

namespace Meridian.View;

/// <summary>Continuous smoke trails. All trails together are one mesh that is rebuilt every frame.</summary>
public partial class Ribbons : MeshInstance3D
{
    internal struct Knot
    {
        public Vector3 Pos,
            Drift;
        public float Age,
            Along;
    }

    /// <summary>The trail of one missile. It keeps fading after the missile is gone.</summary>
    public sealed class Ribbon
    {
        internal readonly List<Knot> Knots = [];
        internal float Width,
            Life,
            Alpha,
            Seed,
            Heat;
        internal Vector3 Color;
        internal bool Broken,
            Smooth;

        /// <summary>Ends this piece; the next point starts a new one.</summary>
        public void Break() => Broken = true;
    }

    private const int Most = 14000; // points in one frame
    private readonly List<Ribbon> _all = [];
    private readonly Vector3[] _pos = new Vector3[Most * 2];
    private readonly Vector3[] _way = new Vector3[Most * 2];
    private readonly Color[] _color = new Color[Most * 2];
    private readonly Vector2[] _uv = new Vector2[Most * 2],
        _age = new Vector2[Most * 2];
    private readonly int[] _index = new int[Most * 6];
    private readonly ArrayMesh _mesh = new();
    private readonly Random _rng = new(3);
    private readonly Godot.Collections.Array _arrays = [];
    public ShaderMaterial Paint { get; } = new() { Shader = GD.Load<Shader>("res://shaders/trail.gdshader"), RenderPriority = 9 };

    public override void _Ready()
    {
        Mesh = _mesh;
        MaterialOverride = Paint;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-9000, -400, -9000), new Vector3(26000, 5000, 26000));
        _arrays.Resize((int)Mesh.ArrayType.Max);
    }

    /// <param name="heat">1 = the engine lights up the fresh smoke behind it.</param>
    /// <param name="smooth">A thread of vapour instead of smoke with billows.</param>
    public Ribbon Start(float width, float life, Color color, float alpha, float heat = 0, bool smooth = false)
    {
        var r = new Ribbon
        {
            Width = width,
            Life = life,
            Alpha = alpha,
            Heat = heat,
            Smooth = smooth,
            Seed = _rng.Next(48),
            Color = new Vector3(MathF.Pow(color.R, 2.2f), MathF.Pow(color.G, 2.2f), MathF.Pow(color.B, 2.2f)),
        };
        _all.Add(r);
        return r;
    }

    /// <summary>Moves the head of the trail; a new point is set every few metres.</summary>
    public void Extend(Ribbon r, Vector3 pos, float every)
    {
        int n = r.Knots.Count;
        float along = n == 0 ? 0 : r.Knots[n - 1].Along + r.Knots[n - 1].Pos.DistanceTo(pos);
        // the air moves neighbouring points almost alike, so that the trail bends softly instead of breaking into a zigzag
        float a = along / (r.Width * 7 + 9) + r.Seed;
        var knot = new Knot
        {
            Pos = pos,
            Along = along,
            Drift =
                new Vector3(
                    MathF.Sin(a) + 0.4f * MathF.Sin(a * 2.7f),
                    0.35f + 0.25f * MathF.Sin(a * 1.3f + 2),
                    MathF.Cos(a * 0.8f) + 0.4f * MathF.Sin(a * 2.3f + 1)
                ) * MathF.Min(0.9f, r.Width * 0.30f),
        };
        // the last point travels with the missile until it is far enough from the one before
        if (n >= 2 && !r.Broken && r.Knots[n - 2].Pos.DistanceSquaredTo(pos) < every * every)
        {
            r.Knots[n - 1] = knot with { Along = r.Knots[n - 2].Along + r.Knots[n - 2].Pos.DistanceTo(pos) };
            return;
        }
        r.Broken = false;
        r.Knots.Add(knot);
    }

    public void Draw(float dt, Vector3 wind)
    {
        int v = 0,
            k = 0;
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            var r = _all[i];
            var list = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(r.Knots);
            int dead = 0;
            for (int j = 0; j < list.Length; j++)
            {
                ref var p = ref list[j];
                p.Age += dt / r.Life;
                p.Pos += (p.Drift + wind) * dt;
                if (p.Age >= 1 && j == dead)
                    dead++;
            }
            if (dead > 0)
            {
                r.Knots.RemoveRange(0, Math.Min(dead, r.Knots.Count));
                list = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(r.Knots);
            }
            if (list.Length == 0)
            {
                if (dead > 0)
                    _all.RemoveAt(i);
                continue;
            }
            if (list.Length < 2 || v + list.Length * 2 > Most * 2)
                continue;
            for (int j = 0; j < list.Length; j++)
            {
                ref readonly var p = ref list[j];
                Vector3 way = list[Math.Min(j + 1, list.Length - 1)].Pos - list[Math.Max(j - 1, 0)].Pos;
                way = way.LengthSquared() > 1e-6f ? way.Normalized() : Vector3.Up;
                float t = MathF.Min(p.Age, 0.999f),
                    wide = r.Width * (0.35f + 2.1f * MathF.Sqrt(t)) * 0.5f;
                float begin = Math.Clamp((p.Along - list[0].Along) / (r.Width * 3 + 1), 0, 1);
                float fade = r.Alpha * MathF.Pow(1 - t, 1.25f) * MathF.Min(1, 0.25f + t * 14) * begin;
                for (int s = 0; s < 2; s++)
                {
                    // both edges start on the middle line; the shader moves them apart, so that every camera sees the full width
                    _pos[v + s] = p.Pos;
                    _way[v + s] = way;
                    _color[v + s] = new Color(r.Color.X, r.Color.Y, r.Color.Z, fade);
                    _uv[v + s] = new Vector2(s == 0 ? -wide : wide, p.Along / r.Width);
                    // negative age: vapour; whole part of the second number: random number of the ribbon, rest: how strongly the engine still lights the smoke
                    _age[v + s] = new Vector2(r.Smooth ? -0.001f - t : t, r.Seed * 2 + 0.25f + r.Heat * MathF.Max(0, 1 - t * r.Life * 3.2f));
                }
                if (j > 0)
                {
                    _index[k++] = v - 2;
                    _index[k++] = v - 1;
                    _index[k++] = v;
                    _index[k++] = v;
                    _index[k++] = v - 1;
                    _index[k++] = v + 1;
                }
                v += 2;
            }
        }
        _mesh.ClearSurfaces();
        if (k == 0)
            return;
        _arrays[(int)Mesh.ArrayType.Vertex] = _pos.AsSpan(0, v);
        _arrays[(int)Mesh.ArrayType.Normal] = _way.AsSpan(0, v);
        _arrays[(int)Mesh.ArrayType.Color] = _color.AsSpan(0, v);
        _arrays[(int)Mesh.ArrayType.TexUV] = _uv.AsSpan(0, v);
        _arrays[(int)Mesh.ArrayType.TexUV2] = _age.AsSpan(0, v);
        _arrays[(int)Mesh.ArrayType.Index] = _index.AsSpan(0, k);
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _arrays);
    }

    public void Clear() => _all.Clear();
}
