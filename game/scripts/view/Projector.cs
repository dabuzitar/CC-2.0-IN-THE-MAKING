using System;
using Godot;

namespace Meridian.View;

/// <summary>Turns places in the world into places on the screen, fast enough for hundreds of units per frame.</summary>
public readonly struct Projector
{
    private readonly Transform3D _view;
    private readonly float _sx,
        _sy,
        _near;
    private readonly Vector2 _half;

    public Projector(Camera3D cam)
    {
        _view = cam.GlobalTransform.AffineInverse();
        _half = cam.GetViewport().GetVisibleRect().Size / 2;
        _sy = _half.Y / MathF.Tan(Mathf.DegToRad(cam.Fov) / 2);
        _sx = _sy;
        _near = cam.Near;
    }

    public bool To(Vector3 p, out Vector2 screen) => To(p, out screen, out _);

    /// <param name="scale">Pixels per metre at that distance.</param>
    public bool To(Vector3 p, out Vector2 screen, out float scale)
    {
        Vector3 v = _view * p;
        if (v.Z > -_near)
        {
            screen = default;
            scale = 0;
            return false;
        }
        scale = _sy / -v.Z;
        screen = new Vector2(_half.X + v.X * _sx / -v.Z, _half.Y - v.Y * _sy / -v.Z);
        return true;
    }

    public bool OnScreen(Vector2 s, float margin = 0) => s.X > -margin && s.Y > -margin && s.X < _half.X * 2 + margin && s.Y < _half.Y * 2 + margin;
}
