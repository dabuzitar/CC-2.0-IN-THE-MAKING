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
    private ImageTexture _ground = null!, _fog = null!;
    private Image _fogImage = null!;
    private byte[] _fogBytes = [];
    private double _wait;
    private readonly List<(V2 Pos, Color Color, double Start)> _pings = [];
    private float _angle, _scale;
    private bool _held;

    public void Setup(BattleScene scene, Commander commander)
    {
        _s = scene;
        _c = commander;
        var map = scene.World.Map;
        var biome = scene.World.Data.Biomes[scene.World.Location.Biome];
        Color land = Color.FromHtml(biome.MapColor), water = Color.FromHtml(biome.WaterColor).Lightened(0.12f);
        if (scene.World.Weather.Id is "snow" or "blizzard") land = land.Lerp(new Color(0.86f, 0.9f, 0.95f), 0.7f);
        var img = Image.CreateEmpty(map.W, map.H, false, Image.Format.Rgba8);
        for (int y = 0; y < map.H; y++)
            for (int x = 0; x < map.W; x++)
            {
                float h = map.HeightAt(map.Center(x, y));
                var kind = map.Kind[map.Index(x, y)];
                var c = kind switch
                {
                    Ground.Water => water.Darkened(Math.Clamp(-h * 0.09f, 0, 0.4f)), Ground.Shallow => water.Lightened(0.15f), Ground.Road or Ground.Bridge => new Color(0.55f, 0.55f, 0.56f), Ground.Urban => new Color(0.47f, 0.45f, 0.43f), Ground.Beach => new Color(0.78f, 0.7f, 0.5f),
                    Ground.Cliff => x < 2 || y < 2 || x >= map.W - 2 || y >= map.H - 2 ? land.Darkened(0.35f) : land.Lerp(new Color(0.42f, 0.4f, 0.37f), 0.7f), _ => land.Lightened(Math.Clamp((h - 2) * 0.03f, -0.1f, 0.3f))
                };
                float light = Math.Clamp((map.HeightAt(map.Clamp(map.Center(x, y) - new V2(4, 4), 0)) - h) * 0.07f, -0.2f, 0.2f);
                img.SetPixel(x, y, light > 0 ? c.Darkened(light) : c.Lightened(-light));
            }
        _ground = ImageTexture.CreateFromImage(img);
        _fogBytes = new byte[map.W * map.H * 2];
        _fogImage = Image.CreateFromData(map.W, map.H, false, Image.Format.La8, _fogBytes);
        _fog = ImageTexture.CreateFromImage(_fogImage);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        ClipContents = true;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public void Ping(V2 pos, Color color) { _pings.Add((pos, color, Now)); if (_pings.Count > 6) _pings.RemoveAt(0); }
    private static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Process(double delta)
    {
        if ((_wait -= delta) <= 0)
        {
            _wait = 0.25;
            var fog = _s.Player.Fog;
            for (int i = 0; i < fog.Length; i++) _fogBytes[i * 2 + 1] = _s.SeeAll ? (byte)0 : fog[i] switch { 0 => (byte)236, 1 => (byte)112, _ => (byte)0 };
            _fogImage.SetData(_s.World.Map.W, _s.World.Map.H, false, Image.Format.La8, _fogBytes);
            _fog.Update(_fogImage);
        }
        QueueRedraw();
    }

    private V2 ToMap(Vector2 at) { var p = (at - Size / 2).Rotated(-_angle) / _scale; return _s.World.Map.Clamp(new V2(p.X + _s.World.Map.SizeX / 2, p.Y + _s.World.Map.SizeY / 2)); }

    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } m:
                _held = m.Pressed;
                if (!m.Pressed) break;
                if (_c.Tool is Tool.Strike or Tool.Operation) { _s.Rig.JumpTo(ToMap(m.Position), false); break; }
                _s.Rig.JumpTo(ToMap(m.Position), false);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } m: _c.OrderTo(ToMap(m.Position), null, m.ShiftPressed, false); break;
            case InputEventMouseMotion m when _held: _s.Rig.JumpTo(ToMap(m.Position), false); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }: _s.Rig.Zoom(1); break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }: _s.Rig.Zoom(-1); break;
            default: return;
        }
        AcceptEvent();
    }

    public override void _Draw()
    {
        var w = _s.World;
        float sx = w.Map.SizeX, sy = w.Map.SizeY;
        _angle = _s.Rig.Satellite ? 0 : _s.Rig.Yaw;
        _scale = MathF.Min(Size.X, Size.Y) * 0.97f / (MathF.Max(sx, sy) * (MathF.Abs(MathF.Cos(_angle)) + MathF.Abs(MathF.Sin(_angle))));
        DrawSetTransform(Size / 2, _angle, Vector2.One * _scale);
        var all = new Rect2(-sx / 2, -sy / 2, sx, sy);
        DrawRect(all.Grow(3 / _scale), new Color(0.25f, 0.36f, 0.44f));
        DrawTextureRect(_ground, all, false);
        Vector2 At(V2 p) => new(p.X - sx / 2, p.Y - sy / 2);
        float px = 1 / _scale;
        foreach (var f in w.Map.Fields) if (f.Amount > 0) DrawCircle(At(f.Pos), 2.2f * px, new Color(1, 0.75f, 0.2f));
        DrawTextureRect(_fog, all, false);

        bool jammed = w.Tick < _s.Player.RadarJammedUntil && !_s.SeeAll;
        foreach (var z in w.Map.Zones)
        {
            var c = z.Owner == w.NeutralId || z.Owner < 0 ? new Color(0.92f, 0.92f, 0.86f) : _s.TeamColor(z.Owner);
            DrawArc(At(z.Pos), MathF.Max(z.Radius * 0.55f, 5 * px), 0, Mathf.Tau, 20, c, 1.6f * px, true);
        }
        if (!jammed)
        {
            foreach (var (id, g) in _s.Player.Known) if (w.Get(id) is not { } live || !_s.Units.Shown(live)) DrawRect(Dot(At(g.Pos), 4 * px), _s.TeamColor(g.Owner).Darkened(0.35f));
            foreach (var e in w.Entities)
            {
                if (!e.Alive || e.Contained || w.Players[e.Owner].IsNeutral || e.Def.Expendable || !_s.Units.Shown(e)) continue;
                var c = _s.TeamColor(e.Owner);
                if (e.Owner == _s.Me && _c.Selected.Contains(e.Id)) c = Colors.White;
                DrawRect(Dot(At(e.Pos), e.Def.IsBuilding ? MathF.Max(4 * px, e.Def.Radius * 1.3f) : 3.2f * px), c);
            }
        }
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            float t = (float)(Now - _pings[i].Start);
            if (t > 4) { _pings.RemoveAt(i); continue; }
            DrawArc(At(_pings[i].Pos), (3 + 16 * (t * 1.4f % 1)) * px, 0, Mathf.Tau, 24, _pings[i].Color with { A = 1 - t * 1.4f % 1 }, 2 * px, true);
        }
        // the part of the map that is on the screen
        Vector2 s = _s.Rig.Camera.GetViewport().GetVisibleRect().Size;
        var view = new List<Vector2>();
        foreach (var corner in new[] { new Vector2(0, 0), new Vector2(s.X, 0), new Vector2(s.X, s.Y - 210), new Vector2(0, s.Y - 210) }) if (_s.Rig.Pick(corner) is { } p) view.Add(At(p));
        if (view.Count == 4) { view.Add(view[0]); DrawPolyline([.. view], new Color(1, 1, 1, 0.85f), 1.5f * px, true); }
        DrawSetTransform(Vector2.Zero);
        if (jammed)
        {
            var rng = new Random((int)(Now * 12));
            for (int i = 0; i < 260; i++) DrawRect(new Rect2(rng.NextSingle() * Size.X, rng.NextSingle() * Size.Y, 6, 2), new Color(1, 1, 1, rng.NextSingle() * 0.4f));
            DrawString(Look.Bold, new Vector2(0, Size.Y / 2), "RADAR JAMMED", HorizontalAlignment.Center, Size.X, 18, Look.Bad);
        }
    }

    private static Rect2 Dot(Vector2 at, float size) => new(at - Vector2.One * size / 2, Vector2.One * size);
}
