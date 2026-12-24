using System;
using Godot;
using Meridian.Sim;

namespace Meridian.View;

/// <summary>What the camera can fly along with: any aircraft, and any bomb or missile.</summary>
public static class Rides
{
    /// <summary>Can this be followed right now?</summary>
    public static bool Possible(Entity e) => e.Alive && e.Flight != null && (e.IsAirborne || e.Air is { Phase: not AirPhase.Parked });

    public static Func<Ride?> With(BattleScene s, Entity e) =>
        () =>
        {
            // the camera stays with an aircraft that was shot down until it hits the ground
            if (!e.Alive && s.Units.Falling(e.Id) is { } wreck)
                return new Ride(wreck.At, wreck.Way, e.Def.Radius * 2.6f);
            if (!Possible(e))
                return null;
            Vector3 from = e.PrevPos.To3(e.PrevAlt),
                to = e.Pos.To3(e.Alt),
                way = to - from;
            // helicopters can drift sideways; the camera looks where the nose points
            if (e.Def.Kind != EntityKind.Jet || way.LengthSquared() < 0.02f)
                way = Geo.Dir(Convert.LerpAngle(e.PrevFacing, e.Facing, s.Alpha)).To3(way.Normalized().Y * 0.3f);
            return new Ride(from.Lerp(to, s.Alpha), way, e.Def.Radius * 2.1f);
        };

    public static Func<Ride?> With(BattleScene s, Projectile p) =>
        () => p.Alive && !p.Buried ? new Ride(p.Prev.To3().Lerp(p.Pos.To3(), s.Alpha), p.Pos.To3() - p.Prev.To3(), 7) : null;
}
