using System;
using System.IO;
using Godot;
using Meridian.Ui;

namespace Meridian.App;

/// <summary>Applies graphics and sound settings to the window and to the engine.</summary>
public static class Launcher
{
    /// <summary>Settings that belong to a picture area, such as edge smoothing and render scale.</summary>
    public static void Apply(Quality q, Viewport view)
    {
        view.Scaling3DScale = q.RenderScale;
        view.Msaa3D = q.Msaa;
        view.ScreenSpaceAA = q.Smooth ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        view.PositionalShadowAtlasSize = 0;
        view.MeshLodThreshold = q.Level >= 4 ? 1 : 2;
        view.UseDebanding = q.Level >= 3;
        if (q.ShadowSize > 0)
            RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowSize, q.Level < 4);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(
            q.Level switch
            {
                <= 2 => RenderingServer.ShadowQuality.Hard,
                3 => RenderingServer.ShadowQuality.SoftLow,
                4 => RenderingServer.ShadowQuality.SoftMedium,
                _ => RenderingServer.ShadowQuality.SoftHigh,
            }
        );
    }

    /// <summary>Everything from the options: picture, window and sound.</summary>
    public static void ApplyAll(Viewport view)
    {
        var s = Settings.Now;
        Apply(s.Quality, view);
        Sound();
        Engine.MaxFps = s.FrameLimit;
        if (view is Window window)
        {
            window.ContentScaleFactor = Math.Clamp(s.InterfaceScale, 0.7f, LargestInterface(window));
            if (Settings.Hidden)
                return; // tests never touch the screen
            var mode = s.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized;
            if (DisplayServer.WindowGetMode() != mode)
                DisplayServer.WindowSetMode(mode);
            var sync = s.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
            if (DisplayServer.WindowGetVsyncMode() != sync)
                DisplayServer.WindowSetVsyncMode(sync);
        }
    }

    private const string Mark = "user://loading_battle";

    /// <summary>
    /// The engine keeps finished shaders in a cache. If a file in it is damaged, for example by a power cut, every battle would crash
    /// while loading. So a mark is set during loading; if it is still there at the next start, the cache is thrown away and made again.
    /// </summary>
    public static void Loading(bool on)
    {
        if (on)
            using (var file = Godot.FileAccess.Open(Mark, Godot.FileAccess.ModeFlags.Write))
                file?.StoreString("loading");
        else if (Godot.FileAccess.FileExists(Mark))
            DirAccess.RemoveAbsolute(Mark);
    }

    public static void Repair()
    {
        if (!Godot.FileAccess.FileExists(Mark))
            return;
        Loading(false);
        try
        {
            System.IO.Directory.Delete(ProjectSettings.GlobalizePath("user://shader_cache"), true);
            GD.Print("the last battle did not load, so the shader cache is made again");
        }
        catch (System.IO.IOException e)
        {
            GD.Print("shader cache: " + e.Message);
        }
    }

    /// <summary>How much larger the interface can be in this window before the bars at the edges no longer fit.</summary>
    public static float LargestInterface(Window window)
    {
        // the engine fits 1920 x 1080 into the window and adds room on the longer side
        Vector2 size = window.Size;
        Vector2 room = size / MathF.Max(0.01f, MathF.Min(size.X / 1920, size.Y / 1080));
        return Math.Clamp(MathF.Min(room.X / Hud.Narrowest, room.Y / Hud.Lowest), 1, 1.5f);
    }

    /// <summary>Creates the sound channels on first use and sets their volumes.</summary>
    public static void Sound()
    {
        var s = Settings.Now;
        Channel("Effects", s.Effects);
        Channel("Interface", s.Effects);
        Channel("Music", s.Music);
        Channel("Voice", s.Voice);
        Channel("Radio", s.Voice * 0.7f);
        Volume(0, Settings.Silent ? 0 : s.Master);
        // whatever happens at the same time, the loudspeakers never distort
        if (AudioServer.GetBusEffectCount(0) == 0)
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1 });

        static void Channel(string name, float volume)
        {
            int i = AudioServer.GetBusIndex(name);
            if (i < 0)
            {
                i = AudioServer.BusCount;
                AudioServer.AddBus(i);
                AudioServer.SetBusName(i, name);
                AudioServer.SetBusSend(i, "Master");
                // the troops speak through a small loudspeaker
                if (name == "Radio")
                {
                    AudioServer.AddBusEffect(i, new AudioEffectHighPassFilter { CutoffHz = 520 });
                    AudioServer.AddBusEffect(i, new AudioEffectLowPassFilter { CutoffHz = 3100 });
                    AudioServer.AddBusEffect(
                        i,
                        new AudioEffectDistortion
                        {
                            Mode = AudioEffectDistortion.ModeEnum.Overdrive,
                            Drive = 0.18f,
                            PostGain = -2,
                        }
                    );
                }
                // many explosions at once are pressed together a little
                if (name == "Effects")
                    AudioServer.AddBusEffect(
                        i,
                        new AudioEffectCompressor
                        {
                            // the first instant of a bang gets through, that is what makes it hit hard
                            // (the engine counts every decibel above the threshold twice, so 1.4 means about 2.5 : 1)
                            Threshold = -13,
                            Ratio = 1.4f,
                            AttackUs = 9000,
                            ReleaseMs = 220,
                            Gain = 3,
                        }
                    );
            }
            Volume(i, volume);
        }
        static void Volume(int bus, float volume)
        {
            AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(MathF.Max(volume, 0.0001f)));
            AudioServer.SetBusMute(bus, volume <= 0.001f);
        }
    }

    // ----- renderer -------------------------------------------------------------------

    public static bool LightRunning => RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";

    /// <summary>
    /// The light renderer for weak computers can only be chosen when the program starts. When the chosen
    /// level needs the other one, the game starts itself again once. The choice is also noted
    /// next to the program, so the next start is right at once.
    /// </summary>
    /// <returns>True when the program is about to restart.</returns>
    public static bool SwitchRenderer(SceneTree tree)
    {
        bool light = Settings.Now.Quality.Light;
        Remember(light);
        if (light == LightRunning || Settings.Hidden || Boot.Args.ContainsKey("restarted") || OS.HasFeature("editor"))
            return false;
        string[] quiet = Settings.Silent ? ["--audio-driver", "Dummy", "--accessibility", "disabled"] : [];
        OS.SetRestartOnExit(
            true,
            [.. quiet, "--rendering-method", light ? "gl_compatibility" : "forward_plus", "--", .. OS.GetCmdlineUserArgs(), "restarted=1"]
        );
        tree.Quit();
        return true;
    }

    private static void Remember(bool light)
    {
        if (Settings.Hidden || OS.HasFeature("editor"))
            return;
        string file = Path.Combine(OS.GetExecutablePath().GetBaseDir(), "override.cfg");
        try
        {
            if (light)
                File.WriteAllText(
                    file,
                    "; Written by the game: light renderer for this computer.\n[rendering]\nrenderer/rendering_method=\"gl_compatibility\"\n"
                );
            else if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception)
        { /* folder is write protected: the restart above does the job */
        }
    }
}
