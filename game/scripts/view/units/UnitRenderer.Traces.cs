using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>Smoke, dust, lamps, flags and fires on units and buildings.</summary>
public sealed partial class UnitRenderer
{
    // ----- smoke, dust, engines ---------------------------------------------------------

    /// <param name="off">switched off by an electronic attack</param>
    /// <param name="unlit">no electricity for lamps</param>
    private void Emit(Entity e, Look l, float dt, float moved, bool off, bool unlit)
    {
        var fx = _s.Fx;
        var def = e.Def;
        float night = _s.Night;
        bool flying = e.IsAirborne;
        float health = e.HealthShare;
        // engines and lamps
        foreach (var m in l.Model.Marks)
        {
            Vector3 at() => (m.Part >= 0 ? l.Global[m.Part] : l.Root) * m.Pos;
            switch (m.Name)
            {
                case "wake" when moved > 1.5f && _rng.NextSingle() < dt * 11:
                    fx.Puff(at() with { Y = 0.15f }, new Vector3(0, 0.1f, 0), 1.6f + def.Radius * 0.18f, 3.2f, 2.6f, new Color(0.88f, 0.94f, 0.96f), 0.30f);
                    break;
                case "smoke" when def.IsBuilding && !off && e.Site == null && _rng.NextSingle() < dt * 2.4f:
                    fx.Puff(at(), new Vector3(0.9f, 1.9f, 0.4f), 1.1f, 3.4f, 4.2f, new Color(0.62f, 0.62f, 0.63f), 0.30f, 0.1f);
                    break;
                // white clouds over cooling towers, only while the station runs
                case "steam" when def.IsBuilding && !off && e.Site == null && health > 0.3f && _rng.NextSingle() < dt * 3.2f:
                    fx.Puff(
                        at() + new Vector3(_rng.NextSingle() - 0.5f, 0, _rng.NextSingle() - 0.5f) * 2.4f,
                        new Vector3(1.3f, 3.1f, 0.5f),
                        4.6f,
                        7.5f,
                        6.5f,
                        new Color(0.93f, 0.94f, 0.95f),
                        0.42f,
                        0.05f
                    );
                    break;
                // burning gas at an oil field
                case "flare" when def.IsBuilding && e.Site == null:
                    fx.Flame(at() + Vector3.Up * 0.5f, 0.62f, l.Seed, 1);
                    break;
                case "flag" when def.IsBuilding && e.Site == null && OwnerOf(e) is var holder && holder != _w.NeutralId:
                    _s.FlagAt(e.Id, holder, at(), def.Role is Role.Headquarters or Role.Monument ? 3.2f : 2.2f);
                    break;
                case "light" when night > 0.4f && !unlit:
                    fx.Now(at(), 1.5f, new Color(1, 0.88f, 0.62f, 0.55f * night), 1.7f);
                    break;
                case "beacon" when night > 0.2f && !unlit && ((float)_s.Clock * 0.8f + l.Seed) % 1 < 0.5f:
                    fx.Now(at(), 1.6f, new Color(1, 0.16f, 0.1f, 0.8f), 2.4f);
                    break;
            }
        }
        if (_w.Tick < e.BurningUntil)
            Blaze(l, dt);
        // a damaged machine smokes, a dying one burns
        if (e.Flight != null && flying)
        {
            Smoulder(l, health);
            return;
        }
        if (health < 0.5f && e.Site == null && (l.Smoke -= dt) <= 0)
        {
            l.Smoke = 0.08f + health * 0.3f;
            float spread = def.IsBuilding ? def.Radius * 0.6f : def.Radius * 0.25f;
            Vector3 p =
                l.Root.Origin
                + new Vector3((_rng.NextSingle() - 0.5f) * 2 * spread, def.Height * (def.IsBuilding ? 0.75f : 0.8f), (_rng.NextSingle() - 0.5f) * 2 * spread);
            fx.Puff(
                p + Vector3.Up * def.Radius * 0.1f,
                new Vector3(0.7f, 2.9f, 0.35f),
                1.3f + def.Radius * 0.2f,
                3.1f,
                3.8f,
                new Color(0.22f, 0.21f, 0.20f),
                0.55f,
                0.18f
            );
        }
        if (health < 0.36f && e.Site == null)
        {
            // fires break out one after the other and grow while the damage gets worse
            int fires = def.IsBuilding ? 5 : 2;
            for (int i = 0; i < fires; i++)
            {
                float a = (l.Seed + i * 0.618f) * Mathf.Tau,
                    r = def.Radius * (def.IsBuilding ? 0.15f + 0.42f * ((l.Seed * 7 + i * 0.37f) % 1) : 0.12f * i);
                fx.Flame(
                    l.Root * new Vector3(MathF.Cos(a) * r, def.Height * (def.IsBuilding ? 0.62f : 0.6f), MathF.Sin(a) * r),
                    0.8f + def.Radius * 0.13f,
                    l.Seed + i * 0.29f,
                    Math.Clamp((0.36f - health) * 9 - i * 0.5f, 0, 1)
                );
            }
        }
        if (def.Kind != EntityKind.Vehicle || moved < 2)
            return;
        // dust behind wheels and tracks
        if ((l.Dust -= dt) <= 0)
        {
            l.Dust = 0.16f;
            var kind = _w.Map.Kind[_w.Map.IndexOf(e.Pos)];
            bool paved = kind is Ground.Road or Ground.Urban or Ground.Bridge;
            if (_s.DustAmount > 0 && !paved)
                fx.Puff(
                    l.Root.Origin - l.Root.Basis.X * def.Radius * 0.8f + Vector3.Up * 0.4f,
                    new Vector3(0, 0.7f, 0),
                    1.2f,
                    2.8f,
                    1.5f,
                    _s.DustColor,
                    0.26f * _s.DustAmount * MathF.Min(1, moved / 9)
                );
            if (def.Move == MoveClass.Tracked)
            {
                V2 side = new(-e.Forward.Y, e.Forward.X);
                // one mark for every metre since the last time
                float gone = V2.Distance(l.TrackFrom, e.Pos);
                for (float t = 0; !paved && gone < 12 && t < gone; t++)
                {
                    V2 p = V2.Lerp(l.TrackFrom, e.Pos, t / gone);
                    _s.Terrain.Track(p + side * 1.4f);
                    _s.Terrain.Track(p - side * 1.4f);
                }
                l.TrackFrom = e.Pos;
                _s.Scenery.Knock(e.Pos, def.Radius * 0.75f, e.Forward);
            }
            else if (def.Radius > 2.8f)
                _s.Scenery.Knock(e.Pos, def.Radius * 0.6f, e.Forward);
        }
    }

    /// <summary>A damaged aircraft draws a trail of smoke, a badly damaged one burns.</summary>
    private void Smoulder(Look l, float health)
    {
        if (health >= 0.55f)
        {
            l.Smoulder = null;
            return;
        }
        Vector3 p = l.Root * new Vector3(-0.22f * l.Model.Bounds.Size.X, 0, 0);
        l.Smoulder ??= _s.Fx.Ribbons.Start(1.7f, 4.5f, new Color(0.13f, 0.12f, 0.12f), 0.8f);
        _s.Fx.Ribbons.Extend(l.Smoulder, p, 8);
        if (health < 0.3f)
            _s.Fx.Flame(p, 1.5f, l.Seed);
    }

    /// <summary>A burning oil well: a roaring column of fire and a black cloud that drifts far away.</summary>
    private void Blaze(Look l, float dt)
    {
        var fx = _s.Fx;
        Vector3 p = l.Root.Origin + Vector3.Up * 1.2f;
        l.Smoke -= dt;
        for (int i = 0; i < 4; i++)
            fx.Flame(p + Vector3.Up * (i * 2.6f), 3.2f + i * 0.9f, l.Seed + i * 0.23f, 1 - i * 0.12f);
        fx.Now(p + Vector3.Up * 4, 9, new Color(1, 0.55f, 0.2f, 0.35f), 2.2f);
        if (l.Smoke > 0)
            return;
        l.Smoke = 0.14f;
        fx.Puff(
            p + Vector3.Up * 10,
            new Vector3(1.8f + _rng.NextSingle(), 7 + _rng.NextSingle() * 3, 0.9f),
            4.2f,
            4.2f,
            9,
            new Color(0.045f, 0.04f, 0.038f),
            0.85f,
            0.12f
        );
    }
}
