using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>Radar picture of the whole map, turned the same way as the camera. Click to look, right-click to send units.</summary>
public partial class Minimap : Control
{
    private BattleScene _s = null!;
    private Commander _c = null!;
    private Goals _goals = null!;
    private ImageTexture _ground = null!,
        _fog = null!;
    private Image _fogImage = null!;
    private byte[] _fogBytes = [];
    private double _wait;
    private readonly List<(V2 Pos, Color Color, double Start)> _pings = [];
    private float _angle,
        _scale;
    private bool _held;

    public void Setup(BattleScene scene, Commander commander, Goals goals)
    {
        (_s, _c, _goals) = (scene, commander, goals);
        var map = scene.World.Map;
        _ground = ImageTexture.CreateFromImage(Image.CreateFromData(map.W, map.H, false, Image.Format.Rgb8, Landscape(scene)));
        _fogBytes = new byte[map.W * map.H * 2];
        _fogImage = Image.CreateFromData(map.W, map.H, false, Image.Format.La8, _fogBytes);
        _fog = ImageTexture.CreateFromImage(_fogImage);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        ClipContents = true;
        TextureFilter = TextureFilterEnum.Linear;
    }

    /// <summary>The map as seen on a physical atlas: colours by height, hills lit from the upper left.</summary>
    private static byte[] Landscape(BattleScene scene)
    {
        var map = scene.World.Map;
        var biome = scene.World.Data.Biomes[scene.World.Location.Biome];
        Color land = Color.FromHtml(biome.MapColor),
            water = Color.FromHtml(biome.WaterColor).Lightened(0.12f);
        if (scene.World.Weather.Id is "snow" or "blizzard")
            land = land.Lerp(new Color(0.86f, 0.9f, 0.95f), 0.7f);
        Color high = land.Lerp(new Color(0.62f, 0.56f, 0.48f), 0.75f),
            rock = land.Lerp(new Color(0.42f, 0.4f, 0.37f), 0.7f);
        var height = new float[map.W * map.H];
        for (int i = 0; i < height.Length; i++)
            height[i] = map.HeightAt(map.Center(i % map.W, i / map.W));
        var bytes = new byte[map.W * map.H * 3];
        for (int y = 0; y < map.H; y++)
        for (int x = 0; x < map.W; x++)
        {
            int i = y * map.W + x;
            float h = height[i];
            var c = map.Kind[i] switch
            {
                Ground.Water => water.Darkened(Math.Clamp(-h * 0.09f, 0, 0.4f)),
                Ground.Shallow => water.Lightened(0.15f),
                Ground.Road or Ground.Bridge => new Color(0.66f, 0.65f, 0.62f),
                Ground.Urban => new Color(0.49f, 0.46f, 0.44f),
                Ground.Beach => new Color(0.78f, 0.7f, 0.5f),
                Ground.Cliff => x < 2 || y < 2 || x >= map.W - 2 || y >= map.H - 2 ? land.Darkened(0.35f) : rock,
                _ => land.Lightened(0.05f).Lerp(high, Math.Clamp((h - 3) / 60, 0, 1)),
            };
            float slope = (height[Math.Max(0, y - 1) * map.W + Math.Max(0, x - 1)] - h) * 0.11f;
            c = slope > 0 ? c.Darkened(MathF.Min(slope, 0.38f)) : c.Lightened(MathF.Min(-slope, 0.3f));
            bytes[i * 3] = (byte)c.R8;
            bytes[i * 3 + 1] = (byte)c.G8;
            bytes[i * 3 + 2] = (byte)c.B8;
        }
        return bytes;
    }

    public void Ping(V2 pos, Color color)
    {
        _pings.Add((pos, color, Now));
        if (_pings.Count > 6)
            _pings.RemoveAt(0);
    }

    private static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Process(double delta)
    {
        if ((_wait -= delta) <= 0)
        {
            _wait = 0.3;
            var fog = _s.Player.Fog;
            for (int i = 0; i < fog.Length; i++)
                _fogBytes[i * 2 + 1] = _s.SeeAll
                    ? (byte)0
                    : fog[i] switch
                    {
                        0 => (byte)96,
                        1 => (byte)44,
                        _ => (byte)0,
                    };
            _fogImage.SetData(_s.World.Map.W, _s.World.Map.H, false, Image.Format.La8, _fogBytes);
            _fog.Update(_fogImage);
        }
        QueueRedraw();
    }

    private V2 ToMap(Vector2 at)
    {
        var p = (at - Size / 2).Rotated(-_angle) / _scale;
        return _s.World.Map.Clamp(new V2(p.X + _s.World.Map.SizeX / 2, p.Y + _s.World.Map.SizeY / 2));
    }

    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } m:
                if (m.Pressed && _c.Tool == Tool.AttackMove)
                {
                    _c.OrderTo(ToMap(m.Position), true, m.ShiftPressed);
                    if (!m.ShiftPressed)
                        _c.Cancel();
                    break;
                }
                _held = m.Pressed;
                if (m.Pressed)
                    _s.Rig.JumpTo(ToMap(m.Position), false);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } m:
                if (_c.Tool != Tool.None)
                    _c.Cancel();
                else
                    _c.OrderTo(ToMap(m.Position), false, m.ShiftPressed);
                break;
            case InputEventMouseMotion m when _held:
                _s.Rig.JumpTo(ToMap(m.Position), false);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                _s.Rig.Zoom(1);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                _s.Rig.Zoom(-1);
                break;
            default:
                return;
        }
        AcceptEvent();
    }

    public override void _Draw()
    {
        var w = _s.World;
        float sx = w.Map.SizeX,
            sy = w.Map.SizeY;
        _angle = _s.Rig.Satellite ? 0 : _s.Rig.Yaw;
        _scale = MathF.Min(Size.X, Size.Y) * 0.97f / (MathF.Max(sx, sy) * (MathF.Abs(MathF.Cos(_angle)) + MathF.Abs(MathF.Sin(_angle))));
        DrawSetTransform(Size / 2, _angle, Vector2.One * _scale);
        var all = new Rect2(-sx / 2, -sy / 2, sx, sy);
        DrawRect(all.Grow(3 / _scale), new Color(0.25f, 0.36f, 0.44f));
        DrawTextureRect(_ground, all, false);
        Vector2 At(V2 p) => new(p.X - sx / 2, p.Y - sy / 2);
        float px = 1 / _scale;
        DrawTextureRect(_fog, all, false);

        foreach (var f in w.Map.Fields)
            if (f.Amount > 0)
                DrawCircle(At(f.Pos), 2.6f * px, new Color(1, 0.75f, 0.2f));
        foreach (var at in w.Map.OilWells)
            if (w.Production.WellAt(at) != null)
            {
                Vector2 c = At(at);
                DrawCircle(c, 3.4f * px, new Color(0.06f, 0.06f, 0.07f));
                DrawArc(c, 3.4f * px, 0, Mathf.Tau, 12, new Color(1, 0.62f, 0.25f), 1.2f * px, true);
            }
        foreach (var z in w.Map.Zones)
        {
            var c = z.Owner == w.NeutralId || z.Owner < 0 ? new Color(0.94f, 0.94f, 0.88f) : _s.TeamColor(z.Owner).Lightened(0.15f);
            float r = MathF.Max(z.IsCity ? z.Extent * 0.8f : z.Radius, 6 * px);
            DrawCircle(At(z.Pos), r, c with { A = 0.16f });
            DrawArc(At(z.Pos), r, 0, Mathf.Tau, 28, c, 1.6f * px, true);
            if (z.IsRoute)
            {
                Vector2 m = At(z.Pos);
                float d = 4.2f * px;
                DrawColoredPolygon([m + new Vector2(0, -d), m + new Vector2(d, 0), m + new Vector2(0, d), m + new Vector2(-d, 0)], c);
            }
        }

        bool jammed = w.Tick < _s.Player.RadarJammedUntil && !_s.SeeAll;
        foreach (var a in w.Guards.All)
            if (a.Owner == _s.Me)
            {
                var c = a.Intruders.Count > 0 ? Look.Bad : new Color("#5fb6ff");
                DrawCircle(At(a.Pos), a.Radius, c with { A = 0.13f });
                DrawArc(At(a.Pos), a.Radius, 0, Mathf.Tau, 28, c, (a.Id == _c.Area ? 2.4f : 1.4f) * px, true);
            }
        foreach (var way in _s.Sights.Ways)
        {
            DrawDashedLine(At(way.From), At(way.To), new Color("#ff9550"), 1.6f * px, 7 * px);
            DrawArc(At(way.To), MathF.Max(way.Reach, 5 * px), 0, Mathf.Tau, 20, Look.Bad, 1.8f * px, true);
        }
        if (!jammed)
        {
            foreach (var (id, g) in _s.Player.Known)
                if (w.Get(id) is not { } live || !_s.Units.Shown(live))
                    DrawRect(Dot(At(g.Pos), 4 * px), _s.TeamColor(g.Owner).Darkened(0.35f));
            // units that have left our sight fade away slowly
            foreach (var (id, g) in _s.Player.Contacts)
                if (w.Get(id) is not { } live || !_s.Units.Shown(live))
                    DrawRect(
                        Dot(At(g.Pos), 3 * px),
                        _s.TeamColor(g.Owner) with
                        {
                            A = Math.Clamp(0.8f * (1 - (w.Tick - g.Tick) / (VisionSystem.ContactSeconds * World.TicksPerSecond)), 0, 1),
                        }
                    );
            foreach (var e in w.Entities)
            {
                if (!e.Alive || e.Contained || w.Players[e.Owner].IsNeutral || e.Def.Expendable || !_s.Units.Shown(e))
                    continue;
                var c = _s.TeamColor(e.Owner);
                if (e.Owner == _s.Me && _c.Selected.Contains(e.Id))
                    c = Colors.White;
                if (e.Convoy != null)
                {
                    DrawCircle(At(e.Pos), 2.6f * px, c.Lerp(new Color(1, 0.85f, 0.35f), 0.7f));
                    continue;
                }
                if (e.Super != null)
                {
                    Vector2 m = At(e.Pos);
                    float d = 6 * px;
                    DrawColoredPolygon(
                        [m + new Vector2(0, -d), m + new Vector2(d, d * 0.8f), m + new Vector2(-d, d * 0.8f)],
                        e.Super.Ready ? c.Lerp(Colors.White, 0.5f + 0.5f * MathF.Sin((float)Now * 6)) : c
                    );
                    continue;
                }
                DrawRect(Dot(At(e.Pos), e.Def.IsBuilding ? MathF.Max(4.2f * px, e.Def.Radius * 1.3f) : 3.2f * px), c);
            }
            foreach (var g in _goals.All)
            {
                if (g.Pos == default || !g.Alarm && g.Kind == GoalKind.Protect)
                    continue;
                float beat = g.Alarm ? 0.5f + 0.5f * MathF.Sin((float)Now * 7) : 0.65f;
                DrawArc(At(g.Pos), (g.Alarm ? 9 + 2 * beat : 9) * px, 0, Mathf.Tau, 20, Goals.ColorOf(g.Kind) with { A = beat }, 1.8f * px, true);
            }
        }
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            float t = (float)(Now - _pings[i].Start);
            if (t > 4)
            {
                _pings.RemoveAt(i);
                continue;
            }
            DrawArc(At(_pings[i].Pos), (3 + 16 * (t * 1.4f % 1)) * px, 0, Mathf.Tau, 24, _pings[i].Color with { A = 1 - t * 1.4f % 1 }, 2 * px, true);
        }
        // the part of the map that is on the screen
        Vector2 s = _s.Rig.Camera.GetViewport().GetVisibleRect().Size;
        var view = new List<Vector2>();
        foreach (var corner in new[] { new Vector2(0, 0), new Vector2(s.X, 0), new Vector2(s.X, s.Y - Hud.BarHeight), new Vector2(0, s.Y - Hud.BarHeight) })
            if (_s.Rig.Pick(corner) is { } p)
                view.Add(At(p));
        if (view.Count == 4)
        {
            view.Add(view[0]);
            DrawPolyline([.. view], new Color(1, 1, 1, 0.85f), 1.5f * px, true);
        }
        DrawSetTransform(Vector2.Zero);
        if (jammed)
        {
            var rng = new Random((int)(Now * 12));
            for (int i = 0; i < 260; i++)
                DrawRect(new Rect2(rng.NextSingle() * Size.X, rng.NextSingle() * Size.Y, 6, 2), new Color(1, 1, 1, rng.NextSingle() * 0.4f));
            DrawString(Look.Bold, new Vector2(0, Size.Y / 2), "RADAR JAMMED", HorizontalAlignment.Center, Size.X, 18, Look.Bad);
        }
    }

    private static Rect2 Dot(Vector2 at, float size) => new(at - Vector2.One * size / 2, Vector2.One * size);
}
