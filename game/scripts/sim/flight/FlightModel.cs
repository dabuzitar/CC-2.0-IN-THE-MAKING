using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>The air near the ground, in SI units.</summary>
public static class Atmosphere
{
    public const float Gravity = 9.81f;

    /// <summary>Kilograms per cubic metre.</summary>
    public static float Density(float height) => 1.225f * MathF.Exp(-MathF.Max(height, 0) / 8500);

    /// <summary>Speed of sound in metres per second.</summary>
    public static float Sound(float height) => 340.3f - 0.0039f * MathF.Max(height, 0);
}

/// <summary>What the pilot asks for in this step.</summary>
/// <param name="Side">Wanted sideways acceleration in m/s², positive towards growing headings.</param>
/// <param name="Up">Wanted upward acceleration in m/s² on top of holding the aircraft in the air.</param>
/// <param name="Speed">Wanted speed in m/s.</param>
/// <param name="Burner">The afterburner may be used.</param>
/// <param name="MostG">Greatest load factor, 0 = whatever the airframe can take.</param>
public readonly record struct Stick(float Side, float Up, float Speed, bool Burner = false, float MostG = 0);

/// <summary>
/// The laws of flight for everything with wings: a point mass that is held up by lift, pushed by thrust and slowed by drag.
///
///   lift   = load factor · weight, and never more than  air pressure · wing area · greatest lift coefficient
///   drag   = air pressure · wing area · (cd0(Mach) + k · cl²)
///   turn   = load factor · g · sin(bank) / speed
///   climb  = (load factor · g · cos(bank) − g · cos(climb)) / speed
///
/// So an aircraft can only turn by banking, hard turns cost speed, slow flight makes wide wings necessary,
/// and nothing can stop in the air. The figures of every type are in data/units (block "flight").
/// </summary>
public static class FlightModel
{
    private const float G = Atmosphere.Gravity;

    /// <summary>Advances one aircraft by one rule step.</summary>
    public static void Step(Entity e, AirframeDef d, in Stick stick, float dt)
    {
        var f = e.Flight!;
        float v = MathF.Max(e.Speed, 5),
            weight = f.Mass * G,
            pressure = 0.5f * Atmosphere.Density(e.Alt) * v * v * d.Wing;

        // ---- bank and load factor: only as much lift as the wing and the airframe can give
        float most = MathF.Min(stick.MostG > 0 ? MathF.Min(stick.MostG, d.MaxG) : d.MaxG, pressure * LiftLimit(d, f) / weight);
        float up = MathF.Min(stick.Up + G * MathF.Cos(f.Climb), most * G),
            room = MathF.Sqrt(MathF.Max(0, most * most * G * G - up * up)),
            side = Math.Clamp(stick.Side, -room, room);
        // big aircraft are never banked steeper than a level turn allows
        float steepest = d.MaxG > 4 ? 1.53f : MathF.Acos(1 / d.MaxG),
            bank = Math.Clamp(MathF.Atan2(side, MathF.Max(up, 0.3f * G)), -steepest, steepest),
            roll = d.Roll * (MathF.PI / 180);
        f.Bank += Math.Clamp(Geo.Wrap(bank - f.Bank) * 4.5f, -roll, roll) * dt;
        float load = (side * MathF.Sin(f.Bank) + up * MathF.Cos(f.Bank)) / G;
        f.Load = Geo.Approach(f.Load, Math.Clamp(load, -0.6f, most), d.MaxG * 1.4f * dt);

        // ---- thrust against drag
        float lift = f.Load * weight / pressure,
            drag =
                pressure * (DragAt(d, v / Atmosphere.Sound(e.Alt)) + d.Induced * lift * lift + (f.Gear ? 0.02f : 0) + (f.Flaps ? 0.02f : 0))
                + pressure / d.Wing * f.Stores;
        float need = drag + f.Mass * (G * MathF.Sin(f.Climb) + (stick.Speed - v) * 0.55f),
            dry = ThrustAt(d, v, false),
            full = ThrustAt(d, v, true);
        f.Burner = stick.Burner && full > dry && need > dry * (f.Burner ? 0.94f : 1.02f);
        float force = Math.Clamp(need, dry * 0.04f, f.Burner ? full : dry);
        f.Brake = Geo.Approach(f.Brake, need < 0 ? MathF.Min(1, -need / (pressure * AirBrake)) : 0, 2.5f * dt);
        f.Throttle = force / dry;
        v += ((force + f.Rockets - drag - pressure * AirBrake * f.Brake) / f.Mass - G * MathF.Sin(f.Climb)) * dt;

        // ---- the path bends
        e.Speed = MathF.Max(v, 5);
        f.Climb += (f.Load * MathF.Cos(f.Bank) - MathF.Cos(f.Climb)) * G / e.Speed * dt;
        f.Climb = Math.Clamp(f.Climb, -1.2f, 1.2f);
        e.Facing = Geo.Wrap(e.Facing + f.Load * G * MathF.Sin(f.Bank) / (e.Speed * MathF.Cos(f.Climb)) * dt);
        float nose = Math.Clamp(lift / LiftSlope, -0.1f, 0.42f);
        f.Nose += (nose - f.Nose) * 0.35f;

        e.Pos += e.Forward * (e.Speed * MathF.Cos(f.Climb) * dt);
        e.Alt += e.Speed * MathF.Sin(f.Climb) * dt;
    }

    /// <summary>Extra drag coefficient of fully opened air brakes.</summary>
    private const float AirBrake = 0.1f;

    /// <summary>Lift coefficient gained by one radian of angle of attack.</summary>
    private const float LiftSlope = 4.2f;

    private static float LiftLimit(AirframeDef d, FlightPart f) => f.Flaps ? d.Lift * 1.3f : d.Lift;

    // ----- figures that pilots know by heart --------------------------------

    /// <summary>Newtons. Jet engines gain from the ram effect at high speed, propellers lose with speed.</summary>
    public static float ThrustAt(AirframeDef d, float speed, bool burner)
    {
        if (d.Shaft > 0)
            return MathF.Min(d.Thrust, d.Shaft * 0.8f / MathF.Max(speed, 10)) * 1000;
        float m = speed / 340;
        return burner && d.Burner > 0 ? d.Burner * (1 - 0.18f * m + 0.24f * m * m) * 1000 : d.Thrust * (1 - 0.3f * m + 0.16f * m * m) * 1000;
    }

    /// <summary>Drag coefficient without lift. Near the speed of sound shock waves form and it rises steeply.</summary>
    public static float DragAt(AirframeDef d, float mach)
    {
        float wave =
            mach < 0.86f ? 0
            : mach < 1.06f ? Smooth((mach - 0.86f) / 0.2f)
            : 1 / MathF.Sqrt(1 + (mach - 1.06f) * 1.3f);
        return d.Drag + d.WaveDrag * wave;
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <summary>Slowest speed at which the wing still carries the aircraft.</summary>
    public static float StallSpeed(AirframeDef d, float mass, bool flaps = false, float load = 1) =>
        MathF.Sqrt(2 * load * mass * G / (Atmosphere.Density(50) * d.Wing * d.Lift * (flaps ? 1.3f : 1)));

    /// <summary>Speed of the tightest turn: slower the wing cannot carry the greatest load, faster the circle becomes wider.</summary>
    public static float CornerSpeed(AirframeDef d, float mass) => StallSpeed(d, mass, false, d.MaxG);

    /// <summary>Load factor that the engines can hold without losing speed.</summary>
    public static float SustainedLoad(AirframeDef d, float mass, float speed, bool burner)
    {
        float pressure = 0.5f * Atmosphere.Density(100) * speed * speed * d.Wing,
            spare = ThrustAt(d, speed, burner) / pressure - DragAt(d, speed / 340);
        return spare <= 0 ? 1 : Math.Clamp(MathF.Sqrt(spare / d.Induced) * pressure / (mass * G), 1, MathF.Min(d.MaxG, pressure * d.Lift / (mass * G)));
    }

    public static float TurnRadius(float speed, float load) => speed * speed / (G * MathF.Sqrt(MathF.Max(load * load - 1, 0.01f)));

    /// <summary>With idling engines and open air brakes the speed falls by this share for every metre.</summary>
    public static float BrakeRate(AirframeDef d, float mass) => 0.5f * Atmosphere.Density(100) * d.Wing * (d.Drag + AirBrake) / mass;

    /// <summary>Metres that it takes to become slower.</summary>
    public static float BrakeWay(AirframeDef d, float mass, float from, float to) => from <= to ? 0 : MathF.Log(from / to) / BrakeRate(d, mass);

    /// <summary>Fastest level flight near the ground: thrust equals drag, or the limit of the airframe.</summary>
    public static float TopSpeed(AirframeDef d, float mass, bool burner)
    {
        for (float v = d.Limit; v > 30; v -= 1)
        {
            float pressure = 0.5f * Atmosphere.Density(100) * v * v * d.Wing,
                lift = mass * G / pressure;
            if (ThrustAt(d, v, burner) >= pressure * (DragAt(d, v / 340) + d.Induced * lift * lift))
                return v;
        }
        return 30;
    }

    /// <summary>Length of the run until the wheels leave the ground, without any help.</summary>
    public static float TakeOffRun(AirframeDef d, float mass)
    {
        float off = StallSpeed(d, mass, true) * 1.1f,
            v = 1,
            run = 0;
        for (int i = 0; i < 4000 && v < off; i++)
        {
            float pressure = 0.5f * 1.225f * v * v * d.Wing;
            v += (ThrustAt(d, v, true) - pressure * (d.Drag + 0.05f) - 0.03f * MathF.Max(0, mass * G - pressure * 0.4f)) / mass * 0.05f;
            run += v * 0.05f;
        }
        return run;
    }
}
