using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Godot;
using Meridian.App;

namespace Meridian.Audio;

/// <summary>
/// Spoken lines, made on the player's computer by the voices that come with Windows.
/// The words are written into memory and then played like any other sound, so volume and mute apply.
/// Ready-made recordings win: put "voice/unit ready.ogg" into game/custom/sounds to replace a line.
/// </summary>
public static class Voice
{
    private sealed record Job(string Text, bool Second, Action<AudioStream>? Done);

    private static readonly BlockingCollection<Job> Jobs = [];
    private static readonly ConcurrentQueue<(AudioStream Stream, Action<AudioStream>? Done)> Finished = new();
    private static readonly Dictionary<string, AudioStream> Known = [];
    private static Thread? _thread;
    private static AudioStreamPlayer? _player;
    private static readonly Queue<AudioStream> Waiting = new();

    /// <summary>Gives the speaker a place in the running scene.</summary>
    public static void Attach(Node host)
    {
        _player = new AudioStreamPlayer { Bus = "Voice", ProcessMode = Node.ProcessModeEnum.Always };
        host.AddChild(_player);
        Waiting.Clear();
    }

    private static string FileName(string text) => "voice/" + text.TrimEnd('.', '!').Replace(".", "").Replace(",", "").ToLowerInvariant();

    /// <summary>Says a short line after the ones already waiting.</summary>
    public static void Say(string text) => Make(text, false, Enqueue);

    private static void Enqueue(AudioStream s)
    {
        if (Waiting.Count < 3)
            Waiting.Enqueue(s);
    }

    /// <summary>Creates speech and hands it over when it is ready.</summary>
    /// <param name="second">Another voice, for conversations.</param>
    public static void Make(string text, bool second, Action<AudioStream> done)
    {
        if (Settings.Now.Voice <= 0 || text == "")
            return;
        if (Known.TryGetValue((second ? "2" : "1") + text, out var ready))
        {
            done(ready);
            return;
        }
        if (Content.Sound(FileName(text)) is { } file)
        {
            Known[(second ? "2" : "1") + text] = file;
            done(file);
            return;
        }
        if (Settings.Hidden || !OperatingSystem.IsWindows())
            return; // tests stay silent
        if (_thread == null)
        {
            _thread = new Thread(Work) { IsBackground = true, Name = "Voice" };
            if (OperatingSystem.IsWindows())
                _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }
        Jobs.Add(new Job(text, second, s =>
            {
                Known[(second ? "2" : "1") + text] = s;
                done(s);
            }));
    }

    /// <summary>Called every frame by the running scene.</summary>
    public static void Update()
    {
        while (Finished.TryDequeue(out var f))
            f.Done?.Invoke(f.Stream);
        if (_player == null || !GodotObject.IsInstanceValid(_player) || _player.Playing || Waiting.Count == 0)
            return;
        _player.Stream = Waiting.Dequeue();
        _player.Play();
    }

    private const int Rate = 22050;

    private static void Work()
    {
        dynamic? speaker = null;
        try
        {
            var type = OperatingSystem.IsWindows() ? Type.GetTypeFromProgID("SAPI.SpVoice") : null;
            if (type != null)
                speaker = Activator.CreateInstance(type);
        }
        catch (Exception)
        { /* no voices installed: the game simply stays quiet */
        }
        foreach (var job in Jobs.GetConsumingEnumerable())
        {
            if (speaker == null || !OperatingSystem.IsWindows())
                continue;
            try
            {
                dynamic voices = speaker.GetVoices("Language=409", "");
                int count = voices.Count;
                if (count == 0)
                {
                    voices = speaker.GetVoices("", "");
                    count = voices.Count;
                }
                if (count > 0)
                    speaker.Voice = voices.Item(job.Second && count > 1 ? 1 : 0);
                dynamic memory = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream")!)!;
                memory.Format.Type = 22; // 22 kHz, 16 bit, one channel
                speaker.AudioOutputStream = memory;
                speaker.Rate = 1;
                speaker.Speak(job.Text, 0);
                byte[] pcm = (byte[])memory.GetData();
                if (pcm.Length > 200)
                    Finished.Enqueue(
                        (
                            new AudioStreamWav
                            {
                                Format = AudioStreamWav.FormatEnum.Format16Bits,
                                MixRate = Rate,
                                Data = pcm,
                            },
                            job.Done
                        )
                    );
            }
            catch (Exception e)
            {
                GD.PushWarning("Voice: " + e.Message);
            }
        }
    }
}
