using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Audio;

/// <summary>
/// Plays every sound of a battle. Names are files in game/sounds; "cannon" also finds cannon_1, cannon_2 ...
/// so variations can be added by dropping in more files.
/// </summary>
public partial class SoundBoard : Node3D
{
    private readonly List<AudioStreamPlayer3D> _far = [];
    private readonly List<AudioStreamPlayer> _near = [];
    private readonly Dictionary<string, AudioStream[]> _sets = [];
    private readonly Dictionary<string, double> _last = [];
    private readonly Random _rng = new(8);
    private int _nextFar,
        _nextNear;
    private double _clock;
    private AudioListener3D? _ear;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 40; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Bus = "Effects",
                UnitSize = 26,
                MaxDistance = 620,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                AttenuationFilterCutoffHz = 9000,
                PanningStrength = 0.75f,
            };
            AddChild(p);
            _far.Add(p);
        }
        for (int i = 0; i < 8; i++)
        {
            var p = new AudioStreamPlayer { Bus = "Interface" };
            AddChild(p);
            _near.Add(p);
        }
        _ear = new AudioListener3D();
        AddChild(_ear);
        _ear.MakeCurrent();
    }

    public override void _Process(double delta) => _clock += delta;

    /// <summary>The ear hangs between the camera and the spot it looks at.</summary>
    public void Listen(Vector3 focus, Vector3 camera, float yaw)
    {
        if (_ear != null)
            _ear.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw), focus.Lerp(camera, 0.35f));
    }

    private AudioStream? Pick(string name)
    {
        if (!_sets.TryGetValue(name, out var set))
        {
            var list = new List<AudioStream>();
            if (Content.Sound(name) is { } one)
                list.Add(one);
            for (int i = 1; Content.Sound($"{name}_{i}") is { } more; i++)
                list.Add(more);
            _sets[name] = set = [.. list];
        }
        return set.Length == 0 ? null : set[_rng.Next(set.Length)];
    }

    public void StopAll()
    {
        foreach (var p in _far)
            p.Stop();
        foreach (var p in _near)
            p.Stop();
    }

    public void At(string name, Vector3 pos, float volume = 0, float wobble = 0.08f, float gap = 0.035f)
    {
        // many guns firing in the same instant would only add noise
        if (_last.TryGetValue(name, out double t) && _clock - t < gap)
            return;
        _last[name] = _clock;
        if (Pick(name) is not { } stream)
            return;
        AudioStreamPlayer3D? free = null;
        for (int i = 0; i < _far.Count && free == null; i++)
        {
            var c = _far[(_nextFar + i) % _far.Count];
            if (!c.Playing)
            {
                free = c;
                _nextFar = (_nextFar + i + 1) % _far.Count;
            }
        }
        free ??= _far[_nextFar++ % _far.Count];
        free.Stream = stream;
        free.Position = pos;
        free.VolumeDb = volume;
        free.PitchScale = 1 + (_rng.NextSingle() - 0.5f) * 2 * wobble;
        free.Play();
    }

    public void Ui(string name, float volume = 0)
    {
        if (Pick(name) is not { } stream)
            return;
        var p = _near[_nextNear++ % _near.Count];
        p.Stream = stream;
        p.VolumeDb = volume;
        p.Play();
    }

    // ----- battle ---------------------------------------------------------------

    public void Shot(WeaponDef d, Vector3 pos)
    {
        if (d.Sound == "")
            return;
        float volume = d.Sound switch
        {
            "rifle" => -9,
            "silenced" => -16,
            "mg" => -7,
            "autocannon" or "aa_gun" => -5,
            "cannon" => 0,
            "cannon_heavy" => 2,
            "howitzer" => 2,
            "howitzer_heavy" => 5,
            "launch" => 7,
            _ => -1,
        };
        At(d.Sound, pos, volume, 0.07f, d.Projectile == ProjectileKind.Bullet ? 0.07f : 0.03f);
    }

    public void Boom(string effect, Vector3 pos)
    {
        string? name = effect switch
        {
            "spark" => null,
            "spark_big" => "hit",
            "small" or "airburst" => "boom_small",
            "medium" or "vehicle_death" or "air_death" or "scatter" => "boom_medium",
            "large" or "fire" or "collapse_small" or "ship_death" or "lightning" => "boom_large",
            "huge" or "collapse_large" or "buster" or "rod" => "boom_huge",
            "emp" => "emp",
            "water" => "splash",
            "nuke" => "nuke",
            _ => "boom_small",
        };
        if (name == null)
            return;
        At(
            name,
            pos,
            name switch
            {
                "hit" => -12,
                "boom_small" => -3,
                "boom_medium" => 1,
                "boom_large" => 5,
                "boom_huge" => 9,
                "nuke" => 16,
                _ => 0,
            },
            0.1f,
            name == "hit" ? 0.09f : 0.04f
        );
    }
}
