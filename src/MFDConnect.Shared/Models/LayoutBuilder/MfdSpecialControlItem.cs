using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Special hardware control binding shown near its real bezel location (not a screen OSB slot).
/// </summary>
public sealed record MfdSpecialControlItem(
    int HidIndex,
    PhysicalInputId PhysicalInputId,
    string DefaultLabel,
    string DisplayLabel,
    MfdSpecialControlGroup Group,
    bool IsScreenPower,
    bool IsBrightnessDown,
    bool IsBrightnessUp);
