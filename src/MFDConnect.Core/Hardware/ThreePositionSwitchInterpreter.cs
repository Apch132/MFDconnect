using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Collapses raw HID representations into a single logical 3-position switch value.
/// </summary>
public static class ThreePositionSwitchInterpreter
{
    /// <summary>
    /// Interprets a switch exposed as two mutually exclusive buttons.
    /// Neither pressed → Position2 (center). Both pressed → Unknown.
    /// </summary>
    public static SwitchLogicalPosition FromTwoButtons(bool position1Pressed, bool position3Pressed)
    {
        if (position1Pressed && position3Pressed)
        {
            return SwitchLogicalPosition.Unknown;
        }

        if (position1Pressed)
        {
            return SwitchLogicalPosition.Position1;
        }

        if (position3Pressed)
        {
            return SwitchLogicalPosition.Position3;
        }

        return SwitchLogicalPosition.Position2;
    }

    /// <summary>
    /// Interprets a normalized axis banded into three zones (low / center / high).
    /// </summary>
    public static SwitchLogicalPosition FromNormalizedAxis(double normalized, double edgeBand = 0.33)
    {
        if (normalized < edgeBand)
        {
            return SwitchLogicalPosition.Position1;
        }

        if (normalized > 1.0 - edgeBand)
        {
            return SwitchLogicalPosition.Position3;
        }

        return SwitchLogicalPosition.Position2;
    }
}
