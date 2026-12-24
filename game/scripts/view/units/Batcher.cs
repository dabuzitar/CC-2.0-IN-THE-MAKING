using System;
using System.Collections.Generic;
using Godot;

namespace Meridian.View;

/// <summary>Creates the lists of copies that the graphics card draws in one go.</summary>
public static class Copies
{
    /// <summary>The light renderer mixes up the four numbers per copy unless every copy has a colour as well.</summary>
    public static readonly bool Coloured = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";

    /// <summary>How many numbers one copy takes: position and size, perhaps a colour, then the four numbers for the shader.</summary>
    public static readonly int Stride = Coloured ? 20 : 16;

    public static MultiMesh Of(Mesh? mesh, int count = 0)
    {
        var m = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = Coloured,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = count,
        };
        if (Coloured)
            for (int i = 0; i < count; i++)
                m.SetInstanceColor(i, Colors.White);
        return m;
    }

    /// <summary>Writes position and size of the copy that starts at <paramref name="o"/>.</summary>
    public static void Place(float[] f, int o, in Transform3D t)
    {
        f[o] = t.Basis.Row0.X;
        f[o + 1] = t.Basis.Row0.Y;
        f[o + 2] = t.Basis.Row0.Z;
        f[o + 3] = t.Origin.X;
        f[o + 4] = t.Basis.Row1.X;
        f[o + 5] = t.Basis.Row1.Y;
        f[o + 6] = t.Basis.Row1.Z;
        f[o + 7] = t.Origin.Y;
        f[o + 8] = t.Basis.Row2.X;
        f[o + 9] = t.Basis.Row2.Y;
        f[o + 10] = t.Basis.Row2.Z;
        f[o + 11] = t.Origin.Z;
    }

    /// <summary>Writes the four numbers of the copy that starts at <paramref name="o"/>.</summary>
    public static void Numbers(float[] f, int o, float a, float b, float c, float d)
    {
        o += 12;
        if (Coloured)
        {
            f[o] = f[o + 1] = f[o + 2] = f[o + 3] = 1;
            o += 4;
        }
        f[o] = a;
        f[o + 1] = b;
        f[o + 2] = c;
        f[o + 3] = d;
    }
}

/// <summary>
/// Draws hundreds of copies of the same mesh in one go. Every frame: Begin, Add everything visible, End.
/// The four numbers per copy reach the shader as INSTANCE_CUSTOM.
/// </summary>
public sealed class Batcher(Node3D parent)
{
    private static readonly int Stride = View.Copies.Stride;

    private sealed class Batch
    {
        public required MultiMesh Multi;
        public required MultiMeshInstance3D Node;
        public float[] Buffer = [];
        public int Count,
            Idle;
    }

    private readonly Dictionary<(ulong Mesh, ulong Material), Batch> _batches = [];
    private static readonly Aabb Everywhere = new(new Vector3(-9000, -400, -9000), new Vector3(26000, 5000, 26000));
    private readonly List<(ulong, ulong)> _gone = [];

    public bool Shadows = true;

    /// <summary>Extra copies that other parts of the picture want drawn this frame.</summary>
    public readonly List<(Mesh Mesh, Material Material, Transform3D At, int Player)> Later = [];
    public int Copies { get; private set; }

    public void Begin()
    {
        foreach (var b in _batches.Values)
            b.Count = 0;
        Copies = 0;
    }

    public void Add(Mesh mesh, Material material, in Transform3D t, float a, float b, float c, float d, bool shadow = true)
    {
        var key = (mesh.GetInstanceId(), material.GetInstanceId());
        if (!_batches.TryGetValue(key, out var batch))
        {
            var multi = View.Copies.Of(mesh);
            var node = new MultiMeshInstance3D
            {
                Multimesh = multi,
                MaterialOverride = material,
                CustomAabb = Everywhere,
                CastShadow = shadow && Shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
            parent.AddChild(node);
            _batches[key] = batch = new Batch { Multi = multi, Node = node };
        }
        int i = batch.Count++ * Stride;
        if (i + Stride > batch.Buffer.Length)
            Array.Resize(ref batch.Buffer, Math.Max(Stride * 8, batch.Buffer.Length * 2));
        var f = batch.Buffer;
        View.Copies.Place(f, i, t);
        View.Copies.Numbers(f, i, a, b, c, d);
        Copies++;
    }

    public void End()
    {
        foreach (var (key, b) in _batches)
        {
            if (b.Count == 0)
            {
                if (b.Node.Visible)
                    b.Node.Visible = false;
                if (++b.Idle > 1800)
                    _gone.Add(key);
                continue;
            }
            b.Idle = 0;
            int room = b.Buffer.Length / Stride;
            if (b.Multi.InstanceCount != room)
                b.Multi.InstanceCount = room;
            b.Multi.VisibleInstanceCount = b.Count;
            RenderingServer.MultimeshSetBuffer(b.Multi.GetRid(), b.Buffer);
            if (!b.Node.Visible)
                b.Node.Visible = true;
        }
        foreach (var key in _gone)
        {
            _batches[key].Node.QueueFree();
            _batches.Remove(key);
        }
        _gone.Clear();
    }

    public void SetShadows(bool on)
    {
        Shadows = on;
        foreach (var b in _batches.Values)
            b.Node.CastShadow = on ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
    }
}
