namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Typed hardware input / lifecycle event (transition, not snapshot).</summary>
public abstract record HardwareInputEvent(
    string DeviceId,
    string? ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source);

public sealed record ButtonPressedEvent(
    string DeviceId,
    string ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    int? RawHidIndex) : HardwareInputEvent(DeviceId, ControlId, TimestampUtc, SequenceNumber, Source);

public sealed record ButtonReleasedEvent(
    string DeviceId,
    string ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    int? RawHidIndex) : HardwareInputEvent(DeviceId, ControlId, TimestampUtc, SequenceNumber, Source);

public sealed record AxisChangedEvent(
    string DeviceId,
    string ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    double RawValue,
    double NormalizedValue) : HardwareInputEvent(DeviceId, ControlId, TimestampUtc, SequenceNumber, Source);

public sealed record SwitchPositionChangedEvent(
    string DeviceId,
    string ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    SwitchLogicalPosition Position,
    string? RawRepresentation) : HardwareInputEvent(DeviceId, ControlId, TimestampUtc, SequenceNumber, Source);

/// <summary>
/// One detent of an incremental encoder. Emitted on the rising edge only —
/// the physical pulse returning to idle must not produce a second event.
/// </summary>
public sealed record EncoderSteppedEvent(
    string DeviceId,
    string ControlId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    EncoderDirection Direction,
    int? RawHidIndex) : HardwareInputEvent(DeviceId, ControlId, TimestampUtc, SequenceNumber, Source);

public sealed record DeviceConnectedEvent(
    string DeviceId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source) : HardwareInputEvent(DeviceId, ControlId: null, TimestampUtc, SequenceNumber, Source);

public sealed record DeviceDisconnectedEvent(
    string DeviceId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source) : HardwareInputEvent(DeviceId, ControlId: null, TimestampUtc, SequenceNumber, Source);

public sealed record DeviceFaultedEvent(
    string DeviceId,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    string Error) : HardwareInputEvent(DeviceId, ControlId: null, TimestampUtc, SequenceNumber, Source);
