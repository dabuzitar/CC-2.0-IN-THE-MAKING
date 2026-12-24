using System;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>Colours, fonts and building blocks of every screen. Change the look of the whole interface here.</summary>
public static class Look
{
    public static readonly Color Back = new(0.030f, 0.048f, 0.066f, 0.94f),
        Raised = new(0.082f, 0.120f, 0.155f, 1),
        Edge = new(0.19f, 0.28f, 0.35f),
        Text = new(0.89f, 0.93f, 0.95f),
        Dim = new(0.56f, 0.65f, 0.71f),
        Accent = new(1f, 0.71f, 0.28f),
        Good = new(0.46f, 0.88f, 0.56f),
        Bad = new(1f, 0.44f, 0.35f),
        Warn = new(1f, 0.81f, 0.35f);

    // the fonts come from the player's own Windows and are not shipped with the game
    public static readonly Font Font = Make(400),
        Bold = Make(700);

    private static SystemFont Make(int weight) =>
        new()
        {
            FontNames = ["Bahnschrift", "Segoe UI", "Arial"],
            FontWeight = weight,
            GenerateMipmaps = true,
        };

    public static Color Of(Section s) =>
        s switch
        {
            Section.Offence => new Color("#ff9550"),
            Section.Defence => new Color("#62b4ff"),
            Section.Economy => new Color("#ffd257"),
            Section.Intelligence => new Color("#5fe3cf"),
            _ => new Color("#bb9bff"),
        };

    public static string NameOf(Section s) =>
        s switch
        {
            Section.Offence => "Offensive",
            Section.Defence => "Defensive",
            Section.Economy => "Economy",
            Section.Intelligence => "Intelligence",
            _ => "Satellites",
        };

    public static Texture2D? Icon(string name) => Content.Texture("icons/" + name);

    public static Texture2D? Flag(string country) => Content.Texture("flags/" + country);

    /// <summary>
    /// The real photograph of a unit, building, weapon or project from the folder "photos". Countries with eastern equipment
    /// use "name.east.jpg" where it exists. Without a photograph the drawn picture is shown.
    /// </summary>
    public static Texture2D? Photo(string id, CountryDef? country = null) =>
        (country?.Style is "eastern" or "oriental" ? Content.Photo(id + ".east") : null) ?? Content.Photo(id) ?? Icon(id) ?? Icon("glyph_" + id);

    /// <summary>A photograph in a thin frame.</summary>
    public static PanelContainer Framed(Texture2D? photo, float w, float h, Color edge)
    {
        var box = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.02f, 0.03f, 0.04f),
            BorderColor = edge,
            ContentMarginLeft = 2,
            ContentMarginRight = 2,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
        };
        style.SetBorderWidthAll(2);
        box.AddThemeStyleboxOverride("panel", style);
        var picture = Picture(photo, w, h, true);
        picture.ClipContents = true;
        box.AddChild(picture);
        return box;
    }

    public static StyleBoxFlat Box(Color fill, Color? edge = null, int width = 1, int radius = 3, int pad = 8)
    {
        var b = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = edge ?? Edge,
            ContentMarginLeft = pad,
            ContentMarginRight = pad,
            ContentMarginTop = pad * 0.6f,
            ContentMarginBottom = pad * 0.6f,
        };
        b.SetBorderWidthAll(edge == null && width == 1 ? 0 : width);
        b.SetCornerRadiusAll(radius);
        return b;
    }

    public static Label Label(string text, int size = 16, Color? color = null, bool bold = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Text);
        if (bold)
            l.AddThemeFontOverride("font", Bold);
        return l;
    }

    public static Label Paragraph(string text, int size, float width, Color? color = null)
    {
        var l = Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        l.VerticalAlignment = VerticalAlignment.Top;
        return l;
    }

    public static Button Button(string text, Action click, int size = 17, Color? accent = null, float width = 0)
    {
        var b = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(width, size * 2.1f),
        };
        b.AddThemeFontSizeOverride("font_size", size);
        if (accent is { } c)
        {
            b.AddThemeStyleboxOverride("normal", Box(c.Darkened(0.55f), c, 2, 4, 14));
            b.AddThemeStyleboxOverride("hover", Box(c.Darkened(0.35f), c.Lightened(0.25f), 2, 4, 14));
            b.AddThemeStyleboxOverride("pressed", Box(c.Darkened(0.15f), Colors.White, 2, 4, 14));
            b.AddThemeFontOverride("font", Bold);
        }
        b.Pressed += () =>
        {
            Sounds?.Invoke("click");
            click();
        };
        return b;
    }

    /// <summary>Set by the running screen; plays a short interface sound.</summary>
    public static Action<string>? Sounds;

    public static TextureRect Picture(Texture2D? texture, float w, float h, bool cover = false) =>
        new()
        {
            Texture = texture,
            CustomMinimumSize = new Vector2(w, h),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = cover ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

    public static PanelContainer Panel(Color? fill = null, Color? edge = null, int pad = 10, int radius = 4)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", Box(fill ?? Back, edge ?? Edge, 1, radius, pad) is var b && Outline(b) ? b : b);
        return p;
    }

    private static bool Outline(StyleBoxFlat b)
    {
        b.SetBorderWidthAll(1);
        b.ShadowColor = new Color(0, 0, 0, 0.35f);
        b.ShadowSize = 6;
        return true;
    }

    /// <summary>A screen that needs this much room is drawn smaller where a window (or a larger interface) leaves less.</summary>
    public static void FitInto(Control screen, float width, float height)
    {
        Fit();
        screen.GetViewport().SizeChanged += Fit;
        screen.TreeExiting += () => screen.GetViewport().SizeChanged -= Fit;

        void Fit()
        {
            Vector2 room = screen.GetViewportRect().Size;
            float k = MathF.Min(1, MathF.Min(room.X / width, room.Y / height));
            screen.Scale = new Vector2(k, k);
            Vector2 more = room / k - room;
            (screen.OffsetRight, screen.OffsetBottom) = (more.X, more.Y);
        }
    }

    public static VBoxContainer Column(int gap = 6)
    {
        var c = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.AddThemeConstantOverride("separation", gap);
        return c;
    }

    public static HBoxContainer Row(int gap = 6)
    {
        var c = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        c.AddThemeConstantOverride("separation", gap);
        return c;
    }

    public static T With<T>(this T parent, params Node[] children)
        where T : Node
    {
        foreach (var c in children)
            parent.AddChild(c);
        return parent;
    }

    public static T Grow<T>(this T c, bool across = true, bool down = false)
        where T : Control
    {
        if (across)
            c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (down)
            c.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return c;
    }

    public static void Empty(this Node n)
    {
        foreach (var c in n.GetChildren())
        {
            n.RemoveChild(c);
            c.QueueFree();
        }
    }

    public static string Money(float v) => "$" + ((int)v).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    public static string Clock(float seconds)
    {
        int s = Math.Max(0, (int)MathF.Ceiling(seconds));
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    private static Theme? _theme;

    /// <summary>Standard look for buttons, sliders, lists and so on.</summary>
    public static Theme Theme()
    {
        if (_theme != null)
            return _theme;
        var t = new Theme { DefaultFont = Font, DefaultFontSize = 16 };
        foreach (string type in new[] { "Button", "OptionButton", "MenuButton" })
        {
            t.SetStylebox("normal", type, Box(Raised, Edge, 1, 3, 12) is var n && Outline1(n) ? n : n);
            t.SetStylebox("hover", type, Box(Raised.Lightened(0.09f), Accent, 1, 3, 12) is var h && Outline1(h) ? h : h);
            t.SetStylebox("pressed", type, Box(Accent.Darkened(0.55f), Accent, 1, 3, 12) is var p && Outline1(p) ? p : p);
            t.SetStylebox("disabled", type, Box(new Color(0.07f, 0.09f, 0.11f), new Color(0.13f, 0.17f, 0.2f), 1, 3, 12) is var d && Outline1(d) ? d : d);
            t.SetStylebox("focus", type, new StyleBoxEmpty());
            t.SetColor("font_color", type, Text);
            t.SetColor("font_hover_color", type, Colors.White);
            t.SetColor("font_pressed_color", type, Colors.White);
            t.SetColor("font_disabled_color", type, new Color(0.4f, 0.47f, 0.52f));
        }
        foreach (string type in new[] { "CheckBox", "CheckButton" })
        {
            foreach (string s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
                t.SetStylebox(s, type, new StyleBoxEmpty());
            t.SetColor("font_color", type, Text);
            t.SetColor("font_hover_color", type, Colors.White);
            t.SetColor("font_pressed_color", type, Text);
        }
        t.SetStylebox("panel", "PopupMenu", Box(Back, Edge, 1, 3, 6));
        t.SetStylebox("hover", "PopupMenu", Box(Accent.Darkened(0.5f), null, 1, 2, 4));
        t.SetColor("font_color", "PopupMenu", Text);
        t.SetStylebox("panel", "TooltipPanel", Box(Back, Edge, 1, 3, 8));
        t.SetColor("font_color", "TooltipLabel", Text);
        t.SetStylebox("normal", "LineEdit", Box(new Color(0.02f, 0.03f, 0.045f), Edge, 1, 3, 10) is var le && Outline1(le) ? le : le);
        t.SetStylebox("focus", "LineEdit", Box(new Color(0, 0, 0, 0), Accent, 1, 3, 10) is var lf && Outline1(lf) ? lf : lf);
        t.SetStylebox(
            "slider",
            "HSlider",
            new StyleBoxFlat
            {
                BgColor = new Color(0.02f, 0.03f, 0.045f),
                ContentMarginTop = 3,
                ContentMarginBottom = 3,
            }
        );
        t.SetStylebox(
            "grabber_area",
            "HSlider",
            new StyleBoxFlat
            {
                BgColor = Accent.Darkened(0.2f),
                ContentMarginTop = 3,
                ContentMarginBottom = 3,
            }
        );
        t.SetStylebox(
            "grabber_area_highlight",
            "HSlider",
            new StyleBoxFlat
            {
                BgColor = Accent,
                ContentMarginTop = 3,
                ContentMarginBottom = 3,
            }
        );
        foreach (string bar in new[] { "VScrollBar", "HScrollBar" })
        {
            t.SetStylebox(
                "scroll",
                bar,
                new StyleBoxFlat
                {
                    BgColor = new Color(0, 0, 0, 0.25f),
                    ContentMarginLeft = 4,
                    ContentMarginRight = 4,
                }
            );
            t.SetStylebox("grabber", bar, Box(Edge, null, 1, 3, 4));
            t.SetStylebox("grabber_highlight", bar, Box(Edge.Lightened(0.2f), null, 1, 3, 4));
            t.SetStylebox("grabber_pressed", bar, Box(Accent, null, 1, 3, 4));
        }
        return _theme = t;
    }

    private static bool Outline1(StyleBoxFlat b)
    {
        b.SetBorderWidthAll(1);
        return true;
    }
}
