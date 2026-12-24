using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Turns clicks into orders. What a click means follows from the mouse scheme and from what lies under the pointer.</summary>
public partial class Commander
{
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
                if (_left && Tool == Tool.Secure && _press.DistanceTo(m.Position) > 12)
                    _dragged = true;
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
                    _pressed = _s.Rig.Pick(m.Position) ?? Ground;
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
    /// In the first one the left button attacks what it points at; where nothing stands, the units simply go there.
    /// The right button selects and sends units somewhere, and never attacks.
    /// </summary>
    private Intent Meaning(Vector2 mouse, bool left, bool force)
    {
        if (_s.Rig.Pick(mouse) is not { } g)
            return default;
        var own = Units.Where(e => e.Owner == _s.Me).ToList();
        var scheme = Settings.Now.Mouse;
        if (scheme == MouseScheme.LeftOrders && !left)
            return new(Deed.Clear, g);
        if (ShieldUnder(mouse) is var area and > 0)
        {
            bool orders = left != (scheme == MouseScheme.RightOrders);
            return new(orders && own.Any(u => !u.Def.IsBuilding && u.AreaId != area) ? Deed.Secure : Deed.Area, _w.Guards.Get(area)!.Pos, null, area);
        }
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
            e = Under(mouse, Foe, 30, true) ?? e;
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
        return new(Deed.Move, g);
    }

    /// <summary>The secured area whose shield is under the mouse, or 0.</summary>
    private int ShieldUnder(Vector2 mouse)
    {
        var pro = new Projector(_s.Rig.Camera);
        foreach (var a in _w.Guards.All)
            if (
                a.Owner == _s.Me
                && pro.To(a.Pos.To3(MathF.Max(0, _w.Map.SurfaceAt(a.Pos)) + 6), out var c)
                && new Rect2(c - new Vector2(34, 27), 68, 68).HasPoint(mouse)
            )
                return a.Id; // the line below the shield counts as well
        return 0;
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
            case Deed.Area:
                SelectArea(i.Area);
                break;
            case Deed.Secure:
                _s.Order(new Command(CommandKind.Secure, _s.Me) { Units = OwnIds(u => !u.Def.IsBuilding), Target = i.Area });
                Ordered?.Invoke(i.Pos, Look.Good);
                Sound("order");
                Spoken?.Invoke(Audio.Radio.Mood.Move);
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
            case Tool.Secure:
                Secure(mouse, g, more);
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
}
