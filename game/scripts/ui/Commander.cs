using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

public enum Tool { None, AttackMove, Guard, Rally, Place, Operation, Strike, Sell, Repair }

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

    public event Action? Changed;
    public event Action<V2, Color>? Ordered;
    /// <summary>The player clicked or commanded units; the troops answer over the radio.</summary>
    public event Action<Audio.Radio.Mood>? Spoken;
    public event Action<string>? Refused;
    public event Action? MenuWanted;
    /// <summary>F1 to F5 open the five sections.</summary>
    public event Action<Section>? SectionWanted;

    private readonly int[][] _groups = new int[10][];
    private Vector2 _press, _mouse;
    private bool _left, _right, _middle, _dragged;
    private ulong _lastClick;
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
        if (!add) Selected.Clear();
        foreach (int id in ids) if (!Selected.Contains(id)) Selected.Add(id);
        Changed?.Invoke();
        if (Selected.Count > 0) { Sound("select"); Spoken?.Invoke(Audio.Radio.Mood.Select); }
    }

    public void ClearSelection() { Selected.Clear(); Changed?.Invoke(); }

    /// <summary>Whatever is under the mouse, units before buildings.</summary>
    private Entity? Under(Vector2 mouse, Func<Entity, bool>? filter = null)
    {
        var pro = new Projector(_s.Rig.Camera);
        var spot = _s.Rig.Pick(mouse);
        Entity? best = null;
        float score = 1;
        foreach (var e in _w.Entities)
        {
            if (!e.Alive || e.Contained || filter != null && !filter(e) || !_s.Units.Shown(e)) continue;
            float s;
            if (e.Def.IsBuilding)
            {
                if (spot is not { } g) continue;
                var (fw, fh) = World.Footprint(e.Def, e.Facing);
                V2 d = V2.Abs(g - e.Pos);
                bool inside = d.X < fw * GameMap.Cell / 2f + 0.5f && d.Y < fh * GameMap.Cell / 2f + 0.5f;
                bool tall = pro.To(e.Center.To3(), out var c, out float k0) && c.DistanceTo(mouse) < e.Def.Radius * 0.8f * k0;
                if (!inside && !tall) continue;
                s = 0.9f;
            }
            else
            {
                if (!pro.To(e.Center.To3(), out var c, out float k)) continue;
                s = c.DistanceTo(mouse) / MathF.Max(17, e.Def.Radius * k * 1.15f) * 0.85f;
            }
            if (s < score) { score = s; best = e; }
        }
        return best;
    }

    private void SelectAt(Vector2 mouse, bool add, bool same)
    {
        var e = Under(mouse);
        if (e == null) { if (!add) ClearSelection(); return; }
        if (same && e.Owner == _s.Me && !e.Def.IsBuilding)
        {
            var pro = new Projector(_s.Rig.Camera);
            Select(_w.Of(_s.Me).Where(o => o.Def == e.Def && !o.Contained && pro.To(o.Center.To3(), out var p) && pro.OnScreen(p)).Select(o => o.Id), add);
            return;
        }
        if (add && Selected.Contains(e.Id)) { Selected.Remove(e.Id); Changed?.Invoke(); return; }
        // own units and foreign things do not mix
        Select([e.Id], add && e.Owner == _s.Me && !e.Def.IsBuilding && Units.All(o => o.Owner == _s.Me && !o.Def.IsBuilding));
    }

    private void SelectBox(Rect2 box, bool add)
    {
        var pro = new Projector(_s.Rig.Camera);
        var inside = _w.Of(_s.Me).Where(e => !e.Contained && pro.To(e.Center.To3(), out var p) && box.HasPoint(p)).ToList();
        var units = inside.Where(e => !e.Def.IsBuilding).ToList();
        // a box over the army should not drag the workers into battle
        if (units.Any(e => e.Armed)) units.RemoveAll(e => e.Harvest != null || e.Def.CanBuild);
        if (units.Count == 0) units = [.. inside.Take(1)];
        if (units.Count > 0) Select(units.Select(e => e.Id), add); else if (!add) ClearSelection();
    }

    private void SelectAll(Func<Entity, bool> want) => Select(_w.Of(_s.Me).Where(e => !e.Def.IsBuilding && !e.Contained && want(e)).Select(e => e.Id));

    // ----- tools ------------------------------------------------------------------

    public void Cancel()
    {
        if (Tool == Tool.Strike) Plan.Close();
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

    public void Use(Tool tool) { Cancel(); Tool = tool; MouseDefaultCursorShape = CursorShape.Cross; }

    public void StartPlacing(EntityDef def)
    {
        Cancel();
        Tool = Tool.Place;
        Placing = def;
        _ghostPaint = new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel, AlbedoColor = new Color(0.4f, 1, 0.5f, 0.45f) };
        _ghost = new Node3D();
        var model = ModelLibrary.Get(def.Model);
        var nodes = new Node3D[model.Parts.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = new MeshInstance3D { Mesh = model.Parts[i].Mesh, MaterialOverride = _ghostPaint, Transform = model.Parts[i].Rest, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            (model.Parts[i].Parent >= 0 ? nodes[model.Parts[i].Parent] : _ghost).AddChild(nodes[i]);
        }
        _s.AddChild(_ghost);
    }

    public void StartOperation(OperationDef o)
    {
        if (o.Target == OperationTarget.None) { _s.Order(new Command(CommandKind.Operation, _s.Me) { Id = o.Id }); return; }
        Use(Tool.Operation);
        Operation = o;
    }

    public void StartStrike(StrikeDef s)
    {
        if (Tool != Tool.Strike) Use(Tool.Strike);
        Plan.Open(s);
        LineStart = null;
        Changed?.Invoke();
    }

    public void LaunchStrike()
    {
        string why = Plan.WhyNot();
        if (why != "") { Refuse(why); return; }
        _s.Order(Plan.ToCommand());
        Sound("launch_order");
        Cancel();
    }

    private void Refuse(string why) { Refused?.Invoke(why); Sound("refuse"); }

    // ----- mouse ------------------------------------------------------------------

    public override void _GuiInput(InputEvent e)
    {
        if (_w.Over) return;
        switch (e)
        {
            case InputEventMouseMotion m:
                _mouse = m.Position;
                if (_middle) { _s.Rig.Turn(-m.Relative.X * 0.006f); break; }
                if (_right && (_dragged || _press.DistanceTo(m.Position) > 12)) { _dragged = true; float k = 1.15f / Size.Y; _s.Rig.Pan(-m.Relative.X * k, -m.Relative.Y * k * 1.3f); break; }
                if (_left && Tool is Tool.None && _press.DistanceTo(m.Position) > 7) { _dragged = true; Box = new Rect2(_press, m.Position - _press).Abs(); }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }: _s.Rig.Zoom(1, _s.Rig.Pick(_mouse) is { } p ? p.To3() : null); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }: _s.Rig.Zoom(-1); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } m: _middle = m.Pressed; break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } m:
                _mouse = m.Position;
                if (m.Pressed) { _left = true; _dragged = false; _press = m.Position; break; }
                if (!_left) break;
                _left = false;
                LeftReleased(m);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } m:
                _mouse = m.Position;
                if (m.Pressed) { _right = true; _dragged = false; _press = m.Position; break; }
                if (!_right) break;
                _right = false;
                if (_dragged) break;
                if (Tool != Tool.None) { Cancel(); break; }
                if (Settings.Now.LeftClickOrders) ClearSelection(); else OrderAt(m.Position, m.ShiftPressed, m.CtrlPressed);
                break;
        }
    }

    private void LeftReleased(InputEventMouseButton m)
    {
        if (Box is { } box) { Box = null; SelectBox(box, m.ShiftPressed); return; }
        if (Tool != Tool.None) { UseToolAt(m.Position, m.ShiftPressed); return; }
        ulong now = Time.GetTicksMsec();
        bool twice = now - _lastClick < 320;
        _lastClick = now;
        if (Settings.Now.LeftClickOrders && Mine && !twice && Units.Any(e => !e.Def.IsBuilding))
        {
            var e = Under(m.Position);
            if (e == null || e.Owner != _s.Me || m.CtrlPressed) { OrderAt(m.Position, m.ShiftPressed, m.CtrlPressed); return; }
        }
        SelectAt(m.Position, m.ShiftPressed, twice);
    }

    private void UseToolAt(Vector2 mouse, bool more)
    {
        if (_s.Rig.Pick(mouse) is not { } g) return;
        switch (Tool)
        {
            case Tool.Place:
                if (PlaceProblem != "") { Refuse(PlaceProblem); return; }
                _s.Order(new Command(CommandKind.Place, _s.Me) { Id = Placing!.Id, Pos = _spot, Angle = _angle, Units = OwnIds(e => e.Def.CanBuild) });
                Sound("place");
                if (!more) Cancel();
                break;
            case Tool.AttackMove:
                if (Under(mouse, e => _w.Hostile(_s.Me, e.Owner)) is { } foe) Send(CommandKind.Attack, foe.Pos, foe.Id, Look.Bad, more); else Send(CommandKind.AttackMove, g, 0, Look.Bad, more);
                if (!more) Cancel();
                break;
            case Tool.Guard: Send(CommandKind.Guard, g, Under(mouse, e => e.Owner == _s.Me)?.Id ?? 0, Look.Good, more); if (!more) Cancel(); break;
            case Tool.Rally: _s.Order(new Command(CommandKind.Rally, _s.Me) { Units = OwnIds(e => e.Factory != null), Pos = g }); Ordered?.Invoke(g, Look.Good); Cancel(); break;
            case Tool.Sell:
                if (Under(mouse, e => e.Owner == _s.Me && e.Def.IsBuilding) is { } b) { _s.Order(new Command(CommandKind.Sell, _s.Me) { Units = [b.Id] }); if (!more) Cancel(); } else Refuse("Click one of your buildings");
                break;
            case Tool.Repair:
                if (Under(mouse, e => e.Owner == _s.Me && e.HealthShare < 1) is { } hurt) { Send(CommandKind.Repair, hurt.Pos, hurt.Id, Look.Good, more); if (!more) Cancel(); } else Refuse("Click something damaged");
                break;
            case Tool.Operation:
                if (Operation!.Target == OperationTarget.Line && LineStart == null) { LineStart = g; Sound("select"); return; }
                _s.Order(new Command(CommandKind.Operation, _s.Me) { Id = Operation.Id, Pos = LineStart ?? g, Pos2 = g });
                Sound("launch_order");
                Cancel();
                break;
            case Tool.Strike:
                if (Plan.Strike!.Pattern == StrikePattern.Line)
                {
                    if (LineStart == null) { LineStart = g; Plan.Aim(g, null, 0); }
                    else { Plan.Aim(LineStart.Value, g, 0); LineStart = null; }
                }
                else Plan.Aim(g, null, Under(mouse, e => e.Owner != _s.Me)?.Id ?? 0);
                Sound("select");
                break;
        }
    }

    private void Send(CommandKind kind, V2 pos, int target, Color color, bool queue)
    {
        var ids = OwnIds();
        if (ids.Length == 0) return;
        _s.Order(new Command(kind, _s.Me) { Units = ids, Pos = pos, Target = target, Queue = queue });
        Ordered?.Invoke(pos, color);
        bool fight = kind is CommandKind.Attack or CommandKind.AttackMove or CommandKind.AttackGround;
        Sound(fight ? "order_attack" : "order");
        Spoken?.Invoke(fight ? Audio.Radio.Mood.Attack : Audio.Radio.Mood.Move);
    }

    /// <summary>The usual order for a click on this spot: move, attack, capture, repair, board, harvest ...</summary>
    public void OrderAt(Vector2 mouse, bool queue, bool force)
    {
        if (_s.Rig.Pick(mouse) is not { } g || !Mine) return;
        OrderTo(g, Under(mouse), queue, force);
    }

    public void OrderTo(V2 g, Entity? t, bool queue, bool force)
    {
        var units = Units.Where(e => e.Owner == _s.Me).ToList();
        if (units.Count == 0) return;
        if (units.All(e => e.Def.IsBuilding))
        {
            if (units.Any(e => e.Factory != null) && (t == null || !_w.Hostile(_s.Me, t.Owner))) { _s.Order(new Command(CommandKind.Rally, _s.Me) { Units = OwnIds(), Pos = g }); Ordered?.Invoke(g, Look.Good); Sound("order"); }
            else if (t != null) Send(CommandKind.Attack, t.Pos, t.Id, Look.Bad, queue);
            return;
        }
        if (force) { if (t != null) Send(CommandKind.Attack, t.Pos, t.Id, Look.Bad, queue); else Send(CommandKind.AttackGround, g, 0, Look.Bad, queue); return; }
        void Group(CommandKind kind, Func<Entity, bool> who, int target, Color color)
        {
            _s.Order(new Command(kind, _s.Me) { Units = OwnIds(who), Pos = t?.Pos ?? g, Target = target, Queue = queue });
            Ordered?.Invoke(t?.Pos ?? g, color);
            Sound("order");
            Spoken?.Invoke(kind is CommandKind.Capture or CommandKind.Harvest ? Audio.Radio.Mood.Attack : Audio.Radio.Mood.Move);
        }
        if (t != null)
        {
            bool hostile = _w.Hostile(_s.Me, t.Owner), engineers = units.All(e => e.Def.CanCapture);
            if (engineers && t.Def.IsBuilding && t.Owner != _s.Me && t.Def.Kind != EntityKind.Defence) { Group(CommandKind.Capture, e => e.Def.CanCapture, t.Id, Look.Warn); return; }
            if (hostile) { Send(CommandKind.Attack, t.Pos, t.Id, Look.Bad, queue); return; }
            if (t.Owner == _s.Me)
            {
                if (t.Site != null && units.Any(e => e.Def.CanBuild)) { Group(CommandKind.AssistBuild, e => e.Def.CanBuild, t.Id, Look.Good); return; }
                if (t.HealthShare < 0.999f && units.Any(e => e.Def.CanRepair)) { Group(CommandKind.Repair, e => e.Def.CanRepair, t.Id, Look.Good); return; }
                if (t.Def.Seats > 0 && units.Any(e => e.Def.Kind == EntityKind.Infantry) && !Selected.Contains(t.Id)) { Group(CommandKind.Enter, e => e.Def.Kind == EntityKind.Infantry, t.Id, Look.Good); return; }
                if (t.Def.AircraftSlots > 0 && units.Any(e => e.Air != null)) { Group(CommandKind.ReturnToBase, e => e.Air != null, t.Id, Look.Good); return; }
            }
        }
        var field = _w.Map.Fields.Where(f => f.Amount > 0 && V2.Distance(f.Pos, g) < 11).OrderBy(f => V2.Distance(f.Pos, g)).FirstOrDefault();
        if (field != null && units.Any(e => e.Harvest != null))
        {
            _s.Order(new Command(CommandKind.Harvest, _s.Me) { Units = OwnIds(e => e.Harvest != null), Target = field.Id });
            if (units.Any(e => e.Harvest == null)) Group(CommandKind.Move, e => e.Harvest == null, 0, Look.Good); else { Ordered?.Invoke(field.Pos, Look.Warn); Sound("order"); }
            return;
        }
        Send(CommandKind.Move, g, 0, Look.Good, queue);
    }

    // ----- keyboard ----------------------------------------------------------------

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } k || _w.Over) return;
        var key = k.PhysicalKeycode != Key.None ? DisplayServer.KeyboardGetKeycodeFromPhysical(k.PhysicalKeycode) : k.Keycode;
        if (key == Key.None) key = k.Keycode;
        bool done = true;
        switch (key)
        {
            case >= Key.Key1 and <= Key.Key9: Group((int)(key - Key.Key0), k.CtrlPressed, k.ShiftPressed); break;
            case >= Key.F1 and <= Key.F5: SectionWanted?.Invoke(new[] { Section.Offence, Section.Defence, Section.Economy, Section.Intelligence, Section.Satellite }[key - Key.F1]); break;
            case Key.Escape: if (Tool != Tool.None) Cancel(); else if (Selected.Count > 0) ClearSelection(); else MenuWanted?.Invoke(); break;
            case Key.A when Mine: Use(Tool.AttackMove); break;
            case Key.G when Mine: Use(Tool.Guard); break;
            case Key.S when Mine: Simple(CommandKind.Stop); break;
            case Key.H when Mine: Simple(CommandKind.Hold); break;
            case Key.X when Mine: Simple(CommandKind.Scatter); break;
            case Key.B when Mine: Simple(CommandKind.ReturnToBase); break;
            case Key.U when Mine: Simple(CommandKind.Unload); break;
            case Key.R when Tool == Tool.Place: _angle += Mathf.Pi / 2; break;
            case Key.Q: SelectAll(e => e.Armed && !e.Def.IsAir && !e.Def.IsNaval && !e.Def.CanBuild); break;
            case Key.W: SelectAll(e => e.Armed && e.Def.IsAir); break;
            case Key.E when Units.FirstOrDefault() is { } first && first.Owner == _s.Me: SelectAll(e => e.Def == first.Def); break;
            case Key.Space: if (Me.LastAlarmPos != default) _s.Rig.JumpTo(Me.LastAlarmPos, false); break;
            case Key.Home or Key.Backspace: _s.Rig.JumpTo(Me.Home, false); break;
            case Key.Tab: _s.SetSatellite(!_s.SatelliteView); break;
            case Key.P or Key.Pause: _s.Paused = !_s.Paused; break;
            case Key.Enter or Key.KpEnter when Tool == Tool.Strike: LaunchStrike(); break;
            case Key.Kp5 or Key.End: _s.Rig.ResetTurn(); break;
            default: done = false; break;
        }
        if (done) GetViewport().SetInputAsHandled();
    }

    public void Simple(CommandKind kind)
    {
        var ids = OwnIds();
        if (ids.Length == 0) return;
        _s.Order(new Command(kind, _s.Me) { Units = ids });
        Sound("order");
    }

    private void Group(int n, bool assign, bool add)
    {
        if (assign) { _groups[n] = OwnIds(); Sound("order"); return; }
        if (_groups[n] == null) return;
        var alive = _groups[n].Where(id => _w.Get(id) != null).ToArray();
        if (alive.Length == 0) return;
        ulong now = Time.GetTicksMsec();
        if (_lastGroup == n && now - _lastGroupTime < 400) _s.Rig.JumpTo(_w.Get(alive[0])!.Pos, false);
        _lastGroup = n;
        _lastGroupTime = now;
        Select(alive, add);
    }

    // ----- every frame ---------------------------------------------------------------

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.1);
        if (_w.Over) { if (Tool != Tool.None) Cancel(); return; }
        int before = Selected.Count;
        Selected.RemoveAll(id => _w.Get(id) is not { } e || e.Contained && e.Owner == _s.Me || e.Owner != _s.Me && !_s.Units.Shown(e));
        if (Selected.Count != before) Changed?.Invoke();
        Steer(dt);
        if (_s.Rig.Pick(_mouse) is { } g) Ground = g;
        Hovered = GetViewport().GuiGetHoveredControl() == this ? Under(_mouse)?.Id ?? 0 : 0;
        Marks(dt);
    }

    private void Steer(float dt)
    {
        Vector2 dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.Left)) dir.X--;
        if (Input.IsKeyPressed(Key.Right)) dir.X++;
        if (Input.IsKeyPressed(Key.Up)) dir.Y--;
        if (Input.IsKeyPressed(Key.Down)) dir.Y++;
        if (Settings.Now.EdgeScroll && !Settings.Hidden && GetWindow().HasFocus() && !_right && !_middle)
        {
            Vector2 m = GetViewport().GetMousePosition(), s = GetViewportRect().Size;
            if (m.X >= 0 && m.Y >= 0 && m.X <= s.X && m.Y <= s.Y)
            {
                if (m.X < 3) dir.X--; if (m.X > s.X - 4) dir.X++;
                if (m.Y < 3) dir.Y--; if (m.Y > s.Y - 4) dir.Y++;
            }
        }
        if (dir != Vector2.Zero) { dir = dir.LimitLength(1) * dt * 0.95f * Settings.Now.ScrollSpeed * (Input.IsKeyPressed(Key.Shift) ? 1.8f : 1); _s.Rig.Pan(dir.X, dir.Y); }
        if (Input.IsKeyPressed(Key.Kp4)) _s.Rig.Turn(dt * 1.6f);
        if (Input.IsKeyPressed(Key.Kp6)) _s.Rig.Turn(-dt * 1.6f);
    }

    /// <summary>Circles and strips on the ground for the current tool and selection.</summary>
    private void Marks(float dt)
    {
        var marks = new List<TerrainView.Mark>();
        switch (Tool)
        {
            case Tool.Place: PlaceGhost(); if (Placing is { Weapons.Length: > 0 } armed) marks.Add(new(_spot, _w.Data.Weapons[armed.Weapons[0].Weapon].Range * Me.Bonus(armed, "range"), new Color(0.45f, 0.8f, 1, 0.8f), 0.4f)); break;
            case Tool.Operation:
            {
                var color = Look.Of(Operation!.Section);
                if (Operation.Target == OperationTarget.Line && LineStart is { } from && V2.Distance(from, Ground) > 3) _s.Terrain.SetStrip(from, Ground, Operation.Radius, color);
                else marks.Add(new(Ground, MathF.Max(6, Operation.Radius), color));
                break;
            }
            case Tool.Strike when Plan.Strike is { } s:
            {
                var color = s.Group == RuleGroup.Nuclear ? new Color("#ff3d2e") : Look.Of(Section.Offence);
                if (s.Pattern == StrikePattern.Line)
                {
                    if (LineStart is { } a) _s.Terrain.SetStrip(a, Plan.LineEnd(a, Ground), 9, color);
                    else if (Plan.HasTarget && Plan.End is { } end) _s.Terrain.SetStrip(Plan.Pos, end, 9, color);
                }
                else if (Plan.HasTarget) marks.Add(new(Plan.Pos, Plan.Reach, color, 0.9f));
                if (LineStart == null) marks.Add(new(Ground, Plan.Reach, color with { A = Plan.HasTarget ? 0.35f : 0.9f }));
                break;
            }
            case Tool.None:
                foreach (var e in Units.Take(3))
                {
                    if (e.Owner != _s.Me || e.Weapons.Length == 0 || e.Def.IsAir || e.Def.Kind == EntityKind.Infantry && Selected.Count > 1) continue;
                    var main = e.Weapons.OrderByDescending(x => x.Def.Range).First().Def;
                    if (e.Def.IsBuilding || e.Def.Role is Role.Artillery or Role.RocketArtillery or Role.Sam or Role.MissileLauncher) marks.Add(new(e.Pos, main.Range * e.RangeMul, new Color(0.5f, 0.85f, 1, 0.55f), 0.35f));
                }
                break;
        }
        _s.Terrain.SetMarks(marks);
    }

    private void PlaceGhost()
    {
        if (Placing == null || _ghost == null) return;
        var (w, h) = World.Footprint(Placing, _angle);
        V2 p = Ground;
        _spot = new V2((MathF.Round(p.X / GameMap.Cell - w / 2f) + w / 2f) * GameMap.Cell, (MathF.Round(p.Y / GameMap.Cell - h / 2f) + h / 2f) * GameMap.Cell);
        if (Placing.Role == Role.Derrick && _w.Production.WellAt(p) is { } well) _spot = well.Pos;
        PlaceProblem = _w.Production.WhyNot(Me, Placing);
        if (PlaceProblem == "") PlaceProblem = _w.Production.CanPlace(Me, Placing, _spot, _angle);
        if (PlaceProblem == "" && _w.Count(_s.Me, Role.Builder) == 0) PlaceProblem = "You need a Construction Rig";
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

    public void Open(StrikeDef d)
    {
        Strike = d;
        _touched = false;
        if (d.Pattern == StrikePattern.Line) End = null;
        Suggest();
    }

    private bool _touched;

    /// <summary>Sensible suggestion: two aircraft, or one launcher.</summary>
    private void Suggest()
    {
        var d = Strike!;
        Chosen.Clear();
        Chosen.AddRange(Able.OrderBy(e => V2.Distance(e.Pos, HasTarget ? Pos : s.Player.Home)).Take(d.Method == StrikeMethod.Aircraft ? 2 : 1).Select(e => e.Id));
    }

    public void Close() { Strike = null; HasTarget = false; End = null; Target = 0; Chosen.Clear(); }

    public V2 LineEnd(V2 from, V2 to)
    {
        V2 dir = Geo.Normalize(to - from);
        if (dir == V2.Zero) dir = new V2(1, 0);
        return from + dir * Math.Clamp(V2.Distance(from, to), Strike!.LineLength * 0.5f, Strike.LineLength);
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
        if (change > 0) { int next = free.FirstOrDefault(id => !Chosen.Contains(id)); if (next != 0) Chosen.Add(next); }
        else { int last = Chosen.LastOrDefault(free.Contains); if (last != 0) Chosen.Remove(last); }
    }

    public string WhyNot()
    {
        if (Strike == null) return "Choose a strike first";
        var able = Able.Select(e => e.Id).ToHashSet();
        Chosen.RemoveAll(id => !able.Contains(id));
        if (Chosen.Count == 0 && !_touched) Suggest();
        if (able.Count == 0) return "Nothing is ready for this strike";
        if (Chosen.Count == 0) return "Choose at least one aircraft or launcher";
        return HasTarget ? "" : Strike.Pattern == StrikePattern.Line ? "Click where the run starts, then where it ends" : "Click a target on the map";
    }

    public Command ToCommand() => new(CommandKind.Strike, s.Me) { Id = Strike!.Id, Units = [.. Chosen], Pos = Pos, Pos2 = End ?? Pos, Target = Target };
}
