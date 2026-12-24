using System;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>Sun, sky, fog, rain, snow, sand and lightning.</summary>
public partial class SkyView : Node3D
{
    private readonly record struct Light(float Height, float Turn, string Sun, float Power, string Sky, string Horizon, float Ambient, float Night);

    private static Light Of(string time) =>
        time switch
        {
            "dawn" => new(19, 118, "#ffd2a8", 1.6f, "#6a93c4", "#e6cdb8", 0.95f, 0.3f),
            "dusk" => new(18, -112, "#ffb88a", 1.75f, "#6478b4", "#d3aeb0", 1.1f, 0.55f),
            // a night as films show it: blue and dark, but everything can be seen
            "night" => new(48, 40, "#b4c8ff", 1.15f, "#1e3164", "#3d5588", 2.7f, 1),
            _ => new(54, 38, "#fff2dc", 1.75f, "#4f86c4", "#b9d2e6", 1.0f, 0),
        };

    private Materials _paint = null!;
    private WeatherDef _weather = null!;
    private Light _light;
    private MeshInstance3D? _fall;
    private ShaderMaterial? _fallMat;
    private float _exposure = 1.05f,
        _baseSun,
        _baseAmbient,
        _saturation;
    private double _nextBolt = 6,
        _bolt;
    private float _shadowReach;
    private readonly Random _rng = new(7);

    public DirectionalLight3D Sun { get; private set; } = null!;
    public Godot.Environment Env { get; private set; } = null!;
    public string FallKind { get; private set; } = "";

    /// <summary>Colour of the sky halfway up, which lights the shaded side of smoke.</summary>
    public Color Middle { get; private set; }

    /// <summary>Called when lightning strikes, so the thunder can follow.</summary>
    public event Action? Thunder;

    public void Setup(World w, Materials paint, Quality q)
    {
        _paint = paint;
        _weather = w.Weather;
        _light = Of(w.Settings.Time);
        var biome = w.Data.Biomes[w.Location.Biome];
        float gloom = _weather.Id switch
        {
            "overcast" => 0.5f,
            "rain" => 0.6f,
            "storm" => 0.78f,
            "fog" => 0.6f,
            "snow" => 0.45f,
            "blizzard" => 0.7f,
            "sandstorm" => 0.62f,
            _ => 0,
        };
        bool heat = _weather.Id == "heat";
        // the light renderer adds up screen colours instead of real light and needs less of it
        bool light = App.Launcher.LightRunning;

        var sunColor = Color.FromHtml(_light.Sun);
        var skyTop = Color.FromHtml(_light.Sky);
        var horizon = Color.FromHtml(_light.Horizon);
        var haze = _weather.Id == "sandstorm" ? Color.FromHtml("#d08f45") : new Color(0.58f, 0.63f, 0.69f);
        haze = haze.Lerp(Color.FromHtml("#0d1626"), _light.Night * 0.82f);
        skyTop = skyTop.Lerp(haze, gloom * 0.85f);
        horizon = horizon.Lerp(haze, gloom * 0.9f);
        Middle = skyTop.Lerp(horizon, 0.5f);
        var paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
        paper.SetShaderParameter("cloud_map", Content.Texture("textures/noise")!);
        paper.SetShaderParameter("top", skyTop);
        paper.SetShaderParameter("horizon", horizon);
        paper.SetShaderParameter(
            "cloud_light",
            sunColor.Lerp(Colors.White, 0.45f).Lerp(haze.Lightened(0.12f), gloom).Lerp(horizon.Lightened(0.08f), _light.Night * 0.85f)
        );
        paper.SetShaderParameter("cloud_dark", haze.Lerp(skyTop, 0.25f).Darkened(gloom * 0.18f));
        paper.SetShaderParameter("stars", gloom > 0 ? 0 : MathF.Max(0, _light.Night - 0.4f) * 1.5f);
        paper.SetShaderParameter(
            "cover",
            _weather.Id switch
            {
                "clear" => 0.38f,
                "heat" => 0.14f,
                "overcast" or "snow" => 0.92f,
                "sandstorm" or "fog" => 0,
                _ => 1f,
            }
        );

        Sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-_light.Height, _light.Turn, 0),
            LightColor = sunColor.Lerp(haze, gloom * 0.5f),
            LightAngularDistance = 0.6f,
            LightEnergy = _baseSun = _light.Power * (light ? 0.70f : 1) * (1 - gloom * (0.66f - 0.3f * _light.Night)) * (heat ? 1.12f : 1),
            ShadowEnabled = q.ShadowSize > 0,
            ShadowOpacity = 0.92f,
            ShadowBias = 0.06f,
            ShadowNormalBias = 1.6f,
            ShadowBlur = 1.2f,
            DirectionalShadowMaxDistance = q.ShadowDistance,
            DirectionalShadowBlendSplits = q.Level >= 4,
            DirectionalShadowFadeStart = 0.85f,
            DirectionalShadowMode = q.ShadowSplits switch
            {
                1 => DirectionalLight3D.ShadowMode.Orthogonal,
                2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
            },
        };
        AddChild(Sun);
        _shadowReach = q.ShadowSize > 0 ? q.ShadowDistance : 0;
        // a soft light from the other side keeps shaded walls readable
        AddChild(
            new DirectionalLight3D
            {
                RotationDegrees = new Vector3(-32, _light.Turn + 165, 0),
                LightColor = skyTop.Lerp(Colors.White, 0.35f),
                LightEnergy = 0.22f + 0.1f * _light.Night,
                ShadowEnabled = false,
                SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
            }
        );

        Env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky
            {
                SkyMaterial = paper,
                RadianceSize = Sky.RadianceSizeEnum.Size64,
                ProcessMode = Sky.ProcessModeEnum.Quality,
            },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = _baseAmbient = _light.Ambient * (light ? 0.72f : 1) * (1 + gloom * (0.25f + 1.2f * _light.Night)),
            AmbientLightSkyContribution = 0.75f,
            AmbientLightColor = skyTop.Lerp(Colors.White, 0.4f),
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = _exposure = 1.05f * (_weather.Id is "snow" or "blizzard" ? MathF.Min(1, biome.Exposure) : biome.Exposure),
            TonemapWhite = 5.5f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.04f,
            AdjustmentSaturation = _saturation = _weather.Id is "sandstorm" or "fog" or "blizzard" ? 1.08f : 1.14f,
            FogEnabled = true,
            FogLightColor = horizon.Lerp(haze, gloom),
            FogLightEnergy = 0.9f,
            FogSunScatter = 0.08f,
            FogAerialPerspective = 0.3f,
            FogSkyAffect = _weather.Id switch
            {
                "fog" or "blizzard" or "sandstorm" => 0.9f,
                "storm" or "rain" or "snow" => 0.4f,
                _ => 0.08f,
            },
            FogDensity = _weather.Id switch
            {
                "fog" => 0.0017f,
                "blizzard" => 0.0014f,
                "sandstorm" => 0.0013f,
                "storm" => 0.00056f,
                "snow" => 0.0005f,
                "rain" => 0.00056f,
                "heat" => 0.00026f,
                _ => 0.0001f,
            },
            GlowEnabled = q.Glow,
            GlowIntensity = 0.75f,
            GlowStrength = 1.0f,
            GlowBloom = 0.02f,
            GlowHdrThreshold = 1.15f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            SsaoEnabled = q.Ssao,
            SsaoRadius = 2.2f,
            SsaoIntensity = 2.4f,
            SsaoPower = 1.4f,
            SsilEnabled = q.Ssil,
            SsilRadius = 6,
            SsilIntensity = 0.8f,
        };
        Env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen;
        if (q.FogVolume && gloom > 0.3f)
        {
            Env.VolumetricFogEnabled = true;
            Env.VolumetricFogDensity = 0.00032f * (1 - 0.3f * _light.Night);
            Env.VolumetricFogAlbedo = haze.Lightened(0.3f);
            Env.VolumetricFogAmbientInject = 0.25f;
            Env.VolumetricFogLength = 1500;
        }
        AddChild(new WorldEnvironment { Environment = Env });

        paint.Share("night", _light.Night);
        paint.Share("cloud_shadow", _weather.Id is "clear" or "heat" && _light.Night < 1 ? 0.33f : 0);
        paint.Share(
            "wet",
            _weather.Id switch
            {
                "rain" => 0.75f,
                "storm" => 1f,
                "fog" => 0.25f,
                _ => 0f,
            }
        );
        float fresh = _weather.Id switch
        {
            "snow" => 0.72f,
            "blizzard" => 1f,
            _ => 0f,
        };
        paint.Share("snow_cover", fresh);
        paint.Share("snow_on_things", MathF.Max(fresh, biome.Ground[0] == "snow" ? 0.66f : 0));

        FallKind = _weather.Id switch
        {
            "rain" or "storm" => "rain",
            "snow" or "blizzard" => "snow",
            "sandstorm" => "sand",
            _ => "",
        };
        if (FallKind != "")
            MakeFall(q);
        // big thunder clouds or sand also bend the trees
        paint.Share(
            "wind",
            _weather.Id switch
            {
                "storm" or "blizzard" or "sandstorm" => 1.15f,
                "rain" => 0.65f,
                "clear" or "overcast" => 0.4f,
                _ => 0.25f,
            }
        );
    }

    private void MakeFall(Quality q)
    {
        bool heavy = _weather.Id is "storm" or "blizzard" or "sandstorm";
        int n = (int)((FallKind == "snow" ? 6000 : 5200) * (heavy ? 1.7f : 1) * (0.4f + 0.6f * q.Particles));
        var rng = new Random(3);
        var pos = new Vector3[n * 4];
        var uv = new Vector2[n * 4];
        var idx = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3(rng.NextSingle(), rng.NextSingle(), rng.NextSingle());
            for (int k = 0; k < 4; k++)
            {
                pos[i * 4 + k] = p;
                uv[i * 4 + k] = new Vector2(k is 1 or 2 ? 1 : 0, k >= 2 ? 1 : 0);
            }
            (idx[i * 6], idx[i * 6 + 1], idx[i * 6 + 2], idx[i * 6 + 3], idx[i * 6 + 4], idx[i * 6 + 5]) = (
                i * 4,
                i * 4 + 1,
                i * 4 + 2,
                i * 4,
                i * 4 + 2,
                i * 4 + 3
            );
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pos;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _fallMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/fall.gdshader") };
        var (vel, card, color, wobble, box) = FallKind switch
        {
            "rain" => (
                new Vector3(heavy ? 11 : 4, -52, heavy ? 6 : 2),
                new Vector2(0.035f, 1.5f),
                new Color(0.72f, 0.8f, 0.92f, heavy ? 0.32f : 0.26f),
                0f,
                new Vector3(120, 70, 120)
            ),
            "snow" => (
                new Vector3(heavy ? 17 : 2.2f, heavy ? -8 : -5.5f, heavy ? 7 : 1),
                new Vector2(0.2f, 0.2f),
                new Color(0.95f, 0.97f, 1, 0.85f),
                heavy ? 1.2f : 0.7f,
                new Vector3(120, 60, 120)
            ),
            _ => (new Vector3(38, -2.5f, 12), new Vector2(0.07f, 2.4f), new Color(0.82f, 0.62f, 0.38f, 0.30f), 0f, new Vector3(130, 50, 130)),
        };
        color = color.Lerp(new Color(0.2f, 0.25f, 0.35f, color.A), _light.Night * 0.6f);
        _fallMat.SetShaderParameter("velocity", vel);
        _fallMat.SetShaderParameter("card", card);
        _fallMat.SetShaderParameter("color", color);
        _fallMat.SetShaderParameter("wobble", wobble);
        _fallMat.SetShaderParameter("box", box);
        _fall = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = _fallMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-9000, -400, -9000), new Vector3(26000, 5000, 26000)),
        };
        AddChild(_fall);
    }

    /// <summary>Keeps falling rain around the camera and flashes lightning.</summary>
    public void Update(double delta, Vector3 focus, Vector3 camera)
    {
        float far = camera.DistanceTo(focus);
        // rain falls in front of the eye, not somewhere far below
        _fallMat?.SetShaderParameter("center", camera + (focus - camera).Normalized() * MathF.Min(far * 0.45f, 62));
        // shadows reach as far as the camera looks; from orbit they would only cost time
        if (_shadowReach > 0)
        {
            bool on = far < 1500;
            if (Sun.ShadowEnabled != on)
                Sun.ShadowEnabled = on;
            Sun.DirectionalShadowMaxDistance = Math.Clamp(far * 1.75f + 40, _shadowReach * 0.6f, MathF.Max(_shadowReach * 3.2f, far * 1.35f));
        }
        if (_weather.Id != "storm")
            return;
        if ((_nextBolt -= delta) <= 0)
        {
            _nextBolt = 5 + _rng.NextDouble() * 14;
            _bolt = 0.55;
            Thunder?.Invoke();
        }
        if (_bolt <= 0)
            return;
        _bolt -= delta;
        float flash = _bolt > 0 && (_bolt > 0.42 || _bolt is < 0.3 and > 0.2) ? 1 : 0;
        Sun.LightEnergy = _baseSun + flash * 2.6f;
        Env.AmbientLightEnergy = _baseAmbient + flash * 0.9f;
    }

    /// <summary>Whitens the light for a moment, for example after a nuclear explosion.</summary>
    public void Flash(float amount)
    {
        if (_bolt > 0)
            return;
        Sun.LightEnergy = _baseSun + amount * 4;
        Env.AmbientLightEnergy = _baseAmbient + amount * 2;
        Env.TonemapExposure = _exposure + amount * 0.6f;
    }

    /// <summary>A satellite looks down from above the rain and has no haze between itself and the ground.</summary>
    public void FromOrbit(bool on)
    {
        if (_fall != null)
            _fall.Visible = !on;
        Env.FogEnabled = !on;
        Env.AdjustmentSaturation = on ? 0.95f : _saturation;
        Env.AdjustmentContrast = on ? 1.12f : 1.04f;
    }
}
