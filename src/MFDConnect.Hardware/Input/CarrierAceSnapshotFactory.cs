using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Input;

/// <summary>Projects <see cref="CarrierAceState"/> into a diagnostic <see cref="HardwareSnapshot"/>.</summary>
public static class CarrierAceSnapshotFactory
{
    public static HardwareSnapshot Create(
        string deviceId,
        CarrierAceState state,
        DateTimeOffset capturedUtc,
        HardwareConnectionStatus connectionStatus,
        string? lastError = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentNullException.ThrowIfNull(state);

        var buttons = new PhysicalButton[WinWingMfdHardwareExpectations.ButtonCount];
        for (var i = 0; i < buttons.Length; i++)
        {
            var button = (CarrierAceButton)i;
            buttons[i] = new PhysicalButton(
                ControlId: CarrierAceControlIds.Button(button),
                DeviceId: deviceId,
                RawHidIndex: null,
                Group: GroupFor(button),
                LogicalName: button.ToString(),
                IsPressed: state.IsPressed(button));
        }

        var axes = new PhysicalAxis[]
        {
            new(
                ControlId: CarrierAceControlIds.UnknownSliderField,
                DeviceId: deviceId,
                RawHidIndex: null,
                RawValue: state.SliderNormalized * CarrierAceState.SliderLogicalMaximum,
                RawMinimum: 0,
                RawMaximum: CarrierAceState.SliderLogicalMaximum,
                NormalizedValue: state.SliderNormalized,
                IsInverted: false,
                DeadZone: 0),
        };

        var switches = new PhysicalSwitch[]
        {
            new(
                ControlId: CarrierAceControlIds.SideSwitch,
                DeviceId: deviceId,
                RawHidIndex: null,
                Position: state.SideSwitch,
                RawRepresentation: state.SideSwitch.ToString()),
        };

        var capabilities = new HardwareCapabilities(
            ButtonCount: WinWingMfdHardwareExpectations.ButtonCount,
            AxisCount: WinWingMfdHardwareExpectations.AxisCount,
            ThreePositionSwitchCount: WinWingMfdHardwareExpectations.ThreePositionSwitchCount,
            SupportsInputReports: true,
            SupportsOutputReports: true,
            Knowledge: HardwareCapabilityKnowledge.Exact,
            Notes: ["carrierace-live-reader"]);

        return new HardwareSnapshot(
            DeviceId: deviceId,
            CapturedUtc: capturedUtc,
            ConnectionStatus: connectionStatus,
            Capabilities: capabilities,
            Buttons: buttons,
            Axes: axes,
            Switches: switches,
            LastError: lastError);
    }

    private static PhysicalButtonGroup GroupFor(CarrierAceButton button) => button switch
    {
        >= CarrierAceButton.Left1 and <= CarrierAceButton.Left9 => PhysicalButtonGroup.LeftColumn,
        >= CarrierAceButton.Bottom1 and <= CarrierAceButton.Bottom9 => PhysicalButtonGroup.BottomRow,
        >= CarrierAceButton.Right1 and <= CarrierAceButton.Right9 => PhysicalButtonGroup.RightColumn,
        >= CarrierAceButton.Top1 and <= CarrierAceButton.Top9 => PhysicalButtonGroup.TopRow,
        _ => PhysicalButtonGroup.Unknown,
    };
}
