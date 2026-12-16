using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.Session;

/// <summary>
/// Single authoritative projection of launcher session + shared telemetry for all UI surfaces (008.6F).
/// Immutable; consumers must not reconstruct status from concurrent providers.
/// </summary>
public sealed record RuntimeStateSnapshot(
    long Sequence,
    DateTimeOffset TimestampUtc,
    SessionState SessionState,
    string SessionStatusLabel,
    SimulatorConnectionState ConnectionState,
    string ConnectionStatusLabel,
    TelemetryGlobalStatus TelemetryState,
    string? CurrentStep,
    string? FaultReason,
    string? LastError,
    string LastTransition)
{
    public static RuntimeStateSnapshot Idle { get; } = new(
        Sequence: 0,
        TimestampUtc: DateTimeOffset.MinValue,
        SessionState: SessionState.Idle,
        SessionStatusLabel: "Idle",
        ConnectionState: SimulatorConnectionState.Stopped,
        ConnectionStatusLabel: "SimConnect disconnected",
        TelemetryState: TelemetryGlobalStatus.Stopped,
        CurrentStep: null,
        FaultReason: null,
        LastError: null,
        LastTransition: "—");
}
