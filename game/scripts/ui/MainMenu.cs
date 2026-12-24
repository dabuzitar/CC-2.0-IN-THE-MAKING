using Godot;
using Meridian.App;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>Title screen with the turning planet.</summary>
public partial class MainMenu : Node
{
    public void Setup(Game game)
    {
        var globe = new GlobeView { Shift = new Vector2(0.20f, 0) };
        AddChild(globe);
        globe.Far(2.75f);
        Look.Sounds = game.Click;
        var ui = new Control { Theme = Look.Theme(), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(ui);
        ui.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade = new TextureRect
        {
            Texture = new GradientTexture2D
            {
                Gradient = new Gradient { Colors = [new Color(0.01f, 0.02f, 0.03f, 0.92f), new Color(0.01f, 0.02f, 0.03f, 0)], Offsets = [0, 1] },
                Width = 64,
                Height = 4,
            },
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        ui.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        shade.OffsetRight = 980;
        var column = Look.Column(14);
        ui.AddChild(column);
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterLeft);
        column.OffsetLeft = 130;
        column.OffsetTop = -290;
        column.OffsetRight = 650;
        var title = Look.Label("IRON MERIDIAN", 78, Colors.White, true);
        title.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        title.AddThemeConstantOverride("shadow_offset_y", 4);
        column.AddChild(title);
        column.AddChild(Look.Label("197 COUNTRIES.  ONE WORLD MAP.  YOUR COMMAND.", 19, Look.Accent, true));
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 34) });
        column.AddChild(Look.Button("SKIRMISH", game.Skirmish, 30, Look.Accent, 420));
        column.AddChild(
            Look.Button(
                "OPTIONS",
                () =>
                {
                    var o = new OptionsPanel();
                    ui.AddChild(o);
                    o.Setup(() => o.QueueFree());
                },
                22,
                null,
                420
            )
        );
        column.AddChild(
            Look.Button(
                "PHOTOS AND SOURCES",
                () =>
                {
                    var p = new SourcesPanel();
                    ui.AddChild(p);
                    p.Setup(game.Data, () => p.QueueFree());
                },
                22,
                null,
                420
            )
        );
        column.AddChild(Look.Button("QUIT", () => GetTree().Quit(), 22, null, 420));
        var note = Look.Label("All countries, leaders, flags and names in this game are invented.", 14, Look.Dim);
        ui.AddChild(note);
        note.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        note.OffsetLeft = 130;
        note.OffsetTop = -54;
        var version = Look.Label(
            "Version " + ProjectSettings.GetSetting("application/config/version").AsString() + "   ·   Graphics: " + Settings.Now.Quality.Name,
            14,
            Look.Dim,
            false,
            HorizontalAlignment.Right
        );
        ui.AddChild(version);
        version.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        version.OffsetLeft = -500;
        version.OffsetRight = -40;
        version.OffsetTop = -54;
    }
}

/// <summary>Shown once on every computer while the game finds the best graphics level.</summary>
public partial class FirstStart : Control
{
    public async System.Threading.Tasks.Task Run(Meridian.Sim.GameData data)
    {
        Theme = Look.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var column = Look.Column(12);
        center.AddChild(column);
        column.AddChild(Look.Label("IRON MERIDIAN", 54, Colors.White, true, HorizontalAlignment.Center));
        column.AddChild(
            Look.Label(
                "Finding the best graphics settings for this computer. This takes a few seconds and happens only once.",
                18,
                Look.Dim,
                false,
                HorizontalAlignment.Center
            )
        );
        column.AddChild(Look.Label(Hardware.Summary(), 16, Look.Accent, false, HorizontalAlignment.Center));
        var result = Look.Label(" ", 24, Look.Good, true, HorizontalAlignment.Center);
        column.AddChild(result);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var (level, ms) = await Hardware.Measure(this, data, GetWindow().Size);
        Settings.Now.AutoLevel = level;
        Settings.Now.Computer = Hardware.Fingerprint;
        // small laptop screens: slightly larger letters
        if (GetWindow().Size.Y < 900 && Settings.Now.InterfaceScale == 1)
            Settings.Now.InterfaceScale = 1.1f;
        Settings.Now.Save();
        GD.Print($"graphics level {level} ({ms:0.0} ms), {Hardware.Summary()}");
        result.Text = "Graphics: " + Quality.Of(level).Name;
        await ToSignal(GetTree().CreateTimer(1.3), SceneTreeTimer.SignalName.Timeout);
    }
}
