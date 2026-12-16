namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Typed input capabilities without native HID types.</summary>
public sealed record HardwareCapabilities(
    int? ButtonCount,
    int? AxisCount,
    int? ThreePositionSwitchCount,
    bool SupportsInputReports,
    bool SupportsOutputReports,
    HardwareCapabilityKnowledge Knowledge,
    IReadOnlyList<string> Notes)
{
    public static HardwareCapabilities Unknown { get; } = new(
        ButtonCount: null,
        AxisCount: null,
        ThreePositionSwitchCount: null,
        SupportsInputReports: false,
        SupportsOutputReports: false,
        Knowledge: HardwareCapabilityKnowledge.Partial,
        Notes: ["capabilities-unknown"]);

    public static HardwareCapabilities TargetProfile { get; } = new(
        ButtonCount: WinWingMfdHardwareExpectations.ButtonCount,
        AxisCount: WinWingMfdHardwareExpectations.AxisCount,
        ThreePositionSwitchCount: WinWingMfdHardwareExpectations.ThreePositionSwitchCount,
        SupportsInputReports: true,
        SupportsOutputReports: false,
        Knowledge: HardwareCapabilityKnowledge.Partial,
        Notes: ["target-profile-expected-not-measured"]);
}
