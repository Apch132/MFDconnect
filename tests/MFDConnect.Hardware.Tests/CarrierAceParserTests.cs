using MFDConnect.Hardware.Parsing;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Tests;

public sealed class CarrierAceParserTests
{
    private readonly CarrierAceParser _parser = new();

    [Fact]
    public void Parse_EmptyReport_IsRejected()
    {
        var result = _parser.Parse([]);
        Assert.Equal(CarrierAceParseStatus.Rejected, result.Status);
        Assert.Null(result.State);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Parse_InvalidLength_IsRejected()
    {
        var shortReport = new byte[] { 0x01, 0x00, 0x00 };
        var result = _parser.Parse(shortReport);
        Assert.Equal(CarrierAceParseStatus.Rejected, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void Parse_InvalidReportId_IsRejected()
    {
        var report = IdleReport();
        report[0] = 0x03;
        var result = _parser.Parse(report);
        Assert.Equal(CarrierAceParseStatus.Rejected, result.Status);
        Assert.Null(result.State);
    }

    [Fact]
    public void Parse_VendorReportId_IsIgnored()
    {
        var report = new byte[14];
        report[0] = CarrierAceParser.VendorReportId;
        report[1] = 0x0D;
        report[2] = 0xCE;
        var result = _parser.Parse(report);
        Assert.Equal(CarrierAceParseStatus.Ignored, result.Status);
        Assert.Null(result.State);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Parse_Idle_RestingLikeState()
    {
        var result = _parser.Parse(IdleReport());
        Assert.True(result.IsSuccess);
        var state = Assert.IsType<CarrierAceState>(result.State);

        Assert.Equal(SwitchLogicalPosition.Position2, state.SideSwitch);
        Assert.Equal(CarrierAceParser.NormalizeSlider(32768), state.SliderNormalized, precision: 12);
        Assert.All(state.Buttons, pressed => Assert.False(pressed));
    }

    [Fact]
    public void Parse_SingleButtonPress_Left1()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 1, pressed: true);

        var state = AssertSuccess(report);
        Assert.True(state.IsPressed(CarrierAceButton.Left1));
        Assert.Equal(1, state.Buttons.Count(b => b));
    }

    [Fact]
    public void Parse_MultipleButtonPresses()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 1, pressed: true);   // Left1
        SetHidButton(report, hidButton: 12, pressed: true);  // Bottom1
        SetHidButton(report, hidButton: 31, pressed: true);  // Right1
        SetHidButton(report, hidButton: 42, pressed: true);  // Top1

        var state = AssertSuccess(report);
        Assert.True(state.IsPressed(CarrierAceButton.Left1));
        Assert.True(state.IsPressed(CarrierAceButton.Bottom1));
        Assert.True(state.IsPressed(CarrierAceButton.Right1));
        Assert.True(state.IsPressed(CarrierAceButton.Top1));
        Assert.Equal(4, state.Buttons.Count(b => b));
    }

    [Fact]
    public void Parse_Release_ClearsPreviouslyPressedButtons()
    {
        var pressed = IdleReport();
        SetHidButton(pressed, hidButton: 5, pressed: true);
        var pressedState = AssertSuccess(pressed);
        Assert.True(pressedState.IsPressed(CarrierAceButton.Left5));

        var released = IdleReport();
        var releasedState = AssertSuccess(released);
        Assert.False(releasedState.IsPressed(CarrierAceButton.Left5));
        Assert.All(releasedState.Buttons, b => Assert.False(b));
    }

    [Theory]
    [InlineData((ushort)0)]
    [InlineData((ushort)32768)]
    [InlineData((ushort)65535)]
    public void Parse_Slider_MinCenterMax(ushort raw)
    {
        var report = IdleReport();
        report[8] = (byte)(raw & 0xFF);
        report[9] = (byte)(raw >> 8);

        var state = AssertSuccess(report);
        Assert.Equal(CarrierAceParser.NormalizeSlider(raw), state.SliderNormalized, precision: 12);
        if (raw == 0)
        {
            Assert.Equal(0.0, state.SliderNormalized);
        }

        if (raw == 65535)
        {
            Assert.Equal(1.0, state.SliderNormalized);
        }
    }

    [Fact]
    public void Parse_Switch_Position1_HighEnd()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 46, pressed: false);
        SetHidButton(report, hidButton: 45, pressed: true);

        var state = AssertSuccess(report);
        Assert.Equal(SwitchLogicalPosition.Position1, state.SideSwitch);
    }

    [Fact]
    public void Parse_Switch_Position2_Center()
    {
        var report = IdleReport();
        // idle already has HID 46
        var state = AssertSuccess(report);
        Assert.Equal(SwitchLogicalPosition.Position2, state.SideSwitch);
    }

    [Fact]
    public void Parse_Switch_Position3_LowEnd()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 46, pressed: false);
        SetHidButton(report, hidButton: 47, pressed: true);

        var state = AssertSuccess(report);
        Assert.Equal(SwitchLogicalPosition.Position3, state.SideSwitch);
    }

    [Fact]
    public void Parse_Switch_Ambiguous_IsUnknown()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 45, pressed: true);
        SetHidButton(report, hidButton: 46, pressed: true);

        var state = AssertSuccess(report);
        Assert.Equal(SwitchLogicalPosition.Unknown, state.SideSwitch);
    }

    [Fact]
    public void Parse_Rockers_MapToFunctionalButtons()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 10, pressed: true); // GainUp
        SetHidButton(report, hidButton: 22, pressed: true); // ContUp
        SetHidButton(report, hidButton: 33, pressed: true); // SymUp
        SetHidButton(report, hidButton: 43, pressed: true); // Day

        var state = AssertSuccess(report);
        Assert.True(state.IsPressed(CarrierAceButton.GainUp));
        Assert.True(state.IsPressed(CarrierAceButton.ContUp));
        Assert.True(state.IsPressed(CarrierAceButton.SymUp));
        Assert.True(state.IsPressed(CarrierAceButton.Day));
        Assert.False(state.IsPressed(CarrierAceButton.GainDown));
        Assert.False(state.IsPressed(CarrierAceButton.Ngt));
    }

    [Fact]
    public void TryParse_ReturnsFalse_OnRejected()
    {
        Assert.False(_parser.TryParse([], out var state));
        Assert.Null(state);
    }

    [Fact]
    public void TryParse_ReturnsTrue_OnSuccess()
    {
        Assert.True(_parser.TryParse(IdleReport(), out var state));
        Assert.NotNull(state);
    }

    [Fact]
    public void Resting_Equals_IdleParse()
    {
        var parsed = AssertSuccess(IdleReport());
        Assert.True(CarrierAceState.Resting.EqualsState(parsed));
    }

    [Fact]
    public void Parse_BrightnessButton_Hid48_PressAndRelease()
    {
        var pressed = IdleReport();
        SetHidButton(pressed, hidButton: 48, pressed: true);
        var pressedState = AssertSuccess(pressed);
        Assert.True(pressedState.BrightnessButtonPressed);
        Assert.False(pressedState.BrightnessEncoderCcw);
        Assert.False(pressedState.BrightnessEncoderCw);
        Assert.All(pressedState.Buttons, b => Assert.False(b));

        var released = IdleReport();
        var releasedState = AssertSuccess(released);
        Assert.False(releasedState.BrightnessButtonPressed);
    }

    [Fact]
    public void Parse_BrightnessEncoder_Hid49_LevelOnly_NotHeldSemanticsInState()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 49, pressed: true);
        var state = AssertSuccess(report);
        Assert.True(state.BrightnessEncoderCcw);
        Assert.False(state.BrightnessEncoderCw);
        Assert.False(state.BrightnessButtonPressed);
    }

    [Fact]
    public void Parse_BrightnessEncoder_Hid50_LevelOnly()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 50, pressed: true);
        var state = AssertSuccess(report);
        Assert.True(state.BrightnessEncoderCw);
        Assert.False(state.BrightnessEncoderCcw);
    }

    [Fact]
    public void Parse_UnknownSliderField_At32768_DoesNotSetEncoderBits()
    {
        var report = IdleReport();
        Assert.Equal(0x00, report[8]);
        Assert.Equal(0x80, report[9]);
        var state = AssertSuccess(report);
        Assert.Equal(CarrierAceParser.NormalizeSlider(32768), state.SliderNormalized, precision: 12);
        Assert.False(state.BrightnessEncoderCcw);
        Assert.False(state.BrightnessEncoderCw);
        Assert.False(state.BrightnessButtonPressed);
    }

    [Fact]
    public void Parse_Ngt_RemainsHid44_NotConfusedWithBrightnessButton()
    {
        var report = IdleReport();
        SetHidButton(report, hidButton: 44, pressed: true);
        var state = AssertSuccess(report);
        Assert.True(state.IsPressed(CarrierAceButton.Ngt));
        Assert.False(state.BrightnessButtonPressed);
    }

    private CarrierAceState AssertSuccess(byte[] report)
    {
        var result = _parser.Parse(report);
        Assert.Equal(CarrierAceParseStatus.Success, result.Status);
        return Assert.IsType<CarrierAceState>(result.State);
    }

    /// <summary>Measured idle: RID 01, HID#46 on, slider 0x8000.</summary>
    private static byte[] IdleReport() =>
    [
        0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00,
        0x00, 0x80, 0x00, 0x00, 0x00, 0x00
    ];

    private static void SetHidButton(byte[] report, int hidButton, bool pressed)
    {
        var bitIndex = hidButton - 1;
        var byteIndex = 1 + (bitIndex / 8);
        var mask = (byte)(1 << (bitIndex % 8));
        if (pressed)
        {
            report[byteIndex] |= mask;
        }
        else
        {
            report[byteIndex] = (byte)(report[byteIndex] & ~mask);
        }
    }
}
