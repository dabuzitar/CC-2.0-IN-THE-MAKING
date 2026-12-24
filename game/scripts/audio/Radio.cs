using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Meridian.App;
using Meridian.Sim;

namespace Meridian.Audio;

/// <summary>Short answers of the troops to clicks and orders. The lines are in data/text/replies.json.</summary>
public sealed class Radio
{
    private sealed class Lines
    {
        public Role[] Roles { get; set; } = [];
        public string[] Select { get; set; } = [];
        public string[] Move { get; set; } = [];
        public string[] Attack { get; set; } = [];
    }

    private readonly Dictionary<Role, Lines> _byRole = [];
    private readonly Random _rng = new();
    private readonly AudioStreamPlayer _player = new() { Bus = "Radio", ProcessMode = Node.ProcessModeEnum.Always };
    private double _next;
    private string _last = "";

    public Radio(Node host)
    {
        host.AddChild(_player);
        if (Content.Find("data/text/replies.json") is not { } file)
            return;
        try
        {
            foreach (var l in JsonSerializer.Deserialize<Lines[]>(File.ReadAllText(file), GameData.Json) ?? [])
            foreach (var r in l.Roles)
                _byRole[r] = l;
        }
        catch (Exception e)
        {
            GD.PushWarning("replies.json: " + e.Message);
        }
    }

    /// <summary>Speaks all lines of a country's army once in the background, so answers come without delay.</summary>
    public void Prepare(IEnumerable<EntityDef> army)
    {
        var lines = new Queue<string>(
            army.Select(d => _byRole.GetValueOrDefault(d.Role))
                .Where(l => l != null)
                .Distinct()
                .SelectMany(l => l!.Select.Concat(l.Move).Concat(l.Attack))
                .Distinct()
        );
        // one after the other, so that a warning never has to wait behind them
        void Next()
        {
            if (lines.TryDequeue(out string? t))
                Voice.Make(t, false, _ => Next());
        }
        Next();
    }

    public enum Mood
    {
        Select,
        Move,
        Attack,
    }

    public void Answer(Entity? e, Mood mood)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (e == null || now < _next || _player.Playing || !_byRole.TryGetValue(e.Def.Role, out var l))
            return;
        // a click now and then stays unanswered, otherwise the radio gets tiring
        if (_rng.NextSingle() < (mood == Mood.Select ? 0.25f : 0.12f))
            return;
        var set = mood switch
        {
            Mood.Select => l.Select,
            Mood.Move => l.Move,
            _ => l.Attack,
        };
        if (set.Length == 0)
            return;
        string text = set[_rng.Next(set.Length)];
        if (text == _last)
            text = set[_rng.Next(set.Length)];
        _last = text;
        _next = now + 1.6;
        Voice.Make(text, false, s =>
        {
            if (!GodotObject.IsInstanceValid(_player) || !_player.IsInsideTree())
                return;
            _player.Stream = s;
            _player.PitchScale = 0.94f + _rng.NextSingle() * 0.12f;
            _player.Play();
        });
    }
}
