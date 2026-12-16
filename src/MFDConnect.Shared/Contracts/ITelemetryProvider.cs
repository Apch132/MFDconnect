using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Shared simulator telemetry facade. One instance serves all MFD windows.
/// Implementations must not leak SimConnect SDK types.
/// </summary>
public interface ITelemetryProvider
{
    SimulatorConnectionState ConnectionState { get; }

    TelemetryHealthSnapshot Health { get; }

    /// <summary>Latest published snapshot, or null when none has been published yet.</summary>
    AircraftStateSnapshot? LatestSnapshot { get; }

    IReadOnlyList<TelemetryCapability> Capabilities { get; }

    event EventHandler? ConnectionStateChanged;

    event EventHandler? HealthChanged;

    event EventHandler<AircraftStateSnapshot>? SnapshotUpdated;

    event EventHandler<TelemetryEvent>? TelemetryEventRaised;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
