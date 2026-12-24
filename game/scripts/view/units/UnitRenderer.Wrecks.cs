using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>What is left of units and buildings: wrecks, flying pieces and rubble.</summary>
public sealed partial class UnitRenderer
{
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
                def.IsNaval || def.IsBuilding ? Math.Clamp(def.Radius / 13, 0.6f, 2.4f) : Math.Clamp(def.Radius / 3.8f, 0.7f, 2.6f)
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
                    new Transform3D(l.Root.Basis.Scaled(Vector3.One * Lifesize), at),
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
                // a tall house needs longer to come down than a low one, as in free fall
                def.IsBuilding
                    ? 1.2f + 1.35f * MathF.Sqrt(2 * def.Height / 9.81f)
                : def.IsNaval ? 8
                : 16,
            l.Root.Basis.X.Normalized()
        );
        w.Id = ev.Entity;
        if (def.IsAir)
        {
            w.Vel = l.Velocity;
            w.Life = 30;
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
            _s.Scenery.Knock(pos.ToSim(), def.Radius + 6, V2.Zero);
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

    /// <summary>Where an aircraft that was shot down is while it still falls, and which way it goes.</summary>
    public (Vector3 At, Vector3 Way)? Falling(int id) => _wrecks.Find(w => w.Id == id && w.Def.IsAir) is { } w ? (w.Root.Origin, w.Vel) : null;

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
                root.Basis = new Basis(w.Axis, t * t * 0.12f) * root.Basis;
                float broad = Math.Clamp(def.Radius / 9, 0.8f, 3.5f);
                if (_rng.NextSingle() < dt * 26 * MathF.Sqrt(broad))
                    _s.Fx.Puff(
                        w.Root.Origin + new Vector3((_rng.NextSingle() - 0.5f) * 2 * def.Radius, 0.6f, (_rng.NextSingle() - 0.5f) * 2 * def.Radius),
                        new Vector3((_rng.NextSingle() - 0.5f) * 14, 2.4f, (_rng.NextSingle() - 0.5f) * 14) * MathF.Sqrt(broad),
                        3.4f * broad,
                        2.6f,
                        3 + broad,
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
            else if (w.Down)
            {
                // the fuel of a crashed aircraft burns on with black smoke
                float left = Math.Clamp((w.Life - w.Age) * 0.2f, 0, 1),
                    big = Math.Clamp(def.Radius / 7, 0.6f, 3);
                _s.Fx.Flame(w.Root.Origin, 2.6f * MathF.Sqrt(big) * (0.45f + 0.55f * left), w.Seed, left);
                _s.Fx.Flame(w.Root.Origin + w.Axis * 3.1f * big, 1.7f * MathF.Sqrt(big) * (0.45f + 0.55f * left), w.Seed + 0.37f, left);
                if ((w.Smoke -= dt) <= 0)
                {
                    w.Smoke = 0.22f;
                    _s.Fx.Puff(
                        w.Root.Origin + Vector3.Up * 2.5f * big,
                        new Vector3(0.9f, 5.2f, 0.45f),
                        3.2f * big,
                        3.6f,
                        6.5f,
                        new Color(0.16f, 0.15f, 0.14f),
                        0.5f * left,
                        0.16f
                    );
                }
                continue;
            }
            else if (def.IsAir)
            {
                // falls like any other body: it keeps its speed, gravity pulls and the air brakes the tumbling hull
                bool rotor = def.Kind == EntityKind.Helicopter;
                float big = Math.Clamp(def.Radius / 7, 0.6f, 3);
                w.Vel += Vector3.Down * 9.81f * dt;
                w.Vel -= w.Vel * w.Vel.Length() * (rotor ? 0.0060f : 0.0016f / big) * dt;
                w.Turn += dt * (rotor ? 4.4f : 2.6f / big);
                w.Root.Origin += w.Vel * dt;
                root.Origin = w.Root.Origin;
                if (rotor)
                    root.Basis = new Basis(Vector3.Up, w.Turn) * root.Basis;
                else if (w.Vel.LengthSquared() > 1)
                {
                    // the nose drops towards the way it falls while the wreck rolls on
                    var fall = w.Vel.Normalized();
                    var side = fall.Cross(Vector3.Up).Normalized();
                    var along = new Basis(fall, side.Cross(fall), side) * new Basis(Vector3.Right, w.Turn);
                    if (side.IsFinite() && side.LengthSquared() > 0.5f)
                        root.Basis = root
                            .Basis.Orthonormalized()
                            .Slerp(along.Orthonormalized(), MathF.Min(1, w.Age * 0.7f))
                            .Scaled(Vector3.One * root.Basis.X.Length());
                }
                w.Trail ??= _s.Fx.Ribbons.Start(2.1f * big, 5.5f, new Color(0.09f, 0.085f, 0.08f), 0.85f, 0.6f);
                _s.Fx.Ribbons.Extend(w.Trail, root.Origin, 7);
                _s.Fx.Flame(root.Origin, 2.0f * big, w.Seed);
                float ground = _w.Map.SurfaceAt(_w.Map.Clamp(root.Origin.ToSim(), 0));
                if (root.Origin.Y <= MathF.Max(0, ground))
                {
                    var place = root.Origin with { Y = MathF.Max(0, ground) };
                    bool sea = ground < -0.3f;
                    _s.Fx.Play(sea ? "water" : "crash", place, (sea ? 1.6f : 1) * MathF.Sqrt(big));
                    _s.Audio.Boom("crash", place);
                    if (sea)
                        _wrecks.RemoveAt(k);
                    else
                    {
                        // the pieces fly on in the direction of the fall
                        Throw(place, 14, big, w.Vel with { Y = 0 } * 0.28f);
                        (w.Down, w.Age, w.Life, w.Smoke) = (true, 0, 16 + 8 * big, 0.6f);
                        w.Axis = (w.Vel with { Y = 0 }).Normalized();
                        w.Root.Origin = place;
                    }
                    continue;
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
                        w.TurretVel += Vector3.Down * 9.81f * dt;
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

    private const int MostChunks = 900;

    public void Throw(Vector3 pos, int count, float scale) => Throw(pos, count, scale, Vector3.Zero);

    /// <param name="along">Speed that all pieces have in common.</param>
    private void Throw(Vector3 pos, int count, float scale, Vector3 along)
    {
        for (int i = 0; i < count && _chunks.Count < MostChunks; i++)
        {
            float a = _rng.NextSingle() * Mathf.Tau,
                s = (4 + _rng.NextSingle() * 15) * MathF.Sqrt(scale);
            _chunks.Add(
                new Chunk
                {
                    Pos = pos + Vector3.Up,
                    Vel = new Vector3(MathF.Cos(a) * s, 9 + _rng.NextSingle() * 17 * MathF.Sqrt(scale), MathF.Sin(a) * s) + along,
                    Axis = new Vector3(_rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f).Normalized(),
                    Spin = 4 + _rng.NextSingle() * 11,
                    Scale = (0.3f + _rng.NextSingle() * 0.65f) * MathF.Min(1.6f, scale),
                    Life = 8 + _rng.NextSingle() * 6,
                    Kind = (byte)_rng.Next(3),
                }
            );
        }
    }

    private void Rubble(Vector3 pos, float radius, float height)
    {
        int n = (int)MathF.Min(70, radius * 2.4f);
        for (int i = 0; i < n && _chunks.Count < MostChunks; i++)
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
                c.Vel.Y -= 9.81f * dt;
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
}
