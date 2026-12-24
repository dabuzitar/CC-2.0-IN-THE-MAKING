using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>
/// Mouse and keyboard on the battlefield: selecting, giving orders, placing buildings and pointing at targets.
/// Everything it decides is sent as a <see cref="Command"/>, exactly like the decisions of the computer players.
/// </summary>
public partial class Commander : Control
{
    private BattleScene _s = null!;
    private World _w = null!;
    public readonly List<int> Selected = [];
    public Tool Tool { get; private set; }
    public EntityDef? Placing { get; private set; }
    public OperationDef? Operation { get; private set; }
    public StrikePlan Plan { get; private set; } = null!;
    public int Hovered { get; private set; }
    public V2 Ground { get; private set; }

    /// <summary>Why the building does not fit at the mouse, or empty.</summary>
    public string PlaceProblem { get; private set; } = "";
    public Rect2? Box { get; private set; }
    public V2? LineStart { get; private set; }

    /// <summary>The secured area that is selected, or 0.</summary>
    public int Area { get; private set; }

    /// <summary>The secured area whose shield is under the mouse, or 0.</summary>
    public int AreaUnder { get; private set; }

    /// <summary>The circle that a click would secure at this moment.</summary>
    public (V2 Pos, float Radius)? Circle { get; private set; }

    /// <summary>The player holds the button down and pulls the circle to its size.</summary>
    public bool Drawing => Tool == Tool.Secure && _left && _dragged;

    /// <summary>What the left and the right button would do at the mouse.</summary>
    public Intent Left { get; private set; }
    public Intent Right { get; private set; }

    public event Action? Changed;
    public event Action<V2, Color>? Ordered;

    /// <summary>The player clicked or commanded units; the troops answer over the radio.</summary>
    public event Action<Audio.Radio.Mood>? Spoken;
    public event Action<string>? Refused;
    public event Action? MenuWanted;

    /// <summary>F1 to F5 open the five sections, F6 the research tree.</summary>
    public event Action<Section>? SectionWanted;
    public event Action? ResearchWanted;

    /// <summary>The satellites shall look for all enemies.</summary>
    public event Action? ScanWanted;

    private readonly int[][] _groups = new int[10][];
    private Vector2 _press,
        _mouse;
    private bool _left,
        _right,
        _middle,
        _dragged;
    private int _lastGroup = -1;
    private ulong _lastGroupTime;
    private float _angle;
    private V2 _spot,
        _pressed;
    private V2? _newArea;
    private Node3D? _ghost;
    private StandardMaterial3D? _ghostPaint;
    private float _alarmStep;

    public void Setup(BattleScene scene)
    {
        _s = scene;
        _w = scene.World;
        Plan = new StrikePlan(scene);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
    }

    private Player Me => _s.Player;
    public IEnumerable<Entity> Units => Selected.Select(_w.Get).OfType<Entity>();

    private int[] OwnIds(Func<Entity, bool>? f = null) => [.. Units.Where(e => e.Owner == _s.Me && (f == null || f(e))).Select(e => e.Id)];

    public bool Mine => Units.Any(e => e.Owner == _s.Me);

    private void Sound(string name) => _s.Audio.Ui(name);

    // ----- tools ------------------------------------------------------------------

    public void Cancel()
    {
        if (Tool == Tool.Strike)
            Plan.Close();
        Tool = Tool.None;
        Placing = null;
        Operation = null;
        LineStart = null;
        Circle = null;
        _s.Sights.Planned = null;
        _ghost?.QueueFree();
        _ghost = null;
        _s.Terrain.SetGrid(default, 0, 0);
        _s.Terrain.SetStrip(default, default, 0, new Color(0, 0, 0, 0));
        _s.Terrain.SetMarks([]);
        MouseDefaultCursorShape = CursorShape.Arrow;
        Changed?.Invoke();
    }

    public void Use(Tool tool)
    {
        Cancel();
        Tool = tool;
    }

    public void StartPlacing(EntityDef def)
    {
        Cancel();
        Tool = Tool.Place;
        Placing = def;
        _ghostPaint = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            AlbedoColor = new Color(0.4f, 1, 0.5f, 0.45f),
        };
        _ghost = new Node3D();
        var model = ModelLibrary.Get(def.Model);
        var nodes = new Node3D[model.Parts.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = new MeshInstance3D
            {
                Mesh = model.Parts[i].Mesh,
                MaterialOverride = _ghostPaint,
                Transform = model.Parts[i].Rest,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            (model.Parts[i].Parent >= 0 ? nodes[model.Parts[i].Parent] : _ghost).AddChild(nodes[i]);
        }
        _s.AddChild(_ghost);
        // a naval base needs deep water: show the nearest bay
        if (def.Role == Role.Shipyard && _w.Map.Harbours.Count > 0)
            _s.Rig.JumpTo(_w.Map.Harbours.MinBy(h => V2.DistanceSquared(h, Me.Home)), false);
    }

    public void StartOperation(OperationDef o)
    {
        if (o.Target == OperationTarget.None)
        {
            _s.Order(new Command(CommandKind.Operation, _s.Me) { Id = o.Id });
            return;
        }
        Use(Tool.Operation);
        Operation = o;
    }

    private void Refuse(string why)
    {
        Refused?.Invoke(why);
        Sound("refuse");
    }

    // ----- keyboard ----------------------------------------------------------------

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } k || _w.Over)
            return;
        var key = k.PhysicalKeycode != Key.None ? DisplayServer.KeyboardGetKeycodeFromPhysical(k.PhysicalKeycode) : k.Keycode;
        if (key == Key.None)
            key = k.Keycode;
        bool done = true;
        switch (key)
        {
            case >= Key.Key1 and <= Key.Key9:
                Group((int)(key - Key.Key0), k.CtrlPressed, k.ShiftPressed);
                break;
            case >= Key.F1 and <= Key.F5:
                SectionWanted?.Invoke(new[] { Section.Offence, Section.Defence, Section.Economy, Section.Intelligence, Section.Satellite }[key - Key.F1]);
                break;
            case Key.F6 or Key.T:
                ResearchWanted?.Invoke();
                break;
            case Key.Escape:
                if (_s.Rig.Riding)
                    _s.Rig.Leave(false);
                else if (Tool != Tool.None)
                    Cancel();
                else if (Selected.Count > 0 || Area != 0)
                    ClearSelection();
                else
                    MenuWanted?.Invoke();
                break;
            case Key.A when Mine:
                Use(Tool.AttackMove);
                break;
            case Key.G:
                Use(Tool.Secure);
                break;
            case Key.S when Mine:
                Simple(CommandKind.Stop);
                break;
            case Key.H when Mine:
                Simple(CommandKind.Hold);
                break;
            case Key.X when Mine:
                Simple(CommandKind.Scatter);
                break;
            case Key.B when Mine:
                Simple(CommandKind.ReturnToBase);
                break;
            case Key.U when Mine:
                Simple(CommandKind.Unload);
                break;
            case Key.R when Tool == Tool.Place:
                _angle += Mathf.Pi / 2;
                break;
            case Key.Q:
                SelectAll(e => e.Armed && !e.Def.IsAir && !e.Def.IsNaval && !e.Def.CanBuild);
                break;
            case Key.W:
                SelectAll(e => e.Armed && e.Def.IsAir);
                break;
            case Key.E when Units.FirstOrDefault() is { } first && first.Owner == _s.Me:
                SelectAll(e => e.Def == first.Def);
                break;
            case Key.Space:
                if (Me.LastAlarmPos != default)
                    _s.Rig.JumpTo(Me.LastAlarmPos, false);
                break;
            case Key.Home or Key.Backspace:
                _s.Rig.JumpTo(Me.Home, false);
                break;
            case Key.F:
                ScanWanted?.Invoke();
                break;
            case Key.Tab:
                _s.SetSatellite(!_s.SatelliteView);
                break;
            case Key.P or Key.Pause:
                _s.Paused = !_s.Paused;
                break;
            case Key.Enter or Key.KpEnter when Tool == Tool.Strike:
                LaunchStrike();
                break;
            case Key.Kp5 or Key.End:
                _s.Rig.ResetTurn();
                break;
            default:
                done = false;
                break;
        }
        if (done)
            GetViewport().SetInputAsHandled();
    }

    public void Simple(CommandKind kind)
    {
        var ids = OwnIds();
        if (ids.Length == 0)
            return;
        _s.Order(new Command(kind, _s.Me) { Units = ids });
        Sound("order");
    }

    private void Group(int n, bool assign, bool add)
    {
        if (assign)
        {
            _groups[n] = OwnIds();
            Sound("order");
            return;
        }
        if (_groups[n] == null)
            return;
        var alive = _groups[n].Where(id => _w.Get(id) != null).ToArray();
        if (alive.Length == 0)
            return;
        ulong now = Time.GetTicksMsec();
        if (_lastGroup == n && now - _lastGroupTime < 400)
            _s.Rig.JumpTo(_w.Get(alive[0])!.Pos, false);
        _lastGroup = n;
        _lastGroupTime = now;
        Select(alive, add);
    }

    // ----- every frame ---------------------------------------------------------------

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.1);
        if (_w.Over)
        {
            if (Tool != Tool.None)
                Cancel();
            return;
        }
        int before = Selected.Count;
        Selected.RemoveAll(id => _w.Get(id) is not { } e || e.Contained && e.Owner == _s.Me || e.Owner != _s.Me && !_s.Units.Shown(e));
        if (Selected.Count != before)
            Changed?.Invoke();
        if (Area != 0 && _w.Guards.Get(Area) == null)
            ClearSelection();
        // a new area is selected as soon as it exists
        if (_newArea is { } wanted && _w.Guards.All.FindLast(a => a.Owner == _s.Me && V2.Distance(a.Pos, wanted) < 1) is { } made)
        {
            _newArea = null;
            SelectArea(made.Id);
        }
        Steer(dt);
        if (_s.Rig.Pick(_mouse) is { } g)
            Ground = g;
        bool here = GetViewport().GuiGetHoveredControl() == this;
        AreaUnder = here && Tool == Tool.None ? ShieldUnder(_mouse) : 0;
        Circle =
            Tool != Tool.Secure ? null
            : Drawing ? (_pressed, Math.Clamp(V2.Distance(_pressed, Ground), GuardSystem.Smallest, GuardSystem.Largest))
            : (Ground, _w.Guards.Get(Area)?.Radius ?? GuardSystem.Suggested(OwnIds(e => !e.Def.IsBuilding) is { Length: > 0 } own ? own.Length : 14));
        _s.Sights.Planned = Planned();
        Left = here && Tool == Tool.None ? Meaning(_mouse, true, Input.IsKeyPressed(Key.Ctrl)) : default;
        Right = here && Tool == Tool.None ? Meaning(_mouse, false, false) : default;
        Hovered = !here
            ? 0
            : Tool switch
            {
                Tool.None => (Left.At ?? Right.At ?? Under(_mouse))?.Id ?? 0,
                Tool.Strike or Tool.AttackMove => Aimed(_mouse, Tool == Tool.Strike ? 40 : 34)?.Id ?? 0,
                _ => Under(_mouse)?.Id ?? 0,
            };
        Pointer();
        Marks(dt);
    }

    private void Pointer()
    {
        var shape = Tool switch
        {
            Tool.None => Settings.Now.Mouse == MouseScheme.RightOrders && Mine ? Shape(Right.Deed) : Shape(Left.Deed),
            Tool.AttackMove => CursorShape.Cross,
            Tool.Operation or Tool.Strike => CursorShape.Help,
            Tool.Place => PlaceProblem == "" ? CursorShape.Arrow : CursorShape.Forbidden,
            _ => CursorShape.CanDrop,
        };
        if (MouseDefaultCursorShape != shape)
            MouseDefaultCursorShape = shape;
        static CursorShape Shape(Deed d) =>
            d switch
            {
                Deed.Attack or Deed.Bombard or Deed.Advance => CursorShape.Cross,
                Deed.Select => CursorShape.PointingHand,
                Deed.Area => CursorShape.PointingHand,
                Deed.Move or Deed.Rally => CursorShape.Move,
                Deed.None or Deed.Clear => CursorShape.Arrow,
                _ => CursorShape.CanDrop,
            };
    }

    private void Steer(float dt)
    {
        Vector2 dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.Left))
            dir.X--;
        if (Input.IsKeyPressed(Key.Right))
            dir.X++;
        if (Input.IsKeyPressed(Key.Up))
            dir.Y--;
        if (Input.IsKeyPressed(Key.Down))
            dir.Y++;
        if (Settings.Now.EdgeScroll && !Settings.Hidden && GetWindow().HasFocus() && !_right && !_middle)
        {
            Vector2 m = GetViewport().GetMousePosition(),
                s = GetViewportRect().Size;
            if (m.X >= 0 && m.Y >= 0 && m.X <= s.X && m.Y <= s.Y)
            {
                if (m.X < 3)
                    dir.X--;
                if (m.X > s.X - 4)
                    dir.X++;
                if (m.Y < 3)
                    dir.Y--;
                if (m.Y > s.Y - 4)
                    dir.Y++;
            }
        }
        if (dir != Vector2.Zero)
        {
            dir = dir.LimitLength(1) * dt * 0.95f * Settings.Now.ScrollSpeed * (Input.IsKeyPressed(Key.Shift) ? 1.8f : 1);
            _s.Rig.Pan(dir.X, dir.Y);
        }
        if (Input.IsKeyPressed(Key.Kp4))
            _s.Rig.Turn(dt * 1.6f);
        if (Input.IsKeyPressed(Key.Kp6))
            _s.Rig.Turn(-dt * 1.6f);
    }

    /// <summary>Circles and strips on the ground for the current tool and selection.</summary>
    private void Marks(float dt)
    {
        var marks = new List<TerrainView.Mark>();
        switch (Tool)
        {
            case Tool.Place:
                PlaceGhost();
                if (Placing is { Weapons.Length: > 0 } armed)
                    marks.Add(new(_spot, _w.Data.Weapons[armed.Weapons[0].Weapon].Range * Me.Bonus(armed, "range"), new Color(0.45f, 0.8f, 1, 0.8f), 0.4f));
                break;
            case Tool.Operation:
            {
                var color = Look.Of(Operation!.Section);
                if (Operation.Target == OperationTarget.Line && LineStart is { } from && V2.Distance(from, Ground) > 3)
                    _s.Terrain.SetStrip(from, Ground, Operation.Radius, color);
                else
                    marks.Add(new(Ground, MathF.Max(6, Operation.Radius), color));
                break;
            }
            case Tool.Strike when Plan.Strike is { } s:
            {
                var color = s.Group == RuleGroup.Nuclear ? new Color("#ff3d2e") : Look.Of(Section.Offence);
                if (s.Pattern == StrikePattern.Line)
                {
                    if (LineStart is { } a)
                        _s.Terrain.SetStrip(a, Plan.LineEnd(a, Ground), 9, color);
                    else if (Plan.HasTarget && Plan.End is { } end)
                        _s.Terrain.SetStrip(Plan.Pos, end, 9, color);
                }
                else if (Plan.HasTarget)
                    marks.Add(new(Plan.Pos, Plan.Reach, color, 0.9f));
                if (LineStart == null)
                    marks.Add(new(_w.Get(Hovered)?.Pos ?? Ground, Plan.Reach, color with { A = Plan.HasTarget ? 0.35f : 0.9f }));
                break;
            }
            case Tool.Secure when Circle is { } circle:
                marks.Add(new(circle.Pos, circle.Radius, new Color(0.35f, 0.68f, 1, 0.9f), 0.8f));
                break;
            case Tool.None:
                if (_w.Guards.Get(Area) is { } mine)
                    marks.Add(new(mine.Pos, mine.Radius, new Color(0.35f, 0.68f, 1, 0.75f), 0.8f));
                foreach (var e in Units.Take(3))
                {
                    if (e.Owner != _s.Me || e.Weapons.Length == 0 || e.Def.IsAir || e.Def.Kind == EntityKind.Infantry && Selected.Count > 1)
                        continue;
                    var main = e.Weapons.OrderByDescending(x => x.Def.Range).First().Def;
                    if (e.Def.IsBuilding || e.Def.Role is Role.Artillery or Role.RocketArtillery or Role.Sam or Role.MissileLauncher)
                        marks.Add(new(e.Pos, main.Range * e.RangeMul, new Color(0.5f, 0.85f, 1, 0.55f), 0.35f));
                }
                break;
        }
        _s.Terrain.SetMarks(marks);
    }

    private void PlaceGhost()
    {
        if (Placing == null || _ghost == null)
            return;
        var (w, h) = World.Footprint(Placing, _angle);
        V2 p = Ground;
        _spot = new V2((MathF.Round(p.X / GameMap.Cell - w / 2f) + w / 2f) * GameMap.Cell, (MathF.Round(p.Y / GameMap.Cell - h / 2f) + h / 2f) * GameMap.Cell);
        if (Placing.Role == Role.Derrick && _w.Production.WellAt(p) is { } well)
            _spot = well.Pos;
        PlaceProblem = _w.Production.WhyNot(Me, Placing);
        if (PlaceProblem == "")
            PlaceProblem = _w.Production.CanPlace(Me, Placing, _spot, _angle);
        if (PlaceProblem == "" && _w.Count(_s.Me, Role.Builder) == 0)
            PlaceProblem = "You need a Construction Rig";
        _ghostPaint!.AlbedoColor = PlaceProblem == "" ? new Color(0.35f, 1, 0.5f, 0.5f) : new Color(1, 0.25f, 0.2f, 0.5f);
        _ghost.Transform = new Transform3D(Meridian.View.Convert.Facing(_angle), _spot.To3(MathF.Max(0.1f, _w.Map.HeightAt(_w.Map.Clamp(_spot)))));
        _s.Terrain.SetGrid(_spot, 34 + Placing.Radius * 1.5f, 0.55f);
    }
}
