using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Ground and water of the battlefield, the traces of war on it, and marks painted onto it.</summary>
public partial class TerrainView : Node3D
{
    private GameMap _map = null!;
    private GroundMaps _maps = null!;
    private GroundMesh _mesh = null!;
    private BridgeView _bridges = null!;
    public GroundTraces Traces { get; private set; } = null!;
    public ShaderMaterial Soil { get; private set; } = null!;
    public ShaderMaterial Water { get; private set; } = null!;

    public readonly record struct Mark(V2 Pos, float Radius, Color Color, float Line = 0.5f);

    public void Setup(World w, Materials paint, Quality q)
    {
        _map = w.Map;
        _maps = new GroundMaps(w);
        var biome = w.Data.Biomes[w.Location.Biome];
        Soil = paint.Make("ground");
        Water = paint.Make("water");
        paint.Share("map_size", new Vector2(_map.SizeX, _map.SizeY));

        string[] layers = [.. biome.Ground.Take(4), "asphalt", "paving"];
        Soil.SetShaderParameter("ground_tex", Layers(layers, ""));
        Soil.SetShaderParameter("ground_nrm", Layers(layers, "_n"));
        Soil.SetShaderParameter("tint", Color.FromHtml(biome.Tint));
        Soil.SetShaderParameter("splat", ImageTexture.CreateFromImage(_maps.Soil()));
        Soil.SetShaderParameter("road_map", ImageTexture.CreateFromImage(_maps.Roads()));
        Soil.SetShaderParameter("plant_map", ImageTexture.CreateFromImage(_maps.Plants()));
        Soil.SetShaderParameter("wood_color", Color.FromHtml(biome.Wood));
        Farms(biome, w.Weather.Id);

        Traces = new GroundTraces(_map.SizeX, _map.SizeY, Soil, q.Level >= 3 ? 200 : 64);
        AddChild(_mesh = new GroundMesh { Name = "Ground" });
        _mesh.Setup(_map, Soil, 130 + 70 * q.Level);
        AddChild(_bridges = new BridgeView { Name = "Bridges" });
        _bridges.Setup(_map, paint.Model);

        Water.SetShaderParameter("water_tex", Content.Texture("textures/water")!);
        Water.SetShaderParameter("deep", Color.FromHtml(biome.WaterColor));
        Water.SetShaderParameter(
            "chop",
            w.Weather.Id switch
            {
                "storm" or "blizzard" => 1f,
                "sandstorm" => 0.85f,
                "rain" or "snow" => 0.6f,
                _ => 0.4f,
            }
        );
        Water.SetShaderParameter("height_map", ImageTexture.CreateFromImage(_maps.Heights()));
        if (_map.Heights.Any(h => h < -0.05f))
            AddChild(
                new MeshInstance3D
                {
                    Name = "Water",
                    Mesh = new PlaneMesh { Size = new Vector2(_map.SizeX, _map.SizeY) + Vector2.One * GroundMesh.Rim * 2 },
                    MaterialOverride = Water,
                    Position = new Vector3(_map.SizeX / 2, 0, _map.SizeY / 2),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                }
            );
    }

    private static Texture2DArray Layers(string[] names, string ending)
    {
        var images = new Godot.Collections.Array<Image>();
        foreach (string n in names)
        {
            var img = Content.LoadImage($"textures/ground/{n}{ending}") ?? Image.CreateEmpty(512, 512, false, Image.Format.Rgba8);
            img.Convert(Image.Format.Rgba8);
            if (img.GetWidth() != 512 || img.GetHeight() != 512)
                img.Resize(512, 512, Image.Interpolation.Lanczos);
            img.GenerateMipmaps();
            images.Add(img);
        }
        var array = new Texture2DArray();
        array.CreateFromImages(images);
        return array;
    }

    /// <summary>Tilled fields around the cities. Fresh snow covers them.</summary>
    private void Farms(BiomeDef biome, string weather)
    {
        if (biome.Farm.Size <= 0 || biome.Farm.Colors.Length == 0)
            return;
        var colors = new Color[4];
        for (int i = 0; i < 4; i++)
            colors[i] = Color.FromHtml(biome.Farm.Colors[i % biome.Farm.Colors.Length]);
        Soil.SetShaderParameter("farm_size", biome.Farm.Size);
        Soil.SetShaderParameter("farm_round", biome.Farm.Round ? 1f : 0f);
        Soil.SetShaderParameter("farm_color", colors);
        Soil.SetShaderParameter("farm_strength", weather is "snow" or "blizzard" ? 0.25f : 0.85f);
    }

    // ----- the shape of the ground ------------------------------------------------

    /// <summary>Metres inside the nearest road (positive) or beside it (negative, down to -8).</summary>
    public float RoadEdge(V2 p) => _maps.RoadEdge(p);

    /// <summary>Shows changed heights, for example the levelled ground under a new building or a crater.</summary>
    public void Reshape(int x0, int y0, int w, int h) => _mesh.Reshape(x0, y0, w, h);

    /// <summary>Draws one piece of a bridge again after it was destroyed or repaired.</summary>
    public void ShowBridge(BridgeSection b) => _bridges.Show(b);

    /// <summary>Brings detail to where the cameras are.</summary>
    /// <param name="all">Finishes everything at once, for example before the first picture.</param>
    public void Update(double delta, Vector3 eye, Vector3? second, bool all = false)
    {
        Traces.Update(delta);
        _mesh.Update(eye, second, all ? int.MaxValue : 4);
    }

    // ----- traces of war ----------------------------------------------------

    /// <summary>Burns a mark of the given radius into the ground.</summary>
    public void Scorch(V2 pos, float radius, float strength = 0.9f, float soil = 0) => Traces.Scorch(pos, radius, strength, soil);

    /// <summary>Darkens the ground a little where heavy vehicles have driven.</summary>
    public void Track(V2 pos) => Traces.Track(pos);

    // ----- marks ------------------------------------------------------------

    public void SetMarks(List<Mark> marks)
    {
        var v = new Vector4[10];
        var c = new Color[10];
        int n = Math.Min(10, marks.Count);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector4(marks[i].Pos.X, marks[i].Pos.Y, marks[i].Radius, marks[i].Line);
            c[i] = marks[i].Color;
        }
        Soil.SetShaderParameter("mark_count", n);
        if (n == 0)
            return;
        Soil.SetShaderParameter("marks", v);
        Soil.SetShaderParameter("mark_color", c);
    }

    public void SetStrip(V2 a, V2 b, float width, Color color)
    {
        Soil.SetShaderParameter("strip", new Vector4(a.X, a.Y, b.X, b.Y));
        Soil.SetShaderParameter("strip_width", width);
        Soil.SetShaderParameter("strip_color", color);
    }

    public void SetGrid(V2 center, float radius, float strength) => Soil.SetShaderParameter("grid", new Vector4(center.X, center.Y, radius, strength));
}
