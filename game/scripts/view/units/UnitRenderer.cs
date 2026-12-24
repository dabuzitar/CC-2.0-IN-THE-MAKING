using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Draws every unit, building, wreck and citizen. The other files of this class hold the details of each kind.</summary>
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
            Bob;
        public V2 TrackFrom;
        public int Barrel;

        /// <summary>Movement through the air in metres per second, and the trails that the aircraft draws.</summary>
        public Vector3 Velocity;
        public Ribbons.Ribbon? TipLeft,
            TipRight,
            Boost,
            Smoulder;
        public ulong Frame;
        public bool OnScreen;
    }

    private sealed class Wreck
    {
        /// <summary>The unit it was.</summary>
        public int Id;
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
        public Ribbons.Ribbon? Trail;
        public int Player,
            Turret = -1;
        public bool Popped;

        /// <summary>An aircraft that has hit the ground and burns there.</summary>
        public bool Down;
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
        PrepareAir();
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

    /// <summary>City buildings exist in five regional styles, and often in several versions: house_western, house_western_b, house_western_c.</summary>
    /// <param name="which">Any number that stays the same for this building.</param>
    private string ModelOf(EntityDef d, int which)
    {
        if (ModelLibrary.Exists(d.Model))
            return d.Model;
        string plain = d.Model + "_" + _w.Location.Style;
        if (!_versions.TryGetValue(plain, out var all))
            _versions[plain] = all = [plain, .. new[] { "_b", "_c", "_d", "_e", "_f" }.Select(e => plain + e).TakeWhile(ModelLibrary.Exists)];
        // neighbours have consecutive numbers, so each one gets another version than the last
        return all[(which + which / 7) % all.Length];
    }

    private readonly Dictionary<string, string[]> _versions = [];

    private Look LookOf(Entity e)
    {
        if (_looks.TryGetValue(e.Id, out var l))
            return l;
        var model = ModelLibrary.Get(ModelOf(e.Def, e.Id));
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
        // cities and landmarks are on every map, so everybody knows where they are
        if (e.Owner == _w.NeutralId)
            return true;
        return _w.Vision.Shown(_s.Me, e) || _s.SatelliteView && _w.Vision.SatelliteDetail(_s.Me, e) >= 2;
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
            case EntityKind.Jet or EntityKind.Helicopter or EntityKind.Drone when e.Flight != null:
                basis = Attitude(e, basis);
                break;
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
        // the shadow of something high above the ground can be in the picture while the thing itself is not
        l.OnScreen = InView(pos + Vector3.Up * def.Height * 0.4f, radius + (_batch.Shadows ? 14 + (def.IsAir ? alt * 0.7f : 0) : 2));
        if (l.Recoil > 0)
            l.Recoil = MathF.Max(0, l.Recoil - dt * 3.4f);
        Animate(e, l, dt, moved, off);
        if (e.Flight != null)
            Airflow(e, l, dt);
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
            : _s.Sights.StateOf(e.Id, unlit ? 5 : 0);
        if (def.Kind == EntityKind.Infantry)
        {
            if (e.Riding)
                DrawLorry(e, l, state);
            else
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
            Emit(e, l, dt, moved, off, unlit);
    }

    /// <summary>The monument of a city or trade route shows the colours of whoever holds the place.</summary>
    private int OwnerOf(Entity e) => _zones.TryGetValue(e.Id, out var z) && z.Owner >= 0 ? z.Owner : e.Owner;

    /// <summary>Three stages of detail: complete, simple, and hardly more than an outline for the satellite view.</summary>
    private Mesh? Shape(ModelPart part, float squared, bool building = false)
    {
        // there are few buildings, and their windows can be seen from further away
        float near = building ? _lod * 2.2f : _lod;
        if (_lod > 0 && squared <= near * near)
            return part.Mesh;
        float edge = MathF.Max(700, near * 2.5f);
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
            if (Shape(part, squared, def is { IsBuilding: true }) is not { } mesh)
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
            _batch.Add(mesh, mat, l.Global[i], code, hurt, building ? clip - (l.Global[i].Origin.Y - l.Root.Origin.Y) / def!.ModelScale : clip, seed);
        }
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
        int floors = Math.Clamp((int)MathF.Ceiling(l.Model.Bounds.End.Y * e.Def.ModelScale * MathF.Min(1, progress + 0.15f) / level), 1, 6);
        var root = new Transform3D(l.Root.Basis.Orthonormalized(), l.Root.Origin);
        for (int k = 0; k < 4; k++)
        for (int f = 0; f < floors; f++)
        {
            var at = new Transform3D(Basis.Identity, new Vector3(k % 2 == 0 ? -w : w, f * level, k < 2 ? -h : h));
            foreach (var part in frame.Parts)
                _batch.Add(part.Mesh!, _s.Paint.Model, root * at * part.Rest, 9, 0, 1000, 0.3f);
        }
        if (_rng.NextSingle() < 0.05f && _w.Tick - e.Site!.LastWorkTick < 30)
        {
            Vector3 p = root * new Vector3((_rng.NextSingle() - 0.5f) * 2 * w, e.Def.Height * progress, (_rng.NextSingle() - 0.5f) * 2 * h);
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
                var model = ModelLibrary.Get(ModelOf(def, id));
                _looks[-id] = l = new Look
                {
                    Model = model,
                    Motions = MotionsOf(model),
                    Global = new Transform3D[model.Parts.Length],
                    Seed = 0.4f,
                };
                l.Root = new Transform3D(Convert.Facing(g.Facing).Scaled(Vector3.One * def.ModelScale), pos);
                for (int i = 0; i < model.Parts.Length; i++)
                    l.Global[i] =
                        (model.Parts[i].Parent >= 0 ? l.Global[model.Parts[i].Parent] : l.Root)
                        * (l.Motions[i] is Motion.Cargo or Motion.RotorDisc ? Hidden : model.Parts[i].Rest);
            }
            l.Frame = _frame;
            DrawParts(l, g.Owner + 16 * _s.Sights.StateOf(id, 4), 0, 1000, l.Seed, false, null);
        }
    }

    // ----- shots leave the barrel ---------------------------------------------------------

    /// <summary>
    /// Position and direction of the barrel that fires next. Also makes the gun kick back.
    /// Missiles leave from the marks called "rail" where a model has them, for example a lorry with tubes beside a heavy gun.
    /// </summary>
    public bool Muzzle(int id, float kick, out Vector3 pos, out Vector3 dir, bool missile = false)
    {
        pos = dir = default;
        if (!_looks.TryGetValue(id, out var l) || _w.Get(id) is not { } e || _frame - l.Frame > 3)
            return false;
        l.Recoil = MathF.Max(l.Recoil, kick);
        // an aircraft shoots where its nose points
        dir = e.Def.Kind == EntityKind.Jet ? l.Root.Basis.X.Normalized() : Geo.Dir(e.Weapons.Any(s => s.Mount.Turret) ? e.Turret : e.Facing).To3();
        string place = missile && l.Model.Marks.Any(m => m.Name == "rail") ? "rail" : "muzzle";
        int n = l.Model.Marks.Count(m => m.Name == place);
        if (e.Def.Kind == EntityKind.Infantry)
        {
            int k = l.Barrel++ % Math.Max(1, (int)MathF.Ceiling(SquadSize(e.Def) * e.HealthShare));
            var man = SquadSize(e.Def) == 1 ? Vector2.Zero : Places[k];
            pos = l.Root * new Vector3(man.X, 0, man.Y) + Vector3.Up * 1.35f * Lifesize + dir * 0.95f * Lifesize;
            return true;
        }
        if (n == 0)
        {
            pos = l.Root.Origin + Vector3.Up * e.Def.Height * 0.7f + dir * e.Def.Radius * 0.8f;
            return true;
        }
        int pick = l.Barrel++ % n;
        foreach (var m in l.Model.Marks)
            if (m.Name == place && pick-- == 0)
            {
                pos = (m.Part >= 0 ? l.Global[m.Part] : l.Root) * m.Pos;
                break;
            }
        return true;
    }
}
