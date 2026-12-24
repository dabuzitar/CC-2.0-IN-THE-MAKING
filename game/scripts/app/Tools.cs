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
///   tool=battle           plays a match by itself and saves pictures of it (see Battle below)
///   tool=play             clicks through the game like a person and saves pictures (see Robot)
///   tool=check            lists everything that the data names but no folder holds (see ContentCheck)
/// </summary>
public static class Tools
{
    public static async Task Run(Node host, Dictionary<string, string> args)
    {
        try
        {
            switch (args["tool"])
            {
                case "icons":
                    await Icons(host, args);
                    break;
                case "sheet":
                    await Sheet(host, args);
                    break;
                case "battle":
                    await Battle(host, args);
                    break;
                case "play":
                    await new Robot(host, args).Run();
                    break;
                case "check":
                    ContentCheck.Print();
                    break;
                default:
                    GD.PrintErr("unknown tool " + args["tool"]);
                    break;
            }
        }
        catch (Exception e)
        {
            GD.PrintErr(e.ToString());
        }
        host.GetTree().Quit();
    }

    /// <summary>A small photo studio: sun, sky light and a camera.</summary>
    private sealed class Studio
    {
        public readonly SubViewport View;
        private readonly Node3D _stage = new();
        private readonly Camera3D _camera = new()
        {
            Projection = Camera3D.ProjectionType.Perspective,
            Fov = 24,
            Current = true,
        };
        private readonly Materials _paint = new(false);
        private readonly Node _host;

        public Studio(Node host, Vector2I size, Color? back = null)
        {
            _host = host;
            View = new SubViewport
            {
                Size = size,
                TransparentBg = back == null,
                OwnWorld3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                Msaa3D = Viewport.Msaa.Msaa8X,
            };
            host.AddChild(View);
            var env = new Godot.Environment
            {
                BackgroundMode = back == null ? Godot.Environment.BGMode.ClearColor : Godot.Environment.BGMode.Color,
                BackgroundColor = back ?? Colors.Transparent,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.62f, 0.72f, 0.88f),
                AmbientLightEnergy = 0.75f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapExposure = 1.15f,
            };
            View.AddChild(new WorldEnvironment { Environment = env });
            View.AddChild(
                new DirectionalLight3D
                {
                    RotationDegrees = new Vector3(-48, 62, 0),
                    LightEnergy = 1.9f,
                    LightColor = new Color(1, 0.95f, 0.86f),
                    ShadowEnabled = true,
                }
            );
            View.AddChild(
                new DirectionalLight3D
                {
                    RotationDegrees = new Vector3(-20, -130, 0),
                    LightEnergy = 0.55f,
                    LightColor = new Color(0.6f, 0.78f, 1),
                }
            );
            View.AddChild(_camera);
            View.AddChild(_stage);
            var player = new Player { Country = new CountryDef { Color = "#2f6fd6" } };
            _paint.SetArmies([player], _ => Color.FromHtml("#2f7fe6"));
        }

        /// <summary>Builds a still copy of a model.</summary>
        public Node3D Place(string id, Vector3 pos, float yaw, EntityDef? def = null)
        {
            var model = ModelLibrary.Get(id);
            var root = new Node3D { Position = pos, RotationDegrees = new Vector3(0, yaw, 0) };
            var nodes = new Node3D[model.Parts.Length];
            for (int i = 0; i < model.Parts.Length; i++)
            {
                var part = model.Parts[i];
                if (part.Name.EndsWith("_blur"))
                {
                    nodes[i] = new Node3D();
                    root.AddChild(nodes[i]);
                    continue;
                }
                var multi = Copies.Of(part.Mesh, 1);
                multi.SetInstanceTransform(0, Transform3D.Identity);
                multi.SetInstanceCustomData(0, part.Name == "leaves" ? new Color(0, 0, 0.5f, 0.37f) : new Color(0, 0, 1000, 0.37f));
                nodes[i] = new MultiMeshInstance3D
                {
                    Multimesh = multi,
                    MaterialOverride = part.Own
                        ?? (
                            part.Name == "leaves" ? _paint.Leaves
                            : def is { IsBuilding: true } ? _paint.Building
                            : def is { Kind: EntityKind.Jet or EntityKind.Drone } ? _paint.Aircraft
                            : _paint.Model
                        ),
                    Transform = part.Rest,
                };
                (part.Parent >= 0 ? nodes[part.Parent] : root).AddChild(nodes[i]);
            }
            _stage.AddChild(root);
            return root;
        }

        public void Frame(Aabb box, float pitch = -30, float yaw = 38, float margin = 1.04f)
        {
            float r = box.Size.Length() * 0.5f * margin,
                d = r / MathF.Sin(Mathf.DegToRad(_camera.Fov / 2));
            _camera.RotationDegrees = new Vector3(pitch, yaw, 0);
            _camera.Position = box.GetCenter() + _camera.Transform.Basis.Z * d;
            _camera.Near = MathF.Max(0.05f, d - r * 3);
            _camera.Far = d + r * 4;
        }

        public void Clear()
        {
            foreach (var c in _stage.GetChildren())
                c.Free();
        }

        public async Task<Image> Shoot()
        {
            for (int i = 0; i < 3; i++)
                await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return View.GetTexture().GetImage();
        }
    }

    private static async Task Icons(Node host, Dictionary<string, string> args)
    {
        var data = Content.LoadData();
        var studio = new Studio(host, new Vector2I(640, 480));
        string dir = Path.Combine(Content.Home, "icons");
        Directory.CreateDirectory(dir);
        int n = 0;
        foreach (var def in data.Entities.Values)
        {
            string id = ModelLibrary.Exists(def.Model) ? def.Model : def.Model + "_western";
            if (!ModelLibrary.Exists(id))
            {
                GD.PrintErr("no model for " + def.Id);
                continue;
            }
            studio.Clear();
            var box = ModelLibrary.Get(id).Bounds;
            if (def.Kind == EntityKind.Infantry)
            {
                studio.Place(id, new Vector3(0, 0, 0), -20);
                studio.Place(id, new Vector3(-0.7f, 0, 0.75f), 5);
                box = box.Grow(0.28f);
            }
            else
                studio.Place(id, Vector3.Zero, 0, def);
            studio.Frame(box, def.IsBuilding ? -32 : -24, 42, 1.02f);
            var img = await studio.Shoot();
            img = Tight(img);
            img.SaveWebp(Path.Combine(dir, def.Id + ".webp"), true, 0.9f);
            n++;
        }
        // weapons for the strike planner
        foreach (
            string shot in Directory.GetFiles(Path.Combine(Content.Home, "models"), "shot_*.glb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order()
        )
        {
            studio.Clear();
            studio.Place(shot, Vector3.Zero, 0);
            studio.Frame(ModelLibrary.Get(shot).Bounds, -18, 28, 1.02f);
            Tight(await studio.Shoot()).SaveWebp(Path.Combine(dir, shot + ".webp"), true, 0.9f);
        }
        GD.Print($"{n} icons");
    }

    /// <summary>Cuts away empty borders and brings the picture to 256 x 192.</summary>
    private static Image Tight(Image img)
    {
        var used = img.GetUsedRect();
        if (used.Size.X < 8)
            return img;
        float ratio = 4f / 3f;
        int w = Math.Max(used.Size.X, (int)(used.Size.Y * ratio)),
            h = (int)(w / ratio);
        var canvas = Image.CreateEmpty(w + 8, h + 6, false, Image.Format.Rgba8);
        canvas.BlitRect(img, used, new Vector2I((w + 8 - used.Size.X) / 2, (h + 6 - used.Size.Y) / 2));
        canvas.Resize(256, 192, Image.Interpolation.Lanczos);
        return canvas;
    }

    private static async Task Sheet(Node host, Dictionary<string, string> args)
    {
        string[] names = args["names"]
            .Split(',')
            .SelectMany(n =>
                n.Contains('*')
                    ? Directory.GetFiles(Path.Combine(Content.Home, "models"), n + ".glb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToArray()
                    : new[] { n }
            )
            .ToArray();
        int cols = int.Parse(args.GetValueOrDefault("cols", "5")),
            rows = (names.Length + cols - 1) / cols,
            w = 1560 / cols,
            h = w * 3 / 4;
        var sheet = Image.CreateEmpty(w * cols, h * rows, false, Image.Format.Rgba8);
        var studio = new Studio(host, new Vector2I(w, h), new Color(0.42f, 0.46f, 0.5f));
        float yaw = float.Parse(args.GetValueOrDefault("yaw", "38")),
            pitch = float.Parse(args.GetValueOrDefault("pitch", "-30"));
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

    /// <summary>
    /// Fast-forwards a match between two computer players, then saves pictures.
    ///   a= b= place= weather= time= size= level= minutes= out=
    ///   shots=target:distance:turn[:seconds];...   target is home, foe, mid, fight, field, city or x,y
    /// </summary>
    private static async Task Battle(Node host, Dictionary<string, string> args)
    {
        string A(string k, string other) => args.GetValueOrDefault(k, other);
        var data = Content.LoadData();
        foreach (string p in data.Problems)
            GD.PrintErr("DATA " + p);
        var set = new MatchSettings
        {
            Location = A("place", A("a", "averica")),
            MapSize = A("size", "medium"),
            Weather = A("weather", "clear"),
            Time = A("time", "day"),
            Seed = int.Parse(A("seed", "1")),
            Players =
            [
                new PlayerSetup { Country = A("a", "averica"), Difficulty = "hard" },
                new PlayerSetup { Country = A("b", "rusovia"), Difficulty = "hard" },
            ],
        };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var world = Meridian.Ai.Match.Create(data, set);
        float minutes = float.Parse(A("minutes", "0"), System.Globalization.CultureInfo.InvariantCulture);
        Vector3 hot = default;
        while (world.Time < minutes * 60 && !world.Over)
        {
            world.Events.Clear();
            world.Step();
            foreach (var e in world.Events)
                if (e.Kind is SimEventKind.Death)
                    hot = e.From.To3();
        }
        GD.Print($"rules ready in {clock.ElapsedMilliseconds} ms, layout {world.Map.Layout}, {world.Entities.Count} entities");
        clock.Restart();
        var view = new SubViewport
        {
            Size = new Vector2I(int.Parse(A("w", "1600")), int.Parse(A("h", "900"))),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        host.AddChild(view);
        var q = Quality.Of(int.Parse(A("level", "4")));
        Launcher.Apply(q, view);
        var scene = new BattleScene();
        view.AddChild(scene);
        scene.Setup(world, 0, q);
        if (A("all", "1") == "1")
            scene.SetSeeAll(true);
        GD.Print($"scene ready in {clock.ElapsedMilliseconds} ms");
        int n = 0;
        foreach (string shot in A("shots", "home:110:45").Split(';'))
        {
            string[] f = shot.Split(':');
            var foe = world.Players[1];
            System.Numerics.Vector2 at = f[0] switch
            {
                "home" => scene.Player.Home,
                "foe" => foe.Home,
                "mid" => new System.Numerics.Vector2(world.Map.SizeX, world.Map.SizeY) / 2,
                "fight" => hot.ToSim(),
                "field" => world.Map.Fields[0].Pos,
                "city" => world.Map.Zones.First(z => z.IsCity).Pos,
                "route" => world.Map.Zones.First(z => z.IsRoute).Pos,
                "air" => world.Entities.Where(e => e.IsAirborne).Select(e => e.Pos).DefaultIfEmpty(scene.Player.Home).First(),
                "ship" => world.Entities.Where(e => e.Def.IsNaval).Select(e => e.Pos).DefaultIfEmpty(scene.Player.Home).First(),
                _ => new System.Numerics.Vector2(float.Parse(f[0].Split(',')[0]), float.Parse(f[0].Split(',')[1])),
            };
            scene.Rig.JumpTo(at, true);
            scene.Rig.SetDistance(float.Parse(f[1]));
            if (f.Length > 2)
                scene.Rig.SetYaw(Mathf.DegToRad(float.Parse(f[2])));
            if (f.Length > 4)
                await Special(scene, f[4], at);
            float wait = f.Length > 3 ? float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture) : 0.5f;
            double until = scene.Clock + wait;
            int frames = 0;
            clock.Restart();
            while (scene.Clock < until || frames < 4)
            {
                await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                frames++;
            }
            view.GetTexture().GetImage().SavePng($"{A("out", "battle")}_{++n}.png");
            GD.Print(
                $"picture {n}: {f[0]} at {at}, {frames / Math.Max(0.001, clock.Elapsed.TotalSeconds):0} frames/s, rules {scene.StepMs:0.00} ms, drawing {scene.DrawMs:0.00} ms, {scene.Units.Drawn} things, {scene.Fx.Pieces} effect pieces"
            );
        }
    }

    /// <summary>Sets off something worth a picture.</summary>
    private static Task Special(BattleScene s, string what, System.Numerics.Vector2 at)
    {
        var w = s.World;
        Vector3 p = at.To3(w.Map.SurfaceAt(at));
        switch (what)
        {
            case "nuke":
                w.Shots.Detonate(w.Data.Weapons["silo_nuclear"], at, p.Y, 1, 0, null, 400);
                break;
            case "blast":
                foreach (var (id, x) in new[] { ("small", -36f), ("medium", -22), ("large", 0), ("huge", 32) })
                    s.Fx.Play(id, p + new Vector3(x, 1, -x * 0.5f));
                break;
            case "fire":
                foreach (var (id, x) in new[] { ("fire", -26f), ("emp", 20), ("airburst", 0) })
                    s.Fx.Play(id, p + new Vector3(x, id == "airburst" ? 18 : 1, 0));
                break;
        }
        return Task.CompletedTask;
    }
}
