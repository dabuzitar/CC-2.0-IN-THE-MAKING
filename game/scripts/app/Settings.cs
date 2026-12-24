using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace Meridian.App;

/// <summary>One graphics level. Levels only change how the game looks, never how it plays.</summary>
public sealed record Quality(int Level, string Name, string Description)
{
    /// <summary>Uses the light OpenGL renderer instead of Vulkan. Needs a restart to change.</summary>
    public bool Light;
    public bool SimpleShaders;
    public float RenderScale = 1;
    public int ShadowSize;
    public float ShadowDistance = 160;
    public int ShadowSplits = 1;
    public Viewport.Msaa Msaa = Viewport.Msaa.Disabled;
    public bool Smooth,
        Glow,
        Ssao,
        Ssil,
        FogVolume;
    public float Trees = 1,
        Grass,
        Particles = 1,
        LodDistance = 120;
    public int Lights = 6;
    public bool SoftParticles;

    public static readonly Quality[] Levels =
    [
        new(1, "Basic", "Old computers and very small laptops")
        {
            Light = true,
            SimpleShaders = true,
            RenderScale = 0.75f,
            Trees = 0.55f,
            Particles = 0.35f,
            LodDistance = 0,
            Lights = 2,
        },
        new(2, "Low", "Laptops with built-in graphics")
        {
            Light = true,
            SimpleShaders = true,
            ShadowSize = 2048,
            ShadowDistance = 120,
            Trees = 0.8f,
            Particles = 0.6f,
            LodDistance = 45,
            Lights = 4,
        },
        new(3, "Medium", "Ordinary gaming laptops")
        {
            ShadowSize = 2048,
            ShadowDistance = 170,
            ShadowSplits = 2,
            Smooth = true,
            Glow = true,
            Particles = 0.85f,
            LodDistance = 90,
            Lights = 10,
            SoftParticles = true,
        },
        new(4, "High", "Gaming computers")
        {
            ShadowSize = 4096,
            ShadowDistance = 230,
            ShadowSplits = 4,
            Msaa = Viewport.Msaa.Msaa2X,
            Smooth = true,
            Glow = true,
            Ssao = true,
            Grass = 0.55f,
            LodDistance = 160,
            Lights = 18,
            SoftParticles = true,
        },
        new(5, "Ultra", "Strong graphics cards")
        {
            ShadowSize = 8192,
            ShadowDistance = 300,
            ShadowSplits = 4,
            Msaa = Viewport.Msaa.Msaa4X,
            Smooth = true,
            Glow = true,
            Ssao = true,
            Ssil = true,
            FogVolume = true,
            Grass = 1,
            LodDistance = 400,
            Lights = 32,
            SoftParticles = true,
        },
    ];

    public static Quality Of(int level) => Levels[Math.Clamp(level, 1, 5) - 1];
}

/// <summary>What the mouse buttons do on the battlefield.</summary>
public enum MouseScheme
{
    /// <summary>The left button decides what is attacked, the right button where everybody goes. Both select own units.</summary>
    LeftAttacks,

    /// <summary>The left button selects and gives every order, the right button lets go. As in the classics of the genre.</summary>
    LeftOrders,

    /// <summary>The left button selects, the right button gives every order.</summary>
    RightOrders,
}

/// <summary>Everything the player can change in the options, stored in settings.json in the user folder.</summary>
public sealed class Settings
{
    private const string Path = "user://settings.json";
    public static Settings Now { get; private set; } = new();

    // graphics
    /// <summary>0 = chosen automatically, otherwise 1 to 5.</summary>
    public int Level { get; set; }
    public int AutoLevel { get; set; }

    /// <summary>Computer the automatic level was measured on. A new graphics card triggers a new test.</summary>
    public string Computer { get; set; } = "";
    public bool Fullscreen { get; set; } = true;
    public bool VSync { get; set; } = true;
    public int FrameLimit { get; set; }
    public bool AdaptDetail { get; set; } = true;
    public bool ShowFrameRate { get; set; }
    public float ScreenShake { get; set; } = 1;
    public float InterfaceScale { get; set; } = 1;

    // sound
    public float Master { get; set; } = 0.8f;
    public float Effects { get; set; } = 0.9f;
    public float Music { get; set; } = 0.45f;
    public float Voice { get; set; } = 0.9f;

    // controls
    public bool EdgeScroll { get; set; } = true;
    public float ScrollSpeed { get; set; } = 1;
    public MouseScheme Mouse { get; set; }
    public bool Broadcasts { get; set; } = true;
    public bool LivePictures { get; set; } = true;
    public bool Tips { get; set; } = true;

    // last match setup
    public string Country { get; set; } = "averica";
    public string Opponent { get; set; } = "rusovia";

    public Quality Quality =>
        Quality.Of(
            Level > 0 ? Level
            : AutoLevel > 0 ? AutoLevel
            : 3
        );

    /// <summary>True in automatic tests: no sound, no speech, no window on the desktop.</summary>
    public static bool Hidden => System.Environment.GetEnvironmentVariable("MERIDIAN_HIDDEN") == "1";

    /// <summary>True in tests that behave like a real start: everything works as usual, but nothing can be heard.</summary>
    public static bool Silent => Hidden || System.Environment.GetEnvironmentVariable("MERIDIAN_SILENT") == "1";

    public static void Load()
    {
        try
        {
            string file = ProjectSettings.GlobalizePath(Path);
            if (File.Exists(file))
                Now = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new();
        }
        catch (Exception e)
        {
            GD.PushWarning("Settings could not be read: " + e.Message);
        }
    }

    public void Save()
    {
        if (Hidden)
            return;
        try
        {
            File.WriteAllText(ProjectSettings.GlobalizePath(Path), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e)
        {
            GD.PushWarning("Settings could not be saved: " + e.Message);
        }
    }
}
