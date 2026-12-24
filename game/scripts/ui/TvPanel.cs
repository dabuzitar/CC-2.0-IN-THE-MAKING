using System;
using Godot;
using Meridian.Audio;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>A television set in the corner: a host asks the leader a hard question and the player answers.</summary>
public partial class TvPanel : PanelContainer
{
    private BattleScene _s = null!;
    private Label _show = null!,
        _text = null!,
        _who = null!;
    private VBoxContainer _answers = null!;
    private Portrait _face = null!;
    private ProgressBar _time = null!;
    private double _closeAt = -1,
        _clock;

    public void Setup(BattleScene scene)
    {
        _s = scene;
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        AddThemeStyleboxOverride("panel", Look.Box(new Color(0.02f, 0.03f, 0.045f, 0.97f), new Color("#c23b3b"), 2, 6, 12));
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight);
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.Both;
        OffsetRight = -14;
        OffsetTop = -120;
        OffsetBottom = -120;
        CustomMinimumSize = new Vector2(440, 0);
        var all = Look.Column(8);
        AddChild(all);
        var head = Look.Row(8);
        var live = Look.Panel(new Color("#c22626"), null, 6, 2);
        live.AddChild(Look.Label("LIVE", 13, Colors.White, true));
        head.AddChild(live);
        head.AddChild(_show = Look.Label("", 15, null, true));
        all.AddChild(head);
        all.AddChild(_face = new Portrait { CustomMinimumSize = new Vector2(412, 232) });
        all.AddChild(_who = Look.Label("", 13, Look.Dim));
        all.AddChild(_text = Look.Paragraph("", 17, 412));
        all.AddChild(_answers = Look.Column(5));
        all.AddChild(
            _time = new ProgressBar
            {
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 5),
                MaxValue = 1,
                Step = 0.001,
            }
        );
    }

    public void Open()
    {
        if (_s.Player.OpenBroadcast is not { } b)
            return;
        Visible = true;
        _closeAt = -1;
        _show.Text = b.Show;
        var leader = _s.Player.Country.Leader;
        _who.Text = $"{b.Host} asks {leader.Title} {leader.Name}";
        _text.Text = Fill(b.Question);
        _face.Show(leader, _s.Player.Country, false);
        _answers.Empty();
        for (int i = 0; i < b.Options.Length; i++)
        {
            int n = i;
            var o = b.Options[i];
            var button = Look.Button(o.Text, () => _s.Order(new Command(CommandKind.Answer, _s.Me) { Number = n }), 15);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.CustomMinimumSize = new Vector2(412, 0);
            button.Alignment = HorizontalAlignment.Left;
            _answers.AddChild(button);
        }
        _s.Audio.Ui("news");
        Voice.Make(Fill(b.Question), true, s => _face.Speak(s, false));
        ResetSize();
    }

    public void Reply(string text)
    {
        if (!Visible)
            return;
        _answers.Empty();
        _text.Text = Fill(text);
        _closeAt = _clock + 7;
        Voice.Make(Fill(text), false, s => _face.Speak(s, true));
        ResetSize();
    }

    private string Fill(string text) =>
        text.Replace("{country}", _s.Player.Country.Name).Replace("{leader}", _s.Player.Country.Leader.Name).Replace("{title}", _s.Player.Country.Leader.Title);

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        _clock += delta;
        var p = _s.Player;
        if (_closeAt < 0 && p.OpenBroadcast == null)
            _closeAt = _clock + 0.5;
        _time.Visible = _closeAt < 0;
        if (_closeAt < 0)
            _time.Value = Math.Clamp((p.BroadcastDeadline - _s.World.Tick) / ((double)PoliticsSystem.AnswerSeconds * World.TicksPerSecond), 0, 1);
        else if (_clock > _closeAt)
            Visible = false;
    }
}

/// <summary>A painted leader who blinks and moves the mouth while speaking.</summary>
public partial class Portrait : Control
{
    private Texture2D? _calm,
        _open,
        _blink,
        _flag;
    private double _t,
        _nextBlink = 2;
    private AudioStreamPlayer? _voice;
    private double _talkUntil;

    public override void _Ready()
    {
        ClipContents = true;
        AddChild(_voice = new AudioStreamPlayer { Bus = "Voice" });
    }

    public void Show(LeaderDef leader, CountryDef country, bool quiet)
    {
        string name = $"portraits/leader_{leader.Face:00}";
        _calm = App.Content.Texture(name);
        _open = App.Content.Texture(name + "_open");
        _blink = App.Content.Texture(name + "_blink");
        _flag = Look.Flag(country.Id);
        QueueRedraw();
    }

    /// <param name="self">True when the leader speaks, false for the voice of the host.</param>
    public void Speak(AudioStream stream, bool self)
    {
        if (_voice == null)
            return;
        _voice.Stream = stream;
        _voice.Play();
        _talkUntil = self ? _t + stream.GetLength() : 0;
    }

    public void Talk(double seconds) => _talkUntil = _t + seconds;

    public override void _Process(double delta)
    {
        _t += delta;
        if (IsVisibleInTree())
            QueueRedraw();
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        DrawRect(all, new Color(0.10f, 0.14f, 0.2f));
        if (_flag != null)
            DrawTextureRect(_flag, new Rect2(Size.X * 0.42f, -Size.Y * 0.05f, Size.X * 0.62f, Size.X * 0.42f), false, new Color(0.5f, 0.52f, 0.56f, 0.55f));
        if (_t > _nextBlink + 0.13)
            _nextBlink = _t + 2 + _t * 7.3 % 3;
        bool talking = _t < _talkUntil && MathF.Sin((float)_t * 21) + MathF.Sin((float)_t * 13.7f) > 0;
        var face =
            talking && _open != null ? _open
            : _t > _nextBlink && _blink != null ? _blink
            : _calm;
        if (face != null)
        {
            Vector2 s = face.GetSize();
            float k = Size.Y * 1.02f / s.Y,
                sway = MathF.Sin((float)_t * 0.9f) * 2;
            DrawTextureRect(face, new Rect2(Size.X * 0.30f - s.X * k / 2 + sway, Size.Y * 0.01f, s * k), false);
        }
        for (float y = 0; y < Size.Y; y += 3)
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(0, 0, 0, 0.10f));
        DrawRect(all, new Color(0, 0, 0, 0.6f), false, 2);
    }
}
