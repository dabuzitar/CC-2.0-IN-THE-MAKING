using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>Everything worth knowing about a country, on one card.</summary>
public partial class CountryCard : PanelContainer
{
    private VBoxContainer _body = null!;
    private Color _accent;
    private string _title = "";

    public void Setup(string title, Color accent, float width)
    {
        _title = title;
        _accent = accent;
        CustomMinimumSize = new Vector2(width, 0);
        AddThemeStyleboxOverride("panel", Look.Box(Look.Back, accent.Darkened(0.35f), 1, 6, 16));
        AddChild(_body = Look.Column(7));
    }

    public void Show(GameData data, CountryDef c, params Control[] below)
    {
        float width = CustomMinimumSize.X - 34;
        foreach (var n in below)
            n.GetParent()?.RemoveChild(n);
        _body.Empty();
        _body.AddChild(Look.Label(_title, 14, _accent, true));
        var head = Look.Row(14);
        var frame = Look.Panel(Colors.Black, null, 2, 2);
        frame.AddChild(Look.Picture(Look.Flag(c.Id), 126, 84));
        head.AddChild(frame);
        var names = Look.Column(0).Grow();
        var big = Look.Label(c.Name, c.Name.Length > 14 ? 23 : 29, null, true);
        names.AddChild(big);
        names.AddChild(Look.Label(c.Capital + "  ·  " + c.Region, 13, Look.Dim));
        names.AddChild(Stars(c.Power));
        head.AddChild(names);
        _body.AddChild(head);
        var lead = Look.Row(10);
        var face = Look.Panel(new Color(0.1f, 0.14f, 0.2f), null, 0, 2);
        face.AddChild(Look.Picture(App.Content.Texture($"portraits/leader_{c.Leader.Face:00}"), 62, 62, true));
        lead.AddChild(face);
        var who = Look.Column(0).Grow();
        who.AddChild(Look.Label($"{c.Leader.Title} {c.Leader.Name}", 15, null, true));
        who.AddChild(Look.Paragraph(c.Summary, 14, width - 80, Look.Dim));
        lead.AddChild(who);
        _body.AddChild(lead);
        void System(string icon, string kind, BonusDef? d, Color color)
        {
            if (d == null)
                return;
            var row = Look.Row(10);
            row.AddChild(Look.Picture(Look.Icon(icon), 40, 30));
            var t = Look.Column(0).Grow();
            var line = Look.Row(6);
            line.AddChild(Look.Label(kind, 12, color, true));
            line.AddChild(Look.Label(d.Name, 15, null, true));
            t.AddChild(line);
            t.AddChild(Look.Paragraph(d.Description, 13, width - 54, Look.Dim));
            row.AddChild(t);
            _body.AddChild(row);
        }
        System("glyph_offence", "MILITARY", data.Doctrines.GetValueOrDefault(c.Doctrine), Look.Of(Section.Offence));
        System("glyph_barrage", "ARTILLERY", data.Artilleries.GetValueOrDefault(c.Artillery), Look.Of(Section.Defence));
        System("glyph_intelligence", "INTELLIGENCE", data.IntelSystems.GetValueOrDefault(c.Intelligence), Look.Of(Section.Intelligence));
        System("glyph_economy", "ECONOMY", data.Economies.GetValueOrDefault(c.Economy), Look.Of(Section.Economy));
        var special = Look.Row(12);
        if (data.Entities.TryGetValue(c.Signature.Unit, out var unit))
        {
            var box = Look.Row(8).Grow();
            box.AddChild(Look.Framed(Look.Photo(unit.Id, c), 84, 54, Look.Edge));
            var t = Look.Column(0);
            t.AddChild(Look.Label("OWN DESIGN", 11, Look.Accent, true));
            t.AddChild(Look.Paragraph(c.Signature.Name, 14, width / 2 - 108));
            box.AddChild(t);
            special.AddChild(box);
        }
        if (data.Operations.TryGetValue(c.Special, out var op))
        {
            var box = Look.Row(8).Grow();
            box.AddChild(Look.Framed(Catalogue.PhotoOf(op), 84, 54, Look.Edge));
            var t = Look.Column(0);
            t.AddChild(Look.Label("SPECIAL OPERATION", 11, Look.Accent, true));
            t.AddChild(Look.Paragraph(op.Name, 14, width / 2 - 108));
            box.AddChild(t);
            box.TooltipText = op.Description;
            box.MouseFilter = MouseFilterEnum.Stop;
            special.AddChild(box);
        }
        _body.AddChild(special);
        _body.AddChild(Weapons(data, c));
        foreach (var n in below)
            _body.AddChild(n);
    }

    /// <summary>Photographs of the best weapon of each kind, attack first, then defence.</summary>
    private static Control Weapons(GameData data, CountryDef c)
    {
        var row = Look.Row(6);
        Role[][] kinds =
        [
            [Role.HeavyTank, Role.Tank],
            [Role.StealthFighter, Role.Fighter],
            [Role.Bomber, Role.AttackJet, Role.AttackHeli],
            [Role.MissileLauncher, Role.RocketArtillery, Role.Artillery],
            [Role.Destroyer, Role.Submarine, Role.MissileBoat],
            [Role.Sam, Role.AntiAir],
        ];
        var arsenal = c.Arsenal.Select(id => data.Entities[id]).ToList();
        foreach (var kind in kinds)
        {
            // the first kind of the group that the country has, and of that the most valuable one
            var best = kind.Select(r => arsenal.Where(e => e.Role == r).MaxBy(e => e.Cost)).FirstOrDefault(e => e != null);
            if (best == null)
                continue;
            var photo = Look.Framed(Look.Photo(best.Id, c), 78, 50, best.Section == Section.Defence ? Look.Of(Section.Defence) : Look.Of(Section.Offence));
            photo.MouseFilter = MouseFilterEnum.Stop;
            photo.TooltipText = c.Signature.Unit == best.Id ? c.Signature.Name : best.Name;
            row.AddChild(photo);
        }
        return row;
    }

    private static Control Stars(int power)
    {
        var row = Look.Row(6);
        row.AddChild(
            Look.Label(
                power switch
                {
                    5 => "Superpower",
                    4 => "Great power",
                    3 => "Regional power",
                    2 => "Small state",
                    _ => "Tiny state, foreign aid",
                },
                13,
                Look.Accent
            )
        );
        row.AddChild(new Pips { Count = power, CustomMinimumSize = new Vector2(74, 14) });
        return row;
    }

    private partial class Pips : Control
    {
        public int Count;

        public override void _Draw()
        {
            for (int i = 0; i < 5; i++)
                DrawRect(new Rect2(i * 14, 3, 11, 8), i < Count ? Look.Accent : new Color(1, 1, 1, 0.12f));
        }
    }
}
