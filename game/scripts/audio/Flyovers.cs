using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Audio;

/// <summary>
/// The roar of aircraft as it really reaches the ear. Sound leaves the engine, travels at 340 metres per second and arrives late.
/// So the noise comes from behind the aircraft that is seen, its pitch falls as it passes, and an aircraft that is faster than
/// sound cannot be heard at all until it has passed. Then its shock wave arrives: the double bang of the sound barrier.
/// </summary>
public partial class Flyovers : Node3D
{
    /// <summary>What an engine sounds like.</summary>
    /// <param name="Loop">File in game/sounds.</param>
    /// <param name="Power">Loudness compared with a fighter at full dry thrust.</param>
    public readonly record struct Engine(string Loop, float Power, bool Burner);

    private sealed class Track
    {
        public bool Super,
            Heard;
        public ulong Frame;
    }

    private sealed class Voice
    {
        public long Id;
        public string Loop = "";
        public ulong Frame;
        public required AudioStreamPlayer3D Roar,
            Burner;
    }

    private const int Most = 5;
    private const float Far = 4200;

    private readonly Dictionary<long, Track> _tracks = [];
    private readonly List<Voice> _voices = [];
    private readonly List<(long Id, Engine Engine, Vector3 From, float Loud, float Pitch)> _heard = [];
    private SoundBoard _board = null!;
    private Vector3 _ear;
    private bool _jumped;
    private ulong _frame;

    /// <summary>The shock wave of an aircraft has just passed over the player. Carries how close it was, 0 to 1.</summary>
    public event Action<float>? Struck;

    public void Setup(SoundBoard board)
    {
        _board = board;
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < Most; i++)
        {
            AudioStreamPlayer3D Player(string loop, float cutoff)
            {
                var p = new AudioStreamPlayer3D
                {
                    Stream = Content.Sound(loop),
                    Bus = "Effects",
                    UnitSize = 150,
                    MaxDistance = Far,
                    MaxDb = 6,
                    VolumeDb = -80,
                    PanningStrength = 0.8f,
                    AttenuationFilterCutoffHz = cutoff,
                };
                AddChild(p);
                return p;
            }
            _voices.Add(new Voice { Roar = Player("loop_jet", 4200), Burner = Player("loop_burner", 2600) });
        }
    }

    /// <summary>Begins a new picture.</summary>
    public void Begin()
    {
        _frame++;
        _jumped = _ear.DistanceTo(_board.Ear) > 250;
        _ear = _board.Ear;
        _heard.Clear();
    }

    /// <summary>Tells where an aircraft is. Call it once per picture for everything that has an engine and flies.</summary>
    /// <param name="v">Metres per second.</param>
    public void Hear(long id, Vector3 pos, Vector3 v, Engine engine)
    {
        Vector3 d = _ear - pos;
        float c = SoundBoard.Speed,
            speed = v.Length(),
            along = d.Dot(v);
        if (d.LengthSquared() > Far * Far)
        {
            _tracks.Remove(id);
            return;
        }
        // The sound heard now left the aircraft t seconds ago at pos - v t, and it had to travel |d + v t| = c t.
        float a = speed * speed - c * c,
            disc = along * along - a * d.LengthSquared(),
            t = MathF.Abs(a) < 200 ? (along < 0 ? -d.LengthSquared() / (2 * along) : -1)
            : disc < 0 ? -1
            : (-along - MathF.Sqrt(disc)) / a;
        bool audible = t > 0;
        Barrier(id, pos, v, speed / c, along, audible);
        if (!audible)
            return;
        Vector3 from = pos - v * t,
            way = _ear - from;
        float r = MathF.Max(1, way.Length()),
            toward = speed > 1 ? v.Dot(way) / (speed * r) : 0,
            pitch = Math.Clamp(1 / MathF.Max(0.2f, MathF.Abs(1 - speed / c * toward)), 0.62f, 1.9f),
            // a jet engine is loudest behind it
            loud = engine.Power * (0.35f + 0.65f * (1 - toward) / 2) * (engine.Burner ? 2.2f : 1);
        _heard.Add((id, engine, from, loud / r, pitch));
    }

    /// <summary>Watches the shock wave of an aircraft that is faster than sound.</summary>
    private void Barrier(long id, Vector3 pos, Vector3 v, float mach, float along, bool inside)
    {
        if (!_tracks.TryGetValue(id, out var track))
            // comes into earshot already faster than sound: its bang is still on the way, unless the wave has passed
            _tracks[id] = track = new Track { Super = mach > 1.005f, Heard = inside || mach <= 1.005f };
        track.Frame = _frame;
        if (_jumped)
            track.Heard = inside || mach <= 1.005f;
        if (mach > 1.005f)
        {
            if (!track.Super)
            {
                track.Super = true;
                // someone behind the place where it happens hears the bang from there, everyone ahead when the wave comes by
                track.Heard = along <= 0;
                if (track.Heard)
                    Bang(pos, pos.DistanceTo(_ear), true);
            }
            else if (!track.Heard && inside)
            {
                track.Heard = true;
                Vector3 closest = pos + v * (along / v.LengthSquared());
                Bang(closest, closest.DistanceTo(_ear), false);
            }
        }
        else if (mach < 0.985f && track.Super)
        {
            track.Super = false;
            // the wave leaves the aircraft and runs on alone
            if (!track.Heard)
                Bang(pos, pos.DistanceTo(_ear), true);
            track.Heard = true;
        }
    }

    private void Bang(Vector3 at, float distance, bool travels)
    {
        // the pressure of a shock wave falls more slowly with the distance than ordinary sound
        float volume = 13 - 9 * MathF.Log10(MathF.Max(1, distance / 120));
        // the direction counts, the loss over the distance is already in the volume
        Vector3 place = travels ? at : _ear + (at - _ear).Normalized() * MathF.Min(distance, 40);
        _board.At("sonic_boom", place, travels ? volume + 4 : volume, 0.05f, 0.12f, 9000);
        if (!travels || distance < 260)
            Struck?.Invoke(Math.Clamp(1.15f - distance / 700, 0, 1));
    }

    /// <summary>Gives the loudest aircraft a voice.</summary>
    public void End(bool silent)
    {
        _heard.Sort((x, y) => y.Loud.CompareTo(x.Loud));
        int n = silent ? 0 : Math.Min(Most, _heard.Count);
        for (int i = 0; i < n; i++)
        {
            var (id, engine, from, loud, pitch) = _heard[i];
            var voice = _voices.Find(x => x.Id == id) ?? _voices.Find(x => x.Frame < _frame && !Among(x.Id, n)) ?? _voices[^1];
            if (voice.Id != id || voice.Loop != engine.Loop)
            {
                voice.Id = id;
                if (voice.Loop != engine.Loop)
                    voice.Roar.Stream = Content.Sound(voice.Loop = engine.Loop);
                voice.Roar.VolumeDb = voice.Burner.VolumeDb = -80;
                Start(voice.Roar);
                Start(voice.Burner);
            }
            voice.Frame = _frame;
            float r = MathF.Max(1, from.DistanceTo(_ear)),
                want = Mathf.LinearToDb(MathF.Max(0.0001f, loud * r));
            voice.Roar.Position = voice.Burner.Position = from;
            voice.Roar.PitchScale = pitch;
            voice.Burner.PitchScale = 0.55f + 0.45f * pitch;
            voice.Roar.VolumeDb = Near(voice.Roar.VolumeDb, want + 1);
            voice.Burner.VolumeDb = Near(voice.Burner.VolumeDb, engine.Burner ? want + 4 : -80);
        }
        foreach (var v in _voices)
        {
            if (v.Frame == _frame || !v.Roar.Playing)
                continue;
            v.Roar.VolumeDb = v.Burner.VolumeDb = Near(v.Roar.VolumeDb, -80);
            if (v.Roar.VolumeDb > -60)
                continue;
            v.Roar.Stop();
            v.Burner.Stop();
            v.Id = 0;
        }
        if (_frame % 240 == 0)
            foreach (var (id, track) in _tracks)
                if (track.Frame != _frame)
                    _tracks.Remove(id);
    }

    private bool Among(long id, int n)
    {
        for (int i = 0; i < n; i++)
            if (_heard[i].Id == id)
                return true;
        return false;
    }

    private static void Start(AudioStreamPlayer3D p)
    {
        if (p.Stream != null)
            p.Play(GD.Randf() * (float)p.Stream.GetLength());
    }

    /// <summary>Quickly but without a click.</summary>
    private static float Near(float now, float want) => want > now ? MathF.Min(want, MathF.Max(now, want - 24) + 2.5f) : MathF.Max(want, now - 1.6f);
}
