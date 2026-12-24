using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>Turns "fly there" into bank, lift and throttle, and keeps clear of the ground and of high buildings.</summary>
public sealed class Autopilot(World w, Skyline roofs)
{
    private const float G = Atmosphere.Gravity;

    /// <summary>
    /// Follows a planned path at a height above the ground. The aircraft begins to bank before the bend, as early as its
    /// roll rate demands, and steers back onto the line when it has drifted off.
    /// </summary>
    public void Follow(Entity e, FlightPath path, float height, float speed, bool burner = false, float mostG = 0)
    {
        path.Advance(e.Pos);
        var d = e.Def.Flight!;
        float v = MathF.Max(e.Speed, 20),
            roll = d.Roll * (MathF.PI / 180),
            window = v * MathF.Max(0.5f, MathF.Acos(1 / MathF.Min(d.MaxG, 4)) / roll);
        var (here, course) = path.At(path.Flown);
        float bend = Geo.Wrap(path.At(path.Flown + window).Heading - course) / window;
        Vector2 off = e.Pos - here;
        float drift = off.Y * MathF.Cos(course) - off.X * MathF.Sin(course),
            eager = d.MaxG > 4 ? 1.1f : 0.42f, // how quickly errors are corrected
            back = -Math.Clamp(MathF.Atan(drift * eager / (1.8f * v)), -0.9f, 0.9f),
            side = v * v * bend + 1.8f * eager * v * MathF.Sin(Math.Clamp(Geo.Wrap(course + back - e.Facing), -1.5f, 1.5f));
        Level(e, side, height, speed, burner, mostG);
    }

    /// <summary>Flies towards a point on the map at a height above the ground.</summary>
    public void Head(Entity e, Vector2 to, float height, float speed, bool burner = false, float mostG = 0) =>
        Fly(e, to, height, speed, burner, mostG, MathF.Max(e.Speed * Patience(e), 40));

    /// <summary>Straight and level over a target: holds an altitude above the sea and leaves it only for a hill.</summary>
    public void Steady(Entity e, Vector2 to, float altitude, float speed, bool burner = false, float mostG = 0)
    {
        float ahead = MathF.Max(e.Speed * Patience(e), 40),
            angle = Geo.Wrap(Geo.Angle(to - e.Pos) - e.Facing),
            climb = MathF.Max(Math.Clamp((altitude - e.Alt) / (e.Speed * 5), -0.05f, 0.08f), Lowest(e, 32));
        Bend(e, 2 * e.Speed * e.Speed / ahead * MathF.Sin(Math.Clamp(angle, -MathF.PI / 2, MathF.PI / 2)), climb, speed, burner, mostG);
    }

    /// <summary>Flies a circle around a point; from far away it joins the circle along its edge.</summary>
    /// <param name="turn">1 or -1: the direction of the circle.</param>
    public void Circle(Entity e, Vector2 centre, float radius, int turn, float height, float speed)
    {
        Vector2 off = e.Pos - centre;
        float dist = MathF.Max(off.Length(), 1),
            ahead = MathF.Max(e.Speed * Patience(e), 40);
        Vector2 to;
        if (dist > radius * 1.25f)
        {
            float edge = MathF.Asin(MathF.Min(1, radius / dist));
            to = e.Pos + Geo.Dir(Geo.Angle(-off) - turn * edge) * ahead;
        }
        else
            to = centre + Geo.Dir(Geo.Angle(off) + turn * ahead / radius) * radius;
        Fly(e, to, height, speed, false, 0, ahead);
    }

    /// <summary>Points the path straight at a place in the air or on the ground: dives and air combat.</summary>
    public void Aim(Entity e, Vector3 to, float speed, bool burner, float eager = 2.2f)
    {
        var d = e.Def.Flight!;
        var f = e.Flight!;
        Vector2 flat = new Vector2(to.X, to.Z) - e.Pos;
        float dist = MathF.Max(flat.Length(), 1),
            climb = Math.Clamp(MathF.Atan2(to.Y - e.Alt, dist), -0.7f, 0.7f);
        climb = MathF.Max(climb, Lowest(e));
        float turn = Geo.Wrap(Geo.Angle(flat) - e.Facing);
        var stick = new Stick(e.Speed * eager * Math.Clamp(turn, -0.9f, 0.9f), e.Speed * eager * (climb - f.Climb), speed * Haste(e), burner);
        FlightModel.Step(e, d, stick, World.Dt);
    }

    /// <summary>A hard level turn to one side, without a goal.</summary>
    public void Turn(Entity e, int side, float load, float height, float speed) =>
        Level(e, side * Atmosphere.Gravity * MathF.Sqrt(MathF.Max(load * load - 1, 0)), height, speed, false, load);

    private void Fly(Entity e, Vector2 to, float height, float speed, bool burner, float mostG, float ahead)
    {
        // the acceleration that leads through the point on a circle
        float angle = Geo.Wrap(Geo.Angle(to - e.Pos) - e.Facing);
        Level(e, 2 * e.Speed * e.Speed / ahead * MathF.Sin(Math.Clamp(angle, -MathF.PI / 2, MathF.PI / 2)), height, speed, burner, mostG);
    }

    private void Level(Entity e, float side, float height, float speed, bool burner, float mostG)
    {
        // up and down: hold the height above the ground that is coming, and more above a city with towers
        float reach = MathF.Max(e.Speed * 2.4f, 60),
            goal = 0,
            steep = e.Def.Flight!.MaxG > 4 ? 0.34f : 0.16f;
        for (int k = 0; k <= 2; k++)
        {
            Vector2 p = e.Pos + e.Forward * (reach * 0.5f * k);
            goal = MathF.Max(goal, MathF.Max(GroundAt(p) + height, roofs.At(p) + 32));
        }
        float climb = Math.Clamp((goal - e.Alt) / reach, -steep * 0.7f, steep);
        Bend(e, side, MathF.Max(climb, Lowest(e, height * 0.55f)), speed, burner, mostG);
    }

    private void Bend(Entity e, float side, float climb, float speed, bool burner, float mostG) =>
        FlightModel.Step(e, e.Def.Flight!, new Stick(side, e.Speed * 1.5f * (climb - e.Flight!.Climb), speed * Haste(e), burner, mostG), World.Dt);

    private float GroundAt(Vector2 p) => MathF.Max(w.Map.SurfaceAt(w.Map.Clamp(p)), 0);

    /// <summary>The flattest climb that still clears every hill and every roof within the next seconds.</summary>
    private float Lowest(Entity e, float clear = 26)
    {
        float low = -1.2f;
        for (int k = 1; k <= 7; k++)
        {
            float x = k * MathF.Max(e.Speed * 0.75f, 25);
            Vector2 p = e.Pos + e.Forward * x;
            low = MathF.Max(low, MathF.Atan((MathF.Max(GroundAt(p) + clear, roofs.At(p) + 16) - e.Alt) / x));
        }
        return MathF.Min(low, e.Def.Flight!.MaxG > 4 ? 0.7f : 0.3f);
    }

    /// <summary>Seconds that a pilot looks ahead: agile aircraft correct quickly, big ones slowly.</summary>
    private static float Patience(Entity e) => e.Def.Flight!.MaxG > 4 ? 1.25f : 2.6f;

    /// <summary>Research, weather and a general offensive change how fast an aircraft is flown.</summary>
    public float Haste(Entity e) => e.SpeedMul * w.Weather.AirSpeed * (w.Tick < e.BoostUntil ? 1.12f : 1);
}
