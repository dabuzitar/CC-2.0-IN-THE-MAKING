using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Meridian.App;

/// <summary>First thing that runs. Reads the command line and starts either the game or a pipeline tool.</summary>
public partial class Boot : Node
{
    /// <summary>Words after "--" on the command line, for example "tool=icons".</summary>
    public static readonly Dictionary<string, string> Args = OS.GetCmdlineUserArgs()
        .Where(a => a.Contains('='))
        .GroupBy(a => a[..a.IndexOf('=')], a => a[(a.IndexOf('=') + 1)..])
        .ToDictionary(g => g.Key, g => g.Last()); // given twice (as after two restarts), the last one counts

    public override void _Ready()
    {
        Settings.Load();
        Launcher.Sound();
        if (Args.ContainsKey("tool"))
        {
            _ = Tools.Run(this, Args);
            return;
        }
        AddChild(new Game());
        if (Args.TryGetValue("watch", out string? seconds))
            _ = Watch([.. seconds.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture))]);
    }

    /// <summary>For tests of the finished game: photographs the real window at the given seconds after the start, reports how it runs, then quits.</summary>
    private async Task Watch(double[] seconds)
    {
        string name = Args.GetValueOrDefault("out", "watch") + (Args.ContainsKey("restarted") ? "_again" : "");
        for (int i = 0; i < seconds.Length; i++)
        {
            while (Time.GetTicksMsec() / 1000.0 < seconds[i])
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var window = GetWindow();
            window.GetTexture().GetImage().SavePng($"{name}_{i + 1}.png");
            GD.Print(
                $"watch {seconds[i]:0.#} s: {DisplayServer.WindowGetMode()} {window.Size}, interface {window.GetVisibleRect().Size}, level {Settings.Now.Quality.Level} {Settings.Now.Quality.Name}, light renderer {Launcher.LightRunning}, 3D size {window.Scaling3DScale:0.00}, {Engine.GetFramesPerSecond()} pictures a second, screens {string.Join(" > ", GetTree().Root.FindChildren("*", "Control", true, false).Take(1).Select(c => c.GetType().Name))}"
            );
        }
        GetTree().Quit();
    }
}
