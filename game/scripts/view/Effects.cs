using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.View;

// ----- mirrors game/data/effects ------------------------------------------

public sealed class EffectLayer
{
    public string Image { get; set; } = "smoke";
    public int Count { get; set; } = 1;
    public float[] Size { get; set; } = [1, 1];
    public float[] Life { get; set; } = [1, 1];
    public float[] Speed { get; set; } = [0, 0];
    public float[] Rise { get; set; } = [0, 0];
    public float[] Delay { get; set; } = [0, 0];
    public float Grow { get; set; } = 1;
    public float Spread { get; set; }
    public float Gravity { get; set; }
    public float Drag { get; set; }
    public float Stretch { get; set; }
    public float Alpha { get; set; } = 1;
    public float Glow { get; set; }
    public string Color { get; set; } = "#ffffff";
    public bool Flat { get; set; }
}

public sealed class EffectLight
{
    public string Color { get; set; } = "#ffb060";
    public float Power { get; set; } = 5;
    public float Range { get; set; } = 20;
    public float Seconds { get; set; } = 0.4f;
}

public sealed class EffectDef
{
    public string Id { get; set; } = "";
    public EffectLight? Light { get; set; }
    public float Shake { get; set; }
    public float Scorch { get; set; }

    /// <summary>Share of the mark that is freshly dug earth.</summary>
    public float Soil { get; set; }
    public int Debris { get; set; }

    /// <summary>Burning pieces that fly off and draw smoke behind them.</summary>
    public int Streamers { get; set; }

    /// <summary>Blast radius of the weapon for which the sizes in the file are right; 0 = never made larger or smaller.</summary>
    public float Splash { get; set; }
    public EffectLayer[] Layers { get; set; } = [];
}

/// <summary>How the 64 pictures of a simulated explosion are shown. Mirrors game/textures/fx/sheets.json.</summary>
public sealed class SheetDef
{
    /// <summary>Height of the ground point in the picture, from the lower edge.</summary>
    public float Foot { get; set; } = 0.5f;

    /// <summary>Above 1 the start has more pictures than the end.</summary>
    public float Pace { get; set; } = 1;
    public bool Loop { get; set; }
    public float Flow { get; set; }
}

/// <summary>
/// All smoke, fire, sparks, flashes and lights. Thousands of pieces are drawn in a single call.
/// Fireballs are sheets of 64 pictures that were computed with real fluid dynamics (pipeline/effects).
/// </summary>
public partial class Effects : Node3D
{
    public const byte Smoke = 0,
        Glow = 20,
        Flash = 21,
        Muzzle = 22,
        Ring = 23,
        Dirt = 24,
        Spark = 25,
        Splash = 26,
        Sheet = 40;
    private const int Clouds = 16,
        MostSheets = 12;

    private enum Motion : byte
    {
        Free,
        Surge,
    }

    private struct Piece
    {
        public Vector3 Pos,
            Vel,
            Home,
            Color;
        public float Age,
            Life,
            Size,
            Grow,
            Rot,
            Spin,
            Drag,
            Gravity,
            Alpha,
            Glow,
            Stretch;
        public byte Image;
        public bool Flat;
        public Motion Move;
    }

    private struct Lamp
    {
        public OmniLight3D Node;
        public float Age,
            Life,
            Power;
    }

    private struct Streamer
    {
        public Vector3 Pos,
            Vel;
        public float Age,
            Life,
            Size,
            Glow;
        public Vector3 Color;
        public Ribbons.Ribbon Smoke;
    }

    private readonly Dictionary<string, (byte Image, SheetDef Def)> _sheets = [];
    private SheetDef[] _sheet = [];
    private readonly List<Streamer> _streamers = [];
    private float _clock;

    private readonly Dictionary<string, EffectDef> _defs = [];
    private Piece[] _pieces = new Piece[7000];
    private int _count;
    private float[] _buffer = [],
        _keys = [];
    private int[] _order = [];
    private Lamp[] _lamps = [];
    private MultiMesh _multi = null!;
    private MultiMeshInstance3D _node = null!;
    private ShaderMaterial _mat = null!;
    private readonly Random _rng = new(5);
    private float _amount = 1;
    private Vector3 _toSun = Vector3.Up;
    private Quality _q = null!;

    // sprites that live for one frame only
    private readonly List<Piece> _once = [];

    public event Action<float, Vector3>? Shaken;
    public event Action<Vector3, float, float>? Scorched;
    public event Action<Vector3, int, float>? Debris;
    public float NukeFlash { get; private set; }
    public int Pieces => _count;
    public Ribbons Ribbons { get; } = new() { Name = "Ribbons" };

    /// <summary>Slow drift of smoke, in metres per second.</summary>
    public Vector3 Wind { get; set; } = new(0.7f, 0, 0.35f);

    /// <summary>Colour of what an explosion throws up at a place: earth, or concrete dust in a city. Effects use it as the colour "soil".</summary>
    public Func<Vector3, Color> SoilAt { get; set; } = _ => new Color("#6b5640");

    private float R(float a, float b) => a + (b - a) * _rng.NextSingle();

    private float R(float[] r) => r.Length > 1 ? R(r[0], r[1]) : r[0];

    public void Setup(Quality q, SkyView sky)
    {
        _q = q;
        _amount = q.Particles;
        foreach (var d in Content.Entries<EffectDef>("effects"))
            _defs[d.Id] = d;
        _mat = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = GD.Load<Shader>("res://shaders/fx.gdshader")
                    .Code.Replace("//DEFINES", (q.SoftParticles ? "#define SOFT\n" : "") + (q.Level >= 2 ? "#define FLOW\n" : "")),
            },
            RenderPriority = 10,
        };
        LoadSheets(q);
        _mat.SetShaderParameter("smoke_tex", Content.Texture("textures/fx/puffs")!);
        _mat.SetShaderParameter("small_tex", Content.Texture("textures/fx_small")!);
        Ribbons.Paint.SetShaderParameter("billows", Content.Texture("textures/billows")!);
        AddChild(Ribbons);
        SetLight(sky);
        _multi = Copies.Of(new QuadMesh { Size = Vector2.One });
        _node = new MultiMeshInstance3D
        {
            Multimesh = _multi,
            MaterialOverride = _mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-9000, -400, -9000), new Vector3(26000, 5000, 26000)),
        };
        AddChild(_node);
        _lamps = new Lamp[q.Lights];
        for (int i = 0; i < _lamps.Length; i++)
        {
            _lamps[i].Node = new OmniLight3D
            {
                Visible = false,
                ShadowEnabled = false,
                OmniAttenuation = 1.3f,
                LightSpecular = 0.3f,
            };
            AddChild(_lamps[i].Node);
        }
    }

    /// <summary>Loads the simulated explosions. Weak computers get smaller pictures of the same films.</summary>
    private void LoadSheets(Quality q)
    {
        string? list = Content.Find("textures/fx/sheets.json");
        if (list == null)
            return;
        var defs = (JsonSerializer.Deserialize<Dictionary<string, SheetDef>>(File.ReadAllText(list), GameData.Json) ?? [])
            .Where(d => d.Key != "puffs" && Content.FindAny("textures/fx/" + d.Key, ".webp", ".png") != null)
            .Take(MostSheets)
            .ToArray();
        if (defs.Length == 0)
            return;
        int edge = q.Level switch
        {
            5 => 3072,
            4 => 2304,
            3 => 1536,
            2 => 1024,
            _ => 768,
        };
        var films = new Image[defs.Length];
        var flows = new Image[defs.Length];
        System.Threading.Tasks.Parallel.For(0, defs.Length, i =>
        {
            var film = Content.LoadImage("textures/fx/" + defs[i].Key)!;
            film.Convert(Image.Format.Rgba8);
            if (film.GetWidth() != edge)
                film.Resize(edge, edge, Image.Interpolation.Bilinear);
            film.GenerateMipmaps();
            films[i] = film;
            var flow = Content.LoadImage("textures/fx/" + defs[i].Key + "_flow");
            if (flow == null)
            {
                flow = Image.CreateEmpty(512, 512, false, Image.Format.Rgb8);
                flow.Fill(new Color(0.5f, 0.5f, 0));
            }
            flow.Convert(Image.Format.Rgb8);
            if (flow.GetWidth() != 512)
                flow.Resize(512, 512, Image.Interpolation.Bilinear);
            flows[i] = flow;
        });
        var film3 = new Texture2DArray();
        film3.CreateFromImages([.. films]);
        var flow3 = new Texture2DArray();
        flow3.CreateFromImages([.. flows]);
        foreach (var img in films)
            img.Dispose();
        _mat.SetShaderParameter("sheet_tex", film3);
        _mat.SetShaderParameter("flow_tex", flow3);
        _sheet = [.. defs.Select(d => d.Value)];
        for (int i = 0; i < defs.Length; i++)
            _sheets[defs[i].Key] = ((byte)(Sheet + i), defs[i].Value);
        _mat.SetShaderParameter(
            "sheet_info",
            Enumerable
                .Range(0, MostSheets)
                .Select(i => i < _sheet.Length ? new Vector3(_sheet[i].Foot, _sheet[i].Flow, _sheet[i].Loop ? 1 : 0) : Vector3.Zero)
                .ToArray()
        );
    }

    public void SetLight(SkyView sky)
    {
        Color sun = sky.Sun.LightColor * sky.Sun.LightEnergy * 0.62f;
        var top = sky.Middle * sky.Env.AmbientLightEnergy * 0.75f;
        foreach (var m in new[] { _mat, Ribbons.Paint })
        {
            m.SetShaderParameter("sun_color", new Vector3(sun.R, sun.G, sun.B));
            m.SetShaderParameter("sky_color", new Vector3(top.R, top.G, top.B));
        }
        _mat.SetShaderParameter("sun_height", Math.Clamp(-MathF.Sin(sky.Sun.Rotation.X) * 1.3f, 0.2f, 1));
        _toSun = sky.Sun.GlobalBasis.Z;
    }

    // ----- adding -----------------------------------------------------------

    /// <summary>Turns the name in the data file into a picture. "blast" picks one of the two big fireballs.</summary>
    private byte ImageOf(string name)
    {
        if (name == "blast")
            name = _rng.Next(2) == 0 ? "blast_a" : "blast_b";
        if (_sheets.TryGetValue(name, out var s))
            return s.Image;
        return name switch
        {
            "glow" => Glow,
            "flash" => Flash,
            "muzzle" => Muzzle,
            "ring" => Ring,
            "dirt" => Dirt,
            "spark" => Spark,
            "splash" => Splash,
            _ => (byte)(Smoke + _rng.Next(Clouds)),
        };
    }

    private void Add(in Piece p)
    {
        if (_count == _pieces.Length)
        {
            if (_count >= 14000)
                return;
            Array.Resize(ref _pieces, _pieces.Length * 2);
        }
        _pieces[_count++] = p;
    }

    private static Vector3 Rgb(Color c) => new(c.R, c.G, c.B);

    /// <summary>How much larger or smaller an effect has to be for a weapon with this blast radius.</summary>
    public float ScaleOf(string id, float splash) => _defs.TryGetValue(id, out var d) && d.Splash > 0 ? Math.Clamp(splash / d.Splash, 0.55f, 3) : 1;

    /// <summary>A burning lure that an aircraft throws out against missiles.</summary>
    public void Flare(Vector3 pos, Vector3 vel) =>
        _streamers.Add(
            new Streamer
            {
                Pos = pos,
                Vel = vel,
                Life = R(2.4f, 3.2f),
                Size = 2.6f,
                Color = new Vector3(1, 0.86f, 0.66f),
                Glow = 13,
                Smoke = Ribbons.Start(1.1f, R(2.4f, 3.4f), new Color(0.86f, 0.86f, 0.88f), 0.7f, 1),
            }
        );

    /// <summary>Plays an effect from data/effects.</summary>
    /// <param name="scale">1 = as written in the file.</param>
    public void Play(string id, Vector3 pos, float scale = 1)
    {
        if (!_defs.TryGetValue(id, out var d))
        {
            if (id != "")
                _defs.TryGetValue("small", out d);
            if (d == null)
                return;
        }
        Color soil = SoilAt(pos);
        foreach (var l in d.Layers)
        {
            int n = l.Count <= 2 ? l.Count : Math.Max(1, (int)MathF.Round(l.Count * _amount));
            Vector3 color = Rgb(l.Color == "soil" ? soil : Color.FromHtml(l.Color));
            for (int i = 0; i < n; i++)
            {
                float a = R(0, Mathf.Tau),
                    r = MathF.Sqrt(_rng.NextSingle()) * l.Spread * scale,
                    dir = l.Spread > 0 ? a + R(-0.5f, 0.5f) : a,
                    speed = R(l.Speed);
                float size = R(l.Size) * scale;
                byte image = ImageOf(l.Image);
                var p = new Piece
                {
                    Pos = pos + new Vector3(MathF.Cos(a) * r, l.Flat ? 0.4f : 0, MathF.Sin(a) * r),
                    Vel = new Vector3(MathF.Cos(dir) * speed, R(l.Rise), MathF.Sin(dir) * speed) * MathF.Sqrt(scale),
                    Age = -R(l.Delay),
                    Life = R(l.Life) * (0.7f + 0.3f * scale),
                    Size = size,
                    Grow = l.Grow,
                    Rot = R(0, Mathf.Tau),
                    Spin = R(-0.35f, 0.35f),
                    Drag = l.Drag,
                    Gravity = l.Gravity,
                    Alpha = l.Alpha,
                    Glow = l.Glow,
                    Stretch = l.Stretch,
                    Color = color,
                    Image = image,
                    Flat = l.Flat,
                };
                if (image < Clouds)
                {
                    p.Rot = R(-0.7f, 0.7f);
                    p.Spin = R(-0.15f, 0.15f);
                } // the painted light comes from above
                if (image >= Sheet)
                {
                    p.Rot = R(-0.12f, 0.12f);
                    p.Spin = 0;
                }
                if (image is Dirt or Splash)
                {
                    p.Rot = R(-0.35f, 0.35f);
                    p.Spin = 0;
                    p.Pos.Y += size * 0.42f;
                }
                Add(p);
            }
        }
        if (d.Light is { } light)
            Light(pos + Vector3.Up * 2, Color.FromHtml(light.Color), light.Power, light.Range * MathF.Sqrt(scale), light.Seconds);
        if (d.Shake > 0)
            Shaken?.Invoke(d.Shake * scale, pos);
        if (d.Scorch > 0)
            Scorched?.Invoke(pos, d.Scorch * scale, d.Soil);
        for (int i = (int)(d.Streamers * _amount + 0.5f); i > 0; i--)
        {
            float a = R(0, Mathf.Tau),
                up = R(0.45f, 1.1f),
                speed = R(11, 25) * MathF.Sqrt(scale),
                size = R(0.5f, 1.1f) * MathF.Sqrt(scale);
            _streamers.Add(
                new Streamer
                {
                    Pos = pos + Vector3.Up,
                    Vel = new Vector3(MathF.Cos(a), up, MathF.Sin(a)) * speed,
                    Life = R(1.8f, 3.6f),
                    Size = size,
                    Color = new Vector3(1, 0.55f, 0.2f),
                    Glow = 4.5f,
                    Smoke = Ribbons.Start(size * 0.75f, R(1.6f, 3.0f), new Color(0.36f, 0.34f, 0.32f), 0.62f),
                }
            );
        }
        if (d.Debris > 0)
            Debris?.Invoke(pos, Math.Max(1, (int)(d.Debris * _amount)), scale);
    }

    public void Light(Vector3 pos, Color color, float power, float range, float seconds)
    {
        if (_lamps.Length == 0)
            return;
        int best = 0;
        float weakest = float.MaxValue;
        for (int i = 0; i < _lamps.Length; i++)
        {
            float left = _lamps[i].Node.Visible ? _lamps[i].Power * (1 - _lamps[i].Age / _lamps[i].Life) : -1;
            if (left < weakest)
            {
                weakest = left;
                best = i;
            }
        }
        if (weakest > power)
            return;
        ref var l = ref _lamps[best];
        l.Age = 0;
        l.Life = seconds;
        l.Power = power;
        l.Node.Position = pos;
        l.Node.LightColor = color;
        l.Node.OmniRange = range;
        l.Node.LightEnergy = power;
        l.Node.Visible = true;
    }

    /// <summary>One puff of smoke or dust.</summary>
    public void Puff(Vector3 pos, Vector3 vel, float size, float grow, float life, Color color, float alpha, float drag = 0.6f)
    {
        if (_amount < 0.5f && _rng.NextSingle() > _amount * 1.6f)
            return;
        Add(
            new Piece
            {
                Pos = pos,
                Vel = vel,
                Size = size,
                Grow = grow,
                Life = life,
                Color = Rgb(color),
                Alpha = alpha,
                Rot = R(-0.7f, 0.7f),
                Spin = R(-0.12f, 0.12f),
                Drag = drag,
                Image = (byte)(Smoke + _rng.Next(Clouds)),
            }
        );
    }

    /// <summary>Fire that burns on. Call it every frame; the seed keeps different fires from moving in step.</summary>
    public void Flame(Vector3 pos, float size, float seed, float strength = 1)
    {
        if (strength <= 0.02f || !_sheets.TryGetValue("burn", out var s))
            return;
        _once.Add(
            new Piece
            {
                Pos = pos,
                Size = size * 3.1f,
                Age = (_clock * 0.30f / MathF.Pow(MathF.Max(0.6f, size), 0.35f) + seed * 7.31f) % 1,
                Life = 1,
                Color = new Vector3(0.09f, 0.085f, 0.08f),
                Alpha = strength,
                Glow = 3.4f,
                Image = s.Image,
            }
        );
        _once.Add(
            new Piece
            {
                Pos = pos + Vector3.Up * size * 0.7f,
                Size = size * (3.4f + 0.5f * MathF.Sin(_clock * 11 + seed * 40)),
                Color = new Vector3(1, 0.5f, 0.2f),
                Alpha = 0.30f * strength,
                Glow = 0.75f,
                Image = Glow,
                Life = 1,
            }
        );
    }

    /// <summary>Glowing bullet that flies from a to b.</summary>
    /// <param name="speed">Metres per second.</param>
    public void Tracer(Vector3 a, Vector3 b, Color color, float width, float speed)
    {
        Vector3 d = b - a;
        float len = d.Length();
        if (len < 1)
            return;
        Add(
            new Piece
            {
                Pos = a,
                Vel = d / len * speed,
                Life = MathF.Max(0.02f, (len - 3) / speed),
                Size = width,
                Grow = 1,
                Alpha = 1,
                Glow = 7,
                Stretch = MathF.Min(6 + speed * 0.008f, len * 0.6f) / speed,
                Color = Rgb(color),
                Image = Spark,
            }
        );
    }

    /// <summary>A bright line that stands for a moment: energy beams and pieces of lightning.</summary>
    public void Beam(Vector3 a, Vector3 b, Color color, float width, float seconds, float glow = 9)
    {
        Vector3 d = b - a;
        if (d.LengthSquared() < 0.01f)
            return;
        // the length hides in "stretch", because the piece itself must not move
        Vector3 still = d.Normalized() * 0.001f;
        Add(
            new Piece
            {
                Pos = (a + b) / 2,
                Vel = still,
                Stretch = d.Length() * 1150,
                Size = width,
                Grow = 0.4f,
                Life = seconds,
                Color = Rgb(color),
                Alpha = 1,
                Glow = glow,
                Image = Spark,
            }
        );
        Add(
            new Piece
            {
                Pos = (a + b) / 2,
                Vel = still,
                Stretch = d.Length() * 1200,
                Size = width * 4,
                Grow = 1,
                Life = seconds,
                Color = Rgb(color),
                Alpha = 0.4f,
                Glow = glow * 0.25f,
                Image = Spark,
            }
        );
    }

    /// <summary>A jagged flash of lightning from the clouds down to this point.</summary>
    public void Lightning(Vector3 ground)
    {
        Vector3 from = ground + new Vector3(R(-30, 30), 190, R(-30, 30));
        const int steps = 13;
        var last = from;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector3 next = from.Lerp(ground, t) + new Vector3(R(-7, 7), R(-4, 4), R(-7, 7)) * (i == steps ? 0 : 1);
            Beam(last, next, new Color(0.80f, 0.89f, 1), 1.5f, R(0.24f, 0.42f), 14);
            if (_rng.Next(3) == 0)
            {
                Vector3 a = next,
                    b = next + new Vector3(R(-18, 18), R(-24, -8), R(-18, 18));
                Beam(a, b, new Color(0.75f, 0.86f, 1), 0.8f, R(0.14f, 0.26f), 9);
                Beam(b, b + new Vector3(R(-10, 10), R(-16, -5), R(-10, 10)), new Color(0.75f, 0.86f, 1), 0.5f, R(0.10f, 0.2f), 7);
            }
            last = next;
        }
        Light(ground + Vector3.Up * 40, new Color(0.8f, 0.9f, 1), 24, 190, 0.35f);
    }

    /// <summary>Flash and smoke at the end of a barrel.</summary>
    public void Fired(Vector3 pos, Vector3 dir, float size, bool smoky)
    {
        Add(
            new Piece
            {
                Pos = pos + dir * size * 0.55f,
                Vel = dir * 0.01f,
                Life = 0.06f,
                Size = size * 0.6f,
                Grow = 1.25f,
                Alpha = 1,
                Glow = 7,
                Stretch = size * 120,
                Color = new Vector3(1, 0.80f, 0.46f),
                Image = Muzzle,
            }
        );
        Add(
            new Piece
            {
                Pos = pos + dir * 0.1f,
                Life = 0.05f,
                Size = size * 0.9f,
                Grow = 1,
                Alpha = 0.9f,
                Glow = 4,
                Color = new Vector3(1, 0.82f, 0.5f),
                Image = Glow,
            }
        );
        if (!smoky)
            return;
        for (int i = 0; i < 3; i++)
            Puff(
                pos + dir * (0.4f + i * 0.5f),
                dir * R(2, 7) + Vector3.Up * R(0.3f, 1),
                size * 0.5f,
                2.6f,
                R(0.6f, 1.1f),
                new Color(0.62f, 0.6f, 0.57f),
                0.42f,
                2.2f
            );
        if (size > 2.5f)
            Light(pos, new Color(1, 0.75f, 0.4f), 3 + size * 0.5f, 10 + size * 3, 0.12f);
    }

    /// <summary>Glow that exists for this frame only, for engines and lamps.</summary>
    public void Now(Vector3 pos, float size, Color color, float glow, Vector3 along = default, byte image = Glow) =>
        _once.Add(
            new Piece
            {
                Pos = pos,
                Size = size,
                Color = Rgb(color),
                Glow = glow,
                Alpha = color.A,
                Image = image,
                Vel = along,
                Life = 1,
            }
        );

    // ----- nuclear explosion --------------------------------------------------

    /// <summary>The simulated mushroom cloud, and a wall of dust that races along the ground.</summary>
    public void Nuclear(Vector3 pos, float radius)
    {
        float k = radius / 52;
        Play("nuke", pos, MathF.Max(0.45f, k));
        NukeFlash = Math.Clamp(0.55f + k * 0.45f, 0, 1);
        if (_sheets.TryGetValue("nuke", out var s))
            Add(
                new Piece
                {
                    Pos = pos,
                    Size = radius * 3.3f,
                    Grow = 1.06f,
                    Life = 17 + 8 * MathF.Sqrt(k),
                    Color = new Vector3(0.52f, 0.46f, 0.40f),
                    Alpha = 1,
                    Glow = 6.5f,
                    Image = s.Image,
                }
            );
        int surge = (int)(90 * MathF.Max(0.4f, _amount) * MathF.Min(1.3f, k));
        for (int i = 0; i < surge; i++)
            Add(
                new Piece
                {
                    Home = pos,
                    Vel = new Vector3(R(0, Mathf.Tau), R(0.72f, 1.06f), _rng.NextSingle()),
                    Life = R(7, 14),
                    Size = R(9, 15) * k,
                    Grow = 2.3f,
                    Color = Rgb(SoilAt(pos).Lerp(new Color(0.6f, 0.55f, 0.48f), 0.5f)),
                    Alpha = 0.7f,
                    Rot = R(-0.6f, 0.6f),
                    Spin = R(-0.1f, 0.1f),
                    Image = (byte)(Smoke + _rng.Next(Clouds)),
                    Move = Motion.Surge,
                    Gravity = k,
                    Age = -R(0.1f, 0.5f),
                }
            );
    }

    private static Vector3 Surge(in Piece p, float t)
    {
        float k = p.Gravity,
            r = 62 * k * p.Vel.Y * (1 - MathF.Exp(-t * 0.7f)) + 4;
        return p.Home + new Vector3(MathF.Cos(p.Vel.X) * r, (2.5f + p.Vel.Z * 6 * MathF.Min(1, t)) * k, MathF.Sin(p.Vel.X) * r);
    }

    // ----- every frame --------------------------------------------------------

    public void Update(float dt, Camera3D cam)
    {
        _clock += dt;
        NukeFlash = MathF.Max(0, NukeFlash - dt * 0.42f);
        _mat.SetShaderParameter("mirrored", _toSun.Dot(cam.GlobalBasis.X) > 0 ? 1f : 0f); // the films are lit from the left
        for (int i = 0; i < _lamps.Length; i++)
        {
            ref var l = ref _lamps[i];
            if (!l.Node.Visible)
                continue;
            l.Age += dt;
            float t = l.Age / l.Life;
            if (t >= 1)
            {
                l.Node.Visible = false;
                continue;
            }
            l.Node.LightEnergy = l.Power * (1 - t) * (1 - t);
        }

        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _pieces[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _pieces[i--] = _pieces[--_count];
                continue;
            }
            if (p.Age < 0)
                continue;
            p.Rot += p.Spin * dt;
            if (p.Move == Motion.Surge)
            {
                p.Pos = Surge(p, p.Age);
                continue;
            }
            if (p.Drag > 0)
                p.Vel *= MathF.Exp(-p.Drag * dt);
            p.Vel.Y -= p.Gravity * dt;
            p.Pos += p.Vel * dt;
            if (p.Image is < Clouds or >= Sheet && !p.Flat)
                p.Pos += Wind * (dt * MathF.Min(1, p.Age * 0.5f)); // smoke drifts, the older the more
            if (p.Gravity > 8 && p.Pos.Y < -0.5f)
                p.Age = p.Life;
        }

        for (int i = _streamers.Count - 1; i >= 0; i--)
        {
            var f = _streamers[i];
            f.Age += dt;
            f.Vel = f.Vel * MathF.Exp(-0.35f * dt) + Vector3.Down * (9.81f * dt);
            f.Pos += f.Vel * dt;
            if (f.Age >= f.Life || f.Pos.Y < -0.5f)
            {
                _streamers.RemoveAt(i);
                continue;
            }
            _streamers[i] = f;
            float left = 1 - f.Age / f.Life;
            Ribbons.Extend(f.Smoke, f.Pos, MathF.Max(1.6f, f.Vel.Length() * 0.03f) / MathF.Max(0.4f, _amount));
            _once.Add(
                new Piece
                {
                    Pos = f.Pos,
                    Size = f.Size * (0.5f + left),
                    Color = f.Color,
                    Glow = f.Glow * left,
                    Alpha = 1,
                    Image = Glow,
                    Life = 1,
                }
            );
        }
        Ribbons.Draw(dt, Wind);

        // far pieces first, so that smoke covers what lies behind it
        int n = _count + _once.Count;
        if (_order.Length < n)
        {
            _order = new int[n * 2];
            _keys = new float[n * 2];
        }
        int stride = Copies.Stride;
        if (_buffer.Length < n * stride)
            _buffer = new float[n * 2 * stride];
        Vector3 eye = cam.GlobalPosition,
            look = -cam.GlobalTransform.Basis.Z;
        int m = 0;
        for (int i = 0; i < _count; i++)
            if (_pieces[i].Age >= 0)
            {
                _order[m] = i;
                _keys[m++] = -(_pieces[i].Pos - eye).Dot(look);
            }
        for (int i = 0; i < _once.Count; i++)
        {
            _order[m] = -1 - i;
            _keys[m++] = -(_once[i].Pos - eye).Dot(look);
        }
        Array.Sort(_keys, _order, 0, m);
        for (int i = 0; i < m; i++)
        {
            Piece p = _order[i] >= 0 ? _pieces[_order[i]] : _once[-1 - _order[i]];
            Write(i * stride, p, _order[i] < 0);
        }
        _once.Clear();
        int room = _buffer.Length / stride;
        if (_multi.InstanceCount != room)
            _multi.InstanceCount = room;
        _multi.VisibleInstanceCount = m;
        if (room > 0)
            RenderingServer.MultimeshSetBuffer(_multi.GetRid(), _buffer);
    }

    private void Write(int o, in Piece p, bool once)
    {
        float t = once ? 0 : p.Age / p.Life,
            size = p.Size * (1 + (p.Grow - 1) * MathF.Sqrt(t)),
            alpha = p.Alpha,
            frame = t;
        if (p.Image >= Sheet)
        {
            var film = _sheet[p.Image - Sheet];
            frame =
                once ? p.Age
                : film.Loop ? (p.Age * 0.3f + p.Rot * 5 + 5) % 1
                : MathF.Pow(t, 1 / film.Pace);
            if (!once)
                alpha *= MathF.Min(1, (1 - t) * (film.Loop ? 5 : 2.6f)); // the last third fades into the air
        }
        else if (!once)
        {
            if (p.Image < Clouds)
                alpha *= MathF.Min(1, t * 9) * (1 - t) * (1.35f - 0.35f * t);
            else if (p.Image is Ring or Dirt or Splash)
                alpha *= 1 - t * t;
            else if (p.Stretch < 0.05f || p.Image is Flash or Glow)
                alpha *= p.Image == Spark && p.Vel.LengthSquared() > 40000 ? 1 : 1 - t;
        }
        Vector3 axis =
            p.Image >= Sheet ? default
            : once ? p.Vel
            : p.Stretch > 0 ? p.Vel * p.Stretch
            : default;
        float extra = p.Image switch
        {
            Glow or Flash or Muzzle or Spark => 1,
            Ring => p.Glow > 0 ? 1 : 0.35f,
            _ => 0,
        };
        var b = _buffer;
        // columns of the matrix are spread over the three rows
        b[o] = axis.X;
        b[o + 1] = size;
        b[o + 2] = p.Color.X;
        b[o + 3] = p.Pos.X;
        b[o + 4] = axis.Y;
        b[o + 5] = p.Flat ? 1000 + p.Rot % Mathf.Tau : p.Rot;
        b[o + 6] = p.Color.Y;
        b[o + 7] = p.Pos.Y;
        b[o + 8] = axis.Z;
        b[o + 9] = p.Image;
        b[o + 10] = p.Color.Z;
        b[o + 11] = p.Pos.Z;
        Copies.Numbers(b, o, alpha, p.Glow, extra, Math.Clamp(frame, 0, 0.9999f));
    }

    public void Clear()
    {
        _count = 0;
        NukeFlash = 0;
        _streamers.Clear();
        Ribbons.Clear();
    }
}
