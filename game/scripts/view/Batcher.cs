using System;
using System.Collections.Generic;
using Godot;

namespace Meridian.View;

/// <summary>
/// Draws hundreds of copies of the same mesh in one go. Every frame: Begin, Add everything visible, End.
/// The four numbers per copy reach the shader as INSTANCE_CUSTOM.
/// </summary>
public sealed class Batcher(Node3D parent)
{
    private const int Stride = 16;

    private sealed class Batch
    {
        public required MultiMesh Multi;
        public required MultiMeshInstance3D Node;
        public float[] Buffer = [];
        public int Count, Idle;
    }

    private readonly Dictionary<(ulong Mesh, ulong Material), Batch> _batches = [];
    private static readonly Aabb Everywhere = new(new Vector3(-4000, -400, -4000), new Vector3(8000, 1200, 8000));
    private readonly List<(ulong, ulong)> _gone = [];

    public bool Shadows = true;
    /// <summary>Extra copies that other parts of the picture want drawn this frame.</summary>
    public readonly List<(Mesh Mesh, Material Material, Transform3D At, int Player)> Later = [];
    public int Copies { get; private set; }

    public void Begin()
    {
        foreach (var b in _batches.Values) b.Count = 0;
        Copies = 0;
    }

    public void Add(Mesh mesh, Material material, in Transform3D t, float a, float b, float c, float d, bool shadow = true)
    {
        var key = (mesh.GetInstanceId(), material.GetInstanceId());
        if (!_batches.TryGetValue(key, out var batch))
        {
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh };
            var node = new MultiMeshInstance3D
            {
                Multimesh = multi, MaterialOverride = material, CustomAabb = Everywhere,
                CastShadow = shadow && Shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            };
            parent.AddChild(node);
            _batches[key] = batch = new Batch { Multi = multi, Node = node };
        }
        int i = batch.Count++ * Stride;
        if (i + Stride > batch.Buffer.Length) Array.Resize(ref batch.Buffer, Math.Max(Stride * 8, batch.Buffer.Length * 2));
        var f = batch.Buffer;
        f[i] = t.Basis.Row0.X; f[i + 1] = t.Basis.Row0.Y; f[i + 2] = t.Basis.Row0.Z; f[i + 3] = t.Origin.X;
        f[i + 4] = t.Basis.Row1.X; f[i + 5] = t.Basis.Row1.Y; f[i + 6] = t.Basis.Row1.Z; f[i + 7] = t.Origin.Y;
        f[i + 8] = t.Basis.Row2.X; f[i + 9] = t.Basis.Row2.Y; f[i + 10] = t.Basis.Row2.Z; f[i + 11] = t.Origin.Z;
        f[i + 12] = a; f[i + 13] = b; f[i + 14] = c; f[i + 15] = d;
        Copies++;
    }

    public void End()
    {
        foreach (var (key, b) in _batches)
        {
            if (b.Count == 0)
            {
                if (b.Node.Visible) b.Node.Visible = false;
                if (++b.Idle > 1800) _gone.Add(key);
                continue;
            }
            b.Idle = 0;
            int room = b.Buffer.Length / Stride;
            if (b.Multi.InstanceCount != room) b.Multi.InstanceCount = room;
            b.Multi.VisibleInstanceCount = b.Count;
            RenderingServer.MultimeshSetBuffer(b.Multi.GetRid(), b.Buffer);
            if (!b.Node.Visible) b.Node.Visible = true;
        }
        foreach (var key in _gone) { _batches[key].Node.QueueFree(); _batches.Remove(key); }
        _gone.Clear();
    }

    public void SetShadows(bool on)
    {
        Shadows = on;
        foreach (var b in _batches.Values) b.Node.CastShadow = on ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
    }
}
