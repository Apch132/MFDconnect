using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Bounded telemetry health for launcher diagnostics.
/// Must not carry SDK handles, native objects, or unbounded logs.
/// </summary>
public sealed record TelemetryHealthSnapshot(
    SimulatorConnectionState ConnectionState,
    string ConnectionStateLabel,
    SimulatorPresence MsfsPresence,
    DateTimeOffset? LastConnectedUtc,
    DateTimeOffset? LastDataReceivedUtc,
    TimeSpan? LatestSnapshotAge,
    double? EffectivePublishHz,
    int ReconnectCount,
    string? LastError,
    int CapabilityCount,
    TelemetryGlobalStatus GlobalStatus,
    IReadOnlyList<string> DegradedReasons,
    int RetryAttempt = 0,
    TimeSpan? CurrentBackoff = null,
    DateTimeOffset? NextRetryUtc = null,
    DateTimeOffset? DegradedSinceUtc = null,
    TimeSpan? DegradedDuration = null,
    DateTimeOffset? LastTransitionUtc = null,
    string? LastTransitionLabel = null,
    /// <summary>Sticky fault reason — never empty while <see cref="GlobalStatus"/> is Faulted.</summary>
    string? FaultReason = null,
    /// <summary>Bounded recent connection transitions (newest last).</summary>
    IReadOnlyList<string>? TransitionJournal = null,
    /// <summary>Current startup / resilience step label for diagnostics.</summary>
    string? CurrentStep = null,
    /// <summary>Last detected engine count from SimConnect (null if never received).</summary>
    int? DetectedEngineCount = null,
    /// <summary>UTC of last engine sample that carried at least one engine channel.</summary>
    DateTimeOffset? LastEngineDataUtc = null,
    /// <summary>Active engine definition / group label (e.g. engine-kernel:piston).</summary>
    string? EngineGroupLabel = null,
    /// <summary>Last engine SimVar fault with business name (timeouts included).</summary>
    string? LastEngineSimVarFault = null,
    /// <summary>Multi-cadence catalogue collection metrics (009.5).</summary>
    SimConnectCollectionMetrics? CollectionMetrics = null,
    /// <summary>TEMPORARY (016.7.1A) — ValueBag / residual triage probe.</summary>
    TelemetryBagProbeSnapshot? BagProbe = null,
    long? NativeMessageCount = null,
    long? RealtimePushCount = null,
    bool SimulatorPaused = false)
{
    public static TelemetryHealthSnapshot Stopped() =>
        new(
            ConnectionState: SimulatorConnectionState.Stopped,
            ConnectionStateLabel: "Stopped",
            MsfsPresence: SimulatorPresence.Unknown,
            LastConnectedUtc: null,
            LastDataReceivedUtc: null,
            LatestSnapshotAge: null,
            EffectivePublishHz: null,
            ReconnectCount: 0,
            LastError: null,
            CapabilityCount: 0,
            GlobalStatus: TelemetryGlobalStatus.Stopped,
            DegradedReasons: [],
            RetryAttempt: 0,
            CurrentBackoff: null,
            NextRetryUtc: null,
            DegradedSinceUtc: null,
            DegradedDuration: null,
            LastTransitionUtc: null,
            LastTransitionLabel: null,
            FaultReason: null,
            TransitionJournal: [],
            CurrentStep: null,
            DetectedEngineCount: null,
            LastEngineDataUtc: null,
            EngineGroupLabel: null,
            LastEngineSimVarFault: null,
            CollectionMetrics: null,
            BagProbe: null);
}
