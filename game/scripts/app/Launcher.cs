using System;
using Godot;

namespace Meridian.App;

/// <summary>Applies graphics settings to the window and to the engine.</summary>
public static class Launcher
{
    /// <summary>Settings that belong to a picture area, such as edge smoothing and render scale.</summary>
    public static void Apply(Quality q, Viewport view)
    {
        view.Scaling3DScale = q.RenderScale;
        view.Msaa3D = q.Msaa;
        view.ScreenSpaceAA = q.Smooth ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        view.PositionalShadowAtlasSize = 0;
        view.MeshLodThreshold = q.Level >= 4 ? 1 : 2;
        view.UseDebanding = q.Level >= 3;
        if (q.ShadowSize > 0) RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowSize, q.Level < 4);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(q.Level switch { <= 2 => RenderingServer.ShadowQuality.Hard, 3 => RenderingServer.ShadowQuality.SoftLow, 4 => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftHigh });
    }
}
