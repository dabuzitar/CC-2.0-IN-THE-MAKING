using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>Creates the few materials the battle uses and keeps their shared settings in step.</summary>
public sealed class Materials
{
    private readonly List<ShaderMaterial> _all = [];
    private readonly Dictionary<string, Variant> _shared = [];
    private readonly string _defines;

    /// <summary>Aircraft wear a grey version of the national camouflage.</summary>
    public readonly ShaderMaterial Model,
        Building,
        Site,
        Aircraft,
        Leaves;

    /// <summary>Photographed surfaces of buildings, in the order that the shader "model" expects.</summary>
    private static readonly string[] Surfaces =
    [
        "cast",
        "worn",
        "board",
        "asphalt",
        "sheet",
        "brick",
        "plaster",
        "gravel",
        "turf",
        "soil",
        "cloth",
        "planks",
        "tiles",
        "shingles",
    ];

    /// <param name="simple">Leaves out fine detail so that weak computers stay fluent.</param>
    public Materials(bool simple)
    {
        _defines = simple ? "#define SIMPLE\n" : "";
        Model = Make("model");
        Building = Make("model", "#define CLIP\n#define WALLS\n");
        Aircraft = Make("model", "#define AIRCRAFT\n");
        Site = Building;
        Building = Make("model", "#define WALLS\n");
        Leaves = Make("leaves");
        foreach (var m in new[] { Model, Building, Site, Aircraft })
        {
            m.SetShaderParameter("camo_tex", Content.Texture("textures/camo")!);
            m.SetShaderParameter("noise_tex", Content.Texture("textures/noise")!);
        }
        if (!simple)
        {
            var (color, normal) = (Content.Layers("textures/surface/", Surfaces, ""), Content.Layers("textures/surface/", Surfaces, "_n"));
            foreach (var m in new[] { Building, Site })
            {
                m.SetShaderParameter("surface_tex", color);
                m.SetShaderParameter("surface_nrm", normal);
            }
        }
        Leaves.SetShaderParameter("leaf_tex", Content.Texture("textures/leaves")!);
        Share("cloud_map", Content.Texture("textures/noise")!);
    }

    /// <summary>A material from game/shaders. The word //DEFINES in the file is replaced by the switches.</summary>
    public ShaderMaterial Make(string shader, string defines = "")
    {
        var source = GD.Load<Shader>($"res://shaders/{shader}.gdshader");
        var copy = new Shader { Code = source.Code.Replace("//DEFINES", _defines + defines) };
        var m = new ShaderMaterial { Shader = copy };
        foreach (var (k, v) in _shared)
            m.SetShaderParameter(k, v);
        _all.Add(m);
        return m;
    }

    /// <summary>Sets a value from shared.gdshaderinc in every material.</summary>
    public void Share(string name, Variant value)
    {
        _shared[name] = value;
        foreach (var m in _all)
            m.SetShaderParameter(name, value);
    }

    // ----- armies ---------------------------------------------------------

    private static readonly Dictionary<string, string[]> Camouflage = new()
    {
        ["temperate"] = ["#5d6540", "#3c4429", "#7d7a55"],
        ["mediterranean"] = ["#85805a", "#5b6040", "#a59a72"],
        ["desert"] = ["#bba278", "#94794f", "#d3c19a"],
        ["tropical"] = ["#465a34", "#2a3a22", "#6a6c40"],
        ["savanna"] = ["#9c8a5c", "#6d6540", "#bfa978"],
        ["steppe"] = ["#7f7a56", "#565438", "#a39b72"],
        ["mountain"] = ["#6a7062", "#434a40", "#8e9384"],
        ["arctic"] = ["#b9c0c4", "#7d878e", "#e2e7ea"],
        ["islands"] = ["#62747a", "#3d4d55", "#8b9b9d"],
    };

    public static Color[] CamouflageOf(CountryDef c)
    {
        var set = Camouflage.GetValueOrDefault(c.Biome) ?? Camouflage["temperate"];
        var own = Color.FromHtml(c.Color);
        // a breath of the national colour keeps neighbours apart
        return [.. set.Select((h, i) => Color.FromHtml(h).Lerp(own, i == 2 ? 0.16f : 0.07f))];
    }

    /// <summary>Paints for every player. Two sides with nearly the same uniform get different brightness.</summary>
    public void SetArmies(IReadOnlyList<Player> players, Func<int, Color> team)
    {
        var teams = new Color[10];
        var a = new Color[10];
        var b = new Color[10];
        var c = new Color[10];
        for (int i = 0; i < 10; i++)
        {
            teams[i] = i < players.Count ? team(i) : Colors.White;
            var set =
                i < players.Count && !players[i].IsNeutral
                    ? CamouflageOf(players[i].Country)
                    : [Color.FromHtml("#8a8c86"), Color.FromHtml("#74766f"), Color.FromHtml("#a5a69f")];
            for (int k = 0; k < i && i < players.Count; k++)
                if (!players[k].IsNeutral && Distance(CamouflageOf(players[k].Country)[0], set[0]) < 0.12f)
                    set = [.. set.Select(x => x.Darkened(0.28f))];
            (a[i], b[i], c[i]) = (set[0], set[1], set[2]);
        }
        foreach (var m in new[] { Model, Building, Site, Aircraft })
        {
            m.SetShaderParameter("team_color", teams);
            m.SetShaderParameter("camo_a", a);
            m.SetShaderParameter("camo_b", b);
            m.SetShaderParameter("camo_c", c);
        }
    }

    private static float Distance(Color a, Color b) => MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B);
}
