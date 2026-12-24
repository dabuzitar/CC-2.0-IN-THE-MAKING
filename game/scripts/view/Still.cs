using System;
using System.Linq;
using Godot;
using Meridian.App;

namespace Meridian.View;

/// <summary>A model that stands still, such as a landmark on the front line, with an optional national flag.</summary>
public partial class Still : Node3D
{
    private MultiMesh[] _parts = [];
    private MeshInstance3D? _flag;
    private ShaderMaterial? _cloth;
    private Materials _paint = null!;
    public Model Model { get; private set; } = null!;

    public static Still Create(Node3D parent, Materials paint, string id, Vector3 pos, float angle, float scale = 1)
    {
        var s = new Still
        {
            Transform = new Transform3D(Convert.Facing(angle).Scaled(Vector3.One * scale), pos),
            _paint = paint,
            Model = ModelLibrary.Get(id),
        };
        parent.AddChild(s);
        var nodes = new Node3D[s.Model.Parts.Length];
        s._parts = new MultiMesh[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            var part = s.Model.Parts[i];
            s._parts[i] = Copies.Of(part.Mesh, 1);
            s._parts[i].SetInstanceTransform(0, Transform3D.Identity);
            nodes[i] = new MultiMeshInstance3D
            {
                Multimesh = s._parts[i],
                MaterialOverride = part.Own ?? paint.Model,
                Transform = part.Rest,
            };
            (part.Parent >= 0 ? nodes[part.Parent] : s).AddChild(nodes[i]);
        }
        s.SetOwner(9);
        return s;
    }

    public void SetOwner(int player, float damage = 0)
    {
        foreach (var m in _parts)
            m.SetInstanceCustomData(0, new Color(player, damage, 1000, 0.4f));
    }

    /// <summary>Raises a flag at the mark called "flag", or lowers it when the country is empty.</summary>
    public void Raise(string country, float size = 2.6f)
    {
        if (_flag == null)
        {
            var mark = Model.Mark("flag");
            var at = mark?.Pos ?? new Vector3(0, Model.Bounds.End.Y - size * 0.7f, 0);
            (_flag, _cloth) = Cloth(_paint, size);
            _flag.Position = at + new Vector3(size * 0.75f, -size * 0.5f, 0);
            AddChild(_flag);
        }
        var tex = country == "" ? null : Content.Texture("flags/" + country);
        _flag.Visible = tex != null;
        if (tex != null)
            _cloth!.SetShaderParameter("flag_tex", tex);
    }

    public static (MeshInstance3D, ShaderMaterial) Cloth(Materials paint, float size)
    {
        var mat = paint.Make("flag");
        return (
            new MeshInstance3D
            {
                Mesh = new QuadMesh
                {
                    Size = new Vector2(size * 1.5f, size),
                    SubdivideWidth = 14,
                    SubdivideDepth = 4,
                },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            },
            mat
        );
    }
}
