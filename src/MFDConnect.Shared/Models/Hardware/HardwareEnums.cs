namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Connection presence for an observed or runtime device.</summary>
public enum HardwareConnectionStatus
{
    Absent = 0,
    Present = 1,
    Connecting = 2,
    Faulted = 3,
}

/// <summary>Runtime lifecycle for a bound hardware device instance.</summary>
public enum HardwareRuntimeState
{
    Disconnected = 0,
    Connecting = 1,
    Ready = 2,
    Faulted = 3,
    Stopping = 4,
    Stopped = 5,
}

/// <summary>How completely capabilities are known relative to the target profile.</summary>
public enum HardwareCapabilityKnowledge
{
    Exact = 0,
    Partial = 1,
    Divergent = 2,
    Incompatible = 3,
}

/// <summary>Frozen normalized axis range for application consumers.</summary>
public enum AxisNormalizedRange
{
    /// <summary>Canonical range: 0.0 → 1.0.</summary>
    ZeroToOne = 0,
}

/// <summary>Logical three-position switch — no invented hardware labels.</summary>
public enum SwitchLogicalPosition
{
    Unknown = 0,
    Position1 = 1,
    Position2 = 2,
    Position3 = 3,
}

/// <summary>
/// Direction of one detent on an incremental encoder (e.g. CarrierAce BRT wheel).
/// Not an analog axis.
/// </summary>
public enum EncoderDirection
{
    CounterClockwise = 0,
    Clockwise = 1,
}

/// <summary>Optional visual group hints — not a HID index map.</summary>
public enum PhysicalButtonGroup
{
    Unknown = 0,
    TopRow = 1,
    BottomRow = 2,
    LeftColumn = 3,
    RightColumn = 4,
    LeftMain = 5,
    RightMain = 6,
    LeftIntermediate = 7,
    RightIntermediate = 8,
}

/// <summary>How a function binding reacts to a physical control.</summary>
public enum FunctionTriggerKind
{
    Press = 0,
    Release = 1,
    Hold = 2,
    Axis = 3,
    SwitchPosition = 4,
    /// <summary>Single detent of an incremental encoder (rising-edge pulse).</summary>
    EncoderStep = 5,
}
