using MFDConnect.Core.Hardware;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Tests;

public sealed class CarrierAceStateDifferTests
{
    private readonly CarrierAceStateDiffer _differ = new();
    private static readonly DateTimeOffset Ts = DateTimeOffset.Parse("2026-07-20T01:00:00Z");

    [Fact]
    public void Diff_NullPrevious_EmitsNothing()
    {
        var events = _differ.Diff("dev", previous: null, CarrierAceState.Resting, Ts);
        Assert.Empty(events);
    }

    [Fact]
    public void Diff_BrightnessButton_PressAndRelease()
    {
        var idle = CarrierAceState.Resting;
        var pressed = WithBrt(idle, button: true);
        var pressEvents = _differ.Diff("dev", idle, pressed, Ts);
        var press = Assert.Single(pressEvents);
        var pressedEvent = Assert.IsType<ButtonPressedEvent>(press);
        Assert.Equal(CarrierAceControlIds.BrightnessButton, pressedEvent.ControlId);
        Assert.Equal(48, pressedEvent.RawHidIndex);

        var releaseEvents = _differ.Diff("dev", pressed, idle, Ts);
        var release = Assert.Single(releaseEvents);
        var releasedEvent = Assert.IsType<ButtonReleasedEvent>(release);
        Assert.Equal(CarrierAceControlIds.BrightnessButton, releasedEvent.ControlId);
        Assert.Equal(48, releasedEvent.RawHidIndex);
    }

    [Fact]
    public void Diff_Hid49_RisingEdge_EmitsOneCcwStep()
    {
        var idle = CarrierAceState.Resting;
        var high = WithBrt(idle, ccw: true);

        var rising = _differ.Diff("dev", idle, high, Ts);
        var step = Assert.IsType<EncoderSteppedEvent>(Assert.Single(rising));
        Assert.Equal(EncoderDirection.CounterClockwise, step.Direction);
        Assert.Equal(CarrierAceControlIds.BrightnessEncoderCcw, step.ControlId);
        Assert.Equal(49, step.RawHidIndex);
    }

    [Fact]
    public void Diff_Hid49_HeldHigh_EmitsNoExtraStep()
    {
        var high = WithBrt(CarrierAceState.Resting, ccw: true);
        var stillHigh = WithBrt(CarrierAceState.Resting, ccw: true);
        Assert.Empty(_differ.Diff("dev", high, stillHigh, Ts));
    }

    [Fact]
    public void Diff_Hid49_FallingEdge_EmitsNothing()
    {
        var high = WithBrt(CarrierAceState.Resting, ccw: true);
        var idle = CarrierAceState.Resting;
        Assert.Empty(_differ.Diff("dev", high, idle, Ts));
    }

    [Fact]
    public void Diff_Hid49_NewRisingEdge_EmitsNewStep()
    {
        var idle = CarrierAceState.Resting;
        var high = WithBrt(idle, ccw: true);

        Assert.Single(_differ.Diff("dev", idle, high, Ts));
        Assert.Empty(_differ.Diff("dev", high, idle, Ts));
        Assert.Single(_differ.Diff("dev", idle, high, Ts));
    }

    [Fact]
    public void Diff_Hid50_RisingEdge_EmitsOneCwStep()
    {
        var idle = CarrierAceState.Resting;
        var high = WithBrt(idle, cw: true);
        var step = Assert.IsType<EncoderSteppedEvent>(Assert.Single(_differ.Diff("dev", idle, high, Ts)));
        Assert.Equal(EncoderDirection.Clockwise, step.Direction);
        Assert.Equal(CarrierAceControlIds.BrightnessEncoderCw, step.ControlId);
        Assert.Equal(50, step.RawHidIndex);
    }

    [Fact]
    public void Diff_Hid50_HeldAndFalling_NoExtraEvents()
    {
        var high = WithBrt(CarrierAceState.Resting, cw: true);
        Assert.Empty(_differ.Diff("dev", high, high, Ts));
        Assert.Empty(_differ.Diff("dev", high, CarrierAceState.Resting, Ts));
    }

    [Fact]
    public void Diff_DoesNotConfuse_Hid49_And_Hid50()
    {
        var idle = CarrierAceState.Resting;
        var ccw = Assert.IsType<EncoderSteppedEvent>(
            Assert.Single(_differ.Diff("dev", idle, WithBrt(idle, ccw: true), Ts)));
        var cw = Assert.IsType<EncoderSteppedEvent>(
            Assert.Single(_differ.Diff("dev", idle, WithBrt(idle, cw: true), Ts)));

        Assert.Equal(EncoderDirection.CounterClockwise, ccw.Direction);
        Assert.Equal(EncoderDirection.Clockwise, cw.Direction);
        Assert.NotEqual(ccw.ControlId, cw.ControlId);
    }

    [Fact]
    public void Diff_UnknownSliderField_Unchanged_EmitsNoEncoderOrAxisEvent()
    {
        var a = CarrierAceState.Resting;
        var b = new CarrierAceState(
            a.Buttons,
            a.SliderNormalized,
            a.SideSwitch,
            a.BrightnessButtonPressed,
            a.BrightnessEncoderCcw,
            a.BrightnessEncoderCw);

        Assert.Empty(_differ.Diff("dev", a, b, Ts));
    }

    [Fact]
    public void Diff_UnknownSliderField_Change_EmitsAxisChanged_NotEncoder()
    {
        var mid = CarrierAceState.Resting;
        var max = new CarrierAceState(
            mid.Buttons,
            sliderNormalized: 1.0,
            mid.SideSwitch);

        var events = _differ.Diff("dev", mid, max, Ts);
        Assert.DoesNotContain(events, e => e is EncoderSteppedEvent);
        var axis = Assert.IsType<AxisChangedEvent>(Assert.Single(events));
        Assert.Equal(CarrierAceControlIds.UnknownSliderField, axis.ControlId);
        Assert.Equal(1.0, axis.NormalizedValue, precision: 12);
        Assert.Equal(CarrierAceState.SliderLogicalMaximum, axis.RawValue, precision: 6);
    }

    [Fact]
    public void Diff_UnknownSliderField_WithinJitter_EmitsNothing()
    {
        var mid = CarrierAceState.Resting;
        var tiny = new CarrierAceState(
            mid.Buttons,
            sliderNormalized: mid.SliderNormalized + (CarrierAceStateDiffer.SliderJitterEpsilon / 2.0),
            mid.SideSwitch);

        Assert.Empty(_differ.Diff("dev", mid, tiny, Ts));
    }

    [Fact]
    public void Diff_OsButton_StillEmitsPressRelease()
    {
        var idle = CarrierAceState.Resting;
        var buttons = idle.Buttons.ToArray();
        buttons[(int)CarrierAceButton.Left1] = true;
        var pressed = new CarrierAceState(buttons, idle.SliderNormalized, idle.SideSwitch);

        var press = Assert.IsType<ButtonPressedEvent>(Assert.Single(_differ.Diff("dev", idle, pressed, Ts)));
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left1), press.ControlId);

        var release = Assert.IsType<ButtonReleasedEvent>(Assert.Single(_differ.Diff("dev", pressed, idle, Ts)));
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left1), release.ControlId);
    }

    [Fact]
    public void Diff_SideSwitch_EmitsPositionChanged()
    {
        var mid = CarrierAceState.Resting;
        var up = new CarrierAceState(mid.Buttons, mid.SliderNormalized, SwitchLogicalPosition.Position3);
        var evt = Assert.IsType<SwitchPositionChangedEvent>(Assert.Single(_differ.Diff("dev", mid, up, Ts)));
        Assert.Equal(SwitchLogicalPosition.Position3, evt.Position);
        Assert.Equal(CarrierAceControlIds.SideSwitch, evt.ControlId);
    }

    private static CarrierAceState WithBrt(
        CarrierAceState template,
        bool button = false,
        bool ccw = false,
        bool cw = false) =>
        new(
            template.Buttons,
            template.SliderNormalized,
            template.SideSwitch,
            brightnessButtonPressed: button,
            brightnessEncoderCcw: ccw,
            brightnessEncoderCw: cw);
}
