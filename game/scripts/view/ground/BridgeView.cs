using System;
using System.Collections.Generic;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Draws the bridges. Every section is a steel arch bridge of its own, so that it can fall without the others.</summary>
public partial class BridgeView : Node3D
{
    private const float DeckWidth = 25.6f,
        Asphalted = 17;

    private static readonly Color Asphalt = new(0.20f, 0.20f, 0.21f, 0),
        Concrete = new(0.58f, 0.57f, 0.54f, 0),
        Paint = new(0.8f, 0.78f, 0.7f, 0),
        Steel = new(0.33f, 0.36f, 0.38f, 0),
        Arch = new(0.44f, 0.50f, 0.52f, 0);

    private GameMap _map = null!;
    private Material _material = null!;
    private readonly Dictionary<BridgeSection, MultiMeshInstance3D> _sections = [];

    public void Setup(GameMap map, Material material)
    {
        (_map, _material) = (map, material);
        foreach (var section in map.Bridges)
            Show(section);
    }

    /// <summary>Draws one section: whole, or as broken stumps with slabs lying in the water.</summary>
    public void Show(BridgeSection b)
    {
        if (_sections.Remove(b, out var old))
            old.QueueFree();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        if (b.Broken)
            Ruin(st, b);
        else
        {
            Deck(st, b.Pos, b.Dir, -b.Length / 2, b.Length / 2);
            if (b.Length > 26)
                Arches(st, b.Pos, b.Dir, b.Length / 2);
        }
        st.GenerateNormals();
        var node = new MultiMeshInstance3D { Multimesh = Copies.Of(st.Commit(), 1), MaterialOverride = _material };
        node.Multimesh.SetInstanceTransform(0, Transform3D.Identity);
        node.Multimesh.SetInstanceCustomData(0, new Color(9, b.Broken ? 0.75f : 0, 1000, 0.3f));
        AddChild(node);
        _sections[b] = node;
    }

    /// <summary>Height of the deck. The ground must never poke through it, neither in the middle nor at the kerbs.</summary>
    private float DeckAt(V2 a, V2 dir, float t)
    {
        V2 side = new(-dir.Y, dir.X);
        float h = _map.DeckHeight + 0.02f;
        for (int k = -2; k <= 2; k++)
            h = MathF.Max(h, _map.HeightAt(_map.Clamp(a + dir * t + side * (DeckWidth * 0.25f * k))));
        return h + 0.09f;
    }

    // ----- a whole section --------------------------------------------------------

    private void Deck(SurfaceTool st, V2 a, V2 dir, float from, float to)
    {
        V2 side = new(-dir.Y, dir.X);
        const float half = DeckWidth / 2,
            road = Asphalted / 2;
        Vector3 At(float t, float s, float h) => (a + dir * t + side * s).To3(h);
        int n = Math.Max(1, (int)MathF.Round((to - from) / 6));
        float step = (to - from) / n;
        for (int i = 0; i < n; i++)
        {
            float t = from + i * step,
                u = t + step,
                h0 = DeckAt(a, dir, t),
                h1 = DeckAt(a, dir, u);
            void Strip(float s0, float s1, float up, Color color, float length = 1) =>
                Quad(
                    st,
                    At(t, s0, h0 + up),
                    At(Mathf.Lerp(t, u, length), s0, Mathf.Lerp(h0, h1, length) + up),
                    At(Mathf.Lerp(t, u, length), s1, Mathf.Lerp(h0, h1, length) + up),
                    At(t, s1, h0 + up),
                    color
                );
            Strip(-road, road, 0, Asphalt);
            // a double line in the middle, dashes between the lanes and a line along both edges
            Strip(-0.32f, -0.14f, 0.03f, Paint);
            Strip(0.14f, 0.32f, 0.03f, Paint);
            foreach (float s in new[] { -1f, 1f })
            {
                Strip(s * road * 0.5f - 0.08f, s * road * 0.5f + 0.08f, 0.03f, Paint, 0.5f);
                Strip(s * (road - 0.5f) - 0.08f, s * (road - 0.5f) + 0.08f, 0.03f, Paint);
                // raised footway, side beam and railing
                float o = s * half,
                    k = s * road;
                Box(st, At(t, k, h0), At(u, k, h1), At(t, o, h0), At(u, o, h1), -1.3f, 0.24f, Concrete);
                Box(st, At(t, o - s * 0.14f, h0), At(u, o - s * 0.14f, h1), At(t, o, h0), At(u, o, h1), 1.22f, 1.32f, Steel);
                Box(st, At(t, o - s * 0.12f, h0), At(u, o - s * 0.12f, h1), At(t, o, h0), At(u, o, h1), 0.76f, 0.82f, Steel);
                for (int post = 0; post < 3; post++)
                {
                    float x = t + step * post / 3;
                    Box(st, At(x, o - s * 0.16f, h0), At(x + 0.12f, o - s * 0.16f, h0), At(x, o, h0), At(x + 0.12f, o, h0), 0.24f, 1.24f, Steel);
                }
            }
            Quad(st, At(t, half, h0 - 1.3f), At(u, half, h1 - 1.3f), At(u, -half, h1 - 1.3f), At(t, -half, h0 - 1.3f), Concrete);
            // a cross beam under every joint
            Box(
                st,
                At(t - 0.3f, -half * 0.96f, h0),
                At(t + 0.3f, -half * 0.96f, h0),
                At(t - 0.3f, half * 0.96f, h0),
                At(t + 0.3f, half * 0.96f, h0),
                -2.1f,
                -1.25f,
                Steel
            );
        }
        foreach (float s in new[] { -0.7f, -0.24f, 0.24f, 0.7f })
            Box(
                st,
                At(from, half * s - 0.35f, DeckAt(a, dir, from)),
                At(to, half * s - 0.35f, DeckAt(a, dir, to)),
                At(from, half * s + 0.35f, DeckAt(a, dir, from)),
                At(to, half * s + 0.35f, DeckAt(a, dir, to)),
                -2.6f,
                -1.25f,
                Steel
            );
        Pier(st, a, dir, from + 1.3f, 1);
        Pier(st, a, dir, to - 1.3f, 1);
        Abutment(st, a, dir, from, -1);
        Abutment(st, a, dir, to, 1);
    }

    /// <summary>The block of concrete in the bank on which the deck rests, with walls that hold back the earth of the slope.</summary>
    private void Abutment(SurfaceTool st, V2 a, V2 dir, float t, float outward)
    {
        V2 side = new(-dir.Y, dir.X);
        const float half = DeckWidth / 2 + 0.8f;
        float top = DeckAt(a, dir, t);
        if (_map.HeightAt(_map.Clamp(a + dir * t)) < top - 3)
            return;
        Vector3 At(float x, float s) => (a + dir * (t - outward * x) + side * s).To3(top);
        Box(st, At(-1, -half), At(3.4f, -half), At(-1, half), At(3.4f, half), -9, -1.28f, Concrete);
        foreach (float s in new[] { -1f, 1f })
            Box(st, At(-1, s * half), At(9, s * half), At(-1, s * (half + 0.9f)), At(9, s * (half + 0.9f)), -9, 0.3f, Concrete);
    }

    /// <summary>Two arches that carry the deck by steel hangers, held apart by struts high above the traffic.</summary>
    private void Arches(SurfaceTool st, V2 a, V2 dir, float half)
    {
        V2 side = new(-dir.Y, dir.X);
        const int n = 14;
        const float out0 = Asphalted / 2 + 0.55f,
            thick = 0.42f;
        float rise = MathF.Max(9.5f, half * 0.36f);
        float High(float t) => DeckAt(a, dir, t) + rise * (1 - t * t / (half * half)) + 0.2f;
        Vector3 At(float t, float s, float h) => (a + dir * t + side * s).To3(h);
        for (int i = 0; i < n; i++)
        {
            float t = -half + 2 * half * i / n,
                u = -half + 2 * half * (i + 1) / n;
            foreach (float s in new[] { -1f, 1f })
            {
                float near = s * (out0 - thick),
                    far = s * (out0 + thick);
                Box(st, At(t, near, High(t)), At(u, near, High(u)), At(t, far, High(t)), At(u, far, High(u)), -0.55f, 0.55f, Arch);
                float deck = DeckAt(a, dir, u);
                if (i < n - 1 && High(u) - deck > 1.6f)
                    Box(
                        st,
                        At(u - 0.07f, s * (out0 - 0.07f), 0),
                        At(u + 0.07f, s * (out0 - 0.07f), 0),
                        At(u - 0.07f, s * (out0 + 0.07f), 0),
                        At(u + 0.07f, s * (out0 + 0.07f), 0),
                        deck,
                        High(u) - 0.4f,
                        Steel
                    );
            }
            if (High(u) - DeckAt(a, dir, u) > 7.8f)
                Box(
                    st,
                    At(u - 0.28f, -out0, High(u)),
                    At(u + 0.28f, -out0, High(u)),
                    At(u - 0.28f, out0, High(u)),
                    At(u + 0.28f, out0, High(u)),
                    -0.3f,
                    0.3f,
                    Arch
                );
        }
    }

    private void Pier(SurfaceTool st, V2 a, V2 dir, float t, float tall)
    {
        V2 side = new(-dir.Y, dir.X);
        Vector3 At(float x, float s) => (a + dir * x + side * s).To3(0);
        float bed = _map.HeightAt(_map.Clamp(a + dir * t)),
            top = DeckAt(a, dir, t) - 2.5f;
        const float half = DeckWidth / 2;
        if (bed > -0.4f)
            return;
        float end = Mathf.Lerp(bed, top, tall);
        foreach (float s in new[] { -0.66f, 0, 0.66f })
            Box(
                st,
                At(t - 1.1f, half * s - 1.4f),
                At(t + 1.1f, half * s - 1.4f),
                At(t - 1.1f, half * s + 1.4f),
                At(t + 1.1f, half * s + 1.4f),
                bed - 1,
                end,
                Concrete
            );
        // a low wall of concrete keeps ships away from the columns
        Box(st, At(t - 1.8f, -half * 0.86f), At(t + 1.8f, -half * 0.86f), At(t - 1.8f, half * 0.86f), At(t + 1.8f, half * 0.86f), bed - 1, 0.8f, Concrete);
        if (tall >= 1)
            Box(
                st,
                At(t - 1.4f, -half * 0.94f),
                At(t + 1.4f, -half * 0.94f),
                At(t - 1.4f, half * 0.94f),
                At(t + 1.4f, half * 0.94f),
                top - 0.4f,
                top + 0.75f,
                Concrete
            );
    }

    // ----- a broken section -------------------------------------------------------

    private void Ruin(SurfaceTool st, BridgeSection b)
    {
        V2 a = b.Pos,
            dir = b.Dir,
            side = new(-dir.Y, dir.X);
        const float half = DeckWidth / 2;
        float end = b.Length / 2;
        var rng = new Random((int)(a.X * 31 + a.Y));
        // stumps of different length on both sides
        const int strips = 8;
        for (int e = -1; e <= 1; e += 2)
        for (int k = 0; k < strips; k++)
        {
            float s0 = -half + k * DeckWidth / strips,
                s1 = s0 + DeckWidth / strips,
                len = 2 + rng.NextSingle() * 8,
                t0 = e * end,
                t1 = e * (end - len),
                h = DeckAt(a, dir, t0);
            float sag = rng.NextSingle() * 1.6f;
            Vector3 At(float t, float s, float y) => (a + dir * t + side * s).To3(y);
            var (p, q) = e < 0 ? (t0, t1) : (t1, t0);
            var (hp, hq) = e < 0 ? (h, h - sag) : (h - sag, h);
            Box(st, At(p, s0, hp), At(q, s0, hq), At(p, s1, hp), At(q, s1, hq), -1.2f, 0.02f, k is 0 or strips - 1 ? Concrete : Asphalt);
        }
        Pier(st, a, dir, -end + 1.3f, 1);
        Pier(st, a, dir, end - 1.3f, 0.7f);
        // slabs that slid into the water, and a bent piece of the arch
        for (int k = 0; k < 7; k++)
        {
            V2 at = a + dir * ((k - 3) * b.Length * 0.13f) + side * ((rng.NextSingle() - 0.5f) * DeckWidth * 0.6f),
                x = Geo.Rotate(dir, (rng.NextSingle() - 0.5f) * 1.1f),
                z = new(-x.Y, x.X);
            float bed = MathF.Max(_map.HeightAt(_map.Clamp(at)), -2.4f),
                l = 3.5f + rng.NextSingle() * 4,
                w = 2.4f + rng.NextSingle() * 4,
                tilt = 1.2f + rng.NextSingle() * 3;
            Vector3 At(float u, float v, float y) => (at + x * u + z * v).To3(y);
            bool girder = k == 5;
            if (girder)
                w = 0.6f;
            Box(
                st,
                At(-l, -w, bed),
                At(l, -w, bed + tilt),
                At(-l, w, bed + 0.3f),
                At(l, w, bed + tilt + 0.3f),
                0,
                girder ? 1.4f : 0.9f,
                girder ? Arch
                    : k % 2 == 0 ? Asphalt
                    : Concrete
            );
        }
    }

    // ----- pieces -----------------------------------------------------------------

    /// <summary>A flat piece, seen from the side on which its corners run clockwise.</summary>
    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        foreach (var v in new[] { a, b, c, a, c, d })
        {
            st.SetColor(color);
            st.SetUV(new Vector2(0, 0.85f));
            st.SetUV2(new Vector2(0, 1));
            st.AddVertex(v);
        }
    }

    /// <summary>Block over a ground outline a-b-d-c between two heights relative to that outline.</summary>
    private static void Box(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float low, float high, Color color)
    {
        Vector3 l = Vector3.Up * low,
            h = Vector3.Up * high;
        if ((b - a).Cross(c - a).Y > 0)
            (a, b, c, d) = (c, d, a, b);
        Quad(st, a + h, b + h, d + h, c + h, color);
        Quad(st, a + l, b + l, b + h, a + h, color);
        Quad(st, d + l, c + l, c + h, d + h, color);
        Quad(st, b + l, d + l, d + h, b + h, color);
        Quad(st, c + l, a + l, a + h, c + h, color);
    }
}
