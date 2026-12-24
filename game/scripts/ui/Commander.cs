using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

public enum Tool
{
    None,
    AttackMove,
    Guard,
    Rally,
    Place,
    Operation,
    Strike,
    Sell,
    Repair,
}

/// <summary>What a click means.</summary>
public enum Deed
{
    None,
    Select,
    Clear,
    Move,
    Advance,
    Attack,
    Bombard,
    Capture,
    Repair,
    Board,
    Land,
    Build,
    Harvest,
    Rally,
}

/// <summary>A click translated into an action: what, where and on what. The mouse pointer, the hint and the order all follow from it.</summary>
public readonly record struct Intent(Deed Deed, V2 Pos, Entity? At = null);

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
    private V2 _spot;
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

    // ----- selection --------------------------------------------------------------

    public void Select(IEnumerable<int> ids, bool add = false)
    {
        if (!add)
            Selected.Clear();
        foreach (int id in ids)
            if (!Selected.Contains(id))
                Selected.Add(id);
        Changed?.Invoke();
        if (Selected.Count > 0)
        {
            Sound("select");
            Spoken?.Invoke(Audio.Radio.Mood.Select);
        }
    }

    public void ClearSelection()
    {
        Selected.Clear();
        Changed?.Invoke();
    }

    /// <summary>Whatever is under the mouse, units before buildings. With a reach in pixels, things close to the mouse count as well.</summary>
    private Entity? Under(Vector2 mouse, Func<Entity, bool>? filter = null, float reach = 0)
    {
        var pro = new Projector(_s.Rig.Camera);
        var spot = _s.Rig.Pick(mouse);
        Entity? best = null;
        float score = 1;
        foreach (var e in _w.Entities)
        {
            if (!e.Alive || e.Contained || filter != null && !filter(e) || !pro.To(e.Center.To3(), out var c, out float k) || !_s.Units.Shown(e))
                continue;
            float s;
            if (e.Def.IsBuilding)
            {
                if (spot is not { } g)
                    continue;
                var (fw, fh) = World.Footprint(e.Def, e.Facing);
                V2 d = V2.Max(V2.Zero, V2.Abs(g - e.Pos) - new V2(fw, fh) * GameMap.Cell / 2);
                float gap = c.DistanceTo(mouse) < e.Def.Radius * 0.8f * k ? 0 : d.Length() * k;
                if (gap > 2 + reach)
                    continue;
                s = 0.88f + 0.1f * gap / (2 + reach);
            }
            else
                s = c.DistanceTo(mouse) / MathF.Max(17 + reach, e.Def.Radius * k * 1.15f + reach) * 0.85f;
            if (s < score)
            {
                score = s;
                best = e;
            }
        }
        return best;
    }

    private bool Foe(Entity e) => _w.Hostile(_s.Me, e.Owner);

    private bool Foreign(Entity e) => e.Owner != _s.Me && _w.Players[e.Owner].Team != Me.Team;

    /// <summary>The thing the player means to hit: exactly under the mouse, or an enemy close by.</summary>
    private Entity? Aimed(Vector2 mouse, float reach) => Under(mouse, Foe) ?? Under(mouse, Foe, reach) ?? Under(mouse, Foreign);

    private void SelectAt(Vector2 mouse, bool add, bool same)
    {
        var e = Under(mouse);
        if (e == null)
        {
            if (!add)
                ClearSelection();
            return;
        }
        if (same && e.Owner == _s.Me && !e.Def.IsBuilding)
        {
            var pro = new Projector(_s.Rig.Camera);
            Select(_w.Of(_s.Me).Where(o => o.Def == e.Def && !o.Contained && pro.To(o.Center.To3(), out var p) && pro.OnScreen(p)).Select(o => o.Id), add);
            return;
        }
        if (add && Selected.Contains(e.Id))
        {
            Selected.Remove(e.Id);
            Changed?.Invoke();
            return;
        }
        // own units and foreign things do not mix
        Select([e.Id], add && e.Owner == _s.Me && !e.Def.IsBuilding && Units.All(o => o.Owner == _s.Me && !o.Def.IsBuilding));
        // a silo that is ready wants a target at once
        if (!add && e.Owner == _s.Me && e.Super is { Ready: true } && e.Site == null)
            AimWith(e);
    }

    private void SelectBox(Rect2 box, bool add)
    {
        var pro = new Projector(_s.Rig.Camera);
        var inside = _w.Of(_s.Me).Where(e => !e.Contained && pro.To(e.Center.To3(), out var p) && box.HasPoint(p)).ToList();
        var units = inside.Where(e => !e.Def.IsBuilding).ToList();
        // a box over the army should not drag the workers into battle
        if (units.Any(e => e.Armed))
            units.RemoveAll(e => e.Harvest != null || e.Def.CanBuild);
        if (units.Count == 0)
            units = [.. inside.Take(1)];
        if (units.Count > 0)
            Select(units.Select(e => e.Id), add);
        else if (!add)
            ClearSelection();
    }

    private void SelectAll(Func<Entity, bool> want) => Select(_w.Of(_s.Me).Where(e => !e.Def.IsBuilding && !e.Contained && want(e)).Select(e => e.Id));

    // ----- tools ------------------------------------------------------------------

    public void Cancel()
    {
        if (Tool == Tool.Strike)
            Plan.Close();
        Tool = Tool.None;
        Placing = null;
        Operation = null;
        LineStart = null;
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

    public void StartStrike(StrikeDef s, int only = 0)
    {
        if (Tool != Tool.Strike)
            Use(Tool.Strike);
        Plan.Open(s, only);
        LineStart = null;
        _warned = -99;
        Changed?.Invoke();
    }

    /// <summary>Points a silo, missile complex or launcher at the enemy. With a working satellite the camera shows their base from above.</summary>
    public void AimWith(Entity e, string warhead = "")
    {
        if (e.Def.Super == null)
            return;
        var choices = e.Def.Super.Also.Prepend(e.Def.Super.Strike).Where(id => Me.Knows(_w.Data, id)).ToList();
        if (warhead == "" || !choices.Contains(warhead))
            warhead = choices.Contains(_lastWarhead) ? _lastWarhead : choices.FirstOrDefault() ?? e.Def.Super.Strike;
        _lastWarhead = warhead;
        bool fresh = Tool != Tool.Strike;
        StartStrike(_w.Data.Strikes[warhead], e.Id);
        if (fresh)
            LookAtEnemy();
    }

    private string _lastWarhead = "";

    /// <summary>Shows the best known target, from orbit when our satellites work.</summary>
    public void LookAtEnemy()
    {
        var known = Targets.Known(_s);
        if (known.Count == 0)
            return;
        if (_w.Owns(_s.Me, Role.SatelliteUplink) && !Me.Blackout && _w.Tick >= Me.SatelliteJamUntil && !_s.SatelliteView)
            _s.SetSatellite(true);
        _s.Rig.JumpTo(known[0].Pos, false);
    }

    private double _warned = -99;

    /// <summary>Launches the planned strike. Own troops inside the blast need a second click.</summary>
    public void LaunchStrike() => LaunchStrike(false);

    private void LaunchStrike(bool more)
    {
        string why = Plan.WhyNot();
        if (why != "")
        {
            Refuse(why);
            return;
        }
        double now = Time.GetTicksMsec() / 1000.0;
        if (now - _warned > 4 && Plan.OwnInside() is var own and > 0)
        {
            _warned = now;
            Refuse(
                own == 1
                    ? "One of our own is inside the circle. Click again to launch anyway."
                    : $"{own} of our own are inside the circle. Click again to launch anyway."
            );
            return;
        }
        _s.Order(Plan.ToCommand());
        Sound("launch_order");
        if (more)
            Plan.Reset();
        else
            Cancel();
    }

    private void Refuse(string why)
    {
        Refused?.Invoke(why);
        Sound("refuse");
    }

    // ----- mouse ------------------------------------------------------------------

    public override void _GuiInput(InputEvent e)
    {
        if (_w.Over)
            return;
        switch (e)
        {
            case InputEventMouseMotion m:
                _mouse = m.Position;
                if (_middle)
                {
                    _s.Rig.Turn(-m.Relative.X * 0.006f);
                    break;
                }
                if (_right && !RightSelects && (_dragged || _press.DistanceTo(m.Position) > 12))
                {
                    _dragged = true;
                    float k = 1.15f / Size.Y;
                    _s.Rig.Pan(-m.Relative.X * k, -m.Relative.Y * k * 1.3f);
                    break;
                }
                if ((_left || _right && RightSelects) && Tool is Tool.None && _press.DistanceTo(m.Position) > 7)
                {
                    _dragged = true;
                    Box = new Rect2(_press, m.Position - _press).Abs();
                }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                _s.Rig.Zoom(1, _s.Rig.Pick(_mouse) is { } p ? p.To3() : null);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                _s.Rig.Zoom(-1);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } m:
                _middle = m.Pressed;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } m:
                _mouse = m.Position;
                if (m.Pressed)
                {
                    _left = true;
                    _dragged = false;
                    _press = m.Position;
                    break;
                }
                if (!_left)
                    break;
                _left = false;
                LeftReleased(m);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } m:
                _mouse = m.Position;
                if (m.Pressed)
                {
                    _right = true;
                    _dragged = false;
                    _press = m.Position;
                    break;
                }
                if (!_right)
                    break;
                _right = false;
                if (Boxed(m.ShiftPressed) || _dragged)
                    break;
                if (Tool != Tool.None)
                {
                    Cancel();
                    break;
                }
                Do(Meaning(m.Position, false, m.CtrlPressed), m.Position, m.ShiftPressed, Twice(1));
                break;
        }
    }

    private readonly ulong[] _clicked = new ulong[2];

    private bool Twice(int button)
    {
        ulong now = Time.GetTicksMsec();
        bool twice = now - _clicked[button] < 320;
        _clicked[button] = now;
        return twice;
    }

    /// <summary>The right button draws the selection box as well, instead of moving the view.</summary>
    private static bool RightSelects => Settings.Now.Mouse == MouseScheme.LeftAttacks;

    /// <summary>Takes everything inside the box, if one was drawn.</summary>
    private bool Boxed(bool add)
    {
        if (Box is not { } box)
            return false;
        Box = null;
        SelectBox(box, add);
        return true;
    }

    private void LeftReleased(InputEventMouseButton m)
    {
        if (Boxed(m.ShiftPressed))
            return;
        if (Tool != Tool.None)
        {
            UseToolAt(m.Position, m.ShiftPressed);
            return;
        }
        bool twice = Twice(0);
        var intent = Meaning(m.Position, true, m.CtrlPressed);
        // the second click of a double click on an own unit gathers all of its kind
        if (twice && Under(m.Position) is { } e && e.Owner == _s.Me && !m.CtrlPressed)
            intent = new Intent(Deed.Select, e.Pos, e);
        Do(intent, m.Position, m.ShiftPressed, twice);
    }

    // ----- what a click means ---------------------------------------------------------

    /// <summary>
    /// Translates a click into an action. The three mouse schemes of the options differ only here.
    /// In the first one only the left button attacks. The right button selects and sends units somewhere, whatever it hits.
    /// </summary>
    private Intent Meaning(Vector2 mouse, bool left, bool force)
    {
        if (_s.Rig.Pick(mouse) is not { } g)
            return default;
        var own = Units.Where(e => e.Owner == _s.Me).ToList();
        var scheme = Settings.Now.Mouse;
        if (scheme == MouseScheme.LeftOrders && !left)
            return new(Deed.Clear, g);
        var e = Under(mouse);
        var info = e != null ? new Intent(Deed.Select, e.Pos, e) : new Intent(left ? Deed.Clear : Deed.None, g);
        if (own.Count == 0 || scheme == MouseScheme.RightOrders && left)
            return info;

        bool peaceful = scheme == MouseScheme.LeftAttacks && !left,
            armed = !peaceful && own.Any(u => u.Armed && (!u.Def.IsBuilding || u.Super == null)),
            mobile = own.Any(u => !u.Def.IsBuilding),
            engineers = !peaceful && mobile && own.All(u => u.Def.CanCapture);
        // close counts: a click beside an enemy is meant for the enemy
        if (armed && (e == null || Foreign(e) && !Foe(e)))
            e = Under(mouse, Foe, 30) ?? e;
        if (force && armed)
            return e != null ? new(Deed.Attack, e.Pos, e) : new(Deed.Bombard, g);
        if (e != null && !Foreign(e))
        {
            if (e.Owner != _s.Me)
                return new(Deed.Select, e.Pos, e);
            var help = peaceful ? Deed.None : Help(own, e);
            if (help != Deed.None)
                return new(help, e.Pos, e);
            return scheme == MouseScheme.RightOrders && mobile ? new(Deed.Move, g) : new(Deed.Select, e.Pos, e);
        }
        if (e != null)
        {
            if (engineers && e.Def.IsBuilding && e.Def.Kind != EntityKind.Defence && e.Span == null && e.Def.Role != Role.Monument)
                return new(Deed.Capture, e.Pos, e);
            if (armed && (Foe(e) || scheme == MouseScheme.LeftAttacks || own.All(u => u.Def.IsAir)))
                return new(Deed.Attack, e.Pos, e);
            if (!mobile || left && scheme == MouseScheme.LeftAttacks || peaceful && Foe(e))
                return new(Deed.Select, e.Pos, e);
        }
        if (!mobile)
            return own.Any(u => u.Factory != null) && !(left && scheme == MouseScheme.LeftAttacks) ? new(Deed.Rally, g) : info;
        if (own.Any(u => u.Harvest != null) && FieldAt(g) != null)
            return new(Deed.Harvest, g);
        return new(left && scheme == MouseScheme.LeftAttacks && armed ? Deed.Advance : Deed.Move, g);
    }

    /// <summary>What the chosen units can do for one of our own things.</summary>
    private Deed Help(List<Entity> own, Entity e)
    {
        if (e.Site != null && own.Any(u => u.Def.CanBuild))
            return Deed.Build;
        if (e.HealthShare < 0.999f && own.Any(u => u.Def.CanRepair && u != e))
            return Deed.Repair;
        if (e.Def.Seats > 0 && own.Any(u => u.Def.Kind == EntityKind.Infantry) && !Selected.Contains(e.Id))
            return Deed.Board;
        return e.Def.AircraftSlots > 0 && own.Any(u => u.Air != null) ? Deed.Land : Deed.None;
    }

    private ResourceField? FieldAt(V2 g) =>
        _w.Map.Fields.Where(f => f.Amount > 0 && V2.Distance(f.Pos, g) < 12).OrderBy(f => V2.Distance(f.Pos, g)).FirstOrDefault();

    private void Do(Intent i, Vector2 mouse, bool more, bool twice)
    {
        switch (i.Deed)
        {
            case Deed.Select:
                if (i.At != null)
                    SelectAt(mouse, more, twice);
                break;
            case Deed.Clear:
                if (!more)
                    ClearSelection();
                break;
            case Deed.Move:
                Send(CommandKind.Move, i.Pos, 0, Look.Good, more);
                break;
            case Deed.Attack:
                Send(CommandKind.Attack, i.At!.Pos, i.At.Id, Look.Bad, more);
                break;
            case Deed.Bombard:
                Send(CommandKind.AttackGround, i.Pos, 0, Look.Bad, more);
                break;
            case Deed.Advance:
                Advance(i.Pos, more);
                break;
            case Deed.Capture:
                Part(CommandKind.Capture, u => u.Def.CanCapture, i, Look.Warn, more);
                break;
            case Deed.Repair:
                Part(CommandKind.Repair, u => u.Def.CanRepair, i, Look.Good, more);
                break;
            case Deed.Build:
                Part(CommandKind.AssistBuild, u => u.Def.CanBuild, i, Look.Good, more);
                break;
            case Deed.Board:
                Part(CommandKind.Enter, u => u.Def.Kind == EntityKind.Infantry, i, Look.Good, more);
                break;
            case Deed.Land:
                Part(CommandKind.ReturnToBase, u => u.Air != null, i, Look.Good, more);
                break;
            case Deed.Rally:
                _s.Order(new Command(CommandKind.Rally, _s.Me) { Units = OwnIds(u => u.Factory != null), Pos = i.Pos });
                Ordered?.Invoke(i.Pos, Look.Good);
                Sound("order");
                break;
            case Deed.Harvest:
                _s.Order(new Command(CommandKind.Harvest, _s.Me) { Units = OwnIds(u => u.Harvest != null), Target = FieldAt(i.Pos)!.Id });
                if (Units.Any(u => u.Harvest == null))
                    Part(CommandKind.Move, u => u.Harvest == null, i, Look.Good, more);
                else
                {
                    Ordered?.Invoke(i.Pos, Look.Warn);
                    Sound("order");
                }
                break;
        }
    }

    /// <summary>Gives the order to those of the chosen units that can carry it out.</summary>
    private void Part(CommandKind kind, Func<Entity, bool> who, Intent i, Color color, bool queue)
    {
        _s.Order(
            new Command(kind, _s.Me)
            {
                Units = OwnIds(who),
                Pos = i.Pos,
                Target = i.At?.Id ?? 0,
                Queue = queue,
            }
        );
        Ordered?.Invoke(i.Pos, color);
        Sound("order");
        Spoken?.Invoke(kind is CommandKind.Capture ? Audio.Radio.Mood.Attack : Audio.Radio.Mood.Move);
    }

    /// <summary>An attack on a place: ground troops fight their way there, jets drop their load on it.</summary>
    private void Advance(V2 g, bool queue)
    {
        bool Drops(Entity u) => u.Def.NeedsAirbase && u.Weapons.Any(x => x.Def.HitsGround);
        int[] jets = OwnIds(u => Drops(u)),
            rest = OwnIds(u => !Drops(u) && !u.Def.IsBuilding);
        if (jets.Length > 0)
            _s.Order(
                new Command(CommandKind.AttackGround, _s.Me)
                {
                    Units = jets,
                    Pos = g,
                    Queue = queue,
                }
            );
        if (rest.Length > 0)
            _s.Order(
                new Command(CommandKind.AttackMove, _s.Me)
                {
                    Units = rest,
                    Pos = g,
                    Queue = queue,
                }
            );
        Ordered?.Invoke(g, Look.Bad);
        Sound("order_attack");
        Spoken?.Invoke(Audio.Radio.Mood.Attack);
    }

    private void UseToolAt(Vector2 mouse, bool more)
    {
        if (_s.Rig.Pick(mouse) is not { } g)
            return;
        switch (Tool)
        {
            case Tool.Place:
                if (PlaceProblem != "")
                {
                    Refuse(PlaceProblem);
                    return;
                }
                _s.Order(
                    new Command(CommandKind.Place, _s.Me)
                    {
                        Id = Placing!.Id,
                        Pos = _spot,
                        Angle = _angle,
                        Units = OwnIds(e => e.Def.CanBuild),
                    }
                );
                Sound("place");
                if (!more)
                    Cancel();
                break;
            case Tool.AttackMove:
                if (Aimed(mouse, 34) is { } foe)
                    Send(CommandKind.Attack, foe.Pos, foe.Id, Look.Bad, more);
                else
                    Advance(g, more);
                if (!more)
                    Cancel();
                break;
            case Tool.Guard:
                Send(CommandKind.Guard, g, Under(mouse, e => e.Owner == _s.Me)?.Id ?? 0, Look.Good, more);
                if (!more)
                    Cancel();
                break;
            case Tool.Rally:
                _s.Order(new Command(CommandKind.Rally, _s.Me) { Units = OwnIds(e => e.Factory != null), Pos = g });
                Ordered?.Invoke(g, Look.Good);
                Cancel();
                break;
            case Tool.Sell:
                if (Under(mouse, e => e.Owner == _s.Me && e.Def.IsBuilding) is { } b)
                {
                    _s.Order(new Command(CommandKind.Sell, _s.Me) { Units = [b.Id] });
                    if (!more)
                        Cancel();
                }
                else
                    Refuse("Click one of your buildings");
                break;
            case Tool.Repair:
                if (Under(mouse, e => e.Owner == _s.Me && e.HealthShare < 1) is { } hurt)
                {
                    Send(CommandKind.Repair, hurt.Pos, hurt.Id, Look.Good, more);
                    if (!more)
                        Cancel();
                }
                else
                    Refuse("Click something damaged");
                break;
            case Tool.Operation:
                if (Operation!.Target == OperationTarget.Line && LineStart == null)
                {
                    LineStart = g;
                    Sound("select");
                    return;
                }
                _s.Order(
                    new Command(CommandKind.Operation, _s.Me)
                    {
                        Id = Operation.Id,
                        Pos = LineStart ?? g,
                        Pos2 = g,
                    }
                );
                Sound("launch_order");
                Cancel();
                break;
            case Tool.Strike:
                if (Plan.Strike!.Pattern == StrikePattern.Line)
                {
                    if (LineStart == null)
                    {
                        LineStart = g;
                        Plan.Aim(g, null, 0);
                        Sound("select");
                        break;
                    }
                    Plan.Aim(LineStart.Value, g, 0);
                    LineStart = null;
                }
                else
                {
                    var t = Aimed(mouse, 40);
                    Plan.Aim(t?.Pos ?? g, null, t?.Id ?? 0);
                }
                LaunchStrike(more);
                break;
        }
    }

    private void Send(CommandKind kind, V2 pos, int target, Color color, bool queue)
    {
        var ids = OwnIds();
        if (ids.Length == 0)
            return;
        _s.Order(
            new Command(kind, _s.Me)
            {
                Units = ids,
                Pos = pos,
                Target = target,
                Queue = queue,
            }
        );
        Ordered?.Invoke(pos, color);
        bool fight = kind is CommandKind.Attack or CommandKind.AttackMove or CommandKind.AttackGround;
        Sound(fight ? "order_attack" : "order");
        Spoken?.Invoke(fight ? Audio.Radio.Mood.Attack : Audio.Radio.Mood.Move);
    }

    /// <summary>An order for a place on the radar.</summary>
    public void OrderTo(V2 g, bool attack, bool queue)
    {
        if (!Mine)
            return;
        if (Units.All(e => e.Def.IsBuilding))
        {
            if (Units.Any(e => e.Factory != null))
                Do(new Intent(Deed.Rally, g), default, queue, false);
            return;
        }
        Do(new Intent(attack && Units.Any(e => e.Armed) ? Deed.Advance : Deed.Move, g), default, queue, false);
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
                if (Tool != Tool.None)
                    Cancel();
                else if (Selected.Count > 0)
                    ClearSelection();
                else
                    MenuWanted?.Invoke();
                break;
            case Key.A when Mine:
                Use(Tool.AttackMove);
                break;
            case Key.G when Mine:
                Use(Tool.Guard);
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
        Steer(dt);
        if (_s.Rig.Pick(_mouse) is { } g)
            Ground = g;
        bool here = GetViewport().GuiGetHoveredControl() == this;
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

    /// <summary>The mouse pointer shows what a click would do.</summary>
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
            case Tool.None:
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
        _s.Terrain.SetGrid(_spot, 52, 0.55f);
    }
}

/// <summary>A strike while it is being planned: which kind, which aircraft from which base, and where.</summary>
public sealed class StrikePlan(BattleScene s)
{
    public StrikeDef? Strike { get; private set; }
    public readonly List<int> Chosen = [];
    public bool HasTarget { get; private set; }
    public V2 Pos { get; private set; }
    public V2? End { get; private set; }
    public int Target { get; private set; }

    public float Reach => Strike is { } d ? MathF.Max(d.Radius, s.World.Data.Weapons[d.Weapon].Splash) : 10;
    public List<Entity> Able => Strike == null ? [] : [.. s.World.Strategic.Carriers(s.Player, Strike)];

    /// <param name="only">The silo that has to carry it out, 0 for a free choice.</param>
    public void Open(StrikeDef d, int only = 0)
    {
        Strike = d;
        Only = only;
        _touched = false;
        if (d.Pattern == StrikePattern.Line)
            End = null;
        Suggest();
    }

    /// <summary>The silo chosen with a click, or 0.</summary>
    public int Only { get; private set; }

    /// <summary>Ready for the next target after a launch.</summary>
    public void Reset()
    {
        HasTarget = false;
        End = null;
        Target = 0;
        Suggest();
    }

    /// <summary>How many of our own would be hit.</summary>
    public int OwnInside() =>
        Strike == null || End != null
            ? 0
            : s
                .World.Of(s.Me)
                .Count(e =>
                    e.Convoy == null && !e.Contained && e.Alt < 30 && V2.Distance(e.Pos, Pos) < Reach * 0.9f && !(e.Air is { Phase: not AirPhase.Parked })
                );

    private bool _touched;

    /// <summary>Sensible suggestion: two aircraft, or one launcher.</summary>
    private void Suggest()
    {
        var d = Strike!;
        Chosen.Clear();
        if (Only != 0)
        {
            if (Able.Any(e => e.Id == Only))
                Chosen.Add(Only);
            return;
        }
        Chosen.AddRange(
            Able.OrderBy(e => V2.Distance(e.Pos, HasTarget ? Pos : s.Player.Home)).Take(d.Method == StrikeMethod.Aircraft ? 2 : 1).Select(e => e.Id)
        );
    }

    public void Close()
    {
        Strike = null;
        Only = 0;
        HasTarget = false;
        End = null;
        Target = 0;
        Chosen.Clear();
    }

    /// <summary>Metres that the bombs of one of the chosen aircraft cover.</summary>
    public float Row =>
        Strike is not { } d
            ? 0
            : Able.Where(e => Chosen.Contains(e.Id))
                .DefaultIfEmpty(Able.FirstOrDefault())
                .Max(e => e == null ? d.Spacing * 6 : StrategicSystem.RowOf(e.Def, d));

    /// <summary>A row can be drawn as long as the bombs of all chosen aircraft together reach.</summary>
    public V2 LineEnd(V2 from, V2 to)
    {
        V2 dir = Geo.Normalize(to - from);
        if (dir == V2.Zero)
            dir = new V2(1, 0);
        float row = Row;
        return from + dir * Math.Clamp(V2.Distance(from, to), row * 0.4f, row * Math.Max(1, Chosen.Count));
    }

    public void Aim(V2 pos, V2? end, int target)
    {
        Pos = pos;
        Target = target;
        End = end is { } e ? LineEnd(pos, e) : null;
        HasTarget = Strike!.Pattern != StrikePattern.Line || end != null;
    }

    public void Add(string unit, int baseId, int change)
    {
        _touched = true;
        var free = Able.Where(e => e.Def.Id == unit && (e.Air?.BaseId ?? 0) == baseId).Select(e => e.Id).ToList();
        if (change > 0)
        {
            int next = free.FirstOrDefault(id => !Chosen.Contains(id));
            if (next != 0)
                Chosen.Add(next);
        }
        else
        {
            int last = Chosen.LastOrDefault(free.Contains);
            if (last != 0)
                Chosen.Remove(last);
        }
    }

    public string WhyNot()
    {
        if (Strike == null)
            return "Choose a strike first";
        string no = s.World.Strategic.WhyNot(s.Player, Strike);
        if (no != "")
            return no;
        var able = Able.Select(e => e.Id).ToHashSet();
        Chosen.RemoveAll(id => !able.Contains(id));
        if (Chosen.Count == 0 && !_touched)
            Suggest();
        if (able.Count == 0)
            return "Nothing is ready for this strike";
        if (Chosen.Count == 0)
            return "Choose at least one aircraft or launcher";
        return HasTarget ? ""
            : Strike.Pattern == StrikePattern.Line ? "Click where the run starts, then where it ends"
            : "Click a target on the map";
    }

    public Command ToCommand() =>
        new(CommandKind.Strike, s.Me)
        {
            Id = Strike!.Id,
            Units = [.. Chosen],
            Pos = Pos,
            Pos2 = End ?? Pos,
            Target = Target,
        };
}
