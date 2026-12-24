using System;
using System.Collections.Generic;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Special operations, and the aircraft from abroad that carry them out.</summary>
public partial class BattleScene
{
    /// <summary>An aircraft that only passes over. It does not exist in the rules.</summary>
    private sealed class Flyby
    {
        public int Id,
            Player;
        public required EntityDef Def;

        /// <summary>The place it passes at the time "When", and its direction of flight.</summary>
        public Vector3 Over,
            Way;
        public double When;
        public float Speed,
            Before,
            After;
        public bool Propellers => Def.Flight is { Shaft: > 0 };

        public bool Shown(double clock) => clock > When - Before && clock < When + After;

        public Vector3 At(double clock) => Over + Way * (Speed * (float)(clock - When));
    }

    private sealed class Jumper
    {
        public Vector3 From,
            To;
        public double Leaves,
            Lands;
        public int Player;
    }

    private readonly List<Flyby> _flybys = [];
    private readonly List<Jumper> _jumpers = [];
    private int _flybyId;

    private void Operation(SimEvent e)
    {
        V2 at = new(e.From.X, e.From.Z),
            to = new(e.To.X, e.To.Z);
        Vector3 pos = at.To3(MathF.Max(0, World.Map.SurfaceAt(World.Map.Clamp(at))));
        if (!World.Data.Operations.TryGetValue(e.Id, out var o))
            return;
        bool seen = CanSee(at) || e.Player == Me;
        switch (o.Effect)
        {
            case OperationEffect.Smoke:
                SmokeScreen(pos, o);
                break;
            case OperationEffect.Paradrop when seen:
                Paradrop(pos, e.Player, (int)o.Amount);
                break;
            case OperationEffect.AirRaid:
            {
                V2 dir = StrategicSystem.RaidWay(World.Players[e.Player], at, to);
                Vector3 release = pos + dir.To3() * -StrategicSystem.ThrowOf(World.Data.Weapons[o.Payload]) + Vector3.Up * StrategicSystem.RaidHeight;
                for (int i = 0; i < 3; i++)
                    Fly("bomber_cloudbreaker", release, dir, (i - 1) * 62, i == 1 ? 0 : -46, StrategicSystem.RaidSpeed, StrategicSystem.RaidLead, e.Player);
                break;
            }
            case OperationEffect.RepairAll:
                foreach (var b in World.Of(e.Player))
                    if (b.Def.IsBuilding && CanSee(b.Pos))
                        Fx.Play("spark", b.Center.To3());
                break;
            case OperationEffect.DisableArea when seen:
                Fx.Play("emp", pos + Vector3.Up * 6, Fx.ScaleOf("emp", o.Radius));
                Audio.Boom("emp", pos);
                break;
            case OperationEffect.Storm:
                StormWall(pos, o);
                break;
            case OperationEffect.Convert when seen:
                Fx.Play("signal", pos + Vector3.Up * 1.5f, o.Radius / 32);
                Audio.Boom("emp", pos);
                break;
        }
    }

    private void SmokeScreen(Vector3 pos, OperationDef o)
    {
        for (int i = 0; i < 190; i++)
            Later(_rng.NextDouble() * o.Seconds * 0.8, () =>
            {
                float a = _rng.NextSingle() * Mathf.Tau,
                    r = MathF.Sqrt(_rng.NextSingle()) * o.Radius;
                Fx.Puff(
                    pos + new Vector3(MathF.Cos(a) * r, 1.5f, MathF.Sin(a) * r),
                    new Vector3(0.7f, 0.25f, 0.3f),
                    11 + _rng.NextSingle() * 9,
                    1.9f,
                    6.5f,
                    new Color(0.78f, 0.79f, 0.80f) * (0.86f + 0.14f * _rng.NextSingle()),
                    0.42f,
                    0.3f
                );
            });
    }

    /// <summary>
    /// The storm machine: a wall of dark cloud turns around the target for as long as the lightning falls.
    /// It stays low and leaves the middle open, so the player can always see what is being hit.
    /// </summary>
    private void StormWall(Vector3 pos, OperationDef o)
    {
        float k = o.Radius / 60;
        for (int i = 0; i < 460; i++)
            Later(_rng.NextDouble() * (o.Seconds - 1), () =>
            {
                float a = _rng.NextSingle() * Mathf.Tau,
                    up = _rng.NextSingle();
                Vector3 side = new(MathF.Cos(a), 0, MathF.Sin(a)),
                    at = pos + side * o.Radius * (1.12f + 0.3f * up + 0.12f * _rng.NextSingle());
                at.Y = MathF.Max(0, World.Map.SurfaceAt(World.Map.Clamp(new V2(at.X, at.Z)))) + (3 + up * 30) * k;
                float shade = 0.75f + 0.5f * _rng.NextSingle();
                Fx.Puff(
                    at,
                    new Vector3(-side.Z, 0.12f, side.X) * (13 + 7 * up),
                    (24 + up * 16) * k,
                    1.5f,
                    5.2f,
                    new Color(0.20f, 0.22f, 0.27f) * shade,
                    0.85f,
                    0.05f
                );
            });
        for (int i = 0; i < 14; i++)
            Later(0.6 + _rng.NextDouble() * o.Seconds, () =>
            {
                float a = _rng.NextSingle() * Mathf.Tau;
                Fx.Play("storm_flash", pos + new Vector3(MathF.Cos(a) * o.Radius * 1.25f, 24 * k, MathF.Sin(a) * o.Radius * 1.25f), k);
            });
    }

    // ----- aircraft from abroad -----------------------------------------------------------

    /// <param name="over">The point in the air that the leading aircraft reaches after "wait" seconds.</param>
    /// <param name="side">Metres to the right of the leading aircraft.</param>
    /// <param name="ahead">Metres in front of it.</param>
    private void Fly(string id, Vector3 over, V2 dir, float side, float ahead, float speed, double wait, int player)
    {
        if (dir == V2.Zero)
            dir = new V2(1, 0);
        _flybys.Add(
            new Flyby
            {
                Id = ++_flybyId,
                Def = World.Data.Entities[id],
                Player = player,
                Over = over + new V2(-dir.Y, dir.X).To3() * side + dir.To3() * ahead,
                Way = dir.To3(),
                When = Clock + wait,
                Speed = speed,
                Before = (float)wait,
                After = 2600 / speed,
            }
        );
    }

    private void Paradrop(Vector3 pos, int player, int teams)
    {
        V2 home = World.Players[player].Home,
            dir = Geo.Normalize(pos.ToSim() - home);
        const float height = StrategicSystem.DropHeight,
            speed = StrategicSystem.DropSpeed;
        double over = Clock + StrategicSystem.DropLead;
        Fly("bomber_bear", pos + Vector3.Up * (height + 8), dir, 0, teams * StrategicSystem.DropGap * -speed / 2, speed, StrategicSystem.DropLead, player);
        for (int i = 0; i < teams * 4; i++)
        {
            int team = i / 4;
            V2 to = World.Map.Clamp(pos.ToSim() + Geo.Dir(team * 2.4f) * (8 + team * 2.6f) + Geo.Dir(i * 1.57f) * 5);
            double leaves = over + (team + i % 4 * 0.25) * StrategicSystem.DropGap;
            _jumpers.Add(
                new Jumper
                {
                    From = pos + dir.To3(height) + dir.To3() * ((float)(leaves - over) * speed - teams * StrategicSystem.DropGap * speed / 2),
                    To = to.To3(MathF.Max(0, World.Map.SurfaceAt(to))),
                    Leaves = leaves,
                    Lands = leaves + height / StrategicSystem.Descent,
                    Player = player,
                }
            );
        }
    }

    private void Flybys()
    {
        var later = Units.Batch.Later;
        later.Clear();
        for (int i = _flybys.Count - 1; i >= 0; i--)
        {
            var f = _flybys[i];
            if (Clock > f.When + f.After)
            {
                _flybys.RemoveAt(i);
                continue;
            }
            Vector3 side = f.Way.Cross(Vector3.Up).Normalized();
            var at = new Transform3D(new Basis(f.Way, Vector3.Up, side).Scaled(Vector3.One * f.Def.ModelScale), f.At(Clock));
            Units.Passing(f.Def, at, f.Player, (float)Clock);
        }
        for (int i = _jumpers.Count - 1; i >= 0; i--)
        {
            var j = _jumpers[i];
            if (Clock < j.Leaves)
                continue;
            float t = (float)(Clock - j.Leaves),
                all = (float)(j.Lands - j.Leaves);
            if (t > all + 0.6f)
            {
                _jumpers.RemoveAt(i);
                continue;
            }
            // the speed of the aircraft is lost within seconds, after that the parachute only sinks
            Vector3 at = j.From.Lerp(j.To, MathF.Min(1, (1 - MathF.Exp(-t / 1.4f)) / (1 - MathF.Exp(-all / 1.4f))));
            at.Y = Mathf.Lerp(j.From.Y, j.To.Y, MathF.Min(1, t / all));
            float swing = MathF.Sin(t * 1.7f + i) * 0.10f * MathF.Min(1, t),
                open = Math.Clamp((t - 0.5f) / 0.9f, 0.06f, 1);
            Units.Parachutist(new Transform3D(new Basis(Vector3.Right, swing), at), open * Math.Clamp((all + 0.6f - t) / 0.6f, 0.05f, 1), j.Player);
        }
    }
}
