using Godot;
using Meridian.App;

namespace Meridian.Audio;

/// <summary>Background music. Tracks are files in game/sounds/music: menu_1, battle_1, battle_2 ...</summary>
public partial class Music : Node
{
    private AudioStreamPlayer _player = null!;
    private string _mood = "";
    private int _number;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_player = new AudioStreamPlayer { Bus = "Music" });
        _player.Finished += Next;
    }

    public void Play(string mood)
    {
        if (mood == _mood && _player.Playing)
            return;
        _mood = mood;
        _number = 0;
        if (mood == "")
        {
            Fade();
            return;
        }
        Next();
    }

    private void Next()
    {
        if (_mood == "")
            return;
        _number++;
        var track = Content.Sound($"music/{_mood}_{_number}");
        if (track == null)
        {
            if (_number == 1)
                return;
            _number = 1;
            track = Content.Sound($"music/{_mood}_1");
        }
        _player.Stream = track;
        _player.VolumeDb = 0;
        _player.Play();
    }

    private void Fade()
    {
        var t = CreateTween();
        t.TweenProperty(_player, "volume_db", -40, 1.2);
        t.TweenCallback(
            Callable.From(() =>
            {
                if (_mood == "")
                    _player.Stop();
            })
        );
    }
}
