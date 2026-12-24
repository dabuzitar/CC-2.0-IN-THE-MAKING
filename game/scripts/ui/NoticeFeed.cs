using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>One entry of data/text/notices.json.</summary>
public sealed class NoticeText
{
    public string Key { get; set; } = "";
    public string Text { get; set; } = "";
    public string Tone { get; set; } = "plain";
    public string Sound { get; set; } = "";
    public string Say { get; set; } = "";
    public float Every { get; set; } = 5;
    public bool Ping { get; set; }
}

/// <summary>The list of messages in the corner, and the big red banner for launches.</summary>
public partial class NoticeFeed : VBoxContainer
{
    private readonly Dictionary<string, NoticeText> _texts = [];
    private readonly List<(PanelContainer Box, double Until)> _lines = [];
    private readonly Dictionary<string, double> _last = [];
    private BattleScene _s = null!;
    private Minimap _map = null!;
    private Label _banner = null!;
    private double _bannerUntil;
    private string _lastText = "";
    private double _lastTime;
    private static double Now => Time.GetTicksMsec() / 1000.0;

    public void Setup(BattleScene scene, Minimap map, Label banner)
    {
        _s = scene;
        _map = map;
        _banner = banner;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 4);
        foreach (string root in new[] { Path.Combine(Content.Home, "data/text"), Path.Combine(Content.Home, "custom/data/text") })
        {
            string file = Path.Combine(root, "notices.json");
            if (!File.Exists(file))
                continue;
            try
            {
                foreach (var t in JsonSerializer.Deserialize<NoticeText[]>(File.ReadAllText(file), GameData.Json) ?? [])
                    _texts[t.Key] = t;
            }
            catch (Exception e)
            {
                GD.PushError($"{file}: {e.Message}");
            }
        }
    }

    public void Show(SimEvent e)
    {
        if (e.Player >= 0 && e.Player != _s.Me || !_texts.TryGetValue(e.Id, out var t))
            return;
        string text = t.Text.Replace("{0}", e.Text);
        double now = Now;
        bool same = text == _lastText && now - _lastTime < 2.5;
        _lastText = text;
        _lastTime = now;
        var pos = new V2(e.From.X, e.From.Z);
        if (t.Ping && pos != default)
        {
            _map.Ping(pos, t.Tone is "good" ? Look.Good : Look.Bad);
            if (t.Tone is "bad" or "alert")
                _s.Player.LastAlarmPos = pos;
        }
        if (!same)
            Line(
                text,
                t.Tone switch
                {
                    "good" => Look.Good,
                    "bad" or "alert" => Look.Bad,
                    "warn" => Look.Warn,
                    _ => Look.Text,
                },
                pos
            );
        if (t.Tone == "alert")
        {
            _banner.Text = text;
            _bannerUntil = now + 6;
        }
        if (!same && t.Sound != "")
            _s.Audio.Ui(t.Sound);
        if (t.Say != "" && now - _last.GetValueOrDefault(t.Key, -99) > t.Every)
        {
            _last[t.Key] = now;
            Audio.Voice.Say(t.Say);
        }
    }

    public void Line(string text, Color color, V2 pos = default)
    {
        var box = new PanelContainer
        {
            MouseFilter = pos == default ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        var style = Look.Box(new Color(0.02f, 0.035f, 0.05f, 0.72f), null, 1, 3, 10);
        style.BorderColor = color;
        style.BorderWidthLeft = 3;
        box.AddThemeStyleboxOverride("panel", style);
        box.AddChild(Look.Label(text, 16, color.Lerp(Colors.White, 0.35f)));
        box.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && pos != default)
                _s.Rig.JumpTo(pos, false);
        };
        AddChild(box);
        _lines.Add((box, Now + 7));
        while (_lines.Count > 7)
            Drop(0);
    }

    private void Drop(int i)
    {
        _lines[i].Box.QueueFree();
        _lines.RemoveAt(i);
    }

    public override void _Process(double delta)
    {
        double now = Now;
        for (int i = _lines.Count - 1; i >= 0; i--)
        {
            float left = (float)(_lines[i].Until - now);
            if (left <= 0)
                Drop(i);
            else
                _lines[i].Box.Modulate = new Color(1, 1, 1, MathF.Min(1, left));
        }
        _banner.Visible = now < _bannerUntil;
        if (_banner.Visible)
            _banner.Modulate = new Color(1, 1, 1, 0.55f + 0.45f * MathF.Sin((float)now * 9));
    }
}
