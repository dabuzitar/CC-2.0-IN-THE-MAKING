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
    private readonly List<Flyby> _flybys = [];
    private readonly List<(Vector3 To, double Lands)> _chutes = [];
    private readonly Dictionary<int, (MeshInstance3D Node, ShaderMaterial Cloth, int Owner, ulong Frame)> _flags = [];
    private ulong _frame;
    private readonly Random _rng = new(21);

    private sealed class Flyby
    {
        public Model Model = null!;
        public Vector3 From,
            To;
        public double Start;
        public float Speed;
        public int Player;
    }

    public void Setup(World world, int me, Quality quality)
    {
        World = world;
        Me = me;
        Quality = quality;
        Name = "Battle";
        var biome = world.Data.Biomes[world.Location.Biome];
        Paint = new Materials(quality.SimpleShaders);
        AddChild(Audio = new SoundBoard { Name = "Audio" });
        AddChild(Sky = new SkyView { Name = "Sky" });
        Sky.Setup(world, Paint, quality);
        AddChild(Terrain = new TerrainView { Name = "Terrain" });
        Terrain.Setup(world, Paint);
        AddChild(Scenery = new SceneryView { Name = "Scenery" });
        Scenery.Setup(world, Paint, Terrain, quality);
        AddChild(Fx = new Effects { Name = "Effects" });
        Fx.Setup(quality, Sky);
        AddChild(Rig = new CameraRig { Name = "Camera" });
        Rig.Setup(world.Map, world.Players[me].Home);
        Shots = new ProjectileView(this);
        Units = new UnitRenderer(this);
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

        Fx.Shaken += Rig.Shake;
        Fx.Debris += Units.Throw;
        Fx.Soil = world.Weather.Id is "snow" or "blizzard" ? new Color(0.50f, 0.47f, 0.44f) : Earth(biome.Ground[1]);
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
                Scenery.Clear(e);
        foreach (var f in world.Map.Fields)
            Scenery.Clear(f.Pos, 8);
        world.Events.Clear();
        var ambience = new Ambience { Name = "Ambience" };
        AddChild(ambience);
        ambience.Setup(this);
    }

    /// <summary>National colour, lifted a little so that it stays visible on the battlefield.</summary>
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
        RefreshFog(false);
        BlendFog(real);
        Sky.Update(dt, Rig.Focus, Rig.Camera.GlobalPosition);
        Hazards(dt);
        Flybys();
        Units.Draw(dt, Rig.Camera, SecondCamera);
        Flags();
        Scenery.Update(dt, Rig.Camera.GlobalPosition);
        Fx.Update(dt, Rig.Camera);
        if (Fx.NukeFlash > 0)
            Sky.Flash(MathF.Pow(Fx.NukeFlash, 2.5f));
        Audio.Listen(Rig.Focus, Rig.Camera.GlobalPosition, Rig.Yaw);
        StepMs = StepMs * 0.95 + (t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency * 0.05;
        DrawMs = DrawMs * 0.95 + (System.Diagnostics.Stopwatch.GetTimestamp() - t1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency * 0.05;
    }

    // ----- fog of war -----------------------------------------------------------------

    private int _fogRow;
    private bool[] _fogMoving = [];

    /// <summary>Brings the wanted brightness up to date, a part of the map in every picture, so that large maps stay fluent.</summary>
    private void RefreshFog(bool now)
    {
        var fog = Player.Fog;
        int w = World.Map.W,
            h = World.Map.H;
        if (_fogMoving.Length != h)
            _fogMoving = new bool[h];
        for (int k = now ? h : h / 10 + 1; k > 0; k--)
        {
            int y = _fogRow = (_fogRow + 1) % h,
                up = Math.Max(0, y - 1) * w,
                here = y * w,
                down = Math.Min(h - 1, y + 1) * w;
            bool moving = false;
            // a soft edge instead of square cells: every cell also counts its eight neighbours
            int before = SeeAll ? 6 : fog[up] + fog[here] + fog[down],
                middle = before;
            for (int x = 0; x < w; x++)
            {
                int n = Math.Min(w - 1, x + 1),
                    after = SeeAll ? 6 : fog[up + n] + fog[here + n] + fog[down + n];
                byte want = (byte)((before + middle + after) * 127 / 9);
                _fogWant[here + x] = want;
                moving |= want != _fogNow[here + x];
                before = middle;
                middle = after;
            }
            _fogMoving[y] |= moving;
        }
        if (now)
        {
            Array.Copy(_fogWant, _fogNow, _fogNow.Length);
            _fogImage.SetData(w, h, false, Image.Format.R8, _fogNow);
            _fogTex.Update(_fogImage);
        }
    }

    private void BlendFog(float dt)
    {
        int step = Math.Max(1, (int)(dt * 420)),
            w = World.Map.W;
        bool changed = false;
        for (int y = 0; y < _fogMoving.Length; y++)
        {
            if (!_fogMoving[y])
                continue;
            bool rest = false;
            for (int i = y * w; i < (y + 1) * w; i++)
            {
                int d = _fogWant[i] - _fogNow[i];
                if (d == 0)
                    continue;
                _fogNow[i] = (byte)(_fogNow[i] + Math.Clamp(d, -step, step));
                rest |= _fogNow[i] != _fogWant[i];
            }
            _fogMoving[y] = rest;
            changed = true;
        }
        if (!changed)
            return;
        _fogImage.SetData(World.Map.W, World.Map.H, false, Image.Format.R8, _fogNow);
        _fogTex.Update(_fogImage);
    }

    public void SetSeeAll(bool on)
    {
        SeeAll = on;
        RefreshFog(true);
    }

    public void SetSatellite(bool on)
    {
        SatelliteView = on;
        Rig.SetSatellite(on);
        Paint.Share("satellite", on ? 1f : 0f);
        Sky.FromOrbit(on);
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
            Scenery.Clear(e);
        }
    }

    // ----- reacting to the rules ---------------------------------------------------------

    private static float FlashSize(string sound) =>
        sound switch
        {
            "rifle" => 0.6f,
            "silenced" => 0.3f,
            "mg" => 0.8f,
            "autocannon" => 1.4f,
            "aa_gun" => 1.5f,
            "jet_gun" => 1.5f,
            "cannon" => 3.0f,
            "cannon_heavy" => 3.9f,
            "howitzer" => 4.2f,
            "howitzer_heavy" => 5.6f,
            "mortar" => 2.0f,
            "rocket" => 1.6f,
            "missile" => 1.6f,
            "missile_heavy" => 2.4f,
            "rocket_salvo" => 2.2f,
            "launch" => 5,
            _ => 0,
        };

    private void React(SimEvent e)
    {
        switch (e.Kind)
        {
            case SimEventKind.Shot:
                Shot(e);
                break;
            case SimEventKind.Explosion:
                Explode(e.Id, e.From.To3(), e.Size);
                break;
            case SimEventKind.Nuclear:
                Fx.Nuclear(e.From.To3(), e.Size);
                Scenery.Burn(e.From.To3().ToSim(), e.Size * 1.1f);
                Scenery.Knock(e.From.To3().ToSim(), e.Size * 1.7f, V2.Zero);
                Audio.Boom("nuke", e.From.To3());
                break;
            case SimEventKind.Launch:
            {
                Vector3 at = e.From.To3();
                Units.Muzzle(e.Entity, 1, out _, out _);
                Audio.At("launch", at, 8); // the blast itself belongs to the flight, see data/flights
                break;
            }
            case SimEventKind.Intercept:
                if (e.Size > 0)
                {
                    Fx.Play("airburst", e.To.To3(), 1.5f);
                    Audio.Boom("airburst", e.To.To3());
                }
                break;
            case SimEventKind.Crater:
            {
                V2 at = new(e.From.X, e.From.Z);
                var (cx, cy) = World.Map.CellOf(at - new V2(e.Size));
                int span = (int)(e.Size * 2 / GameMap.Cell) + 2;
                Terrain.Reshape(cx, cy, span, span);
                Terrain.Scorch(at, e.Size * 1.5f, 0.75f, 1);
                Scenery.Clear(at, e.Size * 0.7f);
                Scenery.Settle(at, e.Size + 4);
                break;
            }
            case SimEventKind.WellFire:
                Explode("fire", e.From.To3(), 9);
                break;
            case SimEventKind.Converted:
                Fx.Play("signal", e.From.To3() + Vector3.Up, 0.2f);
                break;
            case SimEventKind.Collapse when World.Get(e.Entity) is { Span: { } span }:
            {
                Terrain.ShowBridge(span);
                Vector3 at = span.Pos.To3(GameMap.DeckHeight);
                if (!CanSee(span.Pos))
                    break;
                Fx.Play("collapse_large", at, 1.1f);
                for (int i = -1; i <= 1; i++)
                    Fx.Play("water", (span.Pos + span.Dir * (i * span.Length * 0.3f)).To3(0), 1.3f);
                Units.Throw(at, 22, 1.4f);
                Audio.Boom("collapse_large", at);
                break;
            }
            case SimEventKind.Death or SimEventKind.Collapse:
                Units.OnDeath(e);
                if (
                    e.Kind == SimEventKind.Collapse && CanSee(new V2(e.From.X, e.From.Z))
                    || World.Data.Entities.TryGetValue(e.Id, out var dead)
                        && dead.Kind != EntityKind.Infantry
                        && !dead.Expendable
                        && CanSee(new V2(e.From.X, e.From.Z))
                )
                    Audio.Boom(
                        e.Kind == SimEventKind.Collapse
                            ? e.Size > 6
                                ? "collapse_large"
                                : "collapse_small"
                            : "vehicle_death",
                        e.From.To3()
                    );
                break;
            case SimEventKind.Created:
                if (World.Data.Entities.TryGetValue(e.Id, out var made) && made.IsBuilding && !made.Open)
                {
                    if (World.Get(e.Entity) is { } house)
                    {
                        Scenery.Clear(house);
                        var (hw, hh) = World.Footprint(made, house.Facing);
                        Terrain.Reshape(house.CellX, house.CellY, hw, hh);
                    }
                }
                break;
            case SimEventKind.CivilianHit:
                if (e.Id == "car" && CanSee(new V2(e.From.X, e.From.Z)))
                    Fx.Play("small", World.Map.Clamp(new V2(e.From.X, e.From.Z)).To3(World.Map.SurfaceAt(new V2(e.From.X, e.From.Z)) + 0.5f));
                break;
            case SimEventKind.Sold:
            case SimEventKind.BuildingFinished:
                if (World.Get(e.Entity)?.Span is { } mended)
                    Terrain.ShowBridge(mended);
                if (e.Player == Me)
                    for (int i = 0; i < 14; i++)
                        Fx.Puff(
                            e.From.To3() + new Vector3((_rng.NextSingle() - 0.5f) * 2 * e.Size, -2, (_rng.NextSingle() - 0.5f) * 2 * e.Size),
                            new Vector3((_rng.NextSingle() - 0.5f) * 8, 1.6f, (_rng.NextSingle() - 0.5f) * 8),
                            2.6f,
                            2.4f,
                            1.8f,
                            new Color(0.7f, 0.66f, 0.58f),
                            0.45f,
                            1.6f
                        );
                break;
            case SimEventKind.Operation:
                Operation(e);
                break;
        }
        Happened?.Invoke(e);
    }

    private void Shot(SimEvent e)
    {
        var d = World.Data.Weapons[e.Id];
        Vector3 from = e.From.To3(),
            to = e.To.To3(),
            origin = from;
        if (!CanSee(from.ToSim()) && e.Player != Me && !CanSee(to.ToSim()))
            return;
        bool bullet = d.Projectile == ProjectileKind.Bullet;
        float size = FlashSize(d.Sound);
        bool known = Units.Muzzle(e.Entity, bullet ? 0.25f : 1, out var muzzle, out var dir);
        if (known)
            from = muzzle;
        if (dir == Vector3.Zero)
            dir = (to - from).Normalized();
        if (size > 0)
            Fx.Fired(from, bullet ? (to - from).Normalized() : dir, size, !bullet || d.Sound == "autocannon" && _rng.Next(3) == 0);
        if (bullet)
        {
            bool heavy = size > 1;
            if (d.Effect == "beam")
            {
                Fx.Beam(from, to, new Color(0.45f, 1, 0.82f), 1.1f, 0.45f, 11);
                Fx.Play("beam", to);
                Audio.Shot(d, from);
                return;
            }
            if (heavy || _rng.Next(2) == 0)
                Fx.Tracer(from, to, e.Player % 2 == 0 ? new Color(1, 0.82f, 0.45f) : new Color(1, 0.55f, 0.32f), heavy ? 0.30f : 0.16f);
            if (e.Size > 0 && CanSee(to.ToSim()))
            {
                Fx.Play(d.Effect, to + new Vector3((_rng.NextSingle() - 0.5f) * 2, 0, (_rng.NextSingle() - 0.5f) * 2));
                if (heavy)
                    Audio.Boom("spark_big", to);
            }
        }
        else if (known)
            Shots.Launched(e.Entity, from, origin);
        Audio.Shot(d, from);
    }

    private void Explode(string effect, Vector3 pos, float splash)
    {
        V2 at = World.Map.Clamp(pos.ToSim(), 0);
        if (!CanSee(at) && splash < 11)
            return;
        float ground = World.Map.HeightAt(at),
            usual = effect switch
            {
                "small" => 2.2f,
                "medium" => 5,
                "large" => 8.5f,
                "huge" => 13,
                "buster" => 7,
                "fire" => 9.5f,
                "rod" => 14,
                _ => splash,
            };
        if (effect == "lightning")
            Fx.Lightning(at.To3(MathF.Max(0, ground)));
        float scale = usual <= 0 ? 1 : Math.Clamp(splash / usual, 0.8f, 1.35f);
        if (
            ground < -0.4f
            && pos.Y < 2
            && effect is "small" or "medium" or "large" or "huge" or "buster" or "fire" or "rod"
            && World.Map.Kind[World.Map.IndexOf(at)] != Ground.Bridge
        )
        {
            Fx.Play("water", pos with { Y = 0 }, Math.Clamp(splash / 5, 0.6f, 2));
            Audio.Boom("water", pos);
            scale *= 0.7f;
        }
        Fx.Play(effect, pos + Vector3.Up * 0.4f, scale);
        Audio.Boom(effect, pos);
        if (pos.Y - ground < 6 && splash > 2.5f)
            Scenery.Burn(at, splash * 0.8f);
    }

    private void Operation(SimEvent e)
    {
        V2 at = new(e.From.X, e.From.Z),
            to = new(e.To.X, e.To.Z);
        Vector3 pos = at.To3(World.Map.SurfaceAt(World.Map.Clamp(at)));
        if (!World.Data.Operations.TryGetValue(e.Id, out var o))
            return;
        switch (o.Effect)
        {
            case OperationEffect.Smoke:
                for (int i = 0; i < 170; i++)
                    Later(_rng.NextDouble() * o.Seconds * 0.8, () =>
                    {
                        float a = _rng.NextSingle() * Mathf.Tau,
                            r = MathF.Sqrt(_rng.NextSingle()) * o.Radius;
                        Fx.Puff(
                            pos + new Vector3(MathF.Cos(a) * r, 1.5f, MathF.Sin(a) * r),
                            new Vector3(0.7f, 0.25f, 0.3f),
                            8 + _rng.NextSingle() * 7,
                            1.9f,
                            6.5f,
                            new Color(0.78f, 0.79f, 0.80f) * (0.86f + 0.14f * _rng.NextSingle()),
                            0.42f,
                            0.3f
                        );
                    });
                break;
            case OperationEffect.Paradrop when CanSee(at) || e.Player == Me:
                Fly("bomber_cloudbreaker", World.Players[e.Player].Home, at, 46, 58, e.Player, 0);
                for (int i = 0; i < (int)o.Amount; i++)
                    _chutes.Add(((at + Geo.Dir(i * 2.4f) * (3 + i * 1.1f)).To3(pos.Y), Clock + 2.6 + i * 0.25));
                break;
            case OperationEffect.AirRaid:
                for (int i = 0; i < 3; i++)
                    Fly("bomber_cloudbreaker", at, to, 62, V2.Distance(at, to) / MathF.Max(1, o.Seconds), e.Player, (i - 1) * 16, true);
                break;
            case OperationEffect.RepairAll:
                foreach (var b in World.Of(e.Player))
                    if (b.Def.IsBuilding && CanSee(b.Pos))
                        Fx.Play("spark", b.Center.To3());
                break;
            case OperationEffect.DisableArea when CanSee(at) || e.Player == Me:
                Fx.Play("emp", pos + Vector3.Up * 6, o.Radius / 28);
                Audio.Boom("emp", pos);
                break;
            case OperationEffect.Storm:
                StormWall(pos, o);
                break;
            case OperationEffect.Convert when CanSee(at) || e.Player == Me:
                Fx.Play("signal", pos + Vector3.Up * 1.5f, o.Radius / 32);
                Audio.Boom("emp", pos);
                break;
        }
    }

    /// <summary>
    /// The storm machine: a wall of dark cloud turns around the target for as long as the lightning falls.
    /// It stays low and leaves the middle open, so the player can always see what is being hit.
    /// </summary>
    private void StormWall(Vector3 pos, OperationDef o)
    {
        for (int i = 0; i < 420; i++)
            Later(_rng.NextDouble() * (o.Seconds - 1), () =>
            {
                float a = _rng.NextSingle() * Mathf.Tau,
                    up = _rng.NextSingle();
                Vector3 side = new(MathF.Cos(a), 0, MathF.Sin(a)),
                    at = pos + side * o.Radius * (1.12f + 0.3f * up + 0.12f * _rng.NextSingle());
                at.Y = MathF.Max(0, World.Map.SurfaceAt(World.Map.Clamp(new V2(at.X, at.Z)))) + 3 + up * 30;
                float shade = 0.75f + 0.5f * _rng.NextSingle();
                Fx.Puff(at, new Vector3(-side.Z, 0.12f, side.X) * (9 + 5 * up), 24 + up * 16, 1.5f, 5.2f, new Color(0.20f, 0.22f, 0.27f) * shade, 0.85f, 0.05f);
            });
        for (int i = 0; i < 14; i++)
            Later(0.6 + _rng.NextDouble() * o.Seconds, () =>
            {
                float a = _rng.NextSingle() * Mathf.Tau;
                Fx.Play("storm_flash", pos + new Vector3(MathF.Cos(a) * o.Radius * 1.25f, 24, MathF.Sin(a) * o.Radius * 1.25f));
            });
    }

    /// <summary>Aircraft from outside the map that only pass over.</summary>
    private void Fly(string model, V2 from, V2 over, float height, float speed, int player, float side, bool timed = false)
    {
        V2 dir = Geo.Normalize(over - from),
            s = new V2(-dir.Y, dir.X) * side;
        if (dir == V2.Zero)
            dir = new V2(1, 0);
        float lead = timed ? speed * 1.6f : 2.6f * speed;
        V2 a = (timed ? from : over) - dir * lead + s,
            b = (timed ? over : over) + dir * 260 + s;
        _flybys.Add(
            new Flyby
            {
                Model = ModelLibrary.Get(model),
                From = a.To3(height),
                To = b.To3(height + 10),
                Start = Clock,
                Speed = MathF.Max(24, speed),
                Player = player,
            }
        );
        Audio.At("jet_pass", over.To3(20), 3);
    }

    private void Flybys()
    {
        var batch = Units.Batch;
        batch.Later.Clear();
        for (int i = _flybys.Count - 1; i >= 0; i--)
        {
            var f = _flybys[i];
            float gone = (float)(Clock - f.Start) * f.Speed,
                len = f.From.DistanceTo(f.To);
            if (gone > len)
            {
                _flybys.RemoveAt(i);
                continue;
            }
            Vector3 dir = (f.To - f.From) / len,
                side = dir.Cross(Vector3.Up).Normalized();
            var at = new Transform3D(new Basis(dir, side.Cross(dir), side), f.From + dir * gone);
            foreach (var part in f.Model.Parts)
                if (part.Mesh != null && part.Name != "gear")
                    batch.Later.Add((part.Mesh, Paint.Aircraft, at * part.Rest, f.Player));
            foreach (var m in f.Model.Marks)
                if (m.Name == "jet")
                    Fx.Now(at * m.Pos, 1.4f, new Color(1, 0.65f, 0.35f), 3, -dir * 4);
        }
        for (int i = _chutes.Count - 1; i >= 0; i--)
        {
            var (to, lands) = _chutes[i];
            float left = (float)(lands - Clock);
            if (left < -0.4f)
            {
                _chutes.RemoveAt(i);
                continue;
            }
            if (left > 5)
                continue;
            Vector3 p = to + new Vector3(MathF.Sin(left * 1.3f + i) * 0.8f, 2.2f + MathF.Max(0, left) * 9, left * 1.5f);
            foreach (var part in ModelLibrary.Get("parachute").Parts)
                if (part.Mesh != null)
                    batch.Later.Add((part.Mesh, Paint.Model, new Transform3D(Basis.Identity, p) * part.Rest, Me));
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
