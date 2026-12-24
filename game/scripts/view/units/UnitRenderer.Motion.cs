using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Turrets, wheels, legs, rotors, doors and everything else that moves on a model.</summary>
public sealed partial class UnitRenderer
{
    // ----- moving parts -----------------------------------------------------------

    private static readonly Transform3D Hidden = new(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero);

    private void Animate(Entity e, Look l, float dt, float moved, bool off)
    {
        var def = e.Def;
        bool flying = def.IsAir && e.Air is not { Phase: AirPhase.Parked or AirPhase.Taxi or AirPhase.TaxiIn } && (e.Air != null || e.IsAirborne);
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
        // the lids of a silo open for a launch, and already while the player aims with it
        bool open = e.Super is { } sup && (_w.Tick < sup.OpenUntil || (e.Owner == _s.Me && _s.Sights.Planned?.From == e.Pos));
        l.Door = Approach(l.Door, open ? 1 : 0, dt * 0.55f);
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
                    if (flying && def.Kind != EntityKind.Helicopter && e.Flight is not { Gear: true })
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
                    t = new Transform3D(t.Basis, t.Origin + new Vector3(0, 0, -l.Door * (parts[i].Mesh?.GetAabb().Size.Z ?? 0) * 0.95f));
                    break;
                case Motion.DoorRight:
                    t = new Transform3D(t.Basis, t.Origin + new Vector3(0, 0, l.Door * (parts[i].Mesh?.GetAabb().Size.Z ?? 0) * 0.95f));
                    break;
                case Motion.Missile:
                    if (e.Weapons.Length > 0 && !e.Weapons[0].HasAmmo || e.Super is { } silo && _w.Tick < silo.EmptyUntil)
                        t = Hidden;
                    break;
            }
            int p = parts[i].Parent;
            l.Global[i] = (p >= 0 ? l.Global[p] : l.Root) * t;
        }
    }
}
