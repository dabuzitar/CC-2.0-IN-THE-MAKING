using System;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>The commander's camera: glides over the map, tilts when close, and turns into a satellite camera on demand.</summary>
public partial class CameraRig : Node3D
{
    private GameMap _map = null!;
    private Vector3 _focus,
        _wantFocus;
    private float _dist = 105,
        _wantDist = 105,
        _yaw = Mathf.Pi * 0.25f,
        _wantYaw = Mathf.Pi * 0.25f,
        _shake;
    private readonly Random _rng = new(11);
    public Camera3D Camera { get; private set; } = null!;
    public const float MinDistance = 24,
        MaxDistance = 260;

    /// <summary>From here a satellite sees the whole map.</summary>
    public float Orbit => MathF.Max(_map.SizeY, _map.SizeX * 0.58f) * 1.9f;

    /// <summary>Straight down from orbit. The lowest height depends on intelligence about the area below.</summary>
    public bool Satellite { get; private set; }
    public float SatelliteFloor = 260;
    private float _satDist = 420,
        _blend;

    public Vector3 Focus => _focus;
    public float Distance => _dist;
    public float Yaw => _yaw;

    public void Setup(GameMap map, V2 start)
    {
        _map = map;
        Camera = new Camera3D
        {
            Fov = 42,
            Near = 1,
            Far = 1600,
            Current = true,
        };
        AddChild(Camera);
        _focus = _wantFocus = start.To3(map.HeightAt(start));
        // look from the home corner towards the middle
        V2 d = new V2(map.SizeX, map.SizeY) / 2 - start;
        _yaw = _wantYaw = MathF.Round((MathF.Atan2(-d.X, -d.Y)) / (Mathf.Pi / 4)) * (Mathf.Pi / 4);
        Place(0);
    }

    // ----- steering -------------------------------------------------------

    /// <param name="x">Right.</param> <param name="y">Down the screen.</param>
    public void Pan(float x, float y)
    {
        float k = (Satellite ? _satDist * 0.55f : 40 + _wantDist * 0.85f) * 0.9f;
        Vector3 right = new(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw)),
            back = new(MathF.Sin(_yaw), 0, MathF.Cos(_yaw));
        if (Satellite)
        {
            right = Vector3.Right;
            back = Vector3.Back;
        }
        JumpTo((_wantFocus + (right * x + back * y) * k).ToSim(), false);
    }

    public void JumpTo(V2 p, bool now)
    {
        p = _map.Clamp(p, 6);
        _wantFocus = p.To3(MathF.Max(0, _map.HeightAt(p)));
        if (now)
            _focus = _wantFocus;
    }

    /// <summary>Zooms towards the spot under the mouse.</summary>
    public void Zoom(float steps, Vector3? towards = null)
    {
        if (Satellite)
        {
            _satDist = Math.Clamp(_satDist * MathF.Pow(0.82f, steps), 60, Orbit);
            if (towards is { } there && steps > 0)
                JumpTo(_wantFocus.Lerp(there, 0.3f).ToSim(), false);
            return;
        }
        float before = _wantDist;
        _wantDist = Math.Clamp(_wantDist * MathF.Pow(0.87f, steps), MinDistance, MaxDistance);
        if (towards is { } t && steps > 0)
            JumpTo(_wantFocus.Lerp(t, 1 - _wantDist / before).ToSim(), false);
    }

    public void Turn(float angle)
    {
        if (!Satellite)
            _wantYaw += angle;
    }

    public void ResetTurn() => _wantYaw = MathF.Round(_wantYaw / (Mathf.Pi / 4)) * (Mathf.Pi / 4);

    public void SetDistance(float d) => _wantDist = _dist = Math.Clamp(d, 8, 400);

    public void SetYaw(float yaw) => _wantYaw = _yaw = yaw;

    public void SetSatellite(bool on)
    {
        Satellite = on;
        if (on)
            _satDist = 620;
    }

    /// <summary>Shakes the picture; far away explosions shake less.</summary>
    public void Shake(float strength, Vector3 at)
    {
        float d = at.DistanceTo(Camera.GlobalPosition);
        _shake = MathF.Min(2.6f, _shake + strength * Settings.Now.ScreenShake * Math.Clamp(1.25f - d / 260, 0, 1));
    }

    // ----- motion ---------------------------------------------------------

    public void Update(float dt)
    {
        float k = 1 - MathF.Exp(-dt * 11);
        _focus = _focus.Lerp(_wantFocus, k);
        _dist += (_wantDist - _dist) * k;
        _yaw += Geo.Wrap(_wantYaw - _yaw) * (1 - MathF.Exp(-dt * 9));
        _blend = Geo.Approach(_blend, Satellite ? 1 : 0, dt * 2.2f);
        if (Satellite && _satDist < SatelliteFloor)
            _satDist += (SatelliteFloor - _satDist) * (1 - MathF.Exp(-dt * 5));
        _shake *= MathF.Exp(-dt * 4.2f);
        Place(dt);
    }

    private void Place(float dt)
    {
        // close to the ground the view is flatter and more dramatic
        float t = Math.Clamp((_dist - MinDistance) / (MaxDistance - MinDistance), 0, 1),
            pitch = Mathf.DegToRad(Mathf.Lerp(32, 60, MathF.Sqrt(t)));
        float s = _blend * _blend * (3 - 2 * _blend);
        float dist = Mathf.Lerp(_dist, _satDist, s),
            yaw = Mathf.LerpAngle(_yaw, 0, s);
        pitch = Mathf.Lerp(pitch, Mathf.Pi / 2 - 0.001f, s);
        var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var pos = _focus + dir * dist;
        if (!Satellite)
            pos.Y = MathF.Max(pos.Y, MathF.Max(0, _map.HeightAt(_map.Clamp(pos.ToSim()))) + 6);
        Camera.Fov = Mathf.Lerp(42, 30, s);
        Camera.Far = dist * 2 + 500;
        Camera.Near = MathF.Max(0.5f, dist * 0.02f);
        Camera.Rotation = new Vector3(-pitch, yaw, 0);
        if (_shake > 0.01f && dt > 0)
        {
            Vector3 j = new(_rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f);
            pos += j * _shake * (0.6f + dist * 0.006f);
            Camera.RotationDegrees += new Vector3(j.Y, 0, j.X) * _shake * 0.5f;
        }
        Camera.Position = pos;
    }

    // ----- picking --------------------------------------------------------

    /// <summary>Spot on the ground under a screen position.</summary>
    public V2? Pick(Vector2 screen)
    {
        Vector3 o = Camera.ProjectRayOrigin(screen),
            d = Camera.ProjectRayNormal(screen);
        if (d.Y > -0.02f)
            return null;
        float t = MathF.Max(0, (o.Y - 110) / -d.Y);
        for (int i = 0; i < 140; i++)
        {
            Vector3 p = o + d * t;
            float gap = p.Y - MathF.Max(0, _map.HeightAt(_map.Clamp(p.ToSim(), 0)));
            if (gap < 0.05f)
                return p.ToSim();
            t += MathF.Max(0.05f, gap / -d.Y * 0.7f);
        }
        return (o + d * t).ToSim();
    }
}
