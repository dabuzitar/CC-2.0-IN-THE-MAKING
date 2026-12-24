using System;
using System.Collections.Generic;
using System.Linq;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>Turns figures from the data into short, plain sentences.</summary>
public static class Explain
{
    /// <summary>Megawatts for one point of electricity in the data.</summary>
    public const int Megawatts = 10;

    private static string Of(ArmorClass a) =>
        a switch
        {
            ArmorClass.Infantry => "soldiers",
            ArmorClass.Light => "light vehicles",
            ArmorClass.Heavy => "tanks",
            ArmorClass.Air => "aircraft",
            ArmorClass.Ship => "ships",
            ArmorClass.Structure => "buildings",
            _ => "bunkers",
        };

    private static string Of(DamageType d) =>
        d switch
        {
            DamageType.Bullet => "machine guns",
            DamageType.Shell => "tank guns",
            DamageType.Blast => "artillery",
            DamageType.AntiTank => "anti-tank missiles",
            DamageType.AntiAir => "air defence",
            DamageType.Bomb => "bombs",
            DamageType.Fire => "fire",
            DamageType.Nuclear => "nuclear weapons",
            _ => "radiation",
        };

    /// <summary>"Good against tanks and light vehicles", or empty for things without weapons.</summary>
    public static string Strong(GameData data, EntityDef d)
    {
        var good = new Dictionary<ArmorClass, float>();
        foreach (
            var weapon in d
                .Weapons.Select(m => data.Weapons[m.Weapon])
                .Concat(d.Strikes.Where(id => id is "precision" or "iron" or "sea").Select(id => data.Weapons[data.Strikes[id].Weapon]))
        )
        {
            if (weapon.Intercepts.Length > 0)
                return weapon.HitsAir ? "Shoots down missiles and aircraft" : "Shoots down missiles";
            if (weapon.Destroys.Contains(ArmorClass.Heavy))
                return "One missile destroys one tank";
            foreach (var (armor, factor) in data.Rules.DamageTable[weapon.Damage])
            {
                bool hits =
                    armor == ArmorClass.Air ? weapon.HitsAir
                    : armor == ArmorClass.Ship ? weapon.HitsSea || weapon.HitsUnderwater
                    : weapon.HitsGround;
                if (hits && factor >= 0.8f)
                    good[armor] = MathF.Max(good.GetValueOrDefault(armor), factor);
            }
        }
        if (good.Count == 0)
            return "";
        if (good.Count >= 6)
            return "Good against everything";
        return "Good against " + Join(good.OrderByDescending(g => g.Value).Take(3).Select(g => Of(g.Key)));
    }

    /// <summary>"Weak against bombs and anti-tank missiles".</summary>
    public static string Weak(GameData data, EntityDef d)
    {
        var bad = data
            .Rules.DamageTable.Where(t => t.Key is not (DamageType.Nuclear or DamageType.Radiation))
            .Select(t => (t.Key, Factor: t.Value.GetValueOrDefault(d.Armor)))
            .Where(t => d.IsAir ? t.Key is DamageType.AntiAir or DamageType.AntiTank : t.Key != DamageType.AntiAir)
            .OrderByDescending(t => t.Factor)
            .Take(2)
            .Select(t => Of(t.Key));
        return "Weak against " + Join(bad);
    }

    private static string Join(IEnumerable<string> parts)
    {
        var p = parts.ToList();
        return p.Count switch
        {
            0 => "",
            1 => p[0],
            _ => string.Join(", ", p.Take(p.Count - 1)) + " and " + p[^1],
        };
    }

    public static string Electricity(EntityDef d) =>
        d.Power > 0 ? $"produces {d.Power * Megawatts} MW"
        : d.Power < 0 ? $"uses {-d.Power * Megawatts} MW"
        : "";
}
