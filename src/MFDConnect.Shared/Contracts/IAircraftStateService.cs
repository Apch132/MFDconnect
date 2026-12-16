using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Shared domain aircraft-state facade for MFD pages.
/// One session singleton; push / latest-wins; does not own SimConnect Start/Stop.
/// Implementations live in Core (007.2+) and must not leak SDK types.
/// </summary>
public interface IAircraftStateService
{
    /// <summary>Latest published domain state, or null when never projected.</summary>
    AircraftState? Current { get; }

    AircraftStateAvailability Availability { get; }

    AircraftDegradationLevel Degradation { get; }

    /// <summary>Mirrored upstream connection state (convenience for chrome).</summary>
    SimulatorConnectionState ConnectionState { get; }

    event EventHandler<AircraftState>? StateChanged;

    event EventHandler? AvailabilityChanged;

    event EventHandler? DegradationChanged;

    /// <summary>Latest-wins fan-out subscription for multi-window consumers.</summary>
    IDisposable Subscribe(Action<AircraftState> consumer);
}
