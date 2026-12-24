using System;
using System.Linq;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Something the camera flies along with at this moment.</summary>
/// <param name="Way">Direction of flight.</param>
/// <param name="Size">Its length in metres; it decides how far behind the camera stays.</param>
public readonly record struct Ride(Vector3 At, Vector3 Way, float Size);

/// <summary>
/// The commander's camera: glides over the map, tilts when close, turns into a satellite camera on demand,
/// and can fly along behind an aircraft or a missile.
/// </summary>
public partial class CameraRig : Node3D
{
    public const float MinDistance = 24,
        MaxDistance = 1300,
        StartDistance = 250;

    private GameMap _map = null!;
    private Vector3 _focus,
        _wantFocus;
    private float _dist = StartDistance,
        _wantDist = StartDistance,
        _yaw = Mathf.Pi * 0.25f,
        _wantYaw = Mathf.Pi * 0.25f,
        _shake,
        _top;
    private readonly Random _rng = new(11);
    public Camera3D Camera { get; private set; } = null!;

    /// <summary>From here a satellite sees the whole map.</summary>
    public float Orbit => MathF.Max(_map.SizeY, _map.SizeX * 0.58f) * 1.9f;

    /// <summary>Straight down from orbit. Without satellites of our own the picture stays far away.</summary>
    public bool Satellite { get; private set; }
    public float SatelliteFloor = 560;
    private float _satDist = 900,
        _blend;

    /// <summary>The spot the player is looking at.</summary>
    public Vector3 Focus => _ride != null ? _rideAt : _focus;
    public float Distance => _ride != null ? _rideFar : _dist;
    public float Yaw => _yaw;

    public void Setup(GameMap map, V2 start)
    {
        _map = map;
        _top = map.Heights.Max() + 6;
        Camera = new Camera3D
        {
            Fov = 42,
            Near = 1,
            Far = 12000,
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
        if (Riding && (x != 0 || y != 0))
            Leave(true);
        float k = (Satellite ? _satDist * 0.55f : 40 + _wantDist * 0.85f) * 0.9f;
        Vector3 right = new(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw)),
            back = new(MathF.Sin(_yaw), 0, MathF.Cos(_yaw));
        if (Satellite)
        {
            right = Vector3.Right;
            back = Vector3.Back;
        }
        GlideTo((_wantFocus + (right * x + back * y) * k).ToSim(), false);
    }

    /// <summary>Goes to a place on the map and ends a ride.</summary>
    public void JumpTo(V2 p, bool now)
    {
        Leave(false);
        GlideTo(p, now || V2.Distance(p, _focus.ToSim()) > 1600);
    }

    private void GlideTo(V2 p, bool now)
    {
        p = _map.Clamp(p, 6);
        _wantFocus = p.To3(MathF.Max(0, _map.HeightAt(p)));
        if (now)
            _focus = _wantFocus;
    }

    /// <summary>Zooms towards the spot under the mouse.</summary>
    public void Zoom(float steps, Vector3? towards = null)
    {
        if (Riding)
        {
            _rideZoom = Math.Clamp(_rideZoom * MathF.Pow(0.87f, steps), 0.45f, 6);
            return;
        }
        if (Satellite)
        {
            _satDist = Math.Clamp(_satDist * MathF.Pow(0.82f, steps), MathF.Min(_satDist, SatelliteFloor), Orbit);
            if (towards is { } there && steps > 0)
                GlideTo(_wantFocus.Lerp(there, 0.3f).ToSim(), false);
            return;
        }
        float before = _wantDist;
        _wantDist = Math.Clamp(_wantDist * MathF.Pow(0.86f, steps), MinDistance, MaxDistance);
        if (towards is { } t && steps > 0)
            GlideTo(_wantFocus.Lerp(t, 1 - _wantDist / before).ToSim(), false);
    }

    public void Turn(float angle)
    {
        if (Riding)
            _rideTurn += angle;
        else if (!Satellite)
            _wantYaw += angle;
    }

    public void ResetTurn()
    {
        _rideTurn = 0;
        _wantYaw = MathF.Round(_wantYaw / (Mathf.Pi / 4)) * (Mathf.Pi / 4);
    }

    public void SetDistance(float d) => _wantDist = _dist = Math.Clamp(d, 8, MaxDistance * 1.6f);

    public void SetYaw(float yaw) => _wantYaw = _yaw = yaw;

    public void SetSatellite(bool on)
    {
        Leave(false);
        Satellite = on;
        if (on)
            _satDist = 1300;
    }

    /// <summary>Shakes the picture; small and far away explosions shake less.</summary>
    public void Shake(float strength, Vector3 at)
    {
        float d = at.DistanceTo(Camera.GlobalPosition);
        _shake = MathF.Min(2.6f, _shake + strength * Settings.Now.ScreenShake * Math.Clamp(1.25f - d / (300 + 420 * strength), 0, 1));
    }

    // ----- flying along ---------------------------------------------------

    private Func<Ride?>? _ride;
    private Vector3 _rideAt,
        _rideWay = Vector3.Forward;
    private float _rideTurn,
        _rideZoom = 1,
        _rideFar = 60,
        _rideOver;

    /// <summary>Seconds the camera looks at the place where the thing it followed came down.</summary>
    private const float Linger = 3.2f;

    /// <summary>The camera is behind an aircraft at the moment.</summary>
    public bool Riding => _ride != null;

    /// <summary>Where the thing is that the camera flies along with.</summary>
    public Vector3 RideAt => _rideAt;

    /// <summary>Follows something that flies until it is gone or the player goes elsewhere.</summary>
    public void Board(Func<Ride?> ride)
    {
        if (ride() is not { } now)
            return;
        _ride = ride;
        (_rideAt, _rideWay) = (now.At, now.Way.Normalized());
        (_rideTurn, _rideZoom, _rideOver) = (0, 1, 0);
    }

    /// <summary>Ends the ride.</summary>
    /// <param name="here">Stays above the place that was reached instead of returning to where the camera was before.</param>
    public void Leave(bool here)
    {
        if (_ride == null)
            return;
        _ride = null;
        if (here)
            GlideTo(_rideAt.ToSim(), true);
    }

    /// <returns>False when there is nothing left to follow.</returns>
    private bool Follow(float dt)
    {
        if (_ride!() is not { } r)
        {
            // draws back a little and watches what happens there
            if ((_rideOver += dt) > Linger)
                return false;
            Vector3 back = (Camera.GlobalPosition - _rideAt).Normalized();
            if (Camera.GlobalPosition.DistanceTo(_rideAt) < 150)
                Camera.GlobalPosition += (back + Vector3.Up * 0.3f) * dt * 55 * MathF.Exp(-_rideOver * 1.1f);
            Camera.LookAtFromPosition(Camera.GlobalPosition + Jitter() * 0.3f, _rideAt, Vector3.Up);
            return true;
        }
        _rideOver = 0;
        _rideAt = r.At;
        // the camera swings round a little later than the aircraft, so that a turn can be seen
        _rideWay = (_rideWay + (r.Way.Normalized() - _rideWay) * (1 - MathF.Exp(-dt * 2.4f))).Normalized();
        Vector3 flat = new Vector3(_rideWay.X, 0, _rideWay.Z).Normalized();
        if (!flat.IsFinite() || flat.LengthSquared() < 0.5f)
            flat = Vector3.Forward;
        var way = (flat + Vector3.Up * _rideWay.Y * 0.6f).Rotated(Vector3.Up, _rideTurn).Normalized();
        _rideFar = r.Size * 2.7f * _rideZoom;
        Vector3 eye = r.At - way * _rideFar + Vector3.Up * _rideFar * 0.26f;
        eye.Y = MathF.Max(eye.Y, MathF.Max(0, _map.SurfaceAt(_map.Clamp(eye.ToSim(), 0))) + 3);
        Camera.Fov = 52;
        Camera.Near = MathF.Max(0.6f, r.Size * 0.08f);
        Camera.Far = 12000;
        Camera.LookAtFromPosition(eye + Jitter() * 0.3f, r.At + way * r.Size * 0.9f, Vector3.Up);
        return true;
    }

    private Vector3 Jitter() => new Vector3(_rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f, _rng.NextSingle() - 0.5f) * _shake;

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
        if (_ride != null && Follow(dt))
            return;
        Leave(true);
        Place(dt);
    }

    private void Place(float dt)
    {
        // close to the ground the view is flatter and more dramatic
        float t = Math.Clamp((_dist - MinDistance) / (MaxDistance - MinDistance), 0, 1),
            pitch = Mathf.DegToRad(Mathf.Lerp(24, 62, MathF.Pow(t, 0.42f)));
        float s = _blend * _blend * (3 - 2 * _blend);
        float dist = Mathf.Lerp(_dist, _satDist, s),
            yaw = Mathf.LerpAngle(_yaw, 0, s);
        pitch = Mathf.Lerp(pitch, Mathf.Pi / 2 - 0.001f, s);
        var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var pos = _focus + dir * dist;
        if (!Satellite)
            pos.Y = MathF.Max(pos.Y, MathF.Max(0, _map.HeightAt(_map.Clamp(pos.ToSim()))) + 8);
        Camera.Fov = Mathf.Lerp(42, 30, s);
        Camera.Far = 12000;
        Camera.Near = MathF.Max(0.5f, dist * 0.016f);
        Camera.Rotation = new Vector3(-pitch, yaw, 0);
        if (_shake > 0.01f && dt > 0)
        {
            Vector3 j = Jitter();
            pos += j * (0.6f + dist * 0.006f);
            Camera.RotationDegrees += new Vector3(j.Y, 0, j.X) * 0.5f;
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
        float t = MathF.Max(0, (o.Y - _top) / -d.Y);
        for (int i = 0; i < 160; i++)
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
