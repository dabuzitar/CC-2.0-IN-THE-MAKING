using Godot;

namespace Meridian.App;

public partial class Boot : Node
{
    private int _frames;

    public override void _Ready()
    {
        var root = new Node3D();
        AddChild(root);
        root.AddChild(new MeshInstance3D { Mesh = new TorusMesh(), Rotation = new Vector3(0.8f, 0, 0.3f) });
        root.AddChild(new DirectionalLight3D { Rotation = new Vector3(-0.9f, 0.6f, 0), ShadowEnabled = true });
        root.AddChild(new Camera3D { Position = new Vector3(0, 0, 4), Current = true });
        GD.Print($"renderer={RenderingServer.GetCurrentRenderingMethod()} gpu={RenderingServer.GetVideoAdapterName()} runtime={System.Environment.Version}");
    }

    public override void _Process(double delta)
    {
        if (++_frames != 20) return;
        GetViewport().GetTexture().GetImage().SavePng("user://smoke.png");
        GD.Print("shot saved: " + ProjectSettings.GlobalizePath("user://smoke.png"));
        GetTree().Quit();
    }
}
