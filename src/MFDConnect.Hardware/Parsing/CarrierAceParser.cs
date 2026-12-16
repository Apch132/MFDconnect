using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Parsing;

/// <summary>
/// Official CarrierAce MFD C HID report parser (005.3).
/// Converts raw Report ID 0x01 input buffers into <see cref="CarrierAceState"/>.
/// Contains no UI / telemetry / renderer logic and performs no device I/O.
/// </summary>
public sealed class CarrierAceParser
{
    public const byte SupportedReportId = 0x01;
    public const byte VendorReportId = 0x02;
    public const int ReportLength = 14;
    public const ushort SliderLogicalMaximum = 65535;

    /// <summary>
    /// HID button numbers (1-based) for each <see cref="CarrierAceButton"/> index 0..43.
    /// Layout frozen from measured Report Descriptor + validated mapping (005.2).
    /// </summary>
    private static ReadOnlySpan<byte> FunctionalToHidButton =>
    [
        // Left column top → bottom
        1, 2, 3, 4, 5, 6, 7, 8, 9,
        // Bottom row left → right
        12, 13, 14, 15, 16, 17, 18, 19, 20,
        // Right column top → bottom (HID descending)
        31, 30, 29, 28, 27, 26, 25, 24, 23,
        // Top row left → right (HID descending)
        42, 41, 40, 39, 38, 37, 36, 35, 34,
        // Rockers / DAY·NGT
        10, 11, // GainUp, GainDown
        22, 21, // ContUp, ContDown
        33, 32, // SymUp, SymDown
        43, 44, // Day, Ngt
    ];

    private const int SideSwitchHidPosition1 = 45; // SIDE down (physical lower position)
    private const int SideSwitchHidPosition2 = 46; // SIDE mid
    private const int SideSwitchHidPosition3 = 47; // SIDE up (physical upper position)
    private const int BrightnessButtonHid = 48;
    private const int BrightnessEncoderCcwHid = 49;
    private const int BrightnessEncoderCwHid = 50;

    /// <summary>
    /// Parses a raw HID input buffer.
    /// Only Report ID <see cref="SupportedReportId"/> yields <see cref="CarrierAceParseStatus.Success"/>.
    /// Vendor Report ID <see cref="VendorReportId"/> is <see cref="CarrierAceParseStatus.Ignored"/>.
    /// </summary>
    public CarrierAceParseResult Parse(ReadOnlySpan<byte> report)
    {
        if (report.IsEmpty)
        {
            return CarrierAceParseResult.Rejected();
        }

        if (report.Length < ReportLength)
        {
            return CarrierAceParseResult.Rejected();
        }

        var reportId = report[0];
        if (reportId == VendorReportId)
        {
            return CarrierAceParseResult.Ignored();
        }

        if (reportId != SupportedReportId)
        {
            return CarrierAceParseResult.Rejected();
        }

        var buttons = new bool[WinWingMfdHardwareExpectations.ButtonCount];
        var map = FunctionalToHidButton;
        for (var i = 0; i < buttons.Length; i++)
        {
            buttons[i] = ReadUsageBit(report, map[i]);
        }

        var sliderRaw = (ushort)(report[8] | (report[9] << 8));
        var sliderNormalized = NormalizeSlider(sliderRaw);

        var sideSwitch = DecodeSideSwitch(report);
        var brightnessButton = ReadUsageBit(report, BrightnessButtonHid);
        var encoderCcw = ReadUsageBit(report, BrightnessEncoderCcwHid);
        var encoderCw = ReadUsageBit(report, BrightnessEncoderCwHid);
        var state = new CarrierAceState(
            buttons,
            sliderNormalized,
            sideSwitch,
            brightnessButtonPressed: brightnessButton,
            brightnessEncoderCcw: encoderCcw,
            brightnessEncoderCw: encoderCw);
        return CarrierAceParseResult.Success(state);
    }

    /// <summary>Convenience: returns <c>true</c> only when a full state was produced.</summary>
    public bool TryParse(ReadOnlySpan<byte> report, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CarrierAceState? state)
    {
        var result = Parse(report);
        state = result.State;
        return result.IsSuccess;
    }

    /// <summary>Maps the unknown HID Slider field (bytes[8..9]) to 0.0 → 1.0. Not the BRT encoder.</summary>
    public static double NormalizeSlider(ushort raw) => raw / (double)SliderLogicalMaximum;

    private static SwitchLogicalPosition DecodeSideSwitch(ReadOnlySpan<byte> report)
    {
        var p1 = ReadUsageBit(report, SideSwitchHidPosition1);
        var p2 = ReadUsageBit(report, SideSwitchHidPosition2);
        var p3 = ReadUsageBit(report, SideSwitchHidPosition3);
        var count = (p1 ? 1 : 0) + (p2 ? 1 : 0) + (p3 ? 1 : 0);
        if (count != 1)
        {
            return SwitchLogicalPosition.Unknown;
        }

        if (p1)
        {
            return SwitchLogicalPosition.Position1;
        }

        if (p2)
        {
            return SwitchLogicalPosition.Position2;
        }

        return SwitchLogicalPosition.Position3;
    }

    /// <summary>HID button usages are 1-based within the Report ID 0x01 bitfield starting at byte[1].</summary>
    private static bool ReadUsageBit(ReadOnlySpan<byte> report, int hidUsageNumber)
    {
        var bitIndex = hidUsageNumber - 1;
        var byteIndex = 1 + (bitIndex / 8);
        var mask = 1 << (bitIndex % 8);
        return (report[byteIndex] & mask) != 0;
    }
}
