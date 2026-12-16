using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// In-memory flight trail recorder (011.0). Session-scoped; not persisted to disk.
/// </summary>
public interface IFlightTrailRecorder
{
    FlightTrailOptions Options { get; }

    FlightTrailState State { get; }

    /// <summary>
    /// Attempt to append from a tracking sample.
    /// Returns true when a point was accepted (new point or new segment start).
    /// </summary>
    bool TryObserve(MapTrackingState tracking);

    void SetVisible(bool visible);

    void ToggleVisible();

    void Clear();

    /// <summary>Full session reset (clears segments and revision).</summary>
    void ResetSession();
}
