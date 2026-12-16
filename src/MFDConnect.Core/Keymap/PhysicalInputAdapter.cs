using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Maps HID <see cref="HardwareInputEvent.ControlId"/> values onto the CarrierAce V1
/// physical catalogue. Never uses HID enumeration order or UI labels as identity.
/// </summary>
public sealed class PhysicalInputAdapter : IPhysicalInputAdapter
{
    public bool TryNormalize(HardwareInputEvent inputEvent, out NormalizedPhysicalInputEvent normalized)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);
        normalized = null!;

        if (string.IsNullOrWhiteSpace(inputEvent.ControlId))
        {
            return false;
        }

        var physicalId = new PhysicalInputId(inputEvent.ControlId);
        if (!CarrierAcePhysicalInputCatalog.TryGet(physicalId, out var descriptor))
        {
            return false;
        }

        normalized = inputEvent switch
        {
            ButtonPressedEvent press => new NormalizedPhysicalInputEvent(
                DeviceId: press.DeviceId,
                PhysicalInputId: physicalId,
                InputKind: descriptor.Kind,
                Trigger: FunctionTriggerKind.Press,
                TimestampUtc: press.TimestampUtc,
                SequenceNumber: press.SequenceNumber,
                Source: press.Source,
                RawHidIndex: press.RawHidIndex),

            ButtonReleasedEvent release => new NormalizedPhysicalInputEvent(
                DeviceId: release.DeviceId,
                PhysicalInputId: physicalId,
                InputKind: descriptor.Kind,
                Trigger: FunctionTriggerKind.Release,
                TimestampUtc: release.TimestampUtc,
                SequenceNumber: release.SequenceNumber,
                Source: release.Source,
                RawHidIndex: release.RawHidIndex),

            AxisChangedEvent axis => new NormalizedPhysicalInputEvent(
                DeviceId: axis.DeviceId,
                PhysicalInputId: physicalId,
                InputKind: PhysicalInputKind.Axis,
                Trigger: FunctionTriggerKind.Axis,
                TimestampUtc: axis.TimestampUtc,
                SequenceNumber: axis.SequenceNumber,
                Source: axis.Source,
                AxisRawValue: axis.RawValue,
                AxisNormalizedValue: axis.NormalizedValue),

            SwitchPositionChangedEvent sw => new NormalizedPhysicalInputEvent(
                DeviceId: sw.DeviceId,
                PhysicalInputId: physicalId,
                InputKind: PhysicalInputKind.Switch3Position,
                Trigger: FunctionTriggerKind.SwitchPosition,
                TimestampUtc: sw.TimestampUtc,
                SequenceNumber: sw.SequenceNumber,
                Source: sw.Source,
                SwitchPosition: sw.Position),

            EncoderSteppedEvent enc => new NormalizedPhysicalInputEvent(
                DeviceId: enc.DeviceId,
                PhysicalInputId: physicalId,
                InputKind: descriptor.Kind,
                Trigger: FunctionTriggerKind.EncoderStep,
                TimestampUtc: enc.TimestampUtc,
                SequenceNumber: enc.SequenceNumber,
                Source: enc.Source,
                EncoderDirection: enc.Direction,
                RawHidIndex: enc.RawHidIndex),

            _ => null!,
        };

        return normalized is not null;
    }
}
