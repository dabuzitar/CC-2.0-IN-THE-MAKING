using System;
using Godot;
using Meridian.App;
using Meridian.View;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

/// <summary>A small live picture above the radar. It shows interceptions, strikes and big missiles that happen outside the main view.</summary>
public partial class LivePicture : PanelContainer
{
    private const float Wide = 344,
        High = 194;
    private BattleScene _s = null!;
    private Reporter _reporter = null!;
    private LiveCamera _camera = null!;
    private Label _title = null!,
        _status = null!;
    private PanelContainer _live = null!;

    public void Setup(BattleScene scene)
    {
        _s = scene;
        _reporter = new Reporter(scene);
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = 6;
        OffsetBottom = -Hud.RadarSize - Hud.SkyHeight - 18;
        OffsetTop = OffsetBottom;
        AddThemeStyleboxOverride("panel", Look.Box(Look.Back, Look.Edge, 1, 4, 6));
        var all = Look.Column(4);
        AddChild(all);

        var head = Look.Row(8);
        all.AddChild(head);
        _live = Look.Panel(new Color("#c22626"), null, 6, 1);
        _live.AddChild(Look.Label("LIVE", 12, Colors.White, true));
        head.AddChild(_live);
        head.AddChild(_title = Look.Label("", 14, null, true).Grow());
        var close = Look.Button("×", End, 14);
        close.TooltipText = "Close this picture";
        head.AddChild(close);

        AddChild(_camera = new LiveCamera());
        _camera.Setup(scene);
        var picture = new TextureRect
        {
            Texture = _camera.GetTexture(),
            CustomMinimumSize = new Vector2(Wide, High),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TooltipText = "Click to fly along or to look there",
        };
        picture.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                GoThere();
        };
        all.AddChild(picture);
        all.AddChild(_status = Look.Label("", 14, Look.Dim));
        _status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _status.CustomMinimumSize = new Vector2(Wide, 0);
    }

    /// <summary>Weak computers would have to draw the battlefield twice, so they get no live picture.</summary>
    private bool Wanted => Settings.Now.LivePictures && _s.Quality.Level >= 3;

    public override void _Process(double delta)
    {
        if (!Wanted)
        {
            if (Visible)
                End();
            return;
        }
        if (
            _reporter.Next() is { } next
            && next.Where() is { } scene
            && !InMainView(scene.At)
            && (_camera.Report is not { } now || next.Weight > now.Weight || _camera.Ended && next.Weight == now.Weight)
        )
            Begin(next);
        if (_camera.Report is not { } report)
            return;
        _title.Text = report.Title;
        _status.Text = report.Status?.Invoke() ?? report.Detail;
        _live.Modulate = new Color(1, 1, 1, 0.65f + 0.35f * MathF.Sin(Time.GetTicksMsec() * 0.006f));
        if (!_camera.Film(_s.Paused ? 0 : (float)Math.Min(delta, 0.1) * _s.Speed) || InMainView(_camera.At))
            End();
    }

    private void Begin(Report report)
    {
        // as many dots as the frame has on this screen
        float scale = GetViewport().GetScreenTransform().Scale.X;
        _camera.Size = new Vector2I((int)(Wide * scale), (int)(High * scale));
        _camera.Begin(report);
        _reporter.Told(report);
        if (!Visible)
            _s.Audio.Ui("news", -14);
        Visible = true;
    }

    private void End()
    {
        _camera.Stop();
        Visible = false;
    }

    private bool InMainView(Vector3 at) =>
        _s.Rig.Riding ? _s.Rig.RideAt.DistanceTo(at) < 260 : !_s.SatelliteView && V2.Distance(_s.Rig.Focus.ToSim(), at.ToSim()) < 25 + _s.Rig.Distance * 0.6f;

    private void GoThere()
    {
        _s.SetSatellite(false);
        if (_camera.Report?.Ride is { } ride && ride() != null)
            _s.Rig.Board(ride);
        else
            _s.Rig.JumpTo(_camera.At.ToSim(), false);
    }
}
