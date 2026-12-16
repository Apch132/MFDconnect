namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Lifecycle of the shared simulator connection.
/// Orthogonal to launcher <c>SessionState</c>.
/// </summary>
public enum SimulatorConnectionState
{
    Stopped = 0,
    Starting = 1,
    WaitingForSimulator = 2,
    Connecting = 3,
    Connected = 4,
    Degraded = 5,
    Reconnecting = 6,
    Stopping = 7,
    Faulted = 8,
}

/// <summary>
/// Per-field quality / freshness. Never invent a numeric value when not <see cref="Current"/>.
/// </summary>
public enum TelemetryValueQuality
{
    NeverReceived = 0,
    Current = 1,
    Stale = 2,
    Unavailable = 3,
    Unsupported = 4,
    NotImplemented = 5,
}

/// <summary>Declared capability of a telemetry feature or command surface.</summary>
public enum CompatibilityKind
{
    Supported = 0,
    Partial = 1,
    ReadOnly = 2,
    Unavailable = 3,
    NotImplemented = 4,
}

/// <summary>Honest MSFS presence as observed by the telemetry stack.</summary>
public enum SimulatorPresence
{
    Unknown = 0,
    Waiting = 1,
    Detected = 2,
    Absent = 3,
}

/// <summary>Bounded global health for launcher diagnostics.</summary>
public enum TelemetryGlobalStatus
{
    Stopped = 0,
    Ok = 1,
    Degraded = 2,
    Faulted = 3,
}

/// <summary>Explicit outcome of a simulator command attempt.</summary>
public enum SimulatorCommandOutcome
{
    Accepted = 0,
    Rejected = 1,
    Unsupported = 2,
    Cancelled = 3,
    Failed = 4,
}

/// <summary>Discrete telemetry edges (not coalesced into the periodic snapshot).</summary>
public enum TelemetryEventKind
{
    Other = 0,
    SimulatorPaused = 1,
    SimulatorUnpaused = 2,
    SimulatorStarted = 3,
    SimulatorStopped = 4,
    AircraftLoaded = 5,
    CrashDetected = 6,
}

/// <summary>Kernel category tags for capability / documentation — not a page catalogue.</summary>
public enum TelemetryCategory
{
    SessionIdentity = 0,
    SimulatorTime = 1,
    PositionOrientation = 2,
    Speeds = 3,
    Altitude = 4,
    Environment = 5,
    FlightPhase = 6,
    EnginesGeneric = 7,
    FlightControlsGeneric = 8,
    BasicNavigation = 9,
}

/// <summary>On-ground / airborne when known — never invent.</summary>
public enum AircraftSurfaceState
{
    Unknown = 0,
    OnGround = 1,
    Airborne = 2,
}
