using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Draws every unit, building, wreck and citizen, and moves their turrets, legs, wheels and rotors.</summary>
public sealed partial class UnitRenderer
{
    private enum Motion : byte
    {
        Fixed,
        Turret,
        Gun,
        Spin,
        Rotor,
        RotorDisc,
        TailRotor,
        Propeller,
        Gear,
        LegLeft,
        LegRight,
        Arm,
        Cargo,
        Crane,
        Pump,
        DoorLeft,
        DoorRight,
        Missile,
    }

    /// <summary>What the picture remembers about one entity between frames.</summary>
    private sealed class Look
    {
        public Model Model = null!;
        public Motion[] Motions = [];
        public Transform3D[] Global = [];
        public Transform3D Root;
        public Vector3 Up = Vector3.Up;
        public float Seed,
            Recoil,
            Elevation,
            Phase,
            Spin,
            Door,
            Smoke,
            Dust,
            Rotor,
            Bob,
            TrackLeft;
        public int Barrel;
        public ulong Frame;
        public bool OnScreen;
    }

    private sealed class Wreck
    {
        public Look Look = null!;
        public EntityDef Def = null!;
        public Transform3D[] Local = [];
        public Transform3D Root;
        public Vector3 Vel,
            Axis,
            TurretVel,
            TurretAxis,
            TurretPos;
        public float Age,
            Life,
            Turn,
            Ground,
            Seed,
            Smoke;
        public int Player,
            Turret = -1;
        public bool Popped,
            Landed;
    }

    private struct Chunk
    {
        public Vector3 Pos,
            Vel,
            Axis;
        public float Turn,
            Spin,
            Scale,
            Age,
            Life;
        public byte Kind;
        public bool Rest;
    }

    private readonly BattleScene _s;
    private readonly World _w;
    private readonly Batcher _batch;
    private readonly Dictionary<int, Look> _looks = [];
    private readonly Dictionary<Model, Motion[]> _motions = [];
    private readonly List<Wreck> _wrecks = [];
    private readonly List<Chunk> _chunks = [];
    private readonly Model[] _debris;
    private readonly StandardMaterial3D _disc;
    private readonly Random _rng = new(3);
    private Plane[] _frustum = [];
    private Vector3 _eye,
        _secondEye;
    private Plane[] _secondFrustum = [];
    private float _lod;
    private readonly Dictionary<int, Zone> _zones = [];
    private ulong _frame;
    private readonly List<int> _gone = [];

    public int Drawn { get; private set; }
    public Batcher Batch => _batch;

    public UnitRenderer(BattleScene scene)
    {
        _s = scene;
        _w = scene.World;
        _batch = new Batcher(scene) { Shadows = scene.Quality.ShadowSize > 0 };
        _lod = scene.Quality.LodDistance;
        foreach (var z in _w.Map.Zones)
            if (z.LandmarkId != 0)
                _zones[z.LandmarkId] = z;
        _debris = [ModelLibrary.Get("debris_a"), ModelLibrary.Get("debris_b"), ModelLibrary.Get("debris_c")];
        _disc = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(0.08f, 0.08f, 0.09f, 0.26f),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    // ----- helpers ------------------------------------------------------------

    private Motion[] MotionsOf(Model m)
    {
        if (_motions.TryGetValue(m, out var known))
            return known;
        // a second rotor or propeller is called rotor_2, rotor_2_blur, propeller_3 and so on
        return _motions[m] = [
            .. m.Parts.Select(p =>
                Numbers().Replace(p.Name, "") switch
                {
                    "gun" or "turret_gun" => Motion.Gun,
                    "spinner" or "dish" or "dish2" => Motion.Spin,
                    "rotor" => Motion.Rotor,
                    "rotor_blur" => Motion.RotorDisc,
                    "tail_rotor" => Motion.TailRotor,
                    "propeller" => Motion.Propeller,
                    "gear" => Motion.Gear,
                    "leg_l" => Motion.LegLeft,
                    "leg_r" => Motion.LegRight,
                    "arm" => Motion.Arm,
                    "cargo" => Motion.Cargo,
                    "crane" => Motion.Crane,
                    "pump" => Motion.Pump,
                    "door_l" => Motion.DoorLeft,
                    "door_r" => Motion.DoorRight,
                    "missile" => Motion.Missile,
                    _ => p.Name.EndsWith("_gun") ? Motion.Gun
                    : p.Name.StartsWith("turret") ? Motion.Turret
                    : Motion.Fixed,
                }
            ),
        ];
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"_\d+(?=_|$)")]
    private static partial System.Text.RegularExpressions.Regex Numbers();

    /// <summary>City buildings exist in five regional styles.</summary>
    private string ModelOf(EntityDef d) => ModelLibrary.Exists(d.Model) ? d.Model : d.Model + "_" + _w.Location.Style;

    private Look LookOf(Entity e)
    {
        if (_looks.TryGetValue(e.Id, out var l))
            return l;
        var model = ModelLibrary.Get(ModelOf(e.Def));
        l = new Look
        {
            Model = model,
            Motions = MotionsOf(model),
            Global = new Transform3D[model.Parts.Length],
            Seed = e.Id * 0.6180339f % 1,
            Phase = e.Id * 1.7f,
        };
        return _looks[e.Id] = l;
    }

    /// <summary>In the picture of the main camera, or in the small live picture.</summary>
    private bool InView(Vector3 center, float radius) =>
        Inside(_frustum, center, radius) || _secondFrustum.Length > 0 && Inside(_secondFrustum, center, radius);

    private static bool Inside(Plane[] frustum, Vector3 center, float radius)
    {
        foreach (var p in frustum)
            if (p.DistanceTo(center) > radius)
                return false;
        return true;
    }

    /// <summary>Squared distance to the nearer of the two cameras.</summary>
    private float Far(Vector3 at) =>
        _secondFrustum.Length == 0 ? at.DistanceSquaredTo(_eye) : MathF.Min(at.DistanceSquaredTo(_eye), at.DistanceSquaredTo(_secondEye));

    private static Transform3D Turn(Vector3 axis, float angle) => new(new Basis(axis, angle), Vector3.Zero);

    private static float Approach(float v, float to, float step) => Geo.Approach(v, to, step);

    /// <summary>May the player see this right now?</summary>
    public bool Shown(Entity e)
    {
        if (_s.SeeAll || e.Owner == _s.Me)
            return true;
        var me = _s.Player;
        // cities and landmarks are on every map, so everybody knows where they are
        if (e.Owner == _w.NeutralId)
            return e.Def.IsBuilding || me.Fog[_w.Map.IndexOf(e.Pos)] >= 1;
        if ((e.SeenBy & (1u << _s.Me)) != 0)
            return true;
        return _s.SatelliteView && _w.Vision.SatelliteDetail(_s.Me, e) >= (e.Def.IsBuilding ? 2 : 3);
    }

    // ----- main drawing ---------------------------------------------------------

    /// <param name="second">Camera of the live picture, if there is one.</param>
    public void Draw(float dt, Camera3D cam, Camera3D? second)
    {
        _frame++;
        Drawn = 0;
        _eye = cam.GlobalPosition;
        _frustum = [.. cam.GetFrustum()];
        _secondFrustum = second != null ? [.. second.GetFrustum()] : [];
        _secondEye = second?.GlobalPosition ?? _eye;
        _batch.Begin();
        foreach (var e in _w.Entities)
        {
            // bridges belong to the ground and are drawn there
            if (!e.Alive || e.Contained || e.Span != null || !Shown(e))
                continue;
            DrawEntity(e, dt);
        }
        DrawRemembered();
        DrawWrecks(dt);
        DrawChunks(dt);
        DrawPeople(dt);
        _s.Shots.Draw(dt, _batch, InView);
        foreach (var (mesh, mat, at, player) in _batch.Later)
            _batch.Add(mesh, mat, at, player, 0, 1000, 0.4f);
        _batch.End();
        if (_frame % 300 != 0)
            return;
        foreach (var (id, l) in _looks)
            if (_w.Get(id) == null && _frame - l.Frame > 200)
                _gone.Add(id);
        foreach (int id in _gone)
            _looks.Remove(id);
        _gone.Clear();
    }

    private void DrawEntity(Entity e, float dt)
    {
        var l = LookOf(e);
        float a = _s.Alpha,
            facing = Convert.LerpAngle(e.PrevFacing, e.Facing, a),
            alt = Mathf.Lerp(e.PrevAlt, e.Alt, a);
        V2 at = V2.Lerp(e.PrevPos, e.Pos, a);
        bool fresh = _frame - l.Frame > 2;
        l.Frame = _frame;
        var def = e.Def;
        Vector3 pos = at.To3(alt);
        float moved = V2.Distance(e.PrevPos, e.Pos) * World.TicksPerSecond;
        bool off = _w.Tick < e.DisabledUntil,
            unlit = off || def.IsBuilding && e.Owner != _w.NeutralId && _w.Players[e.Owner].Blackout;

        Basis basis = Convert.Facing(facing);
        switch (def.Kind)
        {
            case EntityKind.Vehicle:
            {
                // lean with the ground
                V2 f = Geo.Dir(facing),
                    s = new(-f.Y, f.X);
                float r = def.Radius * 0.6f;
                float front = _w.Map.SurfaceAt(_w.Map.Clamp(at + f * r, 0)),
                    back = _w.Map.SurfaceAt(_w.Map.Clamp(at - f * r, 0)),
                    left = _w.Map.SurfaceAt(_w.Map.Clamp(at - s * r, 0)),
                    right = _w.Map.SurfaceAt(_w.Map.Clamp(at + s * r, 0));
                Vector3 along = (f * (2 * r)).To3(front - back),
                    across = (s * (2 * r)).To3(right - left);
                Vector3 up = across.Cross(along).Normalized();
                l.Up = fresh ? up : l.Up.Lerp(up, 1 - MathF.Exp(-dt * 9)).Normalized();
                Vector3 x = (basis.X - l.Up * basis.X.Dot(l.Up)).Normalized();
                basis = new Basis(x, l.Up, x.Cross(l.Up));
                pos.Y = MathF.Max((front + back) / 2, alt - 0.3f);
                if (l.Recoil > 0)
                    basis *= new Basis(Vector3.Back, l.Recoil * 0.05f * (def.Role is Role.Tank or Role.HeavyTank or Role.Artillery ? 1 : 0.3f));
                break;
            }
            case EntityKind.Jet:
            {
                float climb = (e.Alt - e.PrevAlt) * World.TicksPerSecond;
                float bank = e.Air is { } air ? air.Bank : 0;
                l.Bob += (bank - l.Bob) * (1 - MathF.Exp(-dt * 6));
                basis = basis * new Basis(Vector3.Back, Math.Clamp(climb / MathF.Max(20, e.Speed), -0.5f, 0.5f)) * new Basis(Vector3.Right, l.Bob * 1.0f);
                break;
            }
            case EntityKind.Helicopter:
            case EntityKind.Drone:
            {
                float push = Math.Clamp(moved / MathF.Max(1, def.Speed), 0, 1.2f),
                    turn = Geo.Wrap(e.Facing - e.PrevFacing) * World.TicksPerSecond;
                l.Elevation += ((def.Kind == EntityKind.Helicopter ? -0.24f : -0.06f) * push - l.Elevation) * (1 - MathF.Exp(-dt * 3));
                l.Bob += (Math.Clamp(turn * 0.35f, -0.4f, 0.4f) - l.Bob) * (1 - MathF.Exp(-dt * 3));
                basis = basis * new Basis(Vector3.Back, l.Elevation) * new Basis(Vector3.Right, l.Bob);
                if (alt > 3)
                    pos.Y += MathF.Sin((float)_s.Clock * 1.3f + l.Seed * 9) * 0.25f;
                break;
            }
            case EntityKind.Ship:
            {
                float t = (float)_s.Clock,
                    k = 6 / MathF.Max(5, def.Radius);
                pos.Y = MathF.Sin(t * 0.9f + l.Seed * 7) * 0.12f;
                basis =
                    basis
                    * new Basis(Vector3.Right, MathF.Sin(t * 0.8f + l.Seed * 5) * 0.022f * k)
                    * new Basis(Vector3.Back, MathF.Sin(t * 0.63f + l.Seed * 3) * 0.012f * k + push(moved) * 0.02f * k);
                static float push(float m) => Math.Clamp(m / 12, 0, 1);
                break;
            }
            case EntityKind.Submarine:
                l.Bob = Approach(l.Bob, _w.Tick < e.RevealedUntil ? -0.4f : -1.5f, dt * 0.8f);
                pos.Y = l.Bob;
                break;
        }

        float size = def.ModelScale;
        l.Root = new Transform3D(basis.Scaled(Vector3.One * size), pos);
        float radius = MathF.Max(def.Radius * 1.5f, def.Height);
        l.OnScreen = InView(pos + Vector3.Up * def.Height * 0.4f, radius + (_batch.Shadows ? 14 : 2));
        if (l.Recoil > 0)
            l.Recoil = MathF.Max(0, l.Recoil - dt * 3.4f);
        Animate(e, l, dt, moved, off);
        if (!l.OnScreen)
            return;
        Drawn++;

        float hurt = def.Kind == EntityKind.Infantry ? 0 : Math.Clamp(1 - e.HealthShare, 0, 1);
        if (e.Site != null)
            hurt = e.Ruined ? 1 : 0;
        int owner = OwnerOf(e);
        int state =
            off ? 1
            : _w.Tick < e.FortifiedUntil ? 3
            : e.Owner == _s.Me && def.Stealth && _w.Tick >= e.RevealedUntil && e.Air is not { Phase: AirPhase.Parked or AirPhase.Taxi or AirPhase.TaxiIn } ? 2
            : unlit ? 5
            : 0;
        if (_s.SatelliteView && e.Owner != _s.Me && e.Owner != _w.NeutralId && (e.SeenBy & (1u << _s.Me)) == 0)
            state = _w.Vision.SatelliteDetail(_s.Me, e) >= 4 ? 0 : 4;
        if (def.Kind == EntityKind.Infantry)
        {
            DrawSquad(e, l, moved, state);
            return;
        }

        float clip = 1000;
        if (e.Site != null)
        {
            // a ruin still stands up to a third of its height
            float t = e.Ruined ? MathF.Max(0.3f, e.Site.Progress) : e.Site.Progress;
            clip = l.Model.Bounds.End.Y * MathF.Max(0.02f, t);
            Scaffold(e, l, t);
        }
        DrawParts(l, owner + 16 * state, hurt, clip, l.Seed, e.Site != null, def);
        if (def.Kind != EntityKind.Defence || e.Site == null)
            Atmosphere(e, l, dt, moved, off, unlit);
    }

    /// <summary>The monument of a city or trade route shows the colours of whoever holds the place.</summary>
    private int OwnerOf(Entity e) => _zones.TryGetValue(e.Id, out var z) && z.Owner >= 0 ? z.Owner : e.Owner;

    /// <summary>Three stages of detail: complete, simple, and hardly more than an outline for the satellite view.</summary>
    private Mesh? Shape(ModelPart part, float squared)
    {
        if (_lod > 0 && squared <= _lod * _lod)
            return part.Mesh;
        float edge = MathF.Max(300, _lod * 2.5f);
        return squared <= edge * edge ? part.Simple : ModelLibrary.Tiny(part.Simple!);
    }

    private void DrawParts(Look l, float code, float hurt, float clip, float seed, bool building, EntityDef? def)
    {
        float squared = Far(l.Root.Origin);
        bool air = def is { Kind: EntityKind.Jet or EntityKind.Drone };
        for (int i = 0; i < l.Model.Parts.Length; i++)
        {
            var part = l.Model.Parts[i];
            if (part.Mesh == null || l.Global[i].Basis.X == Vector3.Zero)
                continue;
            if (Shape(part, squared) is not { } mesh)
                continue;
            if (l.Motions[i] == Motion.RotorDisc)
            {
                _batch.Add(mesh, _disc, l.Global[i], 0, 0, 0, 0, false);
                continue;
            }
            Material mat = part.Own
                ?? (
                    part.Name == "leaves" ? _s.Paint.Leaves
                    : building ? _s.Paint.Site
                    : def is { IsBuilding: true } ? _s.Paint.Building
                    : air ? _s.Paint.Aircraft
                    : _s.Paint.Model
                );
            _batch.Add(mesh, mat, l.Global[i], code, hurt, building ? clip - (l.Global[i].Origin.Y - l.Root.Origin.Y) : clip, seed);
        }
    }

    // ----- moving parts -----------------------------------------------------------

    private static readonly Transform3D Hidden = new(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero);

    private void Animate(Entity e, Look l, float dt, float moved, bool off)
    {
        var def = e.Def;
        bool flying = def.IsAir && (e.Alt > 3.2f || e.Air is { Phase: AirPhase.Flying or AirPhase.TakeOff or AirPhase.Approach or AirPhase.Landing });
        bool powered = !off && !(def.IsBuilding && _w.Players[e.Owner].Blackout && def.Power < 0) && e.Site == null;
        if (powered)
            l.Spin += dt * 1.5f;
        l.Rotor += dt * (def.IsAir ? (flying ? 24 : MathF.Max(0, 6)) : 0) * (off ? 0.3f : 1);
        l.Phase += moved * dt * 2.3f;
        float turret = -Geo.Wrap(Convert.LerpAngle(e.PrevTurret, e.Turret, _s.Alpha) - Convert.LerpAngle(e.PrevFacing, e.Facing, _s.Alpha));

        float want = 0;
        if (def.Kind is not (EntityKind.Helicopter or EntityKind.Drone))
        {
            bool fighting = e.Target != 0 || e.Order.Kind == OrderKind.AttackGround;
            var foe = _w.Get(e.Target);
            want = def.Role switch
            {
                Role.Artillery => fighting ? 0.75f : 0.12f,
                Role.RocketArtillery => fighting ? 0.72f : 0.05f,
                Role.MissileLauncher => e.Order.Kind == OrderKind.AttackGround || l.Recoil > 0 ? (def.Id == "launcher_ballistic" ? 1.52f : 0.6f) : 0,
                Role.AntiAir or Role.Sam or Role.SamSite or Role.CoastalBattery or Role.InterceptorSite => fighting ? 0.55f : 0.2f,
                _ => foe is { IsAirborne: true } ? 0.6f
                : foe != null ? Math.Clamp((foe.Alt - e.Alt) / MathF.Max(8, V2.Distance(foe.Pos, e.Pos)), -0.1f, 0.5f)
                : 0,
            };
            l.Elevation = Approach(l.Elevation, want, dt * 1.1f);
        }
        bool open = e.Super is { } sup && (sup.Ready || l.Recoil > 0);
        l.Door = Approach(l.Door, open ? 1 : 0, dt * 0.5f);
        bool busy = e.Factory is { Queue.Count: > 0 } || e.Order.Kind == OrderKind.Build && moved < 0.5f;

        var parts = l.Model.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            var t = parts[i].Rest;
            switch (l.Motions[i])
            {
                case Motion.Turret:
                    t *= Turn(Vector3.Up, turret);
                    break;
                case Motion.Gun:
                    t = t * Turn(Vector3.Back, l.Elevation) * new Transform3D(Basis.Identity, new Vector3(-0.42f * l.Recoil, 0, 0));
                    break;
                case Motion.Spin:
                    t *= Turn(Vector3.Up, l.Spin);
                    break;
                case Motion.Rotor:
                    t *= Turn(Vector3.Up, l.Rotor);
                    break;
                case Motion.RotorDisc:
                    if (!flying)
                        t = Hidden;
                    break;
                case Motion.TailRotor:
                    t *= Turn(Vector3.Back, l.Rotor * 1.6f);
                    break;
                case Motion.Propeller:
                    t *= Turn(Vector3.Right, l.Rotor * 1.4f);
                    break;
                case Motion.Gear:
                    if (flying && def.Kind != EntityKind.Helicopter && e.Alt - MathF.Max(0, _w.Map.HeightAt(_w.Map.Clamp(e.Pos))) > 6)
                        t = Hidden;
                    break;
                case Motion.Arm:
                    t *= Turn(Vector3.Back, busy ? MathF.Sin((float)_s.Clock * 3) * 0.18f + 0.1f : 0);
                    break;
                case Motion.Cargo:
                    if (e.Harvest is not { Load: > 0 })
                        t = Hidden;
                    break;
                case Motion.Crane:
                    t *= busy ? Turn(Vector3.Up, MathF.Sin((float)_s.Clock * 0.5f + l.Seed * 6) * 0.9f) : Transform3D.Identity;
                    break;
                case Motion.Pump:
                    t *= Turn(Vector3.Back, powered ? MathF.Sin((float)_s.Clock * 1.9f + l.Seed * 6) * 0.24f : 0);
                    break;
                case Motion.DoorLeft:
                    t = new Transform3D(t.Basis, t.Origin + new Vector3(0, 0, -l.Door * 2.7f));
                    break;
                case Motion.DoorRight:
                    t = new Transform3D(t.Basis, t.Origin + new Vector3(0, 0, l.Door * 2.7f));
                    break;
                case Motion.Missile:
                    if (e.Weapons.Length > 0 && !e.Weapons[0].HasAmmo)
                        t = Hidden;
                    break;
            }
            int p = parts[i].Parent;
            l.Global[i] = (p >= 0 ? l.Global[p] : l.Root) * t;
        }
    }

    // ----- soldiers ------------------------------------------------------------------

    private static readonly Vector2[] Places = [new(0.9f, 0), new(-0.6f, 1.0f), new(-0.7f, -1.0f), new(-1.9f, 0.1f)];

    public static int SquadSize(EntityDef d) =>
        d.Role switch
        {
            Role.Rifle => 4,
            Role.Engineer => 1,
            _ => 3,
        };

    private void DrawSquad(Entity e, Look l, float moved, int state)
    {
        int full = SquadSize(e.Def),
            alive = Math.Clamp((int)MathF.Ceiling(full * e.HealthShare), 1, full);
        const float size = 1.42f; // a little larger than life, so they can be recognised from above
        bool fighting = e.Target != 0;
        for (int k = 0; k < alive; k++)
        {
            var place = full == 1 ? Vector2.Zero : Places[k];
            Vector3 at = l.Root.Origin + l.Root.Basis * new Vector3(place.X, 0, place.Y);
            at.Y = _w.Map.SurfaceAt(_w.Map.Clamp(at.ToSim(), 0));
            float phase = l.Phase * 1.25f + k * 2.1f,
                swing = moved > 0.3f ? MathF.Sin(phase) * 0.75f : 0,
                hop = moved > 0.3f ? MathF.Abs(MathF.Cos(phase)) * 0.06f : 0;
            var root = new Transform3D(l.Root.Basis.Scaled(Vector3.One * size), at + Vector3.Up * hop);
            if (!fighting && moved < 0.3f)
                root.Basis = new Basis(Vector3.Up, MathF.Sin((float)_s.Clock * 0.35f + k * 2 + l.Seed * 8) * 0.6f) * root.Basis;
            Figure(l, root, swing, e.Owner + 16 * state, 0, l.Seed + k * 0.21f);
        }
    }

    private void Figure(Look l, Transform3D root, float swing, float code, float hurt, float seed)
    {
        float squared = Far(root.Origin) * 2.5f;
        var parts = l.Model.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            var t = parts[i].Rest;
            if (l.Motions[i] == Motion.LegLeft)
                t *= Turn(Vector3.Back, swing);
            else if (l.Motions[i] == Motion.LegRight)
                t *= Turn(Vector3.Back, -swing);
            int p = parts[i].Parent;
            l.Global[i] = (p >= 0 ? l.Global[p] : root) * t;
            if (parts[i].Mesh != null && Shape(parts[i], squared) is { } mesh)
                _batch.Add(mesh, _s.Paint.Model, l.Global[i], code, hurt, 1000, seed);
        }
    }

    // ----- smoke, dust, engines ---------------------------------------------------------

    /// <param name="off">switched off by an electronic attack</param>
    /// <param name="unlit">no electricity for lamps</param>
    private void Atmosphere(Entity e, Look l, float dt, float moved, bool off, bool unlit)
    {
        var fx = _s.Fx;
        var def = e.Def;
        float night = _s.Night;
        bool flying = e.IsAirborne;
        float health = e.HealthShare;
        // engines and lamps
        foreach (var m in l.Model.Marks)
        {
            Vector3 at() => (m.Part >= 0 ? l.Global[m.Part] : l.Root) * m.Pos;
            switch (m.Name)
            {
                case "jet" when e.Air is { Phase: AirPhase.Parked or AirPhase.Taxi or AirPhase.TaxiIn }:
                    break;
                case "jet" when flying || e.Air is { Phase: AirPhase.TakeOff }:
                {
                    Vector3 back = -l.Root.Basis.X.Normalized();
                    float push = 0.75f + 0.25f * MathF.Sin((float)_s.Clock * 40 + l.Seed * 9);
                    fx.Now(at() + back * 1.1f, 0.85f, new Color(1, 0.55f, 0.22f, 0.85f), 3.4f, back * 3.6f * push);
                    fx.Now(at(), 1.0f, new Color(1, 0.7f, 0.4f, 0.8f), 2.6f);
                    break;
                }
                case "wake" when moved > 1.5f && _rng.NextSingle() < dt * 11:
                    fx.Puff(at() with { Y = 0.15f }, new Vector3(0, 0.1f, 0), 1.6f + def.Radius * 0.18f, 3.2f, 2.6f, new Color(0.88f, 0.94f, 0.96f), 0.30f);
                    break;
                case "smoke" when def.IsBuilding && !off && e.Site == null && _rng.NextSingle() < dt * 2.4f:
                    fx.Puff(at(), new Vector3(0.9f, 1.9f, 0.4f), 1.1f, 3.4f, 4.2f, new Color(0.62f, 0.62f, 0.63f), 0.30f, 0.1f);
                    break;
                // white clouds over cooling towers, only while the station runs
                case "steam" when def.IsBuilding && !off && e.Site == null && health > 0.3f && _rng.NextSingle() < dt * 3.2f:
                    fx.Puff(
                        at() + new Vector3(_rng.NextSingle() - 0.5f, 0, _rng.NextSingle() - 0.5f) * 2.4f,
                        new Vector3(1.3f, 3.1f, 0.5f),
                        4.6f,
                        7.5f,
                        6.5f,
                        new Color(0.93f, 0.94f, 0.95f),
                        0.42f,
                        0.05f
                    );
                    break;
                // burning gas at an oil field
                case "flare" when def.IsBuilding && e.Site == null:
                    fx.Flame(at() + Vector3.Up * 0.5f, 0.62f, l.Seed, 1);
                    break;
                case "flag" when def.IsBuilding && e.Site == null && OwnerOf(e) is var holder && holder != _w.NeutralId:
                    _s.FlagAt(e.Id, holder, at(), def.Role is Role.Headquarters or Role.Monument ? 3.2f : 2.2f);
                    break;
                case "light" when night > 0.4f && !unlit:
                    fx.Now(at(), 1.5f, new Color(1, 0.88f, 0.62f, 0.55f * night), 1.7f);
                    break;
                case "beacon" when night > 0.2f && !unlit && ((float)_s.Clock * 0.8f + l.Seed) % 1 < 0.5f:
                    fx.Now(at(), 1.6f, new Color(1, 0.16f, 0.1f, 0.8f), 2.4f);
                    break;
            }
        }
        if (_w.Tick < e.BurningUntil)
            Blaze(l, dt);
        // a damaged machine smokes, a dying one burns
        if (health < 0.5f && e.Site == null && (l.Smoke -= dt) <= 0)
        {
            l.Smoke = 0.08f + health * 0.3f;
            float spread = def.IsBuilding ? def.Radius * 0.6f : def.Radius * 0.25f;
            Vector3 p =
                l.Root.Origin
                + new Vector3((_rng.NextSingle() - 0.5f) * 2 * spread, def.Height * (def.IsBuilding ? 0.75f : 0.8f), (_rng.NextSingle() - 0.5f) * 2 * spread);
            fx.Puff(
                p + Vector3.Up * def.Radius * 0.1f,
                new Vector3(0.7f, 2.9f, 0.35f),
                1.3f + def.Radius * 0.2f,
                3.1f,
                3.8f,
                new Color(0.22f, 0.21f, 0.20f),
                0.55f,
                0.18f
            );
        }
        if (health < 0.36f && e.Site == null)
        {
            // fires break out one after the other and grow while the damage gets worse
            int fires = def.IsBuilding ? 5 : 2;
            for (int i = 0; i < fires; i++)
            {
                float a = (l.Seed + i * 0.618f) * Mathf.Tau,
                    r = def.Radius * (def.IsBuilding ? 0.15f + 0.42f * ((l.Seed * 7 + i * 0.37f) % 1) : 0.12f * i);
                fx.Flame(
                    l.Root * new Vector3(MathF.Cos(a) * r, def.Height * (def.IsBuilding ? 0.62f : 0.6f), MathF.Sin(a) * r),
                    0.8f + def.Radius * 0.13f,
                    l.Seed + i * 0.29f,
                    Math.Clamp((0.36f - health) * 9 - i * 0.5f, 0, 1)
                );
            }
        }
        if (def.Kind != EntityKind.Vehicle || moved < 2)
            return;
        // dust behind wheels and tracks
        if ((l.Dust -= dt) <= 0)
        {
            l.Dust = 0.16f;
            var kind = _w.Map.Kind[_w.Map.IndexOf(e.Pos)];
            bool paved = kind is Ground.Road or Ground.Urban or Ground.Bridge;
            if (_s.DustAmount > 0 && !paved)
                fx.Puff(
                    l.Root.Origin - l.Root.Basis.X * def.Radius * 0.8f + Vector3.Up * 0.4f,
                    new Vector3(0, 0.7f, 0),
                    1.2f,
                    2.8f,
                    1.5f,
                    _s.DustColor,
                    0.26f * _s.DustAmount * MathF.Min(1, moved / 9)
                );
            if (def.Move == MoveClass.Tracked)
            {
                V2 side = new(-e.Forward.Y, e.Forward.X);
                if (!paved)
                {
                    _s.Terrain.Track(e.Pos + side * 1.3f);
                    _s.Terrain.Track(e.Pos - side * 1.3f);
                }
                _s.Scenery.Knock(e.Pos, def.Radius * 0.75f, e.Forward);
            }
            else if (def.Radius > 2.8f)
                _s.Scenery.Knock(e.Pos, def.Radius * 0.6f, e.Forward);
        }
    }

    /// <summary>A burning oil well: a roaring column of fire and a black cloud that drifts far away.</summary>
    private void Blaze(Look l, float dt)
    {
        var fx = _s.Fx;
        Vector3 p = l.Root.Origin + Vector3.Up * 1.2f;
        l.Smoke -= dt;
        for (int i = 0; i < 4; i++)
            fx.Flame(p + Vector3.Up * (i * 2.6f), 3.2f + i * 0.9f, l.Seed + i * 0.23f, 1 - i * 0.12f);
        fx.Now(p + Vector3.Up * 4, 9, new Color(1, 0.55f, 0.2f, 0.35f), 2.2f);
        if (l.Smoke > 0)
            return;
        l.Smoke = 0.14f;
        fx.Puff(
            p + Vector3.Up * 10,
            new Vector3(1.8f + _rng.NextSingle(), 7 + _rng.NextSingle() * 3, 0.9f),
            4.2f,
            4.2f,
            9,
            new Color(0.045f, 0.04f, 0.038f),
            0.85f,
            0.12f
        );
    }

    private void Scaffold(Entity e, Look l, float progress)
    {
        if (e.Def.SizeX < 3 || progress > 0.97f)
            return;
        var frame = ModelLibrary.Get("scaffold");
        if (frame.Parts.Length == 0)
            return;
        float w = e.Def.SizeX * GameMap.Cell / 2 - 2.4f,
            h = e.Def.SizeY * GameMap.Cell / 2 - 2.4f,
            level = frame.Bounds.Size.Y;
        int floors = Math.Clamp((int)MathF.Ceiling(l.Model.Bounds.End.Y * MathF.Min(1, progress + 0.15f) / level), 1, 4);
        for (int k = 0; k < 4; k++)
        for (int f = 0; f < floors; f++)
        {
            var at = new Transform3D(Basis.Identity, new Vector3(k % 2 == 0 ? -w : w, f * level, k < 2 ? -h : h));
            foreach (var part in frame.Parts)
                _batch.Add(part.Mesh!, _s.Paint.Model, l.Root * at * part.Rest, 9, 0, 1000, 0.3f);
        }
        if (_rng.NextSingle() < 0.05f && _w.Tick - e.Site!.LastWorkTick < 30)
        {
            Vector3 p = l.Root * new Vector3((_rng.NextSingle() - 0.5f) * 2 * w, l.Model.Bounds.End.Y * progress, (_rng.NextSingle() - 0.5f) * 2 * h);
            _s.Fx.Play("spark", p);
        }
    }

    /// <summary>Enemy buildings that were seen earlier stay visible as a pale memory.</summary>
    private void DrawRemembered()
    {
        if (_s.SeeAll)
            return;
        foreach (var (id, g) in _s.Player.Known)
        {
            var e = _w.Get(id);
            if (e != null && Shown(e))
                continue;
            if (!_w.Data.Entities.TryGetValue(g.Def, out var def) || _w.Vision.Visible(_s.Me, g.Pos))
                continue;
            Vector3 pos = g.Pos.To3(MathF.Max(0.2f, _w.Map.HeightAt(g.Pos)));
            if (!InView(pos, def.Radius * 1.5f))
                continue;
            if (!_looks.TryGetValue(-id, out var l))
            {
                var model = ModelLibrary.Get(ModelOf(def));
                _looks[-id] = l = new Look
                {
                    Model = model,
                    Motions = MotionsOf(model),
                    Global = new Transform3D[model.Parts.Length],
                    Seed = 0.4f,
                };
                l.Root = new Transform3D(Convert.Facing(g.Facing), pos);
                for (int i = 0; i < model.Parts.Length; i++)
                    l.Global[i] =
                        (model.Parts[i].Parent >= 0 ? l.Global[model.Parts[i].Parent] : l.Root)
                        * (l.Motions[i] is Motion.Cargo or Motion.RotorDisc ? Hidden : model.Parts[i].Rest);
            }
            l.Frame = _frame;
            DrawParts(l, g.Owner + 16 * 4, 0, 1000, l.Seed, false, null);
        }
    }

    // ----- shots leave the barrel ---------------------------------------------------------

    /// <summary>Position and direction of the barrel that fires next. Also makes the gun kick back.</summary>
    public bool Muzzle(int id, float kick, out Vector3 pos, out Vector3 dir)
    {
        pos = dir = default;
        if (!_looks.TryGetValue(id, out var l) || _w.Get(id) is not { } e || _frame - l.Frame > 3)
            return false;
        l.Recoil = MathF.Max(l.Recoil, kick);
        dir = Geo.Dir(e.Weapons.Any(s => s.Mount.Turret) ? e.Turret : e.Facing).To3();
        int n = 0;
        foreach (var m in l.Model.Marks)
            if (m.Name == "muzzle")
                n++;
        if (e.Def.Kind == EntityKind.Infantry)
        {
            int k = l.Barrel++ % Math.Max(1, (int)MathF.Ceiling(SquadSize(e.Def) * e.HealthShare));
            var place = SquadSize(e.Def) == 1 ? Vector2.Zero : Places[k];
            pos = l.Root * new Vector3(place.X, 0, place.Y) + Vector3.Up * 1.95f + dir * 1.35f;
            return true;
        }
        if (n == 0)
        {
            pos = l.Root.Origin + Vector3.Up * e.Def.Height * 0.7f + dir * e.Def.Radius * 0.8f;
            return true;
        }
        int pick = l.Barrel++ % n;
        foreach (var m in l.Model.Marks)
            if (m.Name == "muzzle" && pick-- == 0)
            {
                pos = (m.Part >= 0 ? l.Global[m.Part] : l.Root) * m.Pos;
                break;
            }
        return true;
    }

    // ----- destruction ----------------------------------------------------------------------

    public void OnDeath(SimEvent ev)
    {
        if (!_looks.Remove(ev.Entity, out var l) || !_w.Data.Entities.TryGetValue(ev.Id, out var def))
            return;
        if (_frame - l.Frame > 3)
            return;
        Vector3 pos = l.Root.Origin;
        string effect = def.IsBuilding
            ? def.Radius > 6
                ? "collapse_large"
                : "collapse_small"
            : def.IsNaval
                ? "ship_death"
                : def.IsAir
                    ? "air_death"
                    : def.Kind == EntityKind.Vehicle
                        ? "vehicle_death"
                        : "";
        if (def.Expendable || def.Role == Role.Bridge)
            return;
        if (effect != "")
            _s.Fx.Play(
                effect,
                pos + Vector3.Up * MathF.Min(6, def.Height * 0.4f),
                def.IsNaval || def.IsBuilding ? Math.Clamp(def.Radius / 9, 0.6f, 1.6f) : Math.Clamp(def.Radius / 3.4f, 0.7f, 1.4f)
            );
        if (def.Kind == EntityKind.Infantry)
        {
            for (int k = 0; k < SquadSize(def); k++)
            {
                var place = SquadSize(def) == 1 ? Vector2.Zero : Places[k];
                Vector3 at = l.Root.Origin + l.Root.Basis * new Vector3(place.X, 0, place.Y);
                at.Y = _w.Map.SurfaceAt(_w.Map.Clamp(at.ToSim(), 0));
                float a = _rng.NextSingle() * Mathf.Tau;
                Bury(
                    l,
                    def,
                    ev.Player,
                    new Transform3D(l.Root.Basis.Scaled(Vector3.One * 1.42f), at),
                    5 + _rng.NextSingle() * 3,
                    new Vector3(MathF.Cos(a), 0, MathF.Sin(a))
                );
            }
            return;
        }
        var w = Bury(
            l,
            def,
            ev.Player,
            l.Root,
            def.IsBuilding ? 3.4f
                : def.IsNaval ? 8
                : 16,
            l.Root.Basis.X.Normalized()
        );
        if (def.IsAir)
        {
            w.Vel = l.Root.Basis.X.Normalized() * (def.Kind == EntityKind.Jet ? def.Speed * 0.65f : 7) + Vector3.Up * 2;
            w.Life = 9;
        }
        else if (def.Kind == EntityKind.Vehicle && w.Turret >= 0 && def.Role is Role.Tank or Role.HeavyTank or Role.Ifv && _rng.NextSingle() < 0.45f)
        {
            w.Popped = true;
            w.TurretVel = new Vector3((_rng.NextSingle() - 0.5f) * 9, 15 + _rng.NextSingle() * 8, (_rng.NextSingle() - 0.5f) * 9);
            w.TurretAxis = new Vector3(_rng.NextSingle() - 0.5f, 0.2f, _rng.NextSingle() - 0.5f).Normalized();
            w.TurretPos = l.Global[w.Turret].Origin;
        }
        if (def.IsBuilding)
        {
            _s.Scenery.Knock(pos.ToSim(), def.Radius + 4, V2.Zero);
            Rubble(pos, def.Radius, def.Height);
        }
    }

    private Wreck Bury(Look l, EntityDef def, int player, Transform3D root, float life, Vector3 axis)
    {
        var inv = l.Root.AffineInverse();
        var w = new Wreck
        {
            Look = l,
            Def = def,
            Player = player,
            Root = root,
            Life = life,
            Axis = axis,
            Seed = _rng.NextSingle(),
            Ground = root.Origin.Y,
        };
        w.Local = new Transform3D[l.Global.Length];
        for (int i = 0; i < w.Local.Length; i++)
        {
            if (def.Kind == EntityKind.Infantry)
            {
                var p = l.Model.Parts[i];
                w.Local[i] = (p.Parent >= 0 ? w.Local[p.Parent] : Transform3D.Identity) * p.Rest;
            }
            else
                w.Local[i] = l.Global[i].Basis.X == Vector3.Zero ? Hidden : inv * l.Global[i];
            if (l.Motions[i] == Motion.Turret && w.Turret < 0)
                w.Turret = i;
        }
        if (_wrecks.Count > 90)
            _wrecks.RemoveAt(0);
        _wrecks.Add(w);
        return w;
    }

    private bool Under(Model m, int part, int ancestor)
    {
        for (int p = part; p >= 0; p = m.Parts[p].Parent)
            if (p == ancestor)
                return true;
        return false;
    }

    private void DrawWrecks(float dt)
    {
        for (int k = _wrecks.Count - 1; k >= 0; k--)
        {
            var w = _wrecks[k];
            w.Age += dt;
            if (w.Age > w.Life)
            {
                _wrecks.RemoveAt(k);
                continue;
            }
            var root = w.Root;
            float hurt = 1;
            var def = w.Def;
            if (def.Kind == EntityKind.Infantry)
            {
                float fall = MathF.Min(1, w.Age / 0.4f);
                root.Basis = new Basis(w.Axis, fall * fall * 1.5f) * root.Basis;
                root.Origin.Y -= MathF.Max(0, w.Age - w.Life + 1.5f) * 0.35f - 0.12f * fall;
                hurt = 0;
            }
            else if (def.IsBuilding)
            {
                float t = w.Age / w.Life;
                root.Origin.Y -= t * t * (def.Height + 3);
                root.Basis = new Basis(w.Axis, t * t * 0.22f) * root.Basis;
                if (_rng.NextSingle() < dt * 26)
                    _s.Fx.Puff(
                        w.Root.Origin + new Vector3((_rng.NextSingle() - 0.5f) * 2 * def.Radius, 0.6f, (_rng.NextSingle() - 0.5f) * 2 * def.Radius),
                        new Vector3((_rng.NextSingle() - 0.5f) * 9, 1.8f, (_rng.NextSingle() - 0.5f) * 9),
                        3.4f,
                        2.6f,
                        3,
                        new Color(0.55f, 0.51f, 0.46f),
                        0.62f,
                        1.4f
                    );
            }
            else if (def.IsNaval)
            {
                float t = w.Age / w.Life;
                root.Origin.Y -= t * t * (def.Height + 3);
                root.Basis = new Basis(w.Axis, t * 0.55f) * new Basis(root.Basis.Z.Normalized(), t * 0.3f) * root.Basis;
                if (t < 0.8f && _rng.NextSingle() < dt * 9)
                    _s.Fx.Puff(w.Root.Origin + Vector3.Up * 2, new Vector3(0.7f, 3, 0.3f), 3, 2.8f, 4, new Color(0.1f, 0.1f, 0.1f), 0.7f, 0.2f);
            }
            else if (def.IsAir)
            {
                if (!w.Landed)
                {
                    w.Vel += Vector3.Down * 15 * dt;
                    w.Turn += dt * (def.Kind == EntityKind.Helicopter ? 5 : 3.2f);
                    w.Root.Origin += w.Vel * dt;
                    root.Origin = w.Root.Origin;
                    root.Basis = (def.Kind == EntityKind.Helicopter ? new Basis(Vector3.Up, w.Turn) : new Basis(w.Vel.Normalized(), w.Turn)) * root.Basis;
                    if ((w.Smoke -= dt) <= 0)
                    {
                        w.Smoke = 0.03f;
                        _s.Fx.Puff(root.Origin, Vector3.Up, 1.7f, 2.8f, 3.4f, new Color(0.1f, 0.1f, 0.1f), 0.75f);
                    }
                    _s.Fx.Flame(root.Origin, 1.9f, w.Turn);
                    float ground = _w.Map.SurfaceAt(_w.Map.Clamp(root.Origin.ToSim(), 0));
                    if (root.Origin.Y <= MathF.Max(0, ground))
                    {
                        _s.Fx.Play(ground < -0.3f ? "water" : "medium", root.Origin with { Y = MathF.Max(0, ground) }, 1.2f);
                        _s.Audio.Boom("medium", root.Origin);
                        _wrecks.RemoveAt(k);
                        continue;
                    }
                }
            }
            else
            {
                root.Origin.Y -= MathF.Max(0, w.Age - w.Life + 3) * 0.7f;
                if (w.Age < w.Life - 6 && (w.Smoke -= dt) <= 0)
                {
                    w.Smoke = 0.16f + w.Age * 0.02f;
                    _s.Fx.Puff(root.Origin + Vector3.Up * 1.8f, new Vector3(0.6f, 2.8f, 0.3f), 1.6f, 3.2f, 4.5f, new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.2f);
                }
                float burning = Math.Clamp((w.Life - 7 - w.Age) * 0.25f, 0, 1);
                _s.Fx.Flame(root.Origin + Vector3.Up * 0.9f, 1.1f + def.Radius * 0.22f, w.Axis.X + w.Axis.Z, burning);
                if (w.Popped)
                {
                    if (w.TurretPos.Y > w.Ground + 0.4f || w.TurretVel.Y > 0)
                    {
                        w.TurretVel += Vector3.Down * 26 * dt;
                        w.TurretPos += w.TurretVel * dt;
                        w.Turn += dt * 6;
                    }
                    else
                        w.TurretPos.Y = MathF.Min(w.TurretPos.Y, w.Ground + 0.4f) - MathF.Max(0, w.Age - w.Life + 3) * dt;
                }
            }
            if (!InView(root.Origin, def.Radius * 2 + 8))
                continue;
            float squared = Far(root.Origin);
            for (int i = 0; i < w.Local.Length; i++)
            {
                var part = w.Look.Model.Parts[i];
                if (part.Mesh == null || w.Local[i].Basis.X == Vector3.Zero || w.Look.Motions[i] == Motion.RotorDisc)
                    continue;
                var g = root * w.Local[i];
                if (w.Popped && Under(w.Look.Model, i, w.Turret))
                {
                    var pivot = (root * w.Local[w.Turret]).Origin;
                    g = new Transform3D(new Basis(w.TurretAxis, w.Turn), w.TurretPos) * new Transform3D(Basis.Identity, -pivot) * g;
                }
                if (Shape(part, squared) is { } shape)
                    _batch.Add(shape, part.Own ?? (part.Name == "leaves" ? _s.Paint.Leaves : _s.Paint.Model), g, w.Player, hurt, 1000, w.Seed);
            }
        }
    }

    // ----- flying bits ------------------------------------------------------------------------

    public void Throw(Vector3 pos, int count, float scale)
    {
        for (int i = 0; i < count && _chunks.Count < 420; i++)
        {
            float a = _rng.NextSingle() * Mathf.Tau,
                s = (4 + _rng.NextSingle() * 15) * MathF.Sqrt(scale);
            _chunks.Add(
                new Chunk
                {
                    Pos = pos + Vector3.Up,
                    Vel = new Vector3(MathF.Cos(a) * s, 9 + _rng.NextSingle() * 17 * MathF.Sqrt(scale), MathF.Sin(a) * s),
                    Axis = new Vector3(_rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f).Normalized(),
                    Spin = 4 + _rng.NextSingle() * 11,
                    Scale = (0.3f + _rng.NextSingle() * 0.65f) * MathF.Min(1.6f, scale),
                    Life = 5 + _rng.NextSingle() * 5,
                    Kind = (byte)_rng.Next(3),
                }
            );
        }
    }

    private void Rubble(Vector3 pos, float radius, float height)
    {
        int n = (int)MathF.Min(26, radius * 2.2f);
        for (int i = 0; i < n && _chunks.Count < 420; i++)
        {
            float a = _rng.NextSingle() * Mathf.Tau,
                r = MathF.Sqrt(_rng.NextSingle()) * radius * 0.85f;
            var p = pos.ToSim() + new V2(MathF.Cos(a), MathF.Sin(a)) * r;
            _chunks.Add(
                new Chunk
                {
                    Pos = p.To3(_w.Map.SurfaceAt(_w.Map.Clamp(p)) + 0.2f),
                    Axis = new Vector3(_rng.NextSingle() - 0.5f, 1, _rng.NextSingle() - 0.5f).Normalized(),
                    Turn = a * 3,
                    Scale = 0.9f + _rng.NextSingle() * MathF.Min(2.2f, 0.7f + height * 0.06f),
                    Life = 50 + _rng.NextSingle() * 30,
                    Kind = (byte)(i % 4 == 0 ? 0 : 1),
                    Rest = true,
                }
            );
        }
    }

    private void DrawChunks(float dt)
    {
        for (int i = _chunks.Count - 1; i >= 0; i--)
        {
            var c = _chunks[i];
            c.Age += dt;
            if (c.Age > c.Life)
            {
                _chunks.RemoveAt(i);
                continue;
            }
            if (!c.Rest)
            {
                c.Vel.Y -= 25 * dt;
                c.Pos += c.Vel * dt;
                c.Turn += c.Spin * dt;
                float ground = _w.Map.HeightAt(_w.Map.Clamp(c.Pos.ToSim(), 0));
                if (c.Pos.Y < ground + 0.15f)
                {
                    c.Pos.Y = ground + 0.15f;
                    if (ground < -0.2f)
                    {
                        _chunks.RemoveAt(i);
                        continue;
                    }
                    if (MathF.Abs(c.Vel.Y) < 6)
                        c.Rest = true;
                    c.Vel = new Vector3(c.Vel.X * 0.45f, -c.Vel.Y * 0.3f, c.Vel.Z * 0.45f);
                    c.Spin *= 0.5f;
                }
            }
            _chunks[i] = c;
            Vector3 at = c.Pos + Vector3.Down * MathF.Max(0, c.Age - c.Life + 2) * 0.5f;
            if (!InView(at, 3))
                continue;
            foreach (var part in _debris[c.Kind].Parts)
                _batch.Add(
                    part.Simple!,
                    _s.Paint.Model,
                    new Transform3D(new Basis(c.Axis, c.Turn).Scaled(Vector3.One * c.Scale), at) * part.Rest,
                    9,
                    0.55f,
                    1000,
                    c.Scale
                );
        }
    }

    // ----- citizens -------------------------------------------------------------------------------

    private static readonly string[] Cars = ["car_a", "car_b", "car_c", "car_d", "car_a", "car_b", "car_bus", "car_c"],
        People = ["civilian_a", "civilian_b", "civilian_c", "civilian_d"];
    private readonly Dictionary<string, Look> _public = [];

    private void DrawPeople(float dt)
    {
        var fog = _s.Player.Fog;
        var all = _w.City.People;
        for (int i = 0; i < all.Length; i++)
        {
            ref var c = ref all[i];
            if (!c.Alive || (!_s.SeeAll && fog[_w.Map.IndexOf(c.Pos)] != 2))
                continue;
            V2 at = V2.Lerp(c.Prev, c.Pos, _s.Alpha);
            Vector3 pos = at.To3(_w.Map.SurfaceAt(at));
            float far = Far(pos);
            if (far > (c.Car ? 420 * 420 : 230 * 230) || !InView(pos, 4))
                continue;
            string id = c.Car ? Cars[c.Look % Cars.Length] : People[c.Look % People.Length];
            if (!_public.TryGetValue(id, out var l))
            {
                var m = ModelLibrary.Get(id);
                _public[id] = l = new Look
                {
                    Model = m,
                    Motions = MotionsOf(m),
                    Global = new Transform3D[m.Parts.Length],
                };
            }
            float speed = V2.Distance(c.Prev, c.Pos) * World.TicksPerSecond;
            var root = new Transform3D(Convert.Facing(c.Facing).Scaled(Vector3.One * (c.Car ? 1 : 1.35f)), pos);
            Figure(l, root, speed > 0.2f ? MathF.Sin((float)_s.Clock * (3 + speed * 1.8f) + i) * 0.6f : 0, 9, 0, (i * 0.137f) % 1);
            if (c.Car && _s.Night > 0.4f)
            {
                V2 f = Geo.Dir(c.Facing);
                _s.Fx.Now(pos + f.To3() * 2.4f + Vector3.Up * 0.7f, 1.1f, new Color(1, 0.92f, 0.72f, 0.6f), 1.7f);
            }
        }
    }
}
