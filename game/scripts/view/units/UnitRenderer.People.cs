using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Soldiers and citizens.</summary>
public sealed partial class UnitRenderer
{
    // ----- soldiers ------------------------------------------------------------------

    private static readonly Vector2[] Places = [new(1.7f, 0.2f), new(-0.9f, 1.9f), new(-1.1f, -1.8f), new(-3.4f, 0.3f)];

    /// <summary>People are drawn a little larger than life, so that they can be recognised from above.</summary>
    private const float Lifesize = 1.18f;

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
        bool fighting = e.Target != 0;
        for (int k = 0; k < alive; k++)
        {
            var place = full == 1 ? Vector2.Zero : Places[k];
            Vector3 at = l.Root.Origin + l.Root.Basis * new Vector3(place.X, 0, place.Y);
            at.Y = _w.Map.SurfaceAt(_w.Map.Clamp(at.ToSim(), 0));
            float phase = l.Phase * 1.25f + k * 2.1f,
                swing = moved > 0.3f ? MathF.Sin(phase) * 0.75f : 0,
                hop = moved > 0.3f ? MathF.Abs(MathF.Cos(phase)) * 0.06f : 0;
            var root = new Transform3D(l.Root.Basis.Scaled(Vector3.One * Lifesize), at + Vector3.Up * hop);
            if (!fighting && moved < 0.3f)
                root.Basis = new Basis(Vector3.Up, MathF.Sin((float)_s.Clock * 0.35f + k * 2 + l.Seed * 8) * 0.6f) * root.Basis;
            Figure(l, root, swing, e.Owner + 16 * state, 0, l.Seed + k * 0.21f);
        }
    }

    /// <summary>Soldiers on a long way sit in a lorry.</summary>
    private void DrawLorry(Entity e, Look l, int state)
    {
        var lorry = ModelLibrary.Get("convoy_truck");
        V2 f = e.Forward,
            at = l.Root.Origin.ToSim();
        float front = _w.Map.SurfaceAt(_w.Map.Clamp(at + f * 3, 0)),
            back = _w.Map.SurfaceAt(_w.Map.Clamp(at - f * 3, 0));
        var root = new Transform3D(l.Root.Basis * new Basis(Vector3.Back, MathF.Atan2(front - back, 6)), l.Root.Origin with { Y = (front + back) / 2 });
        foreach (var part in lorry.Parts)
            if (part.Mesh != null && part.Name != "cargo" && Shape(part, Far(root.Origin)) is { } mesh)
                _batch.Add(mesh, _s.Paint.Model, root * part.Rest, e.Owner + 16 * state, 0, 1000, l.Seed);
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
            if (far > (c.Car ? 1100 * 1100 : 460 * 460) || !InView(pos, 4))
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
            var root = new Transform3D(Convert.Facing(c.Facing).Scaled(Vector3.One * (c.Car ? 1 : Lifesize)), pos);
            Figure(l, root, speed > 0.2f ? MathF.Sin((float)_s.Clock * (3 + speed * 1.8f) + i) * 0.6f : 0, 9, 0, (i * 0.137f) % 1);
            if (c.Car && _s.Night > 0.4f)
            {
                V2 f = Geo.Dir(c.Facing);
                _s.Fx.Now(pos + f.To3() * 2.4f + Vector3.Up * 0.7f, 1.1f, new Color(1, 0.92f, 0.72f, 0.6f), 1.7f);
            }
        }
    }
}
