using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Meridian.App;

/// <summary>First thing that runs. Reads the command line and starts either the game or a pipeline tool.</summary>
public partial class Boot : Node
{
    /// <summary>Words after "--" on the command line, for example "tool=icons".</summary>
    public static readonly Dictionary<string, string> Args = OS.GetCmdlineUserArgs().Where(a => a.Contains('=')).ToDictionary(a => a[..a.IndexOf('=')], a => a[(a.IndexOf('=') + 1)..]);

    public override void _Ready()
    {
        Settings.Load();
        Launcher.Sound();
        if (Args.ContainsKey("tool")) { _ = Tools.Run(this, Args); return; }
        AddChild(new Game());
    }
}
