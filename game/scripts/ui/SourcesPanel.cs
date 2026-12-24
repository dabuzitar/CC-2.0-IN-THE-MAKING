using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>
/// Shows where every photograph comes from (photos/credits.json) and the licences of the engine.
/// Swap a photograph and add its line to the file, and this screen is up to date.
/// </summary>
public partial class SourcesPanel : ColorRect
{
    private sealed record Source(string Title, string Author, string Licence, string Page);

    public void Setup(GameData data, Action close)
    {
        Color = new Color(0, 0, 0, 0.75f);
        MouseFilter = MouseFilterEnum.Stop;
        Theme = Look.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = Look.Panel(Look.Back, null, 24, 6);
        center.AddChild(panel);
        var body = Look.Column(12);
        panel.AddChild(body);
        body.AddChild(Look.Label("PHOTOS AND SOURCES", 30, Look.Accent, true, HorizontalAlignment.Center));
        body.AddChild(
            Look.Paragraph(
                "Every photograph is in the public domain or released under CC0, so everybody may use it. The photographs show real equipment that comes closest to the units of this game. "
                    + "The names, countries and events in the game are invented. The people and organisations in the photographs have nothing to do with this game and do not endorse it.",
                15,
                1180,
                Look.Dim
            )
        );
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(1200, 640), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var all = Look.Column(14).Grow();
        scroll.AddChild(all);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 12);
        all.AddChild(grid);
        foreach (var (id, s) in Read().OrderBy(p => Name(data, p.Key), StringComparer.OrdinalIgnoreCase))
            grid.AddChild(Line(data, id, s));

        all.AddChild(Look.Label("SURFACES, LEAVES AND MAP", 15, Look.Accent, true));
        all.AddChild(
            Look.Paragraph(
                "Concrete, brick, wood, soil and other surfaces, and the leaves of the plants, are made from photographs by ambientCG.com (CC0). The coastlines of the world map are drawn after Natural Earth (naturalearthdata.com, public domain) and were changed.",
                14,
                1160
            )
        );
        all.AddChild(Look.Label("ENGINE", 15, Look.Accent, true));
        all.AddChild(
            Look.Paragraph("This game is made with the Godot Engine (godotengine.org) and Microsoft .NET (dot.net), both under the MIT licence.", 14, 1160)
        );
        all.AddChild(Look.Paragraph(Engine.GetLicenseText(), 12, 1160, Look.Dim));
        body.AddChild(Look.Button("CLOSE", close, 20, Look.Accent));
    }

    private static Dictionary<string, Source> Read()
    {
        try
        {
            return Content.Find("photos/credits.json") is { } path
                ? JsonSerializer.Deserialize<Dictionary<string, Source>>(
                    File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                ) ?? []
                : [];
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            GD.PushWarning("photos/credits.json: " + e.Message);
            return [];
        }
    }

    private static Control Line(GameData data, string id, Source s)
    {
        var row = Look.Row(12);
        row.AddChild(Look.Framed(Content.Photo(id), 120, 78, Look.Edge));
        var text = Look.Column(1);
        text.AddChild(Look.Label(Name(data, id), 16, null, true));
        text.AddChild(Look.Paragraph(s.Title, 13, 430));
        text.AddChild(Look.Paragraph(s.Author + "  ·  " + s.Licence, 13, 430, Look.Dim));
        var link = new LinkButton
        {
            Text = "Show the original page",
            Uri = s.Page,
            TooltipText = s.Page,
            FocusMode = FocusModeEnum.None,
        };
        link.AddThemeFontSizeOverride("font_size", 13);
        link.AddThemeColorOverride("font_color", Look.Accent);
        text.AddChild(link);
        row.AddChild(text);
        return row;
    }

    /// <summary>The name in the game of the thing a photograph stands for.</summary>
    private static string Name(GameData data, string id)
    {
        bool east = id.EndsWith(".east");
        string key = east ? id[..^5] : id;
        string name =
            data.Entities.TryGetValue(key, out var e) ? e.Name
            : data.Strikes.TryGetValue(key, out var s) ? s.Name
            : data.Operations.TryGetValue(key, out var o) ? o.Name
            : data.Upgrades.TryGetValue(key, out var u) ? u.Name
            : key.StartsWith("op_") ? "Operation: " + key[3..]
            : key;
        return east ? name + " (eastern countries)" : name;
    }
}
