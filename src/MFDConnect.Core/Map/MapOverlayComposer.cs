using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// Deterministic overlay composition facade (011.0 / 011.1).
/// Delegates to <see cref="MapOverlayManager"/> — overlays never touch MapLibre.
/// </summary>
public sealed class MapOverlayComposer : IMapOverlayComposer
{
    public const string OwnshipOverlayId = MapOverlayIds.Ownship;
    public const string TrailOverlayId = MapOverlayIds.Trail;

    private readonly MapOverlayManager _manager;

    public MapOverlayComposer()
        : this(new MapOverlayManager())
    {
    }

    public MapOverlayComposer(MapOverlayManager manager)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
    }

    public MapOverlayManager Manager => _manager;

    public MapOverlayComposition Compose(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc) =>
        _manager.Compose(tracking, trail, nowUtc);
}
