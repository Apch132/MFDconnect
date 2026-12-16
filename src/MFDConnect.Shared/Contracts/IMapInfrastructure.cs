using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Tile provider abstraction (011.1). Implementations never depend on MapLibre types.
/// </summary>
public interface IMapTileProvider
{
    string ProviderId { get; }

    MapTileProviderDefinition Definition { get; }
}

/// <summary>
/// Catalogue / selection of tile providers. Changing provider must not rebuild overlays.
/// </summary>
public interface IMapTileProviderCatalog
{
    IReadOnlyList<MapTileProviderDefinition> Providers { get; }

    MapTileProviderDefinition Active { get; }

    long Revision { get; }

    event EventHandler? Changed;

    bool TrySetProvider(string providerId);

    bool TryGetProvider(string providerId, out MapTileProviderDefinition definition);
}

/// <summary>
/// Theme manager — independent of the map engine and tile provider (011.1).
/// Theme changes must not rebuild the MAP host.
/// </summary>
public interface IMapThemeManager
{
    IReadOnlyList<MapThemeDefinition> Themes { get; }

    MapThemeDefinition Active { get; }

    long Revision { get; }

    event EventHandler? Changed;

    bool TrySetTheme(string themeId);

    bool TrySetTheme(MapThemeKind kind);

    bool TryGetTheme(string themeId, out MapThemeDefinition definition);
}

/// <summary>
/// Overlay provider — produces descriptor / render data only. Never touches MapLibre.
/// </summary>
public interface IMapOverlayProvider
{
    string OverlayId { get; }

    string Name { get; }

    MapOverlayKind Kind { get; }

    int DefaultRenderOrder { get; }

    int DefaultPriority { get; }

    MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority);

    /// <summary>Optional neutral geometry payload for the host (null when using dedicated bridge channels).</summary>
    MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible);
}

/// <summary>
/// Central overlay manager: register, enable, visibility, order, priority, revision, composition (011.1).
/// </summary>
public interface IMapOverlayManager
{
    IReadOnlyList<MapOverlayRegistration> Registrations { get; }

    long Revision { get; }

    event EventHandler? Changed;

    void Register(IMapOverlayProvider provider);

    bool TrySetEnabled(string overlayId, bool enabled);

    bool TrySetVisible(string overlayId, bool visible);

    bool TrySetRenderOrder(string overlayId, int renderOrder);

    bool TrySetPriority(string overlayId, int priority);

    bool TryGetRegistration(string overlayId, out MapOverlayRegistration registration);

    MapOverlayComposition Compose(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc);

    MapOverlayRenderBatch ComposeRenderBatch(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc);
}
