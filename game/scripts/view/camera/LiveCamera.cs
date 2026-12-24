using System;
using Godot;

namespace Meridian.View;

/// <summary>Where the camera of a live picture should look at this moment.</summary>
/// <param name="At">The missile, or the target.</param>
/// <param name="Way">Direction of flight.</param>
/// <param name="Target">0 = close to the missile, 1 = wide view of the target.</param>
/// <param name="Chase">Flies right behind an aircraft instead of looking down on it.</param>
/// <param name="Stand">The camera stands still at this place and only turns.</param>
public readonly record struct Framing(Vector3 At, Vector3 Way, float Target, bool Chase = false, Vector3? Stand = null);

/// <summary>One thing worth a live picture. The reporter fills it in.</summary>
public sealed class Report
{
    /// <summary>The same missile or target is only shown once.</summary>
    public long Key;
    public string Title = "",
        Detail = "";

    /// <summary>A more important report takes over the picture.</summary>
    public int Weight;

    /// <summary>The current scene, or null once the missile or aircraft is gone.</summary>
    public Func<Framing?> Where = () => null;
    public Func<string>? Status;

    /// <summary>What the main camera can fly along with when the picture is clicked.</summary>
    public Func<Ride?>? Ride;

    /// <summary>Metres between camera and missile, and between camera and target.</summary>
    public float Close = 62,
        Wide = 90;

    /// <summary>Seconds the picture stays after the end.</summary>
    public float Stay = 4.5f;
}

/// <summary>A second camera with a small picture of its own. It films the same world as the main view, so all it shows is really happening.</summary>
public partial class LiveCamera : SubViewport
{
    private Vector3 _offset,
        _way = Vector3.Right;
    private float _over;
    private bool _chase;
    private Vector3? _stand;
    private int _frame;
    private Camera3D _camera = null!;
    private BattleScene _s = null!;

    public Report? Report { get; private set; }

    /// <summary>The spot in the middle of the picture.</summary>
    public Vector3 At { get; private set; }
    public bool Ended => _over > 0;

    public void Setup(BattleScene scene)
    {
        _s = scene;
        Name = "LiveCamera";
        GuiDisableInput = true;
        Msaa3D = scene.Quality.Msaa == Msaa.Disabled ? Msaa.Disabled : Msaa.Msaa2X;
        RenderTargetUpdateMode = UpdateMode.Disabled;
        AddChild(
            _camera = new Camera3D
            {
                Fov = 42,
                Near = 1,
                Far = 12000,
            }
        );
    }

    public void Begin(Report report)
    {
        if (report.Where() is not { } scene)
            return;
        Report = report;
        _over = 0;
        _way = Flat(scene.Way) ?? _way;
        _chase = scene.Chase;
        _stand = scene.Stand;
        _offset = Offset(scene.Target);
        At = scene.At;
        _s.SecondCamera = _camera;
        Place();
    }

    public void Stop()
    {
        Report = null;
        _s.SecondCamera = null;
        RenderTargetUpdateMode = UpdateMode.Disabled;
    }

    /// <returns>False when the report is over.</returns>
    public bool Film(float dt)
    {
        if (Report is not { } r)
            return false;
        if (_over == 0 && r.Where() is { } scene)
        {
            At = scene.At;
            if (Flat(scene.Way) is { } way)
                _way = (_way + (way - _way) * MathF.Min(1, dt * 2)).Normalized();
            // from the aircraft to the target is a cut, everything else a smooth move
            bool cut = _chase && !scene.Chase;
            _chase = scene.Chase;
            _offset = cut ? Offset(scene.Target) : _offset + (Offset(scene.Target) - _offset) * MathF.Min(1, dt * 3.5f);
        }
        else
            _over += MathF.Max(dt, 0.0001f);
        Place();
        // medium computers draw every second picture only
        if (_s.Quality.Level >= 4)
            RenderTargetUpdateMode = UpdateMode.Always;
        else if (_frame++ % 2 == 0)
            RenderTargetUpdateMode = UpdateMode.Once;
        return _over < r.Stay;
    }

    private static Vector3? Flat(Vector3 way) => new Vector3(way.X, 0, way.Z) is var v && v.LengthSquared() > 0.02f ? v.Normalized() : null;

    /// <summary>From behind, from the side and from above, so that the ground is always the background.</summary>
    private Vector3 Offset(float target) =>
        _chase
            ? (_way * -0.93f + _way.Cross(Vector3.Up) * 0.12f + Vector3.Up * 0.34f) * Report!.Close
            : (_way * -0.55f + _way.Cross(Vector3.Up) * 0.55f + Vector3.Up * 0.95f).Normalized() * Mathf.Lerp(Report!.Close, Report.Wide, target);

    private void Place()
    {
        if (_stand is { } stand)
        {
            // like a reporter with a long lens: the further away it gets, the closer the picture
            float far = MathF.Max(1, stand.DistanceTo(At));
            _camera.Fov = Math.Clamp(Mathf.RadToDeg(2 * MathF.Atan(38 / far)), 7, 46);
            _camera.LookAtFromPosition(stand, At, Vector3.Up);
            return;
        }
        _camera.Fov = 42;
        Vector3 eye = At + _offset;
        eye.Y = MathF.Max(eye.Y, _s.World.Map.SurfaceAt(_s.World.Map.Clamp(eye.ToSim(), 0)) + (_chase ? 4 : 12));
        _camera.LookAtFromPosition(eye, _chase ? At + _way * Report!.Close * 0.6f : At, Vector3.Up);
    }
}
