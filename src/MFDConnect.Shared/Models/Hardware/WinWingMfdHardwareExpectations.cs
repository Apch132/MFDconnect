namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Known physical expectations for the WinWing / WINCTRL MFD reference unit.
/// Values are product targets — not proof of a live HID report layout.
/// </summary>
public static class WinWingMfdHardwareExpectations
{
    public const int ButtonCount = 44;
    public const int AxisCount = 1;
    public const int ThreePositionSwitchCount = 1;

    public const int TopRowButtons = 9;
    public const int BottomRowButtons = 9;
    public const int LeftColumnButtons = 9;
    public const int RightColumnButtons = 9;
    public const int MainButtonsPerSide = 5;
    public const int IntermediateButtonsPerSide = 4;
}
