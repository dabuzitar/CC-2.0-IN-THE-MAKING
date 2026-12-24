using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.App;

/// <summary>
/// Compares the data with the folders: does every model, sound, explosion, flag and photograph exist?
/// Run it after changing files: python pipeline/make.py check
/// </summary>
public static class ContentCheck
{
    public static void Print()
    {
        var data = Content.LoadData();
        var missing = Missing(data).ToList();
        foreach (string p in data.Problems.Concat(missing))
            GD.Print("PROBLEM " + p);
        var plain = WithoutPhoto(data).ToList();
        if (plain.Count > 0)
            GD.Print($"{plain.Count} without a photograph (a drawing is shown instead): {string.Join(", ", plain)}");
        GD.Print(
            $"content check: {data.Entities.Count} units and buildings, {data.Weapons.Count} weapons, {data.Countries.Count} countries, {data.Problems.Count + missing.Count} problems"
        );
    }

    private static IEnumerable<string> Missing(GameData data)
    {
        foreach (var e in data.Entities.Values.Where(e => e.Role != Role.Bridge)) // bridges are part of the landscape
            if (!ModelLibrary.Exists(e.Model) && !ModelLibrary.Exists(e.Model + "_western"))
                yield return $"{e.Id}: no file models/{e.Model}.glb";

        var flights = Content.Entries<FlightDef>("flights").ToDictionary(f => f.Id);
        var effects = Content.Entries<EffectDef>("effects").Select(e => e.Id).ToHashSet();
        foreach (var f in flights.Values)
        {
            if (f.Model != "" && !ModelLibrary.Exists(f.Model))
                yield return $"flight {f.Id}: no file models/{f.Model}.glb";
            if (f.Start != "" && !effects.Contains(f.Start))
                yield return $"flight {f.Id}: no effect '{f.Start}'";
        }
        foreach (var w in data.Weapons.Values)
        {
            if (w.Flight != "" && !flights.ContainsKey(w.Flight))
                yield return $"weapon {w.Id}: no flight '{w.Flight}'";
            if (w.Effect != "" && w.Effect != "nuke" && !effects.Contains(w.Effect))
                yield return $"weapon {w.Id}: no effect '{w.Effect}'";
            if (w.Sound != "" && !HasSound(w.Sound))
                yield return $"weapon {w.Id}: no file sounds/{w.Sound}.wav";
        }
        foreach (var c in data.Countries.Values)
        {
            if (Content.FindAny("flags/" + c.Id, ".png", ".webp", ".jpg") == null)
                yield return $"{c.Id}: no file flags/{c.Id}.png";
            string face = $"portraits/leader_{c.Leader.Face:00}";
            if (Content.FindAny(face, ".png", ".webp", ".jpg") == null)
                yield return $"{c.Id}: no file {face}.png";
        }
    }

    private static IEnumerable<string> WithoutPhoto(GameData data)
    {
        bool Has(string id) => Content.FindAny("photos/" + id, ".jpg", ".png", ".webp") != null;
        var shown = data.Entities.Values.Where(e => e.Cost > 0).Select(e => e.Id).Concat(data.Strikes.Keys).Where(id => !Has(id));
        var research = data.Upgrades.Values.Where(u => !Has(u.Id) && !(u.Photo != "" && Has(u.Photo)) && !u.Unlocks.Any(Has)).Select(u => u.Id);
        return shown.Concat(research).Concat(data.Operations.Values.Where(o => !Has(o.Id) && !Has(Ui.Catalogue.KindOf(o))).Select(o => o.Id)).Distinct();
    }

    private static bool HasSound(string name) => new[] { name, name + "_1" }.Any(n => Content.FindAny("sounds/" + n, ".wav", ".ogg", ".mp3") != null);
}
