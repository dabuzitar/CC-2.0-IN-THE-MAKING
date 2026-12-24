using System;
using System.Numerics;

namespace Meridian.Sim;

/// <summary>How high the roofs reach in every part of the map, so that nobody flies through a tower.</summary>
public sealed class Skyline
{
    private const int Side = 64;

    /// <summary>Lower houses are no obstacle: everybody flies higher than that anyway.</summary>
    private const float Lowest = 24;

    private readonly World w;
    private readonly int _across,
        _down;
    private readonly float[] _tops;
    private int _next;

    public Skyline(World world)
    {
        w = world;
        (_across, _down) = ((int)(w.Map.SizeX / Side) + 1, (int)(w.Map.SizeY / Side) + 1);
        _tops = new float[_across * _down];
    }

    /// <summary>Looks at the buildings again every few seconds, because they grow and fall.</summary>
    public void Update()
    {
        if (w.Tick < _next)
            return;
        _next = w.Tick + 5 * World.TicksPerSecond;
        Array.Clear(_tops);
        foreach (var e in w.Entities)
        {
            if (!e.Alive || !e.Def.IsBuilding || e.Def.Height < Lowest)
                continue;
            float top = w.Map.SurfaceAt(w.Map.Clamp(e.Pos)) + e.Def.Height,
                r = e.Def.Radius;
            for (int y = Row(e.Pos.Y - r, _down); y <= Row(e.Pos.Y + r, _down); y++)
            for (int x = Row(e.Pos.X - r, _across); x <= Row(e.Pos.X + r, _across); x++)
                _tops[y * _across + x] = MathF.Max(_tops[y * _across + x], top);
        }
    }

    private static int Row(float at, int count) => Math.Clamp((int)(at / Side), 0, count - 1);

    /// <summary>Height above the sea of the highest roof around a spot, 0 = open country.</summary>
    public float At(Vector2 p) => _tops[Row(p.Y, _down) * _across + Row(p.X, _across)];
}
