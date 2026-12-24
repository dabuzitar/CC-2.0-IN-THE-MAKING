using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.App;

/// <summary>Finds out how strong the computer is and picks the best graphics level for it.</summary>
public static class Hardware
{
    public static string Card => RenderingServer.GetVideoAdapterName();
    public static RenderingDevice.DeviceType Kind => RenderingServer.GetVideoAdapterType();
    public static float MemoryGb => (float)(OS.GetMemoryInfo()["physical"].AsInt64() / 1073741824.0);

    /// <summary>Changes when the graphics card or processor changes, which triggers a new test.</summary>
    public static string Fingerprint => $"{Card}|{OS.GetProcessorName()}|{MemoryGb:0}";

    public static string Summary() => $"{Card}  ·  {OS.GetProcessorName().Trim()} ({OS.GetProcessorCount()} threads)  ·  {MemoryGb:0} GB memory";

    /// <summary>First guess from the names and numbers alone. Never above "High": more needs proof.</summary>
    public static int Guess() => Guess(Kind, OS.GetProcessorCount(), MemoryGb, Launcher.LightRunning);

    public static int Guess(RenderingDevice.DeviceType kind, int threads, float memory, bool noVulkan)
    {
        int level = kind switch
        {
            RenderingDevice.DeviceType.DiscreteGpu => 4,
            RenderingDevice.DeviceType.IntegratedGpu => 2,
            _ => 1,
        };
        if (noVulkan)
            level = Math.Min(level, 2);
        if (memory < 7)
            level = Math.Min(level, 2);
        if (memory < 3.6f || threads <= 2)
            level = 1;
        if (threads <= 4)
            level = Math.Min(level, 3);
        return level;
    }

    /// <summary>
    /// Runs a small battle behind the curtain for a few seconds and measures how long the graphics card needs.
    /// </summary>
    /// <param name="screen">Size of the real picture, because more points cost more time.</param>
    public static async Task<(int Level, float Milliseconds)> Measure(Node host, GameData data, Vector2I screen)
    {
        // "pretend=1" on the command line plays through the first start of another computer
        if (Boot.Args.TryGetValue("pretend", out string? level))
            return (int.Parse(level), 0);
        int guess = Guess();
        if (guess <= 1)
            return (1, 0);
        int test = Math.Max(3, guess);
        if (Launcher.LightRunning)
            test = 2;
        var q = Quality.Of(test);
        // half the size in each direction; the result is scaled up again below
        var size = new Vector2I(Math.Max(640, screen.X / 2), Math.Max(360, screen.Y / 2));
        var view = new SubViewport
        {
            Size = size,
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        host.AddChild(view);
        Launcher.Apply(q, view);
        var set = new MatchSettings
        {
            Location = data.Countries.Keys.First(),
            MapSize = "small",
            Seed = 4,
        };
        foreach (string id in data.Countries.Values.OrderByDescending(c => c.Power).Take(2).Select(c => c.Id))
            set.Players.Add(new PlayerSetup { Country = id });
        set.Location = set.Players[0].Country;
        var world = await Task.Run(() => Ai.Match.Create(data, set));
        var scene = new BattleScene();
        view.AddChild(scene);
        scene.Setup(world, 0, q);
        scene.SetSeeAll(true);
        scene.Rig.JumpTo(scene.Player.Home, true);
        scene.Rig.SetDistance(120);
        // at full load: a graphics card that has little to do slows itself down and would look weak
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var picture = view.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(picture, true);
        // The first moments load textures and build shaders. After that, the best quarter of a second counts,
        // because other programs or a card that is still waking up can only make the result worse than it is.
        var gpu = new List<double>();
        var frames = new List<double>();
        var rounds = new List<float>();
        double start = Time.GetTicksUsec() / 1000.0,
            last = start,
            round = start + 900;
        while (last - start < 4600)
        {
            await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            double now = Time.GetTicksUsec() / 1000.0;
            if (now > round)
            {
                gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(picture));
                frames.Add(now - last);
            }
            last = now;
            if (now < round + 250 || gpu.Count < 4)
                continue;
            float middle = (float)Middle(gpu);
            rounds.Add(middle > 0.01f ? middle : (float)Middle(frames));
            gpu.Clear();
            frames.Clear();
            round = now;
            // steady and clearly fast enough: no need to wait any longer
            if (rounds.Count >= 6 && rounds.Min() < 1.5f)
                break;
        }
        DisplayServer.WindowSetVsyncMode(sync);
        Engine.MaxFps = limit;
        scene.Audio.StopAll();
        view.QueueFree();
        static double Middle(List<double> l)
        {
            if (l.Count == 0)
                return 0;
            l.Sort();
            return l[l.Count / 2];
        }
        float ms = rounds.Count > 0 ? rounds.Min() : 1000;
        // about 70 % of the work grows with the number of points on the screen
        float points = screen.X * (float)screen.Y / (size.X * (float)size.Y);
        float full = ms * (0.3f + 0.7f * points);
        GD.Print($"measured at level {test}, {size.X}x{size.Y}: {string.Join(" ", rounds.Select(r => r.ToString("0.0")))} ms");
        return (Choose(test, full, guess), full);
    }

    /// <summary>Typical cost of each level compared with "Medium".</summary>
    private static readonly float[] Cost = [0.3f, 0.5f, 1, 1.75f, 3.1f];

    /// <summary>The highest level that keeps the graphics card below about 11 ms per picture (60 pictures a second with room for big battles).</summary>
    public static int Choose(int tested, float milliseconds, int guess)
    {
        float unit = milliseconds / Cost[tested - 1];
        int best = 1;
        for (int level = 1; level <= 5; level++)
            if (unit * Cost[level - 1] < 11)
                best = level;
        if (Launcher.LightRunning)
            best = Math.Min(best, 2);
        // built-in graphics share memory with the processor, so a short test flatters them
        if (Kind == RenderingDevice.DeviceType.IntegratedGpu)
            best = Math.Min(best, 3);
        // a real graphics card manages "Medium" in any case; if a battle gets slow, the game lowers details by itself
        if (Kind == RenderingDevice.DeviceType.DiscreteGpu && !Launcher.LightRunning && guess >= 3)
            best = Math.Max(best, 3);
        return guess <= 2 ? Math.Min(best, 3) : best;
    }
}
