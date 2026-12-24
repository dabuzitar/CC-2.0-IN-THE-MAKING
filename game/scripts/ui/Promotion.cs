using System;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>Shown for some seconds when the command rank rises: the new rank and what it opens.</summary>
public partial class Promotion : CenterContainer
{
    private double _left = 9;

    public Promotion(BattleScene s, Action research)
    {
        var (w, p) = (s.World, s.Player);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        OffsetTop = 180;
        OffsetBottom = 400;
        var panel = Look.Panel(Look.Back, Look.Accent, 18, 5);
        AddChild(panel);
        var all = Look.Column(8);
        panel.AddChild(all);
        var head = Look.Row(16);
        head.Alignment = BoxContainer.AlignmentMode.Center;
        head.AddChild(new Badge { Rank = p.Rank, CustomMinimumSize = new Vector2(40, 44) });
        head.AddChild(Look.Label("PROMOTED TO " + w.Politics.RankName(p.Rank).ToUpperInvariant(), 26, Look.Accent, true));
        all.AddChild(head);
        var fresh = w.Data.Upgrades.Values.Where(u => u.Rank == p.Rank && w.Production.Useful(p, u)).Take(6).ToList();
        if (fresh.Count > 0)
        {
            all.AddChild(Look.Label("Now open for research:", 14, Look.Dim, false, HorizontalAlignment.Center));
            var row = Look.Row(8);
            row.Alignment = BoxContainer.AlignmentMode.Center;
            foreach (var u in fresh)
            {
                var b = IconButton.Of(128, 86);
                b.Icon = App.Content.Photo(u.Id)
                    ?? u.Unlocks.Where(id => p.Arsenal.Contains(id) || w.Data.Strikes.ContainsKey(id) || w.Data.Operations.ContainsKey(id))
                        .Select(id => Look.Photo(id, p.Country))
                        .FirstOrDefault(t => t != null)
                    ?? Look.Photo(u.Id);
                b.Title = u.Name;
                b.TooltipText = u.Description;
                b.Clicked = () =>
                {
                    QueueFree();
                    research();
                };
                row.AddChild(b);
            }
            all.AddChild(row);
        }
    }

    public override void _Process(double delta)
    {
        _left -= delta;
        Modulate = new Color(1, 1, 1, (float)Math.Clamp(_left, 0, 1));
        if (_left <= 0)
            QueueFree();
    }

    private partial class Badge : Control
    {
        public int Rank;

        public override void _Draw() => RankBadge.Chevrons(this, Size / 2, Rank, Look.Accent);
    }
}
