using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>Smoke behind a rocket engine.</summary>
public sealed class FlightSmoke
{
    public float Width { get; set; } = 0.5f;
    public float Life { get; set; } = 1.5f;
    public float Every { get; set; } = 3;
    public string Color { get; set; } = "#dddddd";
    public float Alpha { get; set; } = 0.5f;
}

/// <summary>How a weapon looks on its way to the target. Mirrors game/data/flights/flights.json.</summary>
public sealed class FlightDef
{
    public string Id { get; set; } = "";
    public string Model { get; set; } = "";
    public float Size { get; set; } = 1.5f;
    /// <summary>Length of the engine flame in metres.</summary>
    public float Flame { get; set; }
    public string Color { get; set; } = "#ffc07a";
    /// <summary>Seconds until the engine stops; 0 = never.</summary>
    public float Burn { get; set; }
    /// <summary>Share of the way without engine, in the middle of the flight of a ballistic missile.</summary>
    public float Coast { get; set; }
    public string Start { get; set; } = "";
    public bool Tumble { get; set; }
    public FlightSmoke? Smoke { get; set; }

    internal Color Fire, Trail;
}

/// <summary>Finds the look of every weapon in flight.</summary>
public static class Flights
{
    private static Dictionary<string, FlightDef>? _all;

    private static Dictionary<string, FlightDef> All
    {
        get
        {
            if (_all != null) return _all;
            _all = [];
            foreach (string root in new[] { Path.Combine(Content.Home, "data/flights"), Path.Combine(Content.Home, "custom/data/flights") })
                if (Directory.Exists(root))
                    foreach (string file in Directory.GetFiles(root, "*.json").Order())
                        try
                        {
                            foreach (var f in JsonSerializer.Deserialize<FlightDef[]>(File.ReadAllText(file), GameData.Json) ?? [])
                            {
                                f.Fire = new Color(f.Color);
                                if (f.Smoke != null) f.Trail = new Color(f.Smoke.Color);
                                _all[f.Id] = f;
                            }
                        }
                        catch (Exception e) { GD.PushError($"{file}: {e.Message}"); }
            return _all;
        }
    }

    /// <summary>The flight named by the weapon, or the usual one for this kind of projectile.</summary>
    public static FlightDef? Of(WeaponDef d)
    {
        if (All.TryGetValue(d.Flight, out var f)) return f;
        string usual = d.Projectile switch
        {
            ProjectileKind.Artillery => "shell", ProjectileKind.Rocket => "rocket", ProjectileKind.Bomb => "bomb", ProjectileKind.Cruise => "cruise", ProjectileKind.Torpedo => "torpedo", ProjectileKind.Ballistic => "ballistic",
            ProjectileKind.Interceptor => "interceptor", ProjectileKind.Glider => "glider", ProjectileKind.Rod => "rod", ProjectileKind.Missile => d.HitsAir && !d.HitsGround ? "sam_short" : "laser_missile", _ => ""
        };
        return All.GetValueOrDefault(usual);
    }

    /// <summary>The picture of a weapon in the interface uses the same model.</summary>
    public static string ModelOf(WeaponDef d) => Of(d)?.Model ?? "";

    /// <summary>Weapons that name a flight that does not exist, for the data check.</summary>
    public static IEnumerable<string> Missing(GameData data) => data.Weapons.Values.Where(w => w.Flight != "" && !All.ContainsKey(w.Flight)).Select(w => $"weapon {w.Id}: no flight '{w.Flight}'");
}
