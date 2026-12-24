using System;
using Godot;
using Meridian.App;

namespace Meridian.Ui;

/// <summary>Graphics, sound and control settings. Used in the main menu and during a match.</summary>
public partial class OptionsPanel : ColorRect
{
    public void Setup(Action close)
    {
        Color = new Color(0, 0, 0, 0.6f);
        MouseFilter = MouseFilterEnum.Stop;
        Theme = Look.Theme();
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = Look.Panel(Look.Back, null, 26, 6);
        center.AddChild(panel);
        var body = Look.Column(14);
        panel.AddChild(body);
        body.AddChild(Look.Label("OPTIONS", 32, Look.Accent, true, HorizontalAlignment.Center));
        var columns = Look.Row(44);
        body.AddChild(columns);
        var s = Settings.Now;

        var graphics = Look.Column(8);
        columns.AddChild(graphics);
        graphics.AddChild(Look.Label("GRAPHICS", 15, Look.Accent, true));
        var level = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(330, 0) };
        level.AddItem($"Automatic ({Quality.Of(s.AutoLevel > 0 ? s.AutoLevel : 3).Name})");
        foreach (var q in Quality.Levels)
            level.AddItem($"{q.Name} - {q.Description}");
        level.Selected = s.Level;
        var note = Look.Paragraph(Hardware.Summary(), 13, 330, Look.Dim);
        level.ItemSelected += i =>
        {
            bool light = s.Quality.Light;
            s.Level = (int)i;
            Changed();
            if (s.Quality.Light != light)
                note.Text = "This change needs a restart of the game.";
            else
                note.Text = "Details of the landscape change with the next battle.";
        };
        graphics.AddChild(level);
        graphics.AddChild(note);
        Check(graphics, "Full screen", s.Fullscreen, v => s.Fullscreen = v);
        Check(graphics, "No picture tearing (V-Sync)", s.VSync, v => s.VSync = v);
        Check(graphics, "Lower details when the game gets slow", s.AdaptDetail, v => s.AdaptDetail = v);
        Check(graphics, "Show frame rate", s.ShowFrameRate, v => s.ShowFrameRate = v);
        Slide(graphics, "Camera shake", s.ScreenShake, 0, 1.5f, v => s.ScreenShake = v);
        if (GetViewport() is Window window)
            Slide(graphics, "Size of the interface", s.InterfaceScale, 0.8f, Launcher.LargestInterface(window), v => s.InterfaceScale = v);

        var other = Look.Column(8);
        columns.AddChild(other);
        other.AddChild(Look.Label("SOUND", 15, Look.Accent, true));
        Slide(other, "Everything", s.Master, 0, 1, v => s.Master = v);
        Slide(other, "Effects", s.Effects, 0, 1, v => s.Effects = v);
        Slide(other, "Music", s.Music, 0, 1, v => s.Music = v);
        Slide(other, "Voices", s.Voice, 0, 1, v => s.Voice = v);
        other.AddChild(Look.Label("CONTROLS", 15, Look.Accent, true));
        Check(other, "Scroll at the edge of the screen", s.EdgeScroll, v => s.EdgeScroll = v);
        var mouse = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(360, 0) };
        mouse.AddItem("Mouse: right selects and moves, left attacks");
        mouse.AddItem("Mouse: left does everything, right lets go");
        mouse.AddItem("Mouse: left selects, right gives orders");
        mouse.Selected = (int)s.Mouse;
        mouse.ItemSelected += i =>
        {
            s.Mouse = (MouseScheme)(int)i;
            Changed();
        };
        other.AddChild(mouse);
        Check(other, "Television interviews", s.Broadcasts, v => s.Broadcasts = v);
        Check(other, "Live pictures of strikes (from graphics level Medium)", s.LivePictures, v => s.LivePictures = v);
        Check(other, "Show tips", s.Tips, v => s.Tips = v);
        Slide(other, "Scroll speed", s.ScrollSpeed, 0.4f, 2, v => s.ScrollSpeed = v);
        body.AddChild(
            Look.Button(
                "Done",
                () =>
                {
                    s.Save();
                    close();
                },
                20,
                Look.Accent
            )
        );
    }

    private void Changed()
    {
        Launcher.ApplyAll(GetViewport());
        Settings.Now.Save();
    }

    private void Check(Container to, string text, bool on, Action<bool> set)
    {
        var c = new CheckBox
        {
            Text = text,
            ButtonPressed = on,
            FocusMode = FocusModeEnum.None,
        };
        c.Toggled += v =>
        {
            set(v);
            Changed();
        };
        to.AddChild(c);
    }

    private void Slide(Container to, string text, float value, float min, float max, Action<float> set)
    {
        var row = Look.Row(10);
        var name = Look.Label(text, 15);
        name.CustomMinimumSize = new Vector2(170, 0);
        row.AddChild(name);
        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = 0.01,
            Value = value,
            CustomMinimumSize = new Vector2(180, 22),
            FocusMode = FocusModeEnum.None,
        };
        slider.ValueChanged += v =>
        {
            set((float)v);
            Launcher.ApplyAll(GetViewport());
        };
        slider.DragEnded += _ => Settings.Now.Save();
        row.AddChild(slider);
        to.AddChild(row);
    }
}
