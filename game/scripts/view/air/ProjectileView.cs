using System;
using System.Collections.Generic;
using Godot;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>Shells, rockets, missiles and bombs in flight, with their flames and trails. Their looks come from data/flights.</summary>
public sealed class ProjectileView(BattleScene s)
{
    private sealed class Track
    {
        public Vector3 Last;
        public ulong Frame;
        public Vector3 Offset;
        public bool Started,
            Off;
        public Ribbons.Ribbon? Smoke;
    }

    private readonly Dictionary<int, Track> _tracks = [];
    private readonly List<int> _gone = [];
    private ulong _frame;
    private float _time;

    /// <summary>Remembers that the visible barrel is not exactly where the rules start the shot.</summary>
    public void Launched(int source, Vector3 muzzle, Vector3 origin)
    {
        for (int i = s.World.Projectiles.Count - 1; i >= 0; i--)
        {
            var p = s.World.Projectiles[i];
            if (p.Source != source || p.Age > 0.06f || _tracks.ContainsKey(p.Id))
                continue;
            _tracks[p.Id] = new Track
            {
                Offset = muzzle - origin,
                Last = muzzle,
                Frame = _frame,
                Started = true,
            };
            return;
        }
    }

    public void Draw(float dt, Batcher batch, Func<Vector3, float, bool> inView)
    {
        _frame++;
        _time += dt;
        var w = s.World;
        foreach (var p in w.Projectiles)
        {
            if (!p.Alive)
                continue;
            var kind = p.Def.Projectile;
            Vector3 pos = p.Prev.To3().Lerp(p.Pos.To3(), s.Alpha);
            if (!s.SeeAll && p.Owner != s.Me && !w.Vision.Visible(s.Me, w.Map.Clamp(pos.ToSim(), 0)) && !p.Conspicuous)
                continue;
            bool fresh = !_tracks.TryGetValue(p.Id, out var t);
            if (fresh)
                _tracks[p.Id] = t = new Track { Last = pos, Frame = _frame };
            t!.Frame = _frame;
            if (p.Buried)
                continue;
            if (t.Started)
                pos += t.Offset * MathF.Max(0, 1 - p.Age * 5);
            Vector3 dir = p.Pos.To3() - p.Prev.To3();
            dir =
                dir.LengthSquared() > 1e-5f ? dir.Normalized()
                : p.Velocity.To3().LengthSquared() > 0 ? p.Velocity.To3().Normalized()
                : Vector3.Up;

            if (kind == ProjectileKind.Shell)
            {
                float width = MathF.Max(0.35f, p.Def.Splash * 0.14f);
                s.Fx.Now(pos, width, new Color(1, 0.78f, 0.42f), 8, dir * (4 + p.Def.Splash), Effects.Spark);
                Trail(t, pos, 24, 0.45f, 0.4f, new Color(0.75f, 0.73f, 0.7f), 0.22f);
                continue;
            }
            if (Flights.Of(p.Def) is not { } f)
                continue;
            if ((fresh || t.Started && p.Age < 0.1f) && !t.Off && f.Start != "" && p.Age < 0.35f)
            {
                t.Off = true;
                s.Fx.Play(f.Start, pos, 1);
            }

            bool visible = inView(pos, 14);
            var model = f.Model != "" && ModelLibrary.Exists(f.Model) ? ModelLibrary.Get(f.Model) : null;
            float back = model?.Mark("tail") is { } mark ? -mark.Pos.X * f.Size : f.Size;
            if (visible && model != null)
            {
                Vector3 up = MathF.Abs(dir.Y) > 0.98f ? Vector3.Right : Vector3.Up,
                    side = dir.Cross(up).Normalized();
                var turn = new Basis(dir, side.Cross(dir), side);
                if (f.Tumble)
                    turn = new Basis(side, -p.Age * 5.5f) * turn;
                var at = new Transform3D(turn.Scaled(Vector3.One * f.Size), pos);
                foreach (var part in model.Parts)
                    if (part.Mesh != null)
                        batch.Add(part.Mesh, part.Own ?? s.Paint.Model, at * part.Rest, p.Owner, 0, 1000, 0.5f);
                if (f.Chute && p.Age > 0.5f)
                    Chute(batch, pos - dir * back, dir, MathF.Min(1, (p.Age - 0.5f) * 2.5f));
            }

            Vector3 tail = pos - dir * back;
            bool burning = f.Flame > 0 && p.Burning;
            if (burning && visible)
                Engine(tail, dir, f.Flame, f.Fire, p.Id);
            if (p.Glowing && visible)
            {
                s.Fx.Now(pos + dir * back * 0.7f, 3.2f, new Color(1, 0.72f, 0.42f), 7);
                s.Fx.Now(pos - dir * back * 2.4f, 2.8f, new Color(1, 0.55f, 0.25f), 4, -dir * back * 9);
            }

            if (kind == ProjectileKind.Torpedo)
            {
                if (visible)
                    s.Fx.Puff(pos with { Y = 0.1f }, Vector3.Zero, 0.9f, 2.6f, 1.6f, new Color(0.9f, 0.96f, 0.98f), 0.4f);
                continue;
            }
            // high above the air a ballistic missile leaves no trace
            if (f.Smoke is not { } smoke || kind == ProjectileKind.Ballistic && !p.Burning && !p.Glowing)
            {
                t.Last = pos;
                t.Smoke = null;
                continue;
            }
            bool thin = !burning && f.Flame > 0;
            if (thin && t.Smoke != null && t.Smoke.Width > smoke.Width * 0.6f)
                t.Smoke = null;
            Trail(
                t,
                tail,
                MathF.Max(smoke.Every, p.Velocity.Length() * 0.022f),
                thin ? smoke.Width * 0.45f : smoke.Width,
                thin ? smoke.Life * 0.5f : smoke.Life,
                f.Trail,
                thin ? smoke.Alpha * 0.32f : smoke.Alpha,
                burning ? 1 : 0
            );
        }
        if (_frame % 120 != 0)
            return;
        foreach (var (id, t) in _tracks)
            if (_frame - t.Frame > 60)
                _gone.Add(id);
        foreach (int id in _gone)
            _tracks.Remove(id);
        _gone.Clear();
    }

    /// <summary>A small parachute behind a bomb.</summary>
    private void Chute(Batcher batch, Vector3 tail, Vector3 dir, float open)
    {
        Vector3 side = dir.Cross(Vector3.Up);
        side = side.LengthSquared() > 0.001f ? side.Normalized() : Vector3.Right;
        var at = new Transform3D(new Basis(side.Cross(-dir), -dir, side).Scaled(new Vector3(open, 1, open) * 0.9f), tail);
        foreach (var part in ModelLibrary.Get("parachute").Parts)
            if (part.Mesh != null)
                batch.Add(part.Mesh, s.Paint.Model, at * part.Rest, 9, 0, 1000, 0.5f);
    }

    /// <summary>White-hot core, orange flame around it and a glow on everything near the nozzle.</summary>
    private void Engine(Vector3 tail, Vector3 dir, float length, Color color, int seed)
    {
        float flicker = 0.88f + 0.12f * MathF.Sin(_time * 67 + seed * 2.1f) * MathF.Sin(_time * 41 + seed),
            wide = 0.35f + length * 0.20f;
        s.Fx.Now(tail - dir * length * 0.48f * flicker, wide * 1.5f, color, 4.2f, -dir * length * 1.2f * flicker);
        s.Fx.Now(tail - dir * length * 0.24f, wide * 0.75f, new Color(1, 0.94f, 0.80f), 10, -dir * length * 0.62f * flicker);
        s.Fx.Now(tail, wide * 3.4f, color with { A = 0.55f }, 1.9f);
    }

    /// <summary>Lets the smoke ribbon of this missile follow it; weak computers get coarser ribbons.</summary>
    private void Trail(Track t, Vector3 pos, float every, float width, float life, Color color, float alpha, float heat = 0)
    {
        if (t.Smoke != null && t.Last.DistanceTo(pos) > 260)
            t.Smoke = null;
        t.Smoke ??= s.Fx.Ribbons.Start(width, life, color, alpha, heat);
        s.Fx.Ribbons.Extend(t.Smoke, pos, every / MathF.Max(0.4f, s.Quality.Particles));
        t.Last = pos;
    }
}
