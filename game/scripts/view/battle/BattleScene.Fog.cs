using System;
using System.Collections.Generic;
using Godot;
using Meridian.App;
using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.View;

/// <summary>What the player can see: the dark cloth over unknown land.</summary>
public partial class BattleScene
{
    // ----- fog of war -----------------------------------------------------------------

    private int _fogRow;
    private bool[] _fogMoving = [];

    /// <summary>Brings the wanted brightness up to date, a part of the map in every picture, so that large maps stay fluent.</summary>
    private void RefreshFog(bool now)
    {
        var fog = Player.Fog;
        int w = World.Map.W,
            h = World.Map.H;
        if (_fogMoving.Length != h)
            _fogMoving = new bool[h];
        for (int k = now ? h : h / 10 + 1; k > 0; k--)
        {
            int y = _fogRow = (_fogRow + 1) % h,
                up = Math.Max(0, y - 1) * w,
                here = y * w,
                down = Math.Min(h - 1, y + 1) * w;
            bool moving = false;
            // a soft edge instead of square cells: every cell also counts its eight neighbours
            int before = SeeAll ? 6 : fog[up] + fog[here] + fog[down],
                middle = before;
            for (int x = 0; x < w; x++)
            {
                int n = Math.Min(w - 1, x + 1),
                    after = SeeAll ? 6 : fog[up + n] + fog[here + n] + fog[down + n];
                byte want = (byte)((before + middle + after) * 127 / 9);
                _fogWant[here + x] = want;
                moving |= want != _fogNow[here + x];
                before = middle;
                middle = after;
            }
            _fogMoving[y] |= moving;
        }
        if (now)
        {
            Array.Copy(_fogWant, _fogNow, _fogNow.Length);
            _fogImage.SetData(w, h, false, Image.Format.R8, _fogNow);
            _fogTex.Update(_fogImage);
        }
    }

    private void BlendFog(float dt)
    {
        int step = Math.Max(1, (int)(dt * 420)),
            w = World.Map.W;
        bool changed = false;
        for (int y = 0; y < _fogMoving.Length; y++)
        {
            if (!_fogMoving[y])
                continue;
            bool rest = false;
            for (int i = y * w; i < (y + 1) * w; i++)
            {
                int d = _fogWant[i] - _fogNow[i];
                if (d == 0)
                    continue;
                _fogNow[i] = (byte)(_fogNow[i] + Math.Clamp(d, -step, step));
                rest |= _fogNow[i] != _fogWant[i];
            }
            _fogMoving[y] = rest;
            changed = true;
        }
        if (!changed)
            return;
        _fogImage.SetData(World.Map.W, World.Map.H, false, Image.Format.R8, _fogNow);
        _fogTex.Update(_fogImage);
    }

    public void SetSeeAll(bool on)
    {
        SeeAll = on;
        RefreshFog(true);
    }
}
