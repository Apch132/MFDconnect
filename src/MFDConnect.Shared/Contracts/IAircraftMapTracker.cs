using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Produces deterministic MAP tracking state from AircraftState (011.0).
/// Pure Core — no WinUI, WebView2, MapLibre, or SimConnect.
/// </summary>
public interface IAircraftMapTracker
{
    MapTrackingOptions Options { get; }

    MapTrackingState Current { get; }

    /// <summary>Observe a published AircraftState (or null) and update <see cref="Current"/>.</summary>
    MapTrackingState Observe(AircraftState? state, DateTimeOffset? nowUtc = null);

    void SetFollowMode(MapFollowMode mode);

    /// <summary>One-shot recenter: requests center on last valid position and switches to Follow.</summary>
    void Recenter();

    /// <summary>Consumes a pending recenter flag (after the frame has been applied).</summary>
    void AcknowledgeRecenter();
}
