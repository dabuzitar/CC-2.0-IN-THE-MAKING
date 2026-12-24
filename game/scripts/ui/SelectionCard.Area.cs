using System.Linq;
using Godot;
using Meridian.Sim;

namespace Meridian.Ui;

/// <summary>A secured area: who protects it, who has come in, and buttons for its size and place.</summary>
public partial class SelectionCard
{
    private void Area(SecuredArea a)
    {
        var row = Look.Row(12);
        AddChild(row);
        row.AddChild(Look.Picture(Look.Icon("glyph_defence"), 76, 76));
        var text = Look.Column(2).Grow();
        row.AddChild(text);
        text.AddChild(Look.Label("SECURED AREA", 19, Look.Of(Section.Defence).Lightened(0.3f), true));
        var state = Look.Label("", 14, Look.Dim);
        text.AddChild(state);
        var facts = Look.Label("", 13, Look.Dim);
        text.AddChild(facts);
        _live.Add(() =>
        {
            state.Text =
                a.Intruders.Count == 0 ? "All quiet"
                : a.Intruders.Count == 1 ? "An intruder: our units attack"
                : $"{a.Intruders.Count} intruders: our units attack them";
            state.AddThemeColorOverride("font_color", a.Intruders.Count == 0 ? Look.Good : Look.Bad);
            var jets = a.Units.Select(_s.World.Get).OfType<Entity>().Where(e => e.Air != null).ToList();
            int above = jets.Count(e => e.Flying && e.Order.Kind == OrderKind.Guard);
            facts.Text = $"{a.Radius:0} m around the shield" + (jets.Count > 0 ? $"  ·  {above} of {jets.Count} jets in the air" : "");
        });

        var grid = new GridContainer { Columns = 6, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 4);
        AddChild(grid);
        foreach (var g in a.Units.Select(_s.World.Get).OfType<Entity>().GroupBy(u => u.Def).OrderByDescending(g => g.Key.Cost).Take(6))
        {
            var b = IconButton.Of(65, 54);
            b.Icon = Look.Photo(g.Key.Id, _s.Player.Country);
            b.Corner = g.Count() > 1 ? g.Count().ToString() : "";
            int[] ids = [.. g.Select(u => u.Id)];
            b.Clicked = () => _c.Select(ids);
            b.TooltipText = $"{_s.Player.NameOf(g.Key)}: click to select them. With another order they leave the area.";
            grid.AddChild(b);
        }
        AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow(false, true));

        var orders = Look.Row(4);
        AddChild(orders);
        void Add(string name, string tip, System.Action act)
        {
            var b = Look.Button(name, act, 12);
            b.TooltipText = tip;
            b.CustomMinimumSize = new Vector2(0, 38);
            orders.AddChild(b.Grow());
        }
        Add("BIGGER", "A wider circle", () => _c.ResizeArea(1.3f));
        Add("SMALLER", "A smaller circle", () => _c.ResizeArea(1 / 1.3f));
        Add("MOVE", "Everyone protects another place: click it, or draw a new circle", () => _c.Use(Tool.Secure));
        Add("UNITS", "Selects everyone who protects this area", () => _c.Select(a.Units.ToArray()));
        Add("GIVE UP", "The units are free again", _c.ReleaseArea);
    }
}
