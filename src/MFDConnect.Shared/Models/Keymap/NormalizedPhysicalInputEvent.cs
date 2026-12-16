using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Hardware event normalized to a stable <see cref="PhysicalInputId"/>.
/// Separates raw HID bus events from Keymap resolution.
/// </summary>
public sealed record NormalizedPhysicalInputEvent(
    string DeviceId,
    PhysicalInputId PhysicalInputId,
    PhysicalInputKind InputKind,
    FunctionTriggerKind Trigger,
    DateTimeOffset TimestampUtc,
    long? SequenceNumber,
    string Source,
    double? AxisRawValue = null,
    double? AxisNormalizedValue = null,
    SwitchLogicalPosition? SwitchPosition = null,
    EncoderDirection? EncoderDirection = null,
    int? RawHidIndex = null);
