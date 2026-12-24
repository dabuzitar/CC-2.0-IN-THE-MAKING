using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Audio;

/// <summary>
/// Plays every sound of a battle. Names are files in game/sounds; "cannon" also finds cannon_1, cannon_2 ...
/// so variations can be added by dropping in more files.
/// Sound needs time to travel: what happens a kilometre away is seen first and heard almost three seconds later.
/// </summary>
public partial class SoundBoard : Node3D
{
    /// <summary>Metres per second.</summary>
    public const float Speed = 340;

    private readonly List<AudioStreamPlayer3D> _far = [];
    private readonly List<AudioStreamPlayer> _near = [];
    private readonly Dictionary<string, AudioStream[]> _sets = [];
    private readonly Dictionary<string, double> _last = [];
    private readonly List<(double Arrives, string Name, Vector3 Pos, float Volume, float Wobble, float Reach)> _onTheWay = [];
    private readonly Random _rng = new(8);
    private int _nextFar,
        _nextNear;
    private double _clock;
    private float _zoom = 1,
        _close = 100;
    private AudioListener3D? _ear;

    /// <summary>Where the player hears from.</summary>
    public Vector3 Ear => _ear?.GlobalPosition ?? Vector3.Zero;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < 40; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Bus = "Effects",
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                PanningStrength = 0.75f,
                MaxDb = 6,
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

    public override void _Process(double delta)
    {
        _clock += delta;
        for (int i = _onTheWay.Count - 1; i >= 0; i--)
        {
            var s = _onTheWay[i];
            if (s.Arrives > _clock)
                continue;
            _onTheWay.RemoveAt(i);
            Play(s.Name, s.Pos, s.Volume, s.Wobble, s.Reach);
        }
    }

    /// <summary>The ear hangs between the camera and the spot it looks at. From high above it hears a wider area.</summary>
    public void Listen(Vector3 focus, Vector3 camera, float yaw)
    {
        float far = focus.DistanceTo(camera);
        _zoom = Math.Clamp(far / 100, 0.8f, 6);
        // everything around the spot the player looks at is heard at once
        _close = 60 + far * 0.6f;
        if (_ear != null)
            _ear.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw), focus.Lerp(camera, 0.35f));
    }

    /// <summary>Seconds until the sound of something at this place arrives.</summary>
    public float Delay(Vector3 pos) => MathF.Max(0, pos.DistanceTo(Ear) - _close) / Speed;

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
        _onTheWay.Clear();
        foreach (var p in _far)
            p.Stop();
        foreach (var p in _near)
            p.Stop();
    }

    /// <param name="gap">The same sound is not started twice within this many seconds.</param>
    /// <param name="reach">Metres after which nothing is left of it.</param>
    public void At(string name, Vector3 pos, float volume = 0, float wobble = 0.08f, float gap = 0.035f, float reach = 700)
    {
        // many guns firing in the same instant would only add noise
        if (_last.TryGetValue(name, out double t) && _clock - t < gap)
            return;
        if (pos.DistanceTo(Ear) > reach * MathF.Sqrt(_zoom))
            return;
        _last[name] = _clock;
        float late = Delay(pos);
        if (late > 0.04f)
            _onTheWay.Add((_clock + late, name, pos, volume, wobble, reach));
        else
            Play(name, pos, volume, wobble, reach);
    }

    private void Play(string name, Vector3 pos, float volume, float wobble, float reach)
    {
        if (Pick(name) is not { } stream)
            return;
        // in a large battle every gun steps back a little, so that it does not become one wall of noise and the great blasts stand out
        if (!(name.StartsWith("boom_large") || name.StartsWith("boom_huge") || name is "nuke" or "sonic_boom"))
            volume -= 1.5f + 11 * MathF.Log10(1 + _far.Count(p => p.Playing) / 4f);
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
        free.UnitSize = 26 * MathF.Pow(_zoom, 0.75f);
        free.MaxDistance = reach * MathF.Sqrt(_zoom);
        // the air swallows the high tones first: far explosions are only a deep rumble
        free.AttenuationFilterCutoffHz = reach > 1000 ? 2600 : 7000;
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
        float reach = d.Sound switch
        {
            "rifle" or "silenced" or "mg" => 600,
            "launch" => 5000,
            "cannon_heavy" or "howitzer" or "howitzer_heavy" or "missile_heavy" => 1800,
            _ => 1000,
        };
        At(d.Sound, pos, volume, 0.07f, d.Projectile == ProjectileKind.Bullet ? 0.07f : 0.03f, reach);
    }

    public void Boom(string effect, Vector3 pos)
    {
        string? name = effect switch
        {
            "spark" => null,
            "spark_big" => "hit",
            "small" or "airburst" => "boom_small",
            "medium" or "vehicle_death" or "air_death" or "scatter" => "boom_medium",
            "large" or "fire" or "crash" or "collapse_small" or "ship_death" or "lightning" => "boom_large",
            "huge" or "collapse_large" or "buster" or "buster_heavy" or "buster_giant" or "rod" => "boom_huge",
            "dig" => "dig",
            "emp" => "emp",
            "water" => "splash",
            "nuke" => "nuke",
            _ => "boom_small",
        };
        if (name == null)
            return;
        var (volume, reach) = name switch
        {
            "hit" => (-12f, 500f),
            "boom_small" => (-3, 1200),
            "boom_medium" => (1, 2400),
            "boom_large" => (5, 4500),
            "boom_huge" => (
                effect is "buster_giant" ? 14
                : effect is "buster_heavy" ? 11
                : 9,
                9000
            ),
            "nuke" => (16, 40000),
            "dig" => (3, 1500),
            _ => (0, 1200),
        };
        At(name, pos, volume, 0.1f, name == "hit" ? 0.09f : 0.04f, reach);
    }
}
