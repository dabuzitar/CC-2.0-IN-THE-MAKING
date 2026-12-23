using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.App;

/// <summary>
/// Jobs for the content pipeline that need the engine. Started by pipeline/make.py, never by players:
///   tool=icons            photographs every unit and building for the build buttons -> game/icons
///   tool=sheet names=a,b  one picture with the named models, to judge them
/// </summary>
public static class Tools
{
    public static async Task Run(Node host, Dictionary<string, string> args)
    {
        try
        {
            switch (args["tool"])
            {
                case "icons": await Icons(host, args); break;
                case "sheet": await Sheet(host, args); break;
                default: GD.PrintErr("unknown tool " + args["tool"]); break;
            }
        }
        catch (Exception e) { GD.PrintErr(e.ToString()); }
        host.GetTree().Quit();
    }

    /// <summary>A small photo studio: sun, sky light and a camera.</summary>
    private sealed class Studio
    {
        public readonly SubViewport View;
        private readonly Node3D _stage = new();
        private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Perspective, Fov = 24, Current = true };
        private readonly Materials _paint = new(false);
        private readonly Node _host;

        public Studio(Node host, Vector2I size, Color? back = null)
        {
            _host = host;
            View = new SubViewport { Size = size, TransparentBg = back == null, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa8X };
            host.AddChild(View);
            var env = new Godot.Environment
            {
                BackgroundMode = back == null ? Godot.Environment.BGMode.ClearColor : Godot.Environment.BGMode.Color, BackgroundColor = back ?? Colors.Transparent,
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.62f, 0.72f, 0.88f), AmbientLightEnergy = 0.75f,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapExposure = 1.15f
            };
            View.AddChild(new WorldEnvironment { Environment = env });
            View.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 62, 0), LightEnergy = 1.9f, LightColor = new Color(1, 0.95f, 0.86f), ShadowEnabled = true });
            View.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, -130, 0), LightEnergy = 0.55f, LightColor = new Color(0.6f, 0.78f, 1) });
            View.AddChild(_camera);
            View.AddChild(_stage);
            var player = new Player { Country = new CountryDef { Color = "#2f6fd6" } };
            _paint.SetArmies([player], _ => Color.FromHtml("#2f7fe6"));
        }

        /// <summary>Builds a still copy of a model.</summary>
        public Node3D Place(string id, Vector3 pos, float yaw)
        {
            var model = ModelLibrary.Get(id);
            var root = new Node3D { Position = pos, RotationDegrees = new Vector3(0, yaw, 0) };
            var nodes = new Node3D[model.Parts.Length];
            for (int i = 0; i < model.Parts.Length; i++)
            {
                var part = model.Parts[i];
                if (part.Name.EndsWith("_blur")) { nodes[i] = new Node3D(); root.AddChild(nodes[i]); continue; }
                var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh, InstanceCount = 1 };
                multi.SetInstanceTransform(0, Transform3D.Identity);
                multi.SetInstanceCustomData(0, new Color(0, 0, 1000, 0.37f));
                nodes[i] = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = part.Own ?? (part.Name == "leaves" ? _paint.Leaves : _paint.Model), Transform = part.Rest };
                (part.Parent >= 0 ? nodes[part.Parent] : root).AddChild(nodes[i]);
            }
            _stage.AddChild(root);
            return root;
        }

        public void Frame(Aabb box, float pitch = -30, float yaw = 38, float margin = 1.04f)
        {
            float r = box.Size.Length() * 0.5f * margin, d = r / MathF.Sin(Mathf.DegToRad(_camera.Fov / 2));
            _camera.RotationDegrees = new Vector3(pitch, yaw, 0);
            _camera.Position = box.GetCenter() + _camera.Transform.Basis.Z * d;
            _camera.Near = MathF.Max(0.05f, d - r * 3); _camera.Far = d + r * 4;
        }

        public void Clear() { foreach (var c in _stage.GetChildren()) c.Free(); }

        public async Task<Image> Shoot()
        {
            for (int i = 0; i < 3; i++) await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return View.GetTexture().GetImage();
        }
    }

    private static async Task Icons(Node host, Dictionary<string, string> args)
    {
        var data = Content.LoadData();
        var studio = new Studio(host, new Vector2I(384, 288));
        string dir = Path.Combine(Content.Home, "icons");
        Directory.CreateDirectory(dir);
        int n = 0;
        foreach (var def in data.Entities.Values)
        {
            string id = ModelLibrary.Exists(def.Model) ? def.Model : def.Model + "_western";
            if (!ModelLibrary.Exists(id)) { GD.PrintErr("no model for " + def.Id); continue; }
            studio.Clear();
            var box = ModelLibrary.Get(id).Bounds;
            if (def.Kind == EntityKind.Infantry) { studio.Place(id, new Vector3(0, 0, 0), -20); studio.Place(id, new Vector3(-0.7f, 0, 0.75f), 5); box = box.Grow(0.28f); }
            else studio.Place(id, Vector3.Zero, 0);
            studio.Frame(box, def.IsBuilding ? -32 : -24, 42, def.IsBuilding ? 0.82f : 0.80f);
            var img = await studio.Shoot();
            img = Tight(img);
            img.SaveWebp(Path.Combine(dir, def.Id + ".webp"), true, 0.9f);
            n++;
        }
        GD.Print($"{n} icons");
    }

    /// <summary>Cuts away empty borders and brings the picture to 256 x 192.</summary>
    private static Image Tight(Image img)
    {
        var used = img.GetUsedRect();
        if (used.Size.X < 8) return img;
        float ratio = 4f / 3f;
        int w = Math.Max(used.Size.X, (int)(used.Size.Y * ratio)), h = (int)(w / ratio);
        var canvas = Image.CreateEmpty(w + 8, h + 6, false, Image.Format.Rgba8);
        canvas.BlitRect(img, used, new Vector2I((w + 8 - used.Size.X) / 2, (h + 6 - used.Size.Y) / 2));
        canvas.Resize(256, 192, Image.Interpolation.Lanczos);
        return canvas;
    }

    private static async Task Sheet(Node host, Dictionary<string, string> args)
    {
        string[] names = args["names"].Split(',').SelectMany(n => n.Contains('*')
            ? Directory.GetFiles(Path.Combine(Content.Home, "models"), n + ".glb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToArray() : new[] { n }).ToArray();
        int cols = int.Parse(args.GetValueOrDefault("cols", "5")), rows = (names.Length + cols - 1) / cols, w = 1560 / cols, h = w * 3 / 4;
        var sheet = Image.CreateEmpty(w * cols, h * rows, false, Image.Format.Rgba8);
        var studio = new Studio(host, new Vector2I(w, h), new Color(0.42f, 0.46f, 0.5f));
        float yaw = float.Parse(args.GetValueOrDefault("yaw", "38")), pitch = float.Parse(args.GetValueOrDefault("pitch", "-30"));
        for (int i = 0; i < names.Length; i++)
        {
            studio.Clear();
            studio.Place(names[i], Vector3.Zero, 0);
            studio.Frame(ModelLibrary.Get(names[i]).Bounds, pitch, yaw, 0.78f);
            var img = await studio.Shoot();
            img.Convert(Image.Format.Rgba8);
            sheet.BlitRect(img, new Rect2I(0, 0, w, h), new Vector2I(i % cols * w, i / cols * h));
        }
        sheet.SavePng(args["out"]);
        GD.Print($"sheet with {names.Length} models: {string.Join(", ", names)}");
    }
}
