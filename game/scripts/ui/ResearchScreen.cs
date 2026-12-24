using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;

namespace Meridian.Ui;

/// <summary>
/// The research tree. One click orders a project together with everything it needs; the list is worked off by itself
/// as soon as there is money. The battle waits while the screen is open.
/// </summary>
public partial class ResearchScreen : ColorRect
{
    private const float TileW = 212,
        TileH = 74,
        GapX = 14,
        GapY = 6;
    private static readonly (string Id, string Name, Color Color)[] Branches =
    [
        ("air", "AIR FORCE", new Color("#7cc4ff")),
        ("land", "ARMY", new Color("#c8d26a")),
        ("sea", "NAVY", new Color("#5fd3d0")),
        ("missiles", "MISSILES", new Color("#ff8b5c")),
        ("defence", "DEFENCE", new Color("#62b4ff")),
        ("intelligence", "INTELLIGENCE", new Color("#5fe3cf")),
        ("economy", "ECONOMY", new Color("#ffd257")),
        ("secret", "SECRET PROJECTS", new Color("#d08bff")),
    ];

    private BattleScene _s = null!;
    private Action _close = null!;
    private Action<EntityDef> _build = null!;
    private Label _hint = null!;
    private HBoxContainer _ranks = null!,
        _detail = null!,
        _list = null!;
    private Button _missing = null!;
    private readonly List<ProjectTile> _tiles = [];
    private string _shown = "";
    private World W => _s.World;
    private Player P => _s.Player;

    public void Setup(BattleScene scene, Action close, Action<EntityDef> build)
    {
        (_s, _close, _build) = (scene, close, build);
        Color = new Color(0.008f, 0.014f, 0.022f, 0.93f);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Look.FitInto(this, 1884, 1030);
        var all = Look.Column(8);
        AddChild(all);
        all.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        all.OffsetLeft = 34;
        all.OffsetRight = -34;
        all.OffsetTop = 16;
        all.OffsetBottom = -14;

        var head = Look.Row(18);
        all.AddChild(head);
        var words = Look.Column(0);
        words.AddChild(Look.Label("RESEARCH", 32, Look.Accent, true));
        words.AddChild(_hint = Look.Label("", 14, Look.Dim));
        head.AddChild(words);
        head.AddChild(
            _missing = Look.Button(
                "BUILD IT",
                () =>
                {
                    if (W.FindDef(P, Role.Research) is { } d)
                        _build(d);
                },
                16,
                Look.Good
            )
        );
        head.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Grow());
        head.AddChild(_ranks = Look.Row(6));
        head.AddChild(Look.Button("BACK  (Esc)", _close, 16));

        // two halves with four branches each
        var halves = Look.Row(30).Grow(true, true);
        all.AddChild(halves);
        foreach (var part in new[] { Branches[..4], Branches[4..] })
        {
            var column = Look.Column(4).Grow();
            halves.AddChild(column);
            foreach (var (id, name, color) in part)
            {
                var projects = W.Data.Upgrades.Values.Where(u => u.Branch == id && W.Production.Useful(P, u) && (id != "sea" || W.Map.HasSea)).ToList();
                if (projects.Count == 0)
                    continue;
                column.AddChild(Look.Label(name, 14, color, true));
                var field = new BranchField { MouseFilter = MouseFilterEnum.Ignore };
                var places = new Dictionary<string, ProjectTile>();
                int rows = 1;
                foreach (var tier in projects.GroupBy(u => u.Tier))
                {
                    int row = 0;
                    foreach (var u in tier)
                    {
                        var tile = new ProjectTile
                        {
                            Project = u,
                            Tint = color,
                            Photo = PhotoOf(u),
                            Position = new Vector2((u.Tier - 1) * (TileW + GapX), row * (TileH + GapY)),
                            Size = new Vector2(TileW, TileH),
                            MouseFilter = MouseFilterEnum.Stop,
                        };
                        tile.Clicked = () => Start(u);
                        tile.RightClicked = () => Stop(u);
                        tile.Hovered = () => Detail(u, color);
                        places[u.Id] = tile;
                        _tiles.Add(tile);
                        row++;
                    }
                    rows = Math.Max(rows, row);
                }
                field.CustomMinimumSize = new Vector2(4 * TileW + 3 * GapX, rows * (TileH + GapY) - GapY);
                foreach (var tile in places.Values)
                foreach (string need in tile.Project.Needs)
                    if (places.TryGetValue(need, out var from))
                        field.Links.Add((from, tile));
                foreach (var tile in places.Values)
                    field.AddChild(tile);
                column.AddChild(field);
            }
        }
        var foot = Look.Panel(new Color(0.03f, 0.05f, 0.07f, 0.95f), null, 12, 4);
        foot.CustomMinimumSize = new Vector2(0, 128);
        var strip = Look.Row(16);
        foot.AddChild(strip);
        strip.AddChild(_detail = Look.Row(16).Grow());
        strip.AddChild(_list = Look.Row(5));
        all.AddChild(foot);
        Refresh();
        Detail(
            _tiles.FirstOrDefault(t => t.State == ProjectState.Running)?.Project
                ?? _tiles.FirstOrDefault(t => t.State == ProjectState.Open)?.Project
                ?? W.Data.Upgrades.Values.First(),
            Look.Accent
        );
    }

    /// <summary>Its own photograph, or that of the first weapon it opens.</summary>
    private Texture2D? PhotoOf(UpgradeDef u) =>
        App.Content.Photo(u.Id)
        ?? (u.Photo != "" ? App.Content.Photo(u.Photo) : null)
        ?? u.Unlocks.Where(id => P.Arsenal.Contains(id) || W.Data.Strikes.ContainsKey(id) || W.Data.Operations.ContainsKey(id))
            .Select(id => W.Data.Operations.TryGetValue(id, out var o) ? Catalogue.PhotoOf(o) : Look.Photo(id, P.Country))
            .FirstOrDefault(t => t != null)
        ?? Look.Photo(u.Id);

    private void Start(UpgradeDef u)
    {
        string why = W.Production.WhyNot(P, u);
        _s.Audio.Ui(why == "" ? "launch_order" : "refuse", -6);
        if (why != "")
            return;
        // the battle stands still, so the order is carried out at once
        W.Commander.Execute(new Command(CommandKind.Research, P.Id) { Id = u.Id });
        Refresh();
        Detail(u, Look.Accent);
    }

    private void Stop(UpgradeDef u)
    {
        if (!ProductionSystem.Ordered(P, u.Id))
            return;
        _s.Audio.Ui("click", -6);
        W.Commander.Execute(new Command(CommandKind.CancelResearch, P.Id) { Id = u.Id });
        Refresh();
        Detail(u, Look.Accent);
    }

    public override void _Process(double delta) => Refresh();

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k || k.Keycode is not (Key.Escape or Key.F6 or Key.T))
            return;
        GetViewport().SetInputAsHandled();
        _close();
    }

    private void Refresh()
    {
        string now =
            $"{P.Upgrades.Count}|{P.Researching}|{P.ResearchProgress:0.00}|{string.Join(",", P.ResearchList)}|{P.Rank}|{(int)P.Money}|{W.Owns(P.Id, Role.Research)}|{(int)P.Experience}";
        if (now == _shown)
            return;
        _shown = now;
        bool building = W.Owns(P.Id, Role.Research);
        _missing.Visible = !building;
        _hint.Text = !building
            ? $"You need a {W.FindDef(P, Role.Research)?.Name ?? "research building"} first."
            : $"Click what you want. Everything it needs is researched with it.   ·   {Look.Money(P.Money)} available";
        foreach (var t in _tiles)
        {
            string why = W.Production.WhyNot(P, t.Project);
            t.State =
                P.Has(t.Project.Id) ? ProjectState.Done
                : P.Researching == t.Project.Id ? ProjectState.Running
                : P.ResearchList.Contains(t.Project.Id) ? ProjectState.Ordered
                : why == "" || !building && !why.StartsWith("Needs rank") ? ProjectState.Open
                : ProjectState.Locked;
            t.Progress = P.ResearchProgress;
            t.Place = P.ResearchList.IndexOf(t.Project.Id) + (P.Researching != null ? 2 : 1);
            t.Why = why;
            var chain = W.Production.Chain(P, t.Project);
            (t.Price, t.Seconds, t.Steps) = (chain.Sum(u => u.Cost), chain.Sum(u => u.Time), chain.Count);
            t.QueueRedraw();
        }
        foreach (var t in _tiles)
            (t.GetParent() as BranchField)?.QueueRedraw();
        ShowList();
        _ranks.Empty();
        for (int r = 1; r <= W.Data.Rules.RankThresholds.Length; r++)
            _ranks.AddChild(
                new RankStep
                {
                    Rank = r,
                    Title = W.Politics.RankName(r),
                    Reached = P.Rank >= r,
                    Next = P.Rank + 1 == r,
                    Progress = W.Politics.RankProgress(P),
                    CustomMinimumSize = new Vector2(150, 50),
                    TooltipText = "Experience comes from destroyed enemies, finished buildings and research, cities taken and convoys brought home.",
                }
            );
    }

    /// <summary>What is being researched and what comes next. A click takes it off the list.</summary>
    private void ShowList()
    {
        _list.Empty();
        var ids = P.ResearchList.ToList();
        if (P.Researching is { } running)
            ids.Insert(0, running);
        if (ids.Count == 0)
            return;
        var name = Look.Column(2);
        name.AddChild(Look.Label("IN PROGRESS", 13, Look.Accent, true, HorizontalAlignment.Right));
        name.AddChild(Look.Label("A click takes\nit off the list", 12, Look.Dim, false, HorizontalAlignment.Right));
        _list.AddChild(name);
        for (int i = 0; i < Math.Min(ids.Count, 6); i++)
        {
            var u = W.Data.Upgrades[ids[i]];
            var b = IconButton.Of(104, 96);
            b.Icon = PhotoOf(u);
            b.Title = u.Name;
            b.Corner =
                P.Researching == u.Id ? $"{(int)(P.ResearchProgress * 100)}%"
                : i == 0 && P.Money < u.Cost ? "needs money"
                : "";
            b.CornerColor = P.Researching == u.Id ? Look.Accent : Look.Warn;
            b.Badge = P.Researching == u.Id ? "" : (i + 1).ToString();
            b.Progress = P.Researching == u.Id ? P.ResearchProgress : -1;
            b.Clicked = b.RightClicked = () => Stop(u);
            b.TooltipText = "Click to take it off the list. The money comes back.";
            _list.AddChild(b);
        }
    }

    /// <summary>The lower strip: what the project does, what it opens, what is missing.</summary>
    private void Detail(UpgradeDef u, Color color)
    {
        _detail.Empty();
        _detail.AddChild(Look.Framed(PhotoOf(u), 156, 100, color));
        var text = Look.Column(3);
        text.CustomMinimumSize = new Vector2(520, 0);
        text.AddChild(Look.Label(u.Name, 21, color.Lightened(0.3f), true));
        text.AddChild(Look.Paragraph(u.Description, 15, 520));
        string why = W.Production.WhyNot(P, u);
        var chain = W.Production.Chain(P, u);
        bool ordered = ProductionSystem.Ordered(P, u.Id);
        text.AddChild(
            Look.Label(
                P.Has(u.Id) ? "Finished"
                    : P.Researching == u.Id ? "In progress"
                    : ordered ? "On the list. Right-click to cancel."
                    : $"{Look.Money(chain.Sum(x => x.Cost))}   ·   {chain.Sum(x => x.Time):0} seconds" + (why == "" ? "" : "   ·   " + why),
                14,
                P.Has(u.Id) || ordered ? Look.Good
                    : why == "" ? Look.Text
                    : Look.Bad,
                true
            )
        );
        if (chain.Count > 1)
            text.AddChild(Look.Label("Together with: " + string.Join(", ", chain.Where(x => x != u).Select(x => x.Name)), 13, Look.Dim));
        _detail.AddChild(text);
        var opens = u.Unlocks.Where(id => P.Arsenal.Contains(id) || W.Data.Operations.ContainsKey(id) || W.Data.Strikes.ContainsKey(id)).ToList();
        if (opens.Count == 0)
            return;
        _detail.AddChild(Look.Label("OPENS", 13, Look.Dim, true));
        foreach (string id in opens.Take(P.ResearchList.Count > 1 ? 3 : 4))
        {
            var box = Look.Column(2);
            box.AddChild(Look.Framed(W.Data.Operations.TryGetValue(id, out var op) ? Catalogue.PhotoOf(op) : Look.Photo(id, P.Country), 118, 66, Look.Edge));
            var name = Look.Label(
                W.Data.Entities.TryGetValue(id, out var e) ? P.NameOf(e)
                    : W.Data.Strikes.TryGetValue(id, out var s) ? s.Name
                    : W.Data.Operations[id].Name,
                12,
                null,
                true,
                HorizontalAlignment.Center
            );
            name.CustomMinimumSize = new Vector2(122, 0);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            box.AddChild(name);
            _detail.AddChild(box);
        }
    }
}

public enum ProjectState
{
    Locked,
    Open,
    Ordered,
    Running,
    Done,
}

/// <summary>Lines from every project to the ones that need it.</summary>
public partial class BranchField : Control
{
    public readonly List<(ProjectTile From, ProjectTile To)> Links = [];

    public override void _Draw()
    {
        foreach (var (a, b) in Links)
        {
            Vector2 p = a.Position + new Vector2(a.Size.X, a.Size.Y / 2),
                q = b.Position + new Vector2(0, b.Size.Y / 2);
            var color = a.State == ProjectState.Done ? a.Tint : new Color(0.3f, 0.38f, 0.44f, 0.7f);
            float mid = q.X - 7;
            DrawPolyline([p, new Vector2(mid, p.Y), new Vector2(mid, q.Y), q], color, 2, true);
        }
    }
}

/// <summary>One project of the tree.</summary>
public partial class ProjectTile : Control
{
    public UpgradeDef Project = null!;
    public Color Tint;
    public Texture2D? Photo;
    public ProjectState State;
    public float Progress;
    public string Why = "";

    /// <summary>Its number on the list, from 1.</summary>
    public int Place;

    /// <summary>Price, time and number of projects, together with everything that has to be finished before.</summary>
    public int Price,
        Steps;
    public float Seconds;
    public Action? Clicked,
        RightClicked,
        Hovered;
    private bool _over;

    public override void _Ready()
    {
        MouseEntered += () =>
        {
            _over = true;
            Hovered?.Invoke();
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _over = false;
            QueueRedraw();
        };
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } m)
            return;
        AcceptEvent();
        if (!m.Pressed)
            (m.ButtonIndex == MouseButton.Left ? Clicked : RightClicked)?.Invoke();
    }

    public override void _Draw()
    {
        Vector2 s = Size;
        var all = new Rect2(Vector2.Zero, s);
        float light = State == ProjectState.Locked ? 0.8f : 1;
        DrawRect(all, new Color(0.045f, 0.065f, 0.085f));
        var frame = new Rect2(0, 0, 84, s.Y);
        if (Photo != null)
        {
            Vector2 t = Photo.GetSize();
            float k = MathF.Max(frame.Size.X / t.X, frame.Size.Y / t.Y);
            Vector2 part = frame.Size / k;
            DrawTextureRectRegion(Photo, frame, new Rect2((t - part) / 2, part), new Color(light, light, light));
        }
        if (_over)
            DrawRect(all, new Color(Tint, 0.12f));
        float x = 92,
            width = s.X - x - 6;
        // the name on one or two lines
        var words = Project.Name.Split(' ');
        string first = "",
            second = "";
        foreach (string word in words)
        {
            string longer = first == "" ? word : first + " " + word;
            if (second == "" && Look.Bold.GetStringSize(longer, HorizontalAlignment.Left, -1, 14).X <= width)
                first = longer;
            else
                second = second == "" ? word : second + " " + word;
        }
        var ink = State == ProjectState.Locked ? new Color(0.55f, 0.62f, 0.67f) : Colors.White;
        DrawString(Look.Bold, new Vector2(x, 18), first, HorizontalAlignment.Left, width, 14, ink);
        if (second != "")
            DrawString(Look.Bold, new Vector2(x, 34), second, HorizontalAlignment.Left, width, 14, ink);
        var (note, color) = State switch
        {
            ProjectState.Done => ("Finished", Look.Good),
            ProjectState.Running => ($"{(int)(Progress * 100)}%", Look.Accent),
            ProjectState.Ordered => ($"No. {Place} on the list", Look.Accent),
            ProjectState.Open => ($"${Price}  ·  {Seconds:0} s", Steps > 1 ? Tint.Lightened(0.25f) : Look.Text),
            _ when Why.StartsWith("Needs rank: ") => ("Rank: " + Why[12..], new Color(0.74f, 0.64f, 0.55f)),
            _ => ($"${Price}  ·  {Seconds:0} s", Look.Dim),
        };
        int small = 13;
        while (small > 11 && Look.Font.GetStringSize(note, HorizontalAlignment.Left, -1, small).X > width)
            small--;
        DrawString(Look.Font, new Vector2(x, s.Y - 9), note, HorizontalAlignment.Left, width, small, color);
        if (State == ProjectState.Running)
            DrawRect(new Rect2(0, s.Y - 4, s.X * Progress, 4), Look.Accent);
        if (State == ProjectState.Open && Steps > 1)
        {
            // so many projects are ordered with one click
            string steps = $"+{Steps - 1}";
            DrawRect(new Rect2(2, 2, 25, 17), new Color(0, 0, 0, 0.7f));
            DrawString(Look.Bold, new Vector2(2, 15), steps, HorizontalAlignment.Center, 25, 13, Tint.Lightened(0.3f));
        }
        if (State == ProjectState.Done)
        {
            DrawCircle(new Vector2(70, 14), 10, new Color(0, 0, 0, 0.7f));
            DrawPolyline([new Vector2(65, 14), new Vector2(69, 18), new Vector2(76, 9)], Look.Good, 2.5f, true);
        }
        if (State == ProjectState.Locked && Look.Icon("glyph_lock") is { } closed)
            DrawTextureRect(closed, new Rect2(3, 3, 22, 18), false, new Color(1, 1, 1, 0.85f));
        DrawRect(
            all.Grow(-0.5f),
            State switch
            {
                ProjectState.Done => Look.Good.Darkened(0.35f),
                ProjectState.Running or ProjectState.Ordered => Look.Accent,
                ProjectState.Open => _over ? Colors.White : Tint,
                _ => _over ? Tint : new Color(0.17f, 0.25f, 0.31f),
            },
            false,
            State is ProjectState.Open or ProjectState.Ordered or ProjectState.Running ? 2 : 1
        );
    }
}

/// <summary>One command rank in the head of the research screen.</summary>
public partial class RankStep : Control
{
    public int Rank;
    public string Title = "";
    public bool Reached,
        Next;
    public float Progress;

    public override void _Draw()
    {
        var color = Reached ? Look.Accent : new Color(0.36f, 0.43f, 0.49f);
        RankBadge.Chevrons(this, new Vector2(Size.X / 2, 13), Rank, color);
        DrawString(Look.Bold, new Vector2(0, 38), Title, HorizontalAlignment.Center, Size.X, 13, Reached ? Look.Text : Look.Dim);
        DrawRect(new Rect2(4, 43, Size.X - 8, 5), new Color(1, 1, 1, 0.08f));
        if (Reached || Next)
            DrawRect(new Rect2(4, 43, (Size.X - 8) * (Reached ? 1 : Progress), 5), Look.Accent);
    }
}
