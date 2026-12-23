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
    public int Debris { get; set; }
    public EffectLayer[] Layers { get; set; } = [];
}

/// <summary>All smoke, fire, sparks, flashes and lights. Thousands of pieces are drawn in a single call.</summary>
public partial class Effects : Node3D
{
    public const byte Fire = 0, Smoke = 1, Glow = 10, Flash = 11, Muzzle = 12, Ring = 13, Dirt = 14, Spark = 15, Splash = 16, Tongue = 20;
    private enum Motion : byte { Free, Cap, Stem, Surge }

    private struct Piece
    {
        public Vector3 Pos, Vel, Home, Color;
        public float Age, Life, Size, Grow, Rot, Spin, Drag, Gravity, Alpha, Glow, Stretch;
        public byte Image;
        public bool Flat;
        public Motion Move;
    }

    private struct Lamp { public OmniLight3D Node; public float Age, Life, Power; }

    private readonly Dictionary<string, EffectDef> _defs = [];
    private Piece[] _pieces = new Piece[7000];
    private int _count;
    private float[] _buffer = [], _keys = [];
    private int[] _order = [];
    private Lamp[] _lamps = [];
    private MultiMesh _multi = null!;
    private MultiMeshInstance3D _node = null!;
    private ShaderMaterial _mat = null!;
    private readonly Random _rng = new(5);
    private float _amount = 1;
    private Quality _q = null!;
    // sprites that live for one frame only
    private readonly List<Piece> _once = [];

    public event Action<float, Vector3>? Shaken;
    public event Action<Vector3, float>? Scorched;
    public event Action<Vector3, int, float>? Debris;
    public float NukeFlash { get; private set; }
    public int Pieces => _count;
    public Ribbons Ribbons { get; } = new() { Name = "Ribbons" };
    /// <summary>Slow drift of smoke, in metres per second.</summary>
    public Vector3 Wind { get; set; } = new(0.7f, 0, 0.35f);

    private float R(float a, float b) => a + (b - a) * _rng.NextSingle();
    private float R(float[] r) => r.Length > 1 ? R(r[0], r[1]) : r[0];

    public void Setup(Quality q, SkyView sky)
    {
        _q = q;
        _amount = q.Particles;
        foreach (string root in new[] { Path.Combine(Content.Home, "data/effects"), Path.Combine(Content.Home, "custom/data/effects") })
            if (Directory.Exists(root))
                foreach (string file in Directory.GetFiles(root, "*.json").Order())
                    try { foreach (var d in JsonSerializer.Deserialize<EffectDef[]>(File.ReadAllText(file), GameData.Json) ?? []) _defs[d.Id] = d; }
                    catch (Exception e) { GD.PushError($"{file}: {e.Message}"); }

        _mat = new ShaderMaterial { Shader = new Shader { Code = GD.Load<Shader>("res://shaders/fx.gdshader").Code.Replace("//DEFINES", q.SoftParticles ? "#define SOFT\n" : "") }, RenderPriority = 10 };
        _mat.SetShaderParameter("fire_tex", Content.Texture("textures/fx_fire")!);
        _mat.SetShaderParameter("smoke_tex", Content.Texture("textures/fx_smoke")!);
        _mat.SetShaderParameter("small_tex", Content.Texture("textures/fx_small")!);
        AddChild(Ribbons);
        SetLight(sky);
        _multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One } };
        _node = new MultiMeshInstance3D { Multimesh = _multi, MaterialOverride = _mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-4000, -400, -4000), new Vector3(8000, 1200, 8000)) };
        AddChild(_node);
        _lamps = new Lamp[q.Lights];
        for (int i = 0; i < _lamps.Length; i++) { _lamps[i].Node = new OmniLight3D { Visible = false, ShadowEnabled = false, OmniAttenuation = 1.3f, LightSpecular = 0.3f }; AddChild(_lamps[i].Node); }
    }

    public void SetLight(SkyView sky)
    {
        Color sun = sky.Sun.LightColor * sky.Sun.LightEnergy * 0.62f;
        var top = ((ProceduralSkyMaterial)sky.Env.Sky.SkyMaterial).SkyTopColor.Lerp(((ProceduralSkyMaterial)sky.Env.Sky.SkyMaterial).SkyHorizonColor, 0.5f) * sky.Env.AmbientLightEnergy * 0.75f;
        foreach (var m in new[] { _mat, Ribbons.Paint })
        {
            m.SetShaderParameter("sun_color", new Vector3(sun.R, sun.G, sun.B));
            m.SetShaderParameter("sky_color", new Vector3(top.R, top.G, top.B));
        }
        _mat.SetShaderParameter("sun_height", Math.Clamp(-MathF.Sin(sky.Sun.Rotation.X) * 1.3f, 0.2f, 1));
    }

    // ----- adding -----------------------------------------------------------

    private static byte ImageOf(string name) => name switch
    {
        "fire" => Fire, "smoke" => Smoke, "glow" => Glow, "flash" => Flash, "muzzle" => Muzzle, "ring" => Ring, "dirt" => Dirt, "spark" => Spark, "splash" => Splash, _ => Smoke
    };

    private void Add(in Piece p)
    {
        if (_count == _pieces.Length) { if (_count >= 14000) return; Array.Resize(ref _pieces, _pieces.Length * 2); }
        _pieces[_count++] = p;
    }

    private static Vector3 Rgb(Color c) => new(c.R, c.G, c.B);

    /// <summary>Plays an effect from data/effects.</summary>
    /// <param name="scale">1 = as written in the file.</param>
    public void Play(string id, Vector3 pos, float scale = 1)
    {
        if (!_defs.TryGetValue(id, out var d)) { if (id != "") _defs.TryGetValue("small", out d); if (d == null) return; }
        foreach (var l in d.Layers)
        {
            int n = l.Count <= 2 ? l.Count : Math.Max(1, (int)MathF.Round(l.Count * _amount));
            byte image = ImageOf(l.Image);
            Vector3 color = Rgb(Color.FromHtml(l.Color));
            for (int i = 0; i < n; i++)
            {
                float a = R(0, Mathf.Tau), r = MathF.Sqrt(_rng.NextSingle()) * l.Spread * scale, dir = l.Spread > 0 ? a + R(-0.5f, 0.5f) : a, speed = R(l.Speed);
                float size = R(l.Size) * scale;
                var p = new Piece
                {
                    Pos = pos + new Vector3(MathF.Cos(a) * r, l.Flat ? 0.4f : 0, MathF.Sin(a) * r), Vel = new Vector3(MathF.Cos(dir) * speed, R(l.Rise), MathF.Sin(dir) * speed) * MathF.Sqrt(scale),
                    Age = -R(l.Delay), Life = R(l.Life) * (0.7f + 0.3f * scale), Size = size, Grow = l.Grow, Rot = R(0, Mathf.Tau), Spin = R(-0.35f, 0.35f), Drag = l.Drag, Gravity = l.Gravity,
                    Alpha = l.Alpha, Glow = l.Glow, Stretch = l.Stretch, Color = color, Image = image == Smoke ? (byte)(Smoke + _rng.Next(4)) : image, Flat = l.Flat
                };
                if (image == Fire) p.Color = new Vector3(0.36f, 0.33f, 0.30f);
                if (image is Fire or Smoke) { p.Rot = R(-0.7f, 0.7f); p.Spin = R(-0.15f, 0.15f); } // the painted light comes from above
                if (image is Dirt or Splash) { p.Rot = R(-0.35f, 0.35f); p.Spin = 0; p.Pos.Y += size * 0.42f; }
                Add(p);
            }
        }
        if (d.Light is { } light) Light(pos + Vector3.Up * 2, Color.FromHtml(light.Color), light.Power, light.Range * MathF.Sqrt(scale), light.Seconds);
        if (d.Shake > 0) Shaken?.Invoke(d.Shake * scale, pos);
        if (d.Scorch > 0) Scorched?.Invoke(pos, d.Scorch * scale);
        if (d.Debris > 0) Debris?.Invoke(pos, Math.Max(1, (int)(d.Debris * _amount)), scale);
    }

    public void Light(Vector3 pos, Color color, float power, float range, float seconds)
    {
        if (_lamps.Length == 0) return;
        int best = 0;
        float weakest = float.MaxValue;
        for (int i = 0; i < _lamps.Length; i++)
        {
            float left = _lamps[i].Node.Visible ? _lamps[i].Power * (1 - _lamps[i].Age / _lamps[i].Life) : -1;
            if (left < weakest) { weakest = left; best = i; }
        }
        if (weakest > power) return;
        ref var l = ref _lamps[best];
        l.Age = 0; l.Life = seconds; l.Power = power;
        l.Node.Position = pos; l.Node.LightColor = color; l.Node.OmniRange = range; l.Node.LightEnergy = power; l.Node.Visible = true;
    }

    /// <summary>One puff of smoke or dust.</summary>
    public void Puff(Vector3 pos, Vector3 vel, float size, float grow, float life, Color color, float alpha, float drag = 0.6f)
    {
        if (_amount < 0.5f && _rng.NextSingle() > _amount * 1.6f) return;
        Add(new Piece { Pos = pos, Vel = vel, Size = size, Grow = grow, Life = life, Color = Rgb(color), Alpha = alpha, Rot = R(-0.7f, 0.7f), Spin = R(-0.12f, 0.12f), Drag = drag, Image = (byte)(Smoke + _rng.Next(4)) });
    }

    /// <summary>One tongue of fire; call it again and again for something that burns.</summary>
    public void Flame(Vector3 pos, float size, float glow = 3.4f)
    {
        float tall = size * R(1.5f, 2.3f), rise = R(0.8f, 1.6f);
        Vector3 up = new Vector3(R(-0.22f, 0.22f), 1, R(-0.22f, 0.22f)).Normalized() * rise;
        Add(new Piece { Pos = pos + new Vector3(R(-0.35f, 0.35f) * size, tall * 0.42f, R(-0.35f, 0.35f) * size), Vel = up, Stretch = tall / rise, Size = size * 1.25f, Grow = 1.15f, Life = R(0.45f, 0.85f), Color = new Vector3(_rng.NextSingle(), 0, 0), Alpha = 1, Glow = glow, Image = Tongue });
        if (_rng.Next(6) == 0) Add(new Piece { Pos = pos + Vector3.Up * size * 0.5f, Size = size * 3.2f, Grow = 1, Life = 0.35f, Color = new Vector3(1, 0.5f, 0.2f), Alpha = 0.35f, Glow = 0.8f, Image = Glow });
    }

    /// <summary>Glowing bullet that flies from a to b.</summary>
    public void Tracer(Vector3 a, Vector3 b, Color color, float width)
    {
        Vector3 d = b - a;
        float len = d.Length();
        if (len < 1) return;
        const float speed = 300;
        Add(new Piece { Pos = a, Vel = d / len * speed, Life = MathF.Max(0.02f, (len - 3) / speed), Size = width, Grow = 1, Alpha = 1, Glow = 7, Stretch = 0.020f, Color = Rgb(color), Image = Spark });
    }

    /// <summary>Flash and smoke at the end of a barrel.</summary>
    public void Fired(Vector3 pos, Vector3 dir, float size, bool smoky)
    {
        Add(new Piece { Pos = pos + dir * size * 0.55f, Vel = dir * 0.01f, Life = 0.06f, Size = size * 0.6f, Grow = 1.25f, Alpha = 1, Glow = 7, Stretch = size * 120, Color = new Vector3(1, 0.80f, 0.46f), Image = Muzzle });
        Add(new Piece { Pos = pos + dir * 0.1f, Life = 0.05f, Size = size * 0.9f, Grow = 1, Alpha = 0.9f, Glow = 4, Color = new Vector3(1, 0.82f, 0.5f), Image = Glow });
        if (!smoky) return;
        for (int i = 0; i < 3; i++) Puff(pos + dir * (0.4f + i * 0.5f), dir * R(2, 7) + Vector3.Up * R(0.3f, 1), size * 0.5f, 2.6f, R(0.6f, 1.1f), new Color(0.62f, 0.6f, 0.57f), 0.42f, 2.2f);
        if (size > 2.5f) Light(pos, new Color(1, 0.75f, 0.4f), 3 + size * 0.5f, 10 + size * 3, 0.12f);
    }

    /// <summary>Glow that exists for this frame only, for engines and lamps.</summary>
    public void Now(Vector3 pos, float size, Color color, float glow, Vector3 along = default, byte image = Glow) =>
        _once.Add(new Piece { Pos = pos, Size = size, Color = Rgb(color), Glow = glow, Alpha = color.A, Image = image, Vel = along, Life = 1 });

    // ----- nuclear explosion --------------------------------------------------

    /// <summary>Builds the mushroom cloud: a rolling cap, a rising stem and a wave of dust along the ground.</summary>
    public void Nuclear(Vector3 pos, float radius)
    {
        Play("nuke", pos);
        NukeFlash = 1;
        float k = radius / 52;
        int cap = (int)(150 * MathF.Max(0.5f, _amount)), stem = (int)(76 * MathF.Max(0.5f, _amount)), surge = (int)(110 * MathF.Max(0.4f, _amount));
        for (int i = 0; i < cap; i++)
            Add(new Piece { Home = pos, Vel = new Vector3(R(0, Mathf.Tau), R(0, Mathf.Tau), MathF.Sqrt(_rng.NextSingle())), Life = R(17, 25), Size = R(13, 20) * k, Grow = 1.9f, Color = new Vector3(0.66f, 0.58f, 0.50f), Alpha = 0.95f, Glow = 6.5f, Rot = R(0, Mathf.Tau), Spin = R(-0.12f, 0.12f), Image = i % 7 < 5 ? Fire : (byte)(Smoke + _rng.Next(4)), Move = Motion.Cap, Gravity = k, Age = -R(0, 0.35f) });
        for (int i = 0; i < stem; i++)
            Add(new Piece { Home = pos, Vel = new Vector3(R(0, Mathf.Tau), _rng.NextSingle(), MathF.Sqrt(_rng.NextSingle())), Life = R(14, 22), Size = R(8, 13) * k, Grow = 1.8f, Color = new Vector3(0.60f, 0.52f, 0.44f), Alpha = 0.9f, Glow = 5.5f, Rot = R(0, Mathf.Tau), Spin = R(-0.15f, 0.15f), Image = i % 2 == 0 ? Fire : (byte)(Smoke + _rng.Next(4)), Move = Motion.Stem, Gravity = k, Age = -R(0.1f, 1.4f) });
        for (int i = 0; i < surge; i++)
            Add(new Piece { Home = pos, Vel = new Vector3(R(0, Mathf.Tau), R(0.72f, 1.06f), _rng.NextSingle()), Life = R(6, 12), Size = R(8, 13) * k, Grow = 2.3f, Color = new Vector3(0.58f, 0.50f, 0.41f), Alpha = 0.8f, Rot = R(0, Mathf.Tau), Spin = R(-0.2f, 0.2f), Image = (byte)(Smoke + _rng.Next(4)), Move = Motion.Surge, Gravity = k, Age = -R(0.1f, 0.5f) });
    }

    private static Vector3 Mushroom(in Piece p, float t)
    {
        float k = p.Gravity, rise = 1 - MathF.Exp(-t * 0.36f);
        float cx = MathF.Cos(p.Vel.X), cz = MathF.Sin(p.Vel.X);
        switch (p.Move)
        {
            case Motion.Cap:
            {
                float ring = (5 + 17 * (1 - MathF.Exp(-t * 0.30f))) * k, tube = (9 + 7 * rise) * k * (0.35f + 0.65f * p.Vel.Z), roll = p.Vel.Y - 3.4f * (1 - MathF.Exp(-t * 0.42f)) * 2;
                float r = MathF.Max(0, ring + MathF.Cos(roll) * tube);
                return p.Home + new Vector3(cx * r, (5 + 86 * rise) * k + MathF.Sin(roll) * tube * 0.8f, cz * r);
            }
            case Motion.Stem:
            {
                float h = p.Vel.Y * MathF.Min(1, 0.15f + t * 0.5f), r = (4.5f + 9 * MathF.Pow(1 - h, 4) + 5 * h * h * h) * p.Vel.Z * k;
                float turn = p.Vel.X + t * 0.22f;
                return p.Home + new Vector3(MathF.Cos(turn) * r, h * (3 + 82 * rise) * k, MathF.Sin(turn) * r);
            }
            default:
            {
                float r = 62 * k * p.Vel.Y * (1 - MathF.Exp(-t * 0.9f)) + 4;
                return p.Home + new Vector3(cx * r, (2.5f + p.Vel.Z * 6 * MathF.Min(1, t)) * k, cz * r);
            }
        }
    }

    // ----- every frame --------------------------------------------------------

    public void Update(float dt, Camera3D cam)
    {
        NukeFlash = MathF.Max(0, NukeFlash - dt * 0.42f);
        for (int i = 0; i < _lamps.Length; i++)
        {
            ref var l = ref _lamps[i];
            if (!l.Node.Visible) continue;
            l.Age += dt;
            float t = l.Age / l.Life;
            if (t >= 1) { l.Node.Visible = false; continue; }
            l.Node.LightEnergy = l.Power * (1 - t) * (1 - t);
        }

        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _pieces[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _pieces[i--] = _pieces[--_count]; continue; }
            if (p.Age < 0) continue;
            p.Rot += p.Spin * dt;
            if (p.Move != Motion.Free) { p.Pos = Mushroom(p, p.Age); continue; }
            if (p.Drag > 0) p.Vel *= MathF.Exp(-p.Drag * dt);
            p.Vel.Y -= p.Gravity * dt;
            p.Pos += p.Vel * dt;
            if (p.Gravity > 8 && p.Pos.Y < -0.5f) p.Age = p.Life;
        }

        Ribbons.Draw(dt, cam.GlobalPosition, Wind);

        // far pieces first, so that smoke covers what lies behind it
        int n = _count + _once.Count;
        if (_order.Length < n) { _order = new int[n * 2]; _keys = new float[n * 2]; }
        if (_buffer.Length < n * 16) _buffer = new float[n * 2 * 16];
        Vector3 eye = cam.GlobalPosition, look = -cam.GlobalTransform.Basis.Z;
        int m = 0;
        for (int i = 0; i < _count; i++) if (_pieces[i].Age >= 0) { _order[m] = i; _keys[m++] = -(_pieces[i].Pos - eye).Dot(look); }
        for (int i = 0; i < _once.Count; i++) { _order[m] = -1 - i; _keys[m++] = -(_once[i].Pos - eye).Dot(look); }
        Array.Sort(_keys, _order, 0, m);
        for (int i = 0; i < m; i++)
        {
            Piece p = _order[i] >= 0 ? _pieces[_order[i]] : _once[-1 - _order[i]];
            Write(i * 16, p, _order[i] < 0);
        }
        _once.Clear();
        int room = _buffer.Length / 16;
        if (_multi.InstanceCount != room) _multi.InstanceCount = room;
        _multi.VisibleInstanceCount = m;
        if (room > 0) RenderingServer.MultimeshSetBuffer(_multi.GetRid(), _buffer);
    }

    private void Write(int o, in Piece p, bool once)
    {
        float t = once ? 0 : p.Age / p.Life, size = p.Size * (1 + (p.Grow - 1) * MathF.Sqrt(t)), alpha = p.Alpha;
        bool puff = p.Image is >= Smoke and <= Smoke + 3;
        if (!once)
        {
            if (puff) alpha *= MathF.Min(1, t * 9) * (1 - t) * (1.35f - 0.35f * t);
            else if (p.Image is Ring or Dirt or Splash) alpha *= 1 - t * t;
            else if (p.Image == Tongue) { }
            else if (p.Image != Fire && p.Stretch < 0.03f || p.Image is Flash or Glow) alpha *= p.Image == Spark && p.Vel.LengthSquared() > 40000 ? 1 : 1 - t;
            else if (p.Image == Fire && p.Move != Motion.Free) alpha *= MathF.Min(1, p.Age * 2.5f) * MathF.Min(1, (1 - t) * 2.6f);
        }
        Vector3 axis = once ? p.Vel : p.Stretch > 0 ? p.Vel * p.Stretch : default;
        float age = p.Move != Motion.Free ? MathF.Min(1, 0.06f + 0.86f * MathF.Pow(MathF.Min(1, p.Age / 17f), 0.92f) * (p.Move == Motion.Stem ? 1.15f : 1)) : p.Image == Fire ? MathF.Pow(t, 1.3f) : t;
        float extra = p.Image switch { Tongue => 0.8f, Glow or Flash or Muzzle or Spark => 1, Ring => p.Glow > 0 ? 1 : 0.35f, _ => 0 };
        float glow = p.Glow;
        var b = _buffer;
        // columns of the matrix are spread over the three rows
        b[o] = axis.X; b[o + 1] = size; b[o + 2] = p.Color.X; b[o + 3] = p.Pos.X;
        b[o + 4] = axis.Y; b[o + 5] = p.Flat ? 1000 + p.Rot % Mathf.Tau : p.Rot; b[o + 6] = p.Color.Y; b[o + 7] = p.Pos.Y;
        b[o + 8] = axis.Z; b[o + 9] = p.Image; b[o + 10] = p.Color.Z; b[o + 11] = p.Pos.Z;
        b[o + 12] = alpha; b[o + 13] = glow; b[o + 14] = extra; b[o + 15] = Math.Clamp(age, 0, 0.999f);
    }

    public void Clear() { _count = 0; NukeFlash = 0; Ribbons.Clear(); }
}
