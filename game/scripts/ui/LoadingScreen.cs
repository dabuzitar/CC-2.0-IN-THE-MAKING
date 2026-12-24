using Godot;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>Who fights whom, where and in which weather, while the battlefield is prepared.</summary>
public partial class LoadingScreen : Control
{
    private static readonly string[] Tips =
    [
        "The country that holds the trade route earns more. If the enemy takes it, your income falls until you win it back.",
        "Aircraft return to their base to rearm. Hit the base and they have nowhere to land.",
        "Radar, spies and drones raise your knowledge of the enemy. More knowledge lets satellites zoom in closer.",
        "Interceptors can stop missiles, but only a few at a time. Send many at once, or destroy the interceptors first.",
        "Civilians live in the cities. Harming them costs world opinion, and low opinion costs trade.",
        "Infantry takes cities and routes. Tanks can hold them, but keep a few soldiers close.",
        "Power plants are the heart of a base. Without electricity radar and missiles fall silent.",
        "Bad weather blinds satellites and shortens the view. A good moment for a ground attack.",
    ];

    public void Setup(GameData data, MatchSettings set)
    {
        Theme = Look.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = new Color(0.02f, 0.03f, 0.045f) });
        ((Control)GetChild(0)).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var all = Look.Column(30);
        center.AddChild(all);
        var place = data.Countries[set.Location];
        all.AddChild(
            Look.Label(
                $"{place.Name.ToUpperInvariant()}  ·  {data.Weathers[set.Weather].Name.ToUpperInvariant()}  ·  {set.Time.ToUpperInvariant()}",
                24,
                Look.Accent,
                true,
                HorizontalAlignment.Center
            )
        );
        var row = Look.Row(60);
        all.AddChild(row);
        for (int i = 0; i < set.Players.Count; i++)
        {
            var c = data.Countries[set.Players[i].Country];
            if (i > 0)
                row.AddChild(Look.Label("VS", 60, Look.Dim, true));
            var side = Look.Column(10);
            var top = Look.Row(0);
            top.AddChild(Look.Picture(Look.Flag(c.Id), 330, 220));
            top.AddChild(Look.Picture(App.Content.Texture($"portraits/leader_{c.Leader.Face:00}"), 220, 220));
            side.AddChild(top);
            side.AddChild(Look.Label(c.Name, 46, i == 0 ? new Color("#63b1ff") : new Color("#ff7a66"), true, HorizontalAlignment.Center));
            side.AddChild(Look.Label($"{c.Leader.Title} {c.Leader.Name}", 18, Look.Dim, false, HorizontalAlignment.Center));
            side.AddChild(
                Look.Label(
                    set.Players[i].Computer ? "Computer, " + data.Difficulties[set.Players[i].Difficulty].Name.ToLowerInvariant() : "You",
                    18,
                    null,
                    true,
                    HorizontalAlignment.Center
                )
            );
            row.AddChild(side);
        }
        var tip = Look.Label(Tips[(int)(GD.Randi() % Tips.Length)], 18, Look.Text, false, HorizontalAlignment.Center);
        all.AddChild(tip);
        all.AddChild(Look.Label("Preparing the battlefield ...", 16, Look.Dim, false, HorizontalAlignment.Center));
    }
}
