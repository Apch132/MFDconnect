using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Deterministic overlay composition (011.0–011.2). Ownship + trail + FPL + waypoints are live; others NOT IMPLEMENTED.
/// </summary>
public interface IMapOverlayComposer
{
    MapOverlayComposition Compose(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc);
}
