using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Audio;

/// <summary>Sounds that never stop: wind, rain, engines, rotors, fire and the murmur of a city near the camera.</summary>
public partial class Ambience : Node3D
{
    private sealed class Loop
    {
        public AudioStreamPlayer? Flat;
        public AudioStreamPlayer3D? Near;
        public float Want,
            Now;
        public Vector3 Where;
    }

    /// <summary>Metres around the middle of the picture in which engines, rotors and fires are heard.</summary>
    private const float Reach = 240;

    private readonly Dictionary<string, Loop> _loops = [];
    private BattleScene _s = null!;
    private double _wait;

    public void Setup(BattleScene scene)
    {
        _s = scene;
        ProcessMode = ProcessModeEnum.Always;
        foreach (string name in new[] { "wind", "rain", "town" })
            Add(name, false);
        foreach (string name in new[] { "engine", "rotor", "fire" })
            Add(name, true);
    }

    private void Add(string name, bool near)
    {
        if (Content.Sound("loop_" + name) is not { } stream)
            return;
        var l = new Loop();
        if (near)
            AddChild(
                l.Near = new AudioStreamPlayer3D
                {
                    Stream = stream,
                    Bus = "Effects",
                    UnitSize = 60,
                    MaxDistance = 1000,
                    VolumeDb = -60,
                }
            );
        else
            AddChild(
                l.Flat = new AudioStreamPlayer
                {
                    Stream = stream,
                    Bus = "Effects",
                    VolumeDb = -60,
                }
            );
        _loops[name] = l;
    }

    private void Want(string name, float loud, Vector3 where = default)
    {
        if (!_loops.TryGetValue(name, out var l))
            return;
        l.Want = loud;
        if (loud > 0)
            l.Where = where;
    }

    /// <summary>Adds up what can be heard around the point the camera looks at.</summary>
    private void Look()
    {
        var focus = _s.Rig.Focus;
        float height = _s.Rig.Camera.GlobalPosition.Y - focus.Y,
            close = Math.Clamp(1.35f - height / 560, 0.12f, 1);
        string weather = _s.World.Weather.Id;
        Want(
            "wind",
            weather switch
            {
                "blizzard" or "sandstorm" => 0.75f,
                "storm" => 0.5f,
                "snow" or "rain" => 0.3f,
                _ => 0.12f,
            } + Math.Clamp(height / 2400, 0, 0.2f)
        );
        Want(
            "rain",
            weather switch
            {
                "storm" => 0.55f,
                "rain" => 0.42f,
                _ => 0,
            } * (0.6f + 0.4f * close)
        );

        float town = 0;
        foreach (var z in _s.World.Map.Zones)
            if (z.IsCity && z.Population > 0)
                town = Math.Max(town, 1 - V2.Distance(z.Pos, focus.ToSim()) / (z.Extent + 60));
        Want("town", Math.Max(0, town) * 0.35f * close);

        float engine = 0,
            rotor = 0,
            fire = 0;
        Vector3 engineAt = default,
            rotorAt = default,
            fireAt = default;
        foreach (var e in _s.World.Entities)
        {
            if (!e.Alive || e.Def.Kind == EntityKind.Infantry)
                continue;
            float d = V2.Distance(e.Pos, focus.ToSim());
            if (d > Reach || e.Owner != _s.Me && !_s.CanSee(e.Pos))
                continue;
            float k = 1 - d / Reach;
            if (e.Def.Role is Role.AttackHeli or Role.TransportHeli)
            {
                if (!e.IsAirborne)
                    continue;
                rotor += k;
                rotorAt += new Vector3(e.Pos.X, e.Alt, e.Pos.Y) * k;
            }
            else if (e.Def.IsBuilding)
            {
                if (e.HealthShare < 0.4f)
                {
                    fire += k;
                    fireAt += e.Pos.To3(2) * k;
                }
            }
            else if (!e.IsAirborne && V2.DistanceSquared(e.Pos, e.PrevPos) > 0.004f)
            {
                engine += k;
                engineAt += e.Pos.To3(1) * k;
            }
        }
        Want("engine", MathF.Min(engine * 0.22f, 0.7f) * close, engine > 0 ? engineAt / engine : default);
        Want("rotor", MathF.Min(rotor * 0.4f, 0.9f) * close, rotor > 0 ? rotorAt / rotor : default);
        Want("fire", MathF.Min(fire * 0.35f, 0.6f) * close, fire > 0 ? fireAt / fire : default);
    }

    public override void _Process(double delta)
    {
        if ((_wait -= delta) < 0)
        {
            _wait = 0.2;
            Look();
        }
        foreach (var l in _loops.Values)
        {
            float want = _s.Paused ? 0 : l.Want;
            l.Now += (want - l.Now) * MathF.Min(1, (float)delta * 2.5f);
            bool on = l.Now > 0.004f;
            float db = Mathf.LinearToDb(MathF.Max(l.Now, 0.0005f));
            if (l.Flat is { } f)
            {
                f.VolumeDb = db;
                if (on != f.Playing)
                {
                    if (on)
                        f.Play(GD.Randf() * (float)f.Stream.GetLength());
                    else
                        f.Stop();
                }
            }
            if (l.Near is { } n)
            {
                n.VolumeDb = db - 3;
                if (l.Where != default)
                    n.Position = n.Playing ? n.Position.Lerp(l.Where, MathF.Min(1, (float)delta * 3)) : l.Where;
                if (on != n.Playing)
                {
                    if (on)
                        n.Play(GD.Randf() * (float)n.Stream.GetLength());
                    else
                        n.Stop();
                }
            }
        }
    }
}
