using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Pure diff of successive <see cref="CarrierAceState"/> snapshots into hardware input events.
/// BRT encoder (HID49/50) emits <see cref="EncoderSteppedEvent"/> on rising edges only.
/// Unknown slider field emits <see cref="AxisChangedEvent"/> when movement exceeds jitter.
/// </summary>
public sealed class CarrierAceStateDiffer : ICarrierAceStateDiffer
{
    public const string DefaultSource = "carrierace";

    /// <summary>Ignore slider noise below ~1.5 LSB of the 16-bit HID field.</summary>
    public const double SliderJitterEpsilon = 1.5 / 65535.0;

    /// <summary>
    /// Compares <paramref name="previous"/> to <paramref name="current"/> and returns transition events.
    /// When <paramref name="previous"/> is null, returns an empty list (baseline only — no synthetic flood).
    /// </summary>
    public IReadOnlyList<HardwareInputEvent> Diff(
        string deviceId,
        CarrierAceState? previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber = null,
        string source = DefaultSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        if (previous is null)
        {
            return Array.Empty<HardwareInputEvent>();
        }

        var events = new List<HardwareInputEvent>();

        DiffButtons(deviceId, previous, current, timestampUtc, sequenceNumber, source, events);
        DiffSideSwitch(deviceId, previous, current, timestampUtc, sequenceNumber, source, events);
        DiffSlider(deviceId, previous, current, timestampUtc, sequenceNumber, source, events);
        DiffBrightnessButton(deviceId, previous, current, timestampUtc, sequenceNumber, source, events);
        DiffBrightnessEncoder(deviceId, previous, current, timestampUtc, sequenceNumber, source, events);

        return events;
    }

    private static void DiffSlider(
        string deviceId,
        CarrierAceState previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber,
        string source,
        List<HardwareInputEvent> events)
    {
        if (AxisNormalizer.IsWithinJitter(
                previous.SliderNormalized,
                current.SliderNormalized,
                SliderJitterEpsilon))
        {
            return;
        }

        events.Add(new AxisChangedEvent(
            deviceId,
            CarrierAceControlIds.UnknownSliderField,
            timestampUtc,
            sequenceNumber,
            source,
            RawValue: current.SliderNormalized * CarrierAceState.SliderLogicalMaximum,
            NormalizedValue: current.SliderNormalized));
    }

    private static void DiffButtons(
        string deviceId,
        CarrierAceState previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber,
        string source,
        List<HardwareInputEvent> events)
    {
        for (var i = 0; i < WinWingMfdHardwareExpectations.ButtonCount; i++)
        {
            var button = (CarrierAceButton)i;
            var was = previous.IsPressed(button);
            var now = current.IsPressed(button);
            if (was == now)
            {
                continue;
            }

            var controlId = CarrierAceControlIds.Button(button);
            if (now)
            {
                events.Add(new ButtonPressedEvent(
                    deviceId, controlId, timestampUtc, sequenceNumber, source, RawHidIndex: null));
            }
            else
            {
                events.Add(new ButtonReleasedEvent(
                    deviceId, controlId, timestampUtc, sequenceNumber, source, RawHidIndex: null));
            }
        }
    }

    private static void DiffSideSwitch(
        string deviceId,
        CarrierAceState previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber,
        string source,
        List<HardwareInputEvent> events)
    {
        if (previous.SideSwitch == current.SideSwitch)
        {
            return;
        }

        events.Add(new SwitchPositionChangedEvent(
            deviceId,
            CarrierAceControlIds.SideSwitch,
            timestampUtc,
            sequenceNumber,
            source,
            current.SideSwitch,
            RawRepresentation: current.SideSwitch.ToString()));
    }

    private static void DiffBrightnessButton(
        string deviceId,
        CarrierAceState previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber,
        string source,
        List<HardwareInputEvent> events)
    {
        if (previous.BrightnessButtonPressed == current.BrightnessButtonPressed)
        {
            return;
        }

        if (current.BrightnessButtonPressed)
        {
            events.Add(new ButtonPressedEvent(
                deviceId,
                CarrierAceControlIds.BrightnessButton,
                timestampUtc,
                sequenceNumber,
                source,
                RawHidIndex: 48));
        }
        else
        {
            events.Add(new ButtonReleasedEvent(
                deviceId,
                CarrierAceControlIds.BrightnessButton,
                timestampUtc,
                sequenceNumber,
                source,
                RawHidIndex: 48));
        }
    }

    private static void DiffBrightnessEncoder(
        string deviceId,
        CarrierAceState previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber,
        string source,
        List<HardwareInputEvent> events)
    {
        // Rising edge only — held high and falling edge produce no additional steps.
        if (!previous.BrightnessEncoderCcw && current.BrightnessEncoderCcw)
        {
            events.Add(new EncoderSteppedEvent(
                deviceId,
                CarrierAceControlIds.BrightnessEncoderCcw,
                timestampUtc,
                sequenceNumber,
                source,
                EncoderDirection.CounterClockwise,
                RawHidIndex: 49));
        }

        if (!previous.BrightnessEncoderCw && current.BrightnessEncoderCw)
        {
            events.Add(new EncoderSteppedEvent(
                deviceId,
                CarrierAceControlIds.BrightnessEncoderCw,
                timestampUtc,
                sequenceNumber,
                source,
                EncoderDirection.Clockwise,
                RawHidIndex: 50));
        }
    }
}
