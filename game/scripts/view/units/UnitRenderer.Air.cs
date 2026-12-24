using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Aircraft: how they lie in the air, engines, vapour around the wings, the speed of sound, rockets and brake parachutes.</summary>
public sealed partial class UnitRenderer
{
    /// <summary>Points of an aircraft model that the effects need, in metres of the model file.</summary>
    private sealed record Outline(Vector3 Left, Vector3 Right, Vector3 Tail, float Length, float Span);

    private readonly Dictionary<Model, Outline> _outlines = [];
    private ShaderMaterial? _vapour;
    private Mesh? _cone,
        _mist;

    /// <summary>How easily the air turns into mist: 0 in a desert storm, above 1 in rain.</summary>
    private float _moist;

    private void PrepareAir()
    {
        _moist = _w.Weather.Id switch
        {
            "rain" or "storm" or "fog" => 1.25f,
            "overcast" or "snow" or "blizzard" => 1,
            "heat" => 0.45f,
            "sandstorm" => 0.15f,
            _ => _w.Location.Biome is "desert" or "steppe" ? 0.6f : 0.85f,
        };
        _vapour = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vapour.gdshader"), RenderPriority = 8 };
        _vapour.SetShaderParameter("noise_tex", Content.Texture("textures/noise")!);
        var sun = _s.Sky.Sun.LightColor * _s.Sky.Sun.LightEnergy;
        _vapour.SetShaderParameter("light", new Vector3(sun.R, sun.G, sun.B) * 0.42f + Vector3.One * (0.34f - 0.26f * _s.Night));
        _cone = Cone();
        _mist = Mist();
    }

    /// <summary>A net of points becomes a surface. The shader finds the place on it in UV, the layer in UV2.x and the kind in UV2.y.</summary>
    private static void Sheet(
        SurfaceTool st,
        int across,
        int along,
        Func<float, float, Vector3> at,
        Func<float, float, Vector3> normal,
        float layer,
        float kind
    )
    {
        void Corner(int i, int j)
        {
            float u = i / (float)across,
                v = j / (float)along;
            st.SetNormal(normal(u, v));
            st.SetUV(new Vector2(u, v));
            st.SetUV2(new Vector2(layer, kind));
            st.AddVertex(at(u, v));
        }
        for (int i = 0; i < across; i++)
        for (int j = 0; j < along; j++)
        {
            Corner(i, j);
            Corner(i + 1, j);
            Corner(i + 1, j + 1);
            Corner(i, j);
            Corner(i + 1, j + 1);
            Corner(i, j + 1);
        }
    }

    /// <summary>The cloud at the speed of sound: bells inside each other, one metre long and one metre in radius, closed by a disc at the rear.</summary>
    private static ArrayMesh Cone()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int shells = 5;
        for (int k = 0; k < shells; k++)
        {
            float wide = 1 - k * 0.17f;
            Sheet(
                st,
                40,
                7,
                (u, v) =>
                    new Vector3(-v, MathF.Cos(u * Mathf.Tau), MathF.Sin(u * Mathf.Tau)) * new Vector3(1, 1, 1) * new Vector3(1, Bell(v) * wide, Bell(v) * wide),
                (u, v) => new Vector3(0.55f, MathF.Cos(u * Mathf.Tau), MathF.Sin(u * Mathf.Tau)).Normalized(),
                k,
                0
            );
        }
        Sheet(st, 40, 5, (u, v) => new Vector3(-0.985f, MathF.Cos(u * Mathf.Tau) * v, MathF.Sin(u * Mathf.Tau) * v), (_, _) => Vector3.Left, 0, 1);
        return st.Commit();
        static float Bell(float t) => 0.10f + 0.90f * MathF.Pow(t, 0.92f);
    }

    /// <summary>Mist over both wings in a hard turn, from the front edge backwards; one metre long, one metre to each side.</summary>
    private static ArrayMesh Mist()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < 3; k++)
        {
            float high = 0.4f + 0.8f * k;
            foreach (float s in new[] { -1f, 1f })
                Sheet(
                    st,
                    8,
                    6,
                    // swept back like the wing, and rising a little behind its thickest part
                    (u, v) => new Vector3(-v - 0.75f * u, high * (0.35f + MathF.Sin(MathF.Min(v, 1) * 2.4f)) * (1 - 0.6f * u), s * u),
                    (_, _) => Vector3.Up,
                    k,
                    2
                );
        }
        return st.Commit();
    }

    private Outline OutlineOf(Model m)
    {
        if (_outlines.TryGetValue(m, out var known))
            return known;
        Vector3 left = Vector3.Zero,
            right = Vector3.Zero,
            tail = Vector3.Zero;
        for (int i = 0; i < m.Parts.Length; i++)
        {
            if (m.Parts[i].Mesh is not { } mesh || m.Parts[i].Parent >= 0 && m.Parts[i].Name != "body")
                continue;
            foreach (var v in mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            {
                var p = m.Parts[i].Rest * v;
                if (p.Z < left.Z)
                    left = p;
                if (p.Z > right.Z)
                    right = p;
                if (p.X < tail.X)
                    tail = p;
            }
        }
        return _outlines[m] = new Outline(left, right, tail, m.Bounds.Size.X, right.Z - left.Z);
    }

    /// <summary>Heading, climb, bank and angle of attack as the rules have computed them.</summary>
    private Basis Attitude(Entity e, Basis heading)
    {
        var f = e.Flight!;
        float a = _s.Alpha,
            bank = Mathf.Lerp(f.PrevBank, f.Bank, a),
            nose = Mathf.Lerp(f.PrevNose, f.Nose, a);
        if (e.Def.Kind == EntityKind.Helicopter)
            return heading * new Basis(Vector3.Back, nose) * new Basis(Vector3.Right, bank);
        return heading * new Basis(Vector3.Back, Mathf.Lerp(f.PrevClimb, f.Climb, a)) * new Basis(Vector3.Right, bank) * new Basis(Vector3.Back, nose);
    }

    /// <summary>Everything that streams, burns or condenses around an aircraft in this picture.</summary>
    private void Airflow(Entity e, Look l, float dt)
    {
        var f = e.Flight!;
        l.Velocity = (e.Pos - e.PrevPos).To3(e.Alt - e.PrevAlt) * World.TicksPerSecond;
        if (e.Air is { Phase: AirPhase.Parked or AirPhase.Taxi or AirPhase.TaxiIn })
        {
            l.TipLeft = l.TipRight = null;
            return;
        }
        var shape = OutlineOf(l.Model);
        Engines(e, l, f);
        if (e.Def.Kind != EntityKind.Jet)
            return;
        Vapour(e, l, f, shape);
        if (f.Supersonic)
            LowPass(e, l, shape, dt);
        if (f.Chute)
            Parachute(l, shape);
    }

    private void Engines(Entity e, Look l, FlightPart f)
    {
        var fx = _s.Fx;
        Vector3 back = -l.Root.Basis.X.Normalized();
        float nozzle = Math.Clamp(e.Def.Radius * 0.085f, 0.5f, 1.2f),
            flicker = 0.93f + 0.07f * MathF.Sin((float)_s.Clock * 57 + l.Seed * 9);
        foreach (var m in l.Model.Marks)
        {
            if (m.Name != "jet")
                continue;
            Vector3 at = (m.Part >= 0 ? l.Global[m.Part] : l.Root) * m.Pos;
            if (f.Burner)
            {
                // raw fuel burns behind the engine: a long flame with bright knots where the shock waves cross
                float length = nozzle * 9 * flicker;
                fx.Now(at + back * length * 0.5f, nozzle * 1.7f, new Color(1, 0.46f, 0.16f, 0.75f), 3.6f, back * length);
                fx.Now(at + back * length * 0.3f, nozzle * 0.95f, new Color(0.80f, 0.80f, 1, 0.9f), 6, back * length * 0.6f);
                for (int i = 0; i < 4; i++)
                    fx.Now(at + back * nozzle * (1.2f + 1.45f * i), nozzle * (0.95f - 0.15f * i), new Color(1, 0.88f, 0.70f, 0.9f), 7 - i);
                fx.Now(at, nozzle * 3.4f, new Color(1, 0.6f, 0.3f, 0.45f), 1.8f);
            }
            else if (f.Throttle > 0.12f)
                fx.Now(at, nozzle * 1.25f, new Color(1, 0.40f, 0.14f, 0.20f + 0.45f * f.Throttle), 1.5f);
        }
        if (f.Rockets <= 0)
        {
            l.Boost = null;
            return;
        }
        // rockets under the fuselage help a heavy aircraft off the runway
        Vector3 belly = l.Root * new Vector3(-0.08f * l.Model.Bounds.Size.X, -0.02f * l.Model.Bounds.Size.X, 0);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 p = belly + l.Root.Basis.Z.Normalized() * s * 2.2f,
                way = (back + Vector3.Down * 0.22f).Normalized();
            fx.Now(p + way * 5 * flicker, 2.4f, new Color(1, 0.62f, 0.26f), 5, way * 10 * flicker);
            fx.Now(p + way * 2, 1.2f, new Color(1, 0.94f, 0.8f), 10, way * 5);
        }
        l.Boost ??= fx.Ribbons.Start(5.5f, 7, new Color(0.88f, 0.87f, 0.85f), 0.8f, 1);
        fx.Ribbons.Extend(l.Boost, belly + back * 9 + Vector3.Down * 1.5f, 5);
    }

    /// <summary>Hard turns and the speed of sound squeeze water out of the air.</summary>
    private void Vapour(Entity e, Look l, FlightPart f, Outline shape)
    {
        var fx = _s.Fx;
        float pull = Math.Clamp((f.Load - 4.2f) / 3.6f, 0, 1) * _moist;
        if (pull > 0.08f)
        {
            // threads from the wing tips
            l.TipLeft ??= fx.Ribbons.Start(0.30f, 0.8f, Colors.White, 0.8f * MathF.Min(1, pull + 0.25f), smooth: true);
            l.TipRight ??= fx.Ribbons.Start(0.30f, 0.8f, Colors.White, 0.8f * MathF.Min(1, pull + 0.25f), smooth: true);
            fx.Ribbons.Extend(l.TipLeft, l.Root * shape.Left, 11);
            fx.Ribbons.Extend(l.TipRight, l.Root * shape.Right, 11);
        }
        else
            l.TipLeft = l.TipRight = null;
        if (pull > 0.25f)
        {
            // mist rolls over the wings; it comes and goes with every pull at the stick
            float beat = 0.8f + 0.2f * MathF.Sin((float)_s.Clock * 7 + l.Seed * 6);
            var wings =
                l.Root
                * new Transform3D(
                    Basis.FromScale(new Vector3(shape.Length * 0.27f, shape.Length * 0.03f, shape.Span * 0.40f)),
                    new Vector3(shape.Left.X + shape.Length * 0.27f, shape.Left.Y, 0)
                );
            _batch.Add(_mist!, _vapour!, wings, MathF.Min(1, (pull - 0.25f) * 1.6f) * beat, l.Seed, 0, 0, false);
        }
        // just below the speed of sound the cloud appears, a little above it is gone
        float mach = e.Speed / Atmosphere.Sound(e.Alt),
            near = Math.Clamp(1 - MathF.Abs(mach - 1.0f) / 0.055f, 0, 1),
            cloud = MathF.Min(1, near * 1.7f) * MathF.Min(1, _moist + 0.25f);
        if (cloud <= 0.03f)
            return;
        float half = shape.Span * (0.46f + 0.16f * near) * (0.97f + 0.03f * MathF.Sin((float)_s.Clock * 23 + l.Seed * 5));
        var at = l.Root * new Transform3D(Basis.FromScale(new Vector3(shape.Length * 0.42f, half, half)), new Vector3(shape.Length * 0.14f, 0, 0));
        _batch.Add(_cone!, _vapour!, at, cloud, l.Seed, 0, 0, false);
    }

    /// <summary>The shock wave of a low pass faster than sound whips up dust, or spray over the sea.</summary>
    private void LowPass(Entity e, Look l, Outline shape, float dt)
    {
        var at = l.Root.Origin;
        float ground = _w.Map.SurfaceAt(_w.Map.Clamp(at.ToSim(), 0)),
            high = at.Y - ground,
            mach = MathF.Max(1.01f, e.Speed / Atmosphere.Sound(e.Alt));
        if (high > 320 || !_w.Map.Inside(at.ToSim()))
            return;
        bool wet = ground < 0;
        var color = wet ? new Color(0.90f, 0.95f, 0.98f) : _s.DustColor;
        float alpha = (wet ? 0.42f : 0.34f * MathF.Max(0.35f, _s.DustAmount)) * Math.Clamp(1.2f - high / 320, 0.2f, 1);
        V2 way = e.Forward,
            side = new(-way.Y, way.X);
        int n = (int)(dt * 70 * _s.Quality.Particles + _rng.NextSingle());
        for (int i = 0; i < n; i++)
        {
            float out_ = (_rng.NextSingle() * 2 - 1) * (20 + high * 0.55f),
                // where the cone touches the ground: further behind, the higher the aircraft flies and the further out one looks
                back = MathF.Sqrt(high * high + out_ * out_) * MathF.Sqrt(mach * mach - 1) + shape.Length * 0.5f;
            V2 p = at.ToSim() - way * back + side * out_;
            if (!_w.Map.Inside(p))
                continue;
            _s.Fx.Puff(
                p.To3(MathF.Max(0, _w.Map.SurfaceAt(p)) + 0.8f),
                (way * 16 + side * MathF.Sign(out_) * 7).To3(3.5f),
                3.5f + 3 * _rng.NextSingle(),
                2.6f,
                1.5f + _rng.NextSingle(),
                color,
                alpha,
                2.2f
            );
        }
    }

    private void Parachute(Look l, Outline shape)
    {
        var chute = ModelLibrary.Get("parachute");
        Vector3 back = -l.Root.Basis.X.Normalized(),
            side = back.Cross(Vector3.Up).Normalized();
        float sway = MathF.Sin((float)_s.Clock * 9) * 0.04f;
        var turn = new Basis(side.Cross(back), back, side).Rotated(Vector3.Up, sway);
        var at = new Transform3D(turn.Scaled(Vector3.One * 1.5f), l.Root * shape.Tail + back * 3);
        foreach (var part in chute.Parts)
            if (part.Mesh != null)
                _batch.Add(part.Mesh, _s.Paint.Model, at * part.Rest, 9, 0, 1000, 0.5f);
    }

    // ----- guests that do not exist in the rules ------------------------------------------

    /// <summary>An aircraft from abroad that only crosses the map. Call it before the units are drawn.</summary>
    public void Passing(EntityDef def, in Transform3D at, int player, float clock)
    {
        if (!InView(at.Origin, def.Radius * 1.6f + 30))
            return;
        var model = ModelLibrary.Get(ModelOf(def, 0));
        var motions = MotionsOf(model);
        var global = new Transform3D[model.Parts.Length];
        float squared = Far(at.Origin);
        for (int i = 0; i < model.Parts.Length; i++)
        {
            var part = model.Parts[i];
            var t = motions[i] == Motion.Propeller ? part.Rest * Turn(Vector3.Right, clock * 34) : part.Rest;
            global[i] = (part.Parent >= 0 ? global[part.Parent] : at) * t;
            if (part.Mesh != null && motions[i] != Motion.Gear && Shape(part, squared) is { } mesh)
                _batch.Later.Add((mesh, _s.Paint.Aircraft, global[i], player));
        }
        foreach (var m in model.Marks)
            if (m.Name == "jet")
                _s.Fx.Now((m.Part >= 0 ? global[m.Part] : at) * m.Pos, 1.5f, new Color(1, 0.42f, 0.16f, 0.5f), 1.5f);
    }

    /// <summary>A soldier who comes down on a parachute.</summary>
    /// <param name="open">How far the canopy has opened, 0 to 1.</param>
    public void Parachutist(in Transform3D at, float open, int player)
    {
        if (!InView(at.Origin, 9))
            return;
        foreach (var part in ModelLibrary.Get("inf_rifle").Parts)
            if (part.Mesh != null)
                _batch.Later.Add((part.Mesh, _s.Paint.Model, at.ScaledLocal(Vector3.One * Lifesize) * part.Rest, player));
        var canopy = at * new Transform3D(Basis.FromScale(new Vector3(open, 0.6f + 0.4f * open, open) * 1.35f), new Vector3(0, 0.55f, 0));
        foreach (var part in ModelLibrary.Get("parachute").Parts)
            if (part.Mesh != null)
                _batch.Later.Add((part.Mesh, _s.Paint.Model, canopy * part.Rest, 9));
    }

    // ----- events -------------------------------------------------------------------

    /// <summary>An aircraft breaks through the sound barrier: a ring of mist stays behind in the air.</summary>
    public void Barrier(SimEvent e)
    {
        Vector3 at = e.From.To3(),
            way = e.To.To3().Normalized(),
            side = way.Cross(Vector3.Up).Normalized(),
            up = side.Cross(way);
        float size = _looks.TryGetValue(e.Entity, out var l) ? OutlineOf(l.Model).Span * l.Root.Basis.X.Length() * 0.5f : 6;
        int n = (int)(46 * _s.Quality.Particles);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            Vector3 out_ = side * MathF.Cos(a) + up * MathF.Sin(a);
            _s.Fx.Puff(
                at + out_ * size,
                out_ * 26 + way * 60,
                2.6f + 1.6f * _rng.NextSingle(),
                3.4f,
                1.1f + 0.7f * _rng.NextSingle(),
                Colors.White,
                0.34f * MathF.Min(1, _moist + 0.2f),
                2.4f
            );
        }
    }

    /// <summary>Smoke from the tyres when the wheels hit the runway.</summary>
    public void Touchdown(SimEvent e)
    {
        if (!_looks.TryGetValue(e.Entity, out var l))
            return;
        Vector3 at = e.From.To3() with { Y = l.Root.Origin.Y + 0.4f },
            way = l.Root.Basis.X.Normalized(),
            side = l.Root.Basis.Z.Normalized();
        float track = OutlineOf(l.Model).Span * l.Root.Basis.X.Length() * 0.14f;
        for (int i = 0; i < 10; i++)
            _s.Fx.Puff(
                at + side * (i % 2 == 0 ? track : -track) - way * i * 1.4f,
                way * (e.Size * 0.22f) + Vector3.Up * 1.4f,
                1.5f,
                3.2f,
                1.6f + _rng.NextSingle(),
                new Color(0.80f, 0.80f, 0.80f),
                0.5f,
                1.6f
            );
    }
}
