using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Audio;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>
/// Shows a running match. The rules advance in fixed steps of 1/20 second; this class advances them,
/// passes on what happened, and draws everything in between two steps so movement looks smooth.
/// </summary>
public partial class BattleScene : Node3D
{
    public World World { get; private set; } = null!;
    public int Me { get; private set; }
    public Player Player => World.Players[Me];
    public Quality Quality { get; private set; } = null!;

    public Materials Paint = null!;
    public TerrainView Terrain = null!;
    public SceneryView Scenery = null!;
    public SkyView Sky = null!;
    public Effects Fx = null!;
    public UnitRenderer Units = null!;
    public ProjectileView Shots = null!;
    public CameraRig Rig = null!;

    /// <summary>The camera of the small live picture while it is running.</summary>
    public Camera3D? SecondCamera;
    public SoundBoard Audio = null!;
    public Flyovers Flyovers = null!;
    public Sights Sights = null!;

    /// <summary>0..1 between the last two rule steps.</summary>
    public float Alpha { get; private set; }
    public double Clock { get; private set; }
    public float Speed = 1;
    public bool Paused;
    public bool SeeAll;
    public bool SatelliteView { get; private set; }
    public float Night { get; private set; }
    public float DustAmount { get; private set; }
    public Color DustColor { get; private set; }

    /// <summary>Everything that happened in the rules, in order. The interface listens here.</summary>
    public event Action<SimEvent>? Happened;
    public double StepMs { get; private set; }
    public double DrawMs { get; private set; }

    private double _left;
    private byte[] _fogNow = [],
        _fogWant = [];
    private Image _fogImage = null!;
    private ImageTexture _fogTex = null!;
    private readonly List<(double When, Action Run)> _later = [];
    private readonly Dictionary<int, (MeshInstance3D Node, ShaderMaterial Cloth, int Owner, ulong Frame)> _flags = [];
    private ulong _frame;
    private readonly Random _rng = new(21);

    public void Setup(World world, int me, Quality quality)
    {
        World = world;
        Me = me;
        Quality = quality;
        Name = "Battle";
        var biome = world.Data.Biomes[world.Location.Biome];
        Paint = new Materials(quality.SimpleShaders);
        AddChild(Audio = new SoundBoard { Name = "Audio" });
        AddChild(Flyovers = new Flyovers { Name = "Flyovers" });
        Flyovers.Setup(Audio);
        AddChild(Sky = new SkyView { Name = "Sky" });
        Sky.Setup(world, Paint, quality);
        AddChild(Terrain = new TerrainView { Name = "Terrain" });
        Terrain.Setup(world, Paint, quality);
        AddChild(Scenery = new SceneryView { Name = "Scenery" });
        Scenery.Setup(world, Paint, Terrain, quality);
        AddChild(Fx = new Effects { Name = "Effects" });
        Fx.Setup(quality, Sky);
        AddChild(Rig = new CameraRig { Name = "Camera" });
        Rig.Setup(world.Map, world.Players[me].Home);
        Shots = new ProjectileView(this);
        Units = new UnitRenderer(this);
        Sights = new Sights(this);
        Paint.SetArmies(world.Players, TeamColor);

        Night = world.Settings.Time switch
        {
            "night" => 1,
            "dusk" => 0.6f,
            "dawn" => 0.35f,
            _ => 0,
        };
        bool wet = world.Weather.Id is "rain" or "storm" or "fog";
        DustAmount =
            wet ? 0
            : world.Weather.Id is "snow" or "blizzard" ? 0.6f
            : world.Location.Biome is "desert" or "savanna" or "steppe" ? 1
            : 0.5f;
        DustColor = world.Weather.Id is "snow" or "blizzard"
            ? new Color(0.9f, 0.93f, 0.97f)
            : Earth(biome.Ground[1]).Lerp(new Color(0.80f, 0.72f, 0.60f), 0.5f);

        // the ground shakes when the shock wave arrives
        Fx.Shaken += (strength, at) => Later(Audio.Delay(at), () => Rig.Shake(strength, at));
        Flyovers.Struck += near => Rig.Shake(0.35f + near * 1.1f, Rig.Camera.GlobalPosition);
        Fx.Debris += Units.Throw;
        // thrown up into the air earth looks greyer than on the ground; in a city it is the dust of concrete
        var earth = world.Weather.Id is "snow" or "blizzard" ? new Color(0.50f, 0.47f, 0.44f) : Earth(biome.Ground[1]);
        earth = earth.Lerp(new Color(earth.Luminance, earth.Luminance, earth.Luminance), 0.5f).Darkened(0.08f);
        var concrete = new Color(0.46f, 0.445f, 0.425f);
        Fx.SoilAt = p =>
        {
            var at = World.Map.Clamp(p.ToSim(), 0);
            bool paved = World.Map.Kind[World.Map.IndexOf(at)] is Ground.Urban or Ground.Road or Ground.Bridge;
            return paved || p.Y - World.Map.HeightAt(at) > 5 ? concrete : earth;
        };
        Fx.Scorched += (p, r, soil) =>
        {
            var at = World.Map.Clamp(p.ToSim());
            float ground = World.Map.HeightAt(at);
            if (ground > -0.2f && p.Y - ground < 5 && World.Map.Kind[World.Map.IndexOf(at)] != Ground.Bridge)
            {
                Terrain.Scorch(at, r, 0.9f, soil);
                Scenery.Mow(at, r, s => V2.Distance(s, at) < r * 0.8f);
            }
        };
        Sky.Thunder += () => Later(0.4 + _rng.NextDouble() * 1.6, () => Audio.At("thunder", Rig.Focus + new Vector3(80, 60, -90), 4, 0.15f));

        _fogNow = new byte[world.Map.W * world.Map.H];
        _fogWant = new byte[_fogNow.Length];
        _fogImage = Image.CreateFromData(world.Map.W, world.Map.H, false, Image.Format.R8, _fogNow);
        _fogTex = ImageTexture.CreateFromImage(_fogImage);
        Paint.Share("fog_map", _fogTex);
        Paint.Share("fog_of_war", 1f);
        RefreshFog(true);
        foreach (var e in world.Entities)
            if (e.Def.IsBuilding)
                Settle(e);
        foreach (var f in world.Map.Fields)
            Scenery.Clear(f.Pos, 14);
        world.Events.Clear();
        var ambience = new Ambience { Name = "Ambience" };
        AddChild(ambience);
        ambience.Setup(this);
        // everything around the first picture has to be there at once
        Rig.Update(0);
        Terrain.Update(0, Rig.Camera.GlobalPosition, null, true);
        Scenery.Update(0, Rig.Camera.GlobalPosition, null, true);
    }

    /// <summary>The colour of bare earth in this landscape, taken from its picture.</summary>
    private static Color Earth(string ground)
    {
        if (App.Content.LoadImage("textures/ground/" + ground) is not { } img)
            return new Color(0.42f, 0.33f, 0.23f);
        img.Convert(Image.Format.Rgba8);
        img.Resize(8, 8, Image.Interpolation.Trilinear);
        Color sum = new(0, 0, 0);
        for (int i = 0; i < 64; i++)
            sum += img.GetPixel(i % 8, i / 8) / 64;
        return new Color(sum.R, sum.G, sum.B);
    }

    /// <summary>National colour, lifted a little so that it stays visible on the battlefield.</summary>
    public Color TeamColor(int player)
    {
        var p = World.Players[Math.Clamp(player, 0, World.Players.Count - 1)];
        if (p.IsNeutral)
            return Color.FromHtml("#c9c4b4");
        var c = Color.FromHtml(p.Country.Color);
        // two similar flags in one match: the later player switches to the second flag colour
        for (int i = 0; i < player; i++)
            if (!World.Players[i].IsNeutral && Close(TeamColor(i), c))
            {
                c = Color.FromHtml(p.Country.Accent);
                if (Close(TeamColor(i), c))
                    c = Color.FromHsv((c.H + 0.45f) % 1, 0.75f, 0.9f);
                break;
            }
        c.ToHsv(out float h, out float s, out float v);
        return Color.FromHsv(h, s, MathF.Max(v, 0.62f));
    }

    private static bool Close(Color a, Color b) => MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) < 0.5f;

    public void Order(Command c) => World.Commands.Enqueue(c);

    public bool CanSee(V2 p) => SeeAll || World.Vision.Visible(Me, World.Map.Clamp(p, 0));

    public void Later(double seconds, Action run) => _later.Add((Clock + seconds, run));

    // ----- main loop ----------------------------------------------------------------

    public override void _Process(double delta)
    {
        float real = (float)Math.Min(delta, 0.1);
        float dt = Paused ? 0 : real * Speed;
        Clock += dt;
        _frame++;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!Paused)
        {
            _left += dt;
            int steps = 0;
            while (_left >= World.Dt && steps < 6)
            {
                _left -= World.Dt;
                steps++;
                World.Step();
                foreach (var e in World.Events)
                    React(e);
                World.Events.Clear();
            }
            if (steps == 6)
                _left = 0;
        }
        Alpha = Math.Clamp((float)(_left / World.Dt), 0, 1);
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();

        for (int i = _later.Count - 1; i >= 0; i--)
            if (_later[i].When <= Clock)
            {
                var run = _later[i].Run;
                _later.RemoveAt(i);
                run();
            }
        Rig.Update(real);
        Sights.Update(real);
        RefreshFog(false);
        BlendFog(real);
        LivePicture();
        Sky.Update(dt, Rig.Focus, Rig.Camera.GlobalPosition);
        Hazards(dt);
        Flybys();
        Units.Draw(dt, Rig.Camera, SecondCamera);
        Flags();
        Vector3 eye = Rig.Camera.GlobalPosition;
        var second = SecondCamera?.GlobalPosition;
        Terrain.Update(dt, eye, second);
        Scenery.Update(dt, eye, second);
        Fx.Update(dt, Rig.Camera);
        if (Fx.NukeFlash > 0)
            Sky.Flash(MathF.Pow(Fx.NukeFlash, 2.5f));
        Audio.Listen(Rig.Focus, eye, Rig.Yaw);
        Engines();
        StepMs = StepMs * 0.95 + (t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency * 0.05;
        DrawMs = DrawMs * 0.95 + (System.Diagnostics.Stopwatch.GetTimestamp() - t1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency * 0.05;
    }

    /// <summary>Tells the ear about every engine in the air.</summary>
    private void Engines()
    {
        Flyovers.Begin();
        foreach (var e in World.Entities)
        {
            if (!e.Alive || !e.IsAirborne || e.Flight is not { } f || e.Def.Flight is not { } frame || e.Owner != Me && !CanSee(e.Pos))
                continue;
            bool propeller = frame.Shaft > 0;
            float power = propeller ? MathF.Sqrt(frame.Shaft / 15000) : MathF.Sqrt(frame.Thrust * (0.3f + 0.7f * f.Throttle) / 90);
            Flyovers.Hear(
                e.Id,
                e.PrevPos.To3(e.PrevAlt).Lerp(e.Pos.To3(e.Alt), Alpha),
                (e.Pos - e.PrevPos).To3(e.Alt - e.PrevAlt) * World.TicksPerSecond,
                new Flyovers.Engine(propeller ? "loop_prop" : "loop_jet", power, f.Burner)
            );
        }
        foreach (var p in World.Projectiles)
            if (p.Alive && p.Def.Projectile == ProjectileKind.Cruise && (p.Owner == Me || CanSee(World.Map.Clamp(p.Pos.To3().ToSim(), 0))))
                Flyovers.Hear(-p.Id, p.Prev.To3().Lerp(p.Pos.To3(), Alpha), p.Velocity.To3(), new Flyovers.Engine("loop_jet", 0.45f, false));
        foreach (var f in _flybys)
            if (f.Shown(Clock))
                Flyovers.Hear(1_000_000 + f.Id, f.At(Clock), f.Way * f.Speed, new Flyovers.Engine(f.Propellers ? "loop_prop" : "loop_jet", 1.8f, false));
        Flyovers.End(Paused);
    }

    public void SetSatellite(bool on)
    {
        SatelliteView = on;
        Rig.SetSatellite(on);
        Sky.FromOrbit(on);
        LivePicture();
    }

    /// <summary>Our satellites are looking at this moment: everything on the map is seen from above as it is right now.</summary>
    public bool Live => SatelliteView && (SeeAll || World.Vision.SatellitesWork(Me));

    private bool _live;

    private void LivePicture()
    {
        if (Live == _live)
            return;
        _live = Live;
        Paint.Share("satellite", _live ? 1f : 0f);
    }

    /// <summary>Clears the plot of a building of a base and digs it up. Town houses keep the trees in their gardens.</summary>
    private void Settle(Entity house)
    {
        if (house.Owner == World.NeutralId && house.Def.Population > 0 || house.Def.Open)
            return;
        Scenery.Clear(house);
        if (house.Owner != World.NeutralId)
            Terrain.Dig(house);
    }

    /// <summary>Brings ground and plants up to date after the rules ran without being watched.</summary>
    public void Resync()
    {
        foreach (var b in World.Map.Bridges)
            Terrain.ShowBridge(b);
        foreach (var e in World.Entities)
        {
            if (!e.Def.IsBuilding || e.Def.Open)
                continue;
            var (w, h) = World.Footprint(e.Def, e.Facing);
            Terrain.Reshape(e.CellX, e.CellY, w, h);
            Settle(e);
        }
    }

    private void Hazards(float dt)
    {
        foreach (var h in World.Hazards)
        {
            if (!CanSee(h.Pos))
                continue;
            float fade = Math.Clamp(h.Remaining / MathF.Max(1, h.Total) * 2, 0.2f, 1);
            if (h.Type != DamageType.Radiation)
                for (int i = Math.Min(14, 2 + (int)(h.Radius * 0.9f)); i > 0; i--)
                {
                    float a = i * 2.4f + h.Pos.X,
                        r = h.Radius * MathF.Sqrt((i * 0.618f + h.Pos.Y * 0.1f) % 1);
                    V2 q = World.Map.Clamp(h.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r, 0);
                    Fx.Flame(q.To3(MathF.Max(0, World.Map.SurfaceAt(q))), 1.5f + (i * 0.37f) % 1.4f, i * 0.31f, fade);
                }
            int n = (int)(dt * h.Radius * 0.5f * fade * Quality.Particles + _rng.NextSingle());
            for (int i = 0; i < n; i++)
            {
                float a = _rng.NextSingle() * Mathf.Tau,
                    r = MathF.Sqrt(_rng.NextSingle()) * h.Radius;
                V2 p = World.Map.Clamp(h.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r, 0);
                Vector3 at = p.To3(MathF.Max(0, World.Map.SurfaceAt(p)));
                if (h.Type == DamageType.Radiation)
                    Fx.Puff(at + Vector3.Up, new Vector3(0.5f, 0.6f, 0.2f), 8, 1.8f, 6.5f, new Color(0.60f, 0.68f, 0.34f), 0.11f);
                else
                    Fx.Puff(at + Vector3.Up * 2, new Vector3(0.7f, 3.4f, 0.2f), 2.8f, 3.4f, 5, new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.2f);
            }
        }
    }

    // ----- flags -------------------------------------------------------------------------------

    /// <summary>Called while drawing for every building with a flag pole in view.</summary>
    public void FlagAt(int entity, int owner, Vector3 pole, float size)
    {
        if (!_flags.TryGetValue(entity, out var f))
        {
            var (node, cloth) = Still.Cloth(Paint, size);
            AddChild(node);
            f = (node, cloth, -1, _frame);
        }
        if (f.Owner != owner)
        {
            f.Owner = owner;
            var tex = Content.Texture("flags/" + World.Players[owner].Country.Id);
            if (tex != null)
                f.Cloth.SetShaderParameter("flag_tex", tex);
        }
        f.Frame = _frame;
        f.Node.Visible = true;
        f.Node.GlobalPosition = pole + new Vector3(size * 0.75f, -size * 0.5f, 0);
        _flags[entity] = f;
    }

    private void Flags()
    {
        foreach (var (_, f) in _flags)
            if (f.Frame != _frame && f.Node.Visible)
                f.Node.Visible = false;
    }
}
