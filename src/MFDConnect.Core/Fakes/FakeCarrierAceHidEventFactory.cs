using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Deterministic Fake HID event factory for the 49 CarrierAce V1 physical inputs.
/// Publishes onto <see cref="Contracts.IHardwareInputBus"/> — never opens a real HID device.
/// </summary>
public static class FakeCarrierAceHidEventFactory
{
    public const string DefaultDeviceId = "fake-carrierace-v1";
    public const string Source = "fake-hid-013.2";

    /// <summary>One representative event per catalogue entry (press / axis mid / switch pos2 / encoder CW).</summary>
    public static IReadOnlyList<HardwareInputEvent> CreateCatalogueSmokeEvents(
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null)
    {
        var ts = timestampUtc ?? DateTimeOffset.UnixEpoch;
        long sequence = 0;
        var list = new List<HardwareInputEvent>(CarrierAcePhysicalInputCatalog.Create().Count);

        foreach (var descriptor in CarrierAcePhysicalInputCatalog.Create())
        {
            sequence++;
            list.Add(CreateRepresentativeEvent(descriptor, deviceId, ts, sequence));
        }

        return list;
    }

    public static ButtonPressedEvent Press(
        PhysicalInputId physicalInputId,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 1) =>
        new(
            DeviceId: deviceId,
            ControlId: physicalInputId.Value,
            TimestampUtc: timestampUtc ?? DateTimeOffset.UtcNow,
            SequenceNumber: sequenceNumber,
            Source: Source,
            RawHidIndex: null);

    public static ButtonPressedEvent Press(
        CarrierAceButton button,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 1) =>
        Press(new PhysicalInputId(CarrierAceControlIds.Button(button)), deviceId, timestampUtc, sequenceNumber);

    public static ButtonReleasedEvent Release(
        PhysicalInputId physicalInputId,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 2) =>
        new(
            DeviceId: deviceId,
            ControlId: physicalInputId.Value,
            TimestampUtc: timestampUtc ?? DateTimeOffset.UtcNow,
            SequenceNumber: sequenceNumber,
            Source: Source,
            RawHidIndex: null);

    public static AxisChangedEvent Axis(
        double rawValue,
        double normalizedValue,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 1) =>
        new(
            DeviceId: deviceId,
            ControlId: CarrierAceControlIds.UnknownSliderField,
            TimestampUtc: timestampUtc ?? DateTimeOffset.UtcNow,
            SequenceNumber: sequenceNumber,
            Source: Source,
            RawValue: rawValue,
            NormalizedValue: normalizedValue);

    public static SwitchPositionChangedEvent Switch(
        SwitchLogicalPosition position,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 1) =>
        new(
            DeviceId: deviceId,
            ControlId: CarrierAceControlIds.SideSwitch,
            TimestampUtc: timestampUtc ?? DateTimeOffset.UtcNow,
            SequenceNumber: sequenceNumber,
            Source: Source,
            Position: position,
            RawRepresentation: position.ToString());

    public static EncoderSteppedEvent Encoder(
        EncoderDirection direction,
        string deviceId = DefaultDeviceId,
        DateTimeOffset? timestampUtc = null,
        long? sequenceNumber = 1)
    {
        var controlId = direction == EncoderDirection.Clockwise
            ? CarrierAceControlIds.BrightnessEncoderCw
            : CarrierAceControlIds.BrightnessEncoderCcw;

        return new EncoderSteppedEvent(
            DeviceId: deviceId,
            ControlId: controlId,
            TimestampUtc: timestampUtc ?? DateTimeOffset.UtcNow,
            SequenceNumber: sequenceNumber,
            Source: Source,
            Direction: direction,
            RawHidIndex: null);
    }

    private static HardwareInputEvent CreateRepresentativeEvent(
        PhysicalInputDescriptor descriptor,
        string deviceId,
        DateTimeOffset timestampUtc,
        long sequence) =>
        descriptor.Kind switch
        {
            PhysicalInputKind.Axis => Axis(
                rawValue: 32768,
                normalizedValue: 0.5,
                deviceId,
                timestampUtc,
                sequence),

            PhysicalInputKind.Switch3Position => Switch(
                SwitchLogicalPosition.Position2,
                deviceId,
                timestampUtc,
                sequence),

            _ when descriptor.Id.Value is CarrierAceControlIds.BrightnessEncoderCw =>
                Encoder(EncoderDirection.Clockwise, deviceId, timestampUtc, sequence),

            _ when descriptor.Id.Value is CarrierAceControlIds.BrightnessEncoderCcw =>
                Encoder(EncoderDirection.CounterClockwise, deviceId, timestampUtc, sequence),

            _ => Press(descriptor.Id, deviceId, timestampUtc, sequence),
        };
}
