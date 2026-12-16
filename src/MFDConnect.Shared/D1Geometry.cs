namespace MFDConnect.Shared;

/// <summary>
/// Validated D1 physical display geometry (doctrine default).
/// Safe viewport is a development guide only — not hardware-frozen.
/// </summary>
public static class D1Geometry
{
    public const int PhysicalWidth = 768;

    public const int PhysicalHeight = 1024;

    public const int HiddenHeight = 256;

    public const int VisibleWidth = 768;

    public const int VisibleHeight = 768;

    public const int VisibleOffsetY = 256;

    /// <summary>
    /// Optional lateral safe guide (development only).
    /// </summary>
    public const int SafeWidth = 752;

    public const int SafeHeight = 768;

    public const int SafeInsetX = (VisibleWidth - SafeWidth) / 2;
}
