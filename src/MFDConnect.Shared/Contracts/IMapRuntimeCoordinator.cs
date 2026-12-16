using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session-scoped MAP runtime coordinator (011.0 / 011.1).
/// Owns tracking mode, trail memory, themes, providers, overlays — survives MAP page unload.
/// </summary>
public interface IMapRuntimeCoordinator : IDisposable
{
    MapRuntimeFrame CurrentFrame { get; }

    MapFollowMode FollowMode { get; }

    bool TrailVisible { get; }

    MapThemeDefinition ActiveTheme { get; }

    MapTileProviderDefinition ActiveTileProvider { get; }

    event EventHandler? Changed;

    void SetFollowMode(MapFollowMode mode);

    void ToggleFollowMode();

    void Recenter();

    void SetTrailVisible(bool visible);

    void ToggleTrailVisible();

    void ClearTrail();

    bool TrySetTheme(string themeId);

    bool TrySetTheme(MapThemeKind kind);

    bool TrySetTileProvider(string providerId);

    /// <summary>Adjust camera zoom by <paramref name="delta"/> (clamped to provider max). Preserves overlays / trail.</summary>
    bool TryAdjustZoom(double delta);

    /// <summary>Adjust MapLibre pitch (degrees). Preserves center / zoom / bearing / overlays.</summary>
    bool TryAdjustPitch(double deltaDegrees);

    void ToggleNorthUp();

    /// <summary>Move the center in display-relative directions in FREE only.</summary>
    bool TryPan(double right, double up);

    bool TrySetOverlayVisible(string overlayId, bool visible);

    bool TrySetOverlayEnabled(string overlayId, bool enabled);

    bool TrySetOverlayPriority(string overlayId, int priority);

    bool TrySetOverlayRenderOrder(string overlayId, int renderOrder);

    /// <summary>Force a frame rebuild (e.g. WebView became Ready).</summary>
    MapRuntimeFrame Refresh();
}
