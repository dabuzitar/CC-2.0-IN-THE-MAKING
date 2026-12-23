using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Shells, rockets, missiles and bombs in flight, with their trails.</summary>
public sealed class ProjectileView(BattleScene s)
{
    private sealed class Track { public Vector3 Last; public ulong Frame; public Vector3 Offset; public bool Started; }

    private readonly Dictionary<int, Track> _tracks = [];
    private readonly List<int> _gone = [];
    private ulong _frame;

    private static string ModelOf(Projectile p) => p.Def.Projectile switch
    {
        ProjectileKind.Artillery => "shot_shell", ProjectileKind.Rocket => "shot_rocket", ProjectileKind.Bomb => "shot_bomb", ProjectileKind.Cruise => "shot_cruise", ProjectileKind.Torpedo => "shot_torpedo",
        ProjectileKind.Interceptor => "shot_interceptor", ProjectileKind.Ballistic => p.Def.Damage == DamageType.Nuclear || p.Def.Id.StartsWith("silo") ? "shot_icbm" : "shot_ballistic",
        ProjectileKind.Missile => p.Def.Effect == "airburst" ? "shot_sam" : "shot_missile", _ => ""
    };

    /// <summary>Remembers that the visible barrel is not exactly where the rules start the shot.</summary>
    public void Launched(int source, Vector3 muzzle, Vector3 origin)
    {
        for (int i = s.World.Projectiles.Count - 1; i >= 0; i--)
        {
            var p = s.World.Projectiles[i];
            if (p.Source != source || p.Age > 0.06f || _tracks.ContainsKey(p.Id)) continue;
            _tracks[p.Id] = new Track { Offset = muzzle - origin, Last = muzzle, Frame = _frame, Started = true };
            return;
        }
    }

    public void Draw(float dt, Batcher batch, Func<Vector3, float, bool> inView)
    {
        _frame++;
        var w = s.World;
        foreach (var p in w.Projectiles)
        {
            if (!p.Alive) continue;
            Vector3 pos = p.Prev.To3().Lerp(p.Pos.To3(), s.Alpha);
            if (!s.SeeAll && p.Owner != s.Me && !w.Vision.Visible(s.Me, w.Map.Clamp(pos.ToSim(), 0)) && !(p.Def.Projectile == ProjectileKind.Ballistic && p.Travel is > 0.4f or < 0.12f)) continue;
            if (!_tracks.TryGetValue(p.Id, out var t)) _tracks[p.Id] = t = new Track { Last = pos, Frame = _frame };
            t.Frame = _frame;
            if (t.Started) pos += t.Offset * MathF.Max(0, 1 - p.Age * 5);
            Vector3 dir = p.Pos.To3() - p.Prev.To3();
            dir = dir.LengthSquared() > 1e-5f ? dir.Normalized() : p.Velocity.To3().LengthSquared() > 0 ? p.Velocity.To3().Normalized() : Vector3.Up;
            var kind = p.Def.Projectile;
            float big = kind is ProjectileKind.Ballistic ? 1.25f : kind is ProjectileKind.Cruise ? 1.35f : 1.7f;

            if (kind == ProjectileKind.Shell)
            {
                float width = MathF.Max(0.35f, p.Def.Splash * 0.14f);
                s.Fx.Now(pos, width, new Color(1, 0.78f, 0.42f), 8, dir * (4 + p.Def.Splash), Effects.Spark);
                Trail(t, pos, 6, 0.35f, 0.35f, new Color(0.75f, 0.73f, 0.7f), 0.22f);
                continue;
            }
            string id = ModelOf(p);
            bool visible = inView(pos, 12);
            if (visible && ModelLibrary.Exists(id))
            {
                Vector3 up = MathF.Abs(dir.Y) > 0.98f ? Vector3.Right : Vector3.Up, side = dir.Cross(up).Normalized();
                var at = new Transform3D(new Basis(dir, side.Cross(dir), side).Scaled(Vector3.One * big), pos);
                foreach (var part in ModelLibrary.Get(id).Parts)
                    if (part.Mesh != null) batch.Add(part.Mesh, part.Own ?? s.Paint.Model, at * part.Rest, p.Owner, 0, 1000, 0.5f);
            }
            switch (kind)
            {
                case ProjectileKind.Artillery: Trail(t, pos, 7, 0.4f, 0.5f, new Color(0.7f, 0.68f, 0.66f), 0.2f); break;
                case ProjectileKind.Bomb: break;
                case ProjectileKind.Torpedo:
                    if (visible) s.Fx.Puff(pos with { Y = 0.1f }, Vector3.Zero, 0.9f, 2.6f, 1.6f, new Color(0.9f, 0.96f, 0.98f), 0.4f);
                    break;
                case ProjectileKind.Ballistic: Engine(pos, dir, 3.2f); if (p.Travel < 0.55f || p.Travel > 0.8f) Trail(t, pos, 3.6f, 2.6f, 4.5f, new Color(0.82f, 0.81f, 0.8f), 0.7f); else t.Last = pos; break;
                case ProjectileKind.Cruise: Engine(pos, dir, 1.1f); Trail(t, pos, 5, 0.7f, 0.9f, new Color(0.75f, 0.75f, 0.76f), 0.26f); break;
                case ProjectileKind.Rocket: Engine(pos, dir, 1.3f); Trail(t, pos, 2.6f, 0.75f, 1.2f, new Color(0.80f, 0.78f, 0.75f), 0.5f); break;
                default: Engine(pos, dir, 1.1f); Trail(t, pos, 2.8f, 0.55f, 1.1f, new Color(0.88f, 0.88f, 0.89f), 0.5f); break;
            }
        }
        if (_frame % 120 != 0) return;
        foreach (var (id, t) in _tracks) if (_frame - t.Frame > 60) _gone.Add(id);
        foreach (int id in _gone) _tracks.Remove(id);
        _gone.Clear();
    }

    private void Engine(Vector3 pos, Vector3 dir, float size)
    {
        s.Fx.Now(pos - dir * size * 1.5f, size * 0.75f, new Color(1, 0.62f, 0.26f), 5, -dir * size * 2.8f);
        s.Fx.Now(pos - dir * size * 0.7f, size * 1.1f, new Color(1, 0.75f, 0.45f, 0.8f), 3);
    }

    /// <summary>Leaves a puff every few metres; weak computers get fewer but longer ones.</summary>
    private void Trail(Track t, Vector3 pos, float every, float width, float life, Color color, float alpha)
    {
        every /= MathF.Max(0.4f, s.Quality.Particles);
        float gap = t.Last.DistanceTo(pos);
        if (gap > 60) { t.Last = pos; return; }
        while (gap >= every)
        {
            Vector3 next = t.Last.MoveToward(pos, every);
            s.Fx.Trail(t.Last, next, width, life, color, alpha);
            t.Last = next;
            gap -= every;
        }
    }
}
