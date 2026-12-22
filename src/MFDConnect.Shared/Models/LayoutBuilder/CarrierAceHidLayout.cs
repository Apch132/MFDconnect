using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Exact CarrierAce / WinWing MFD HID report bit indices (1-based) for the visual Layout Builder.
/// Independent of <see cref="CarrierAceButton"/> enum ordinals — do not invert.
/// </summary>
public static class CarrierAceHidLayout
{
    public const int PeripheralSlotCount = 36;

    public const int LeftFirst = 1;
    public const int LeftLast = 9;
    public const int BottomFirst = 12;
    public const int BottomLast = 20;
    public const int RightFirst = 31;
    public const int RightLast = 23;
    public const int TopFirst = 42;
    public const int TopLast = 34;

    public const int GainUp = 10;
    public const int GainDown = 11;
    public const int ContUp = 22;
    public const int ContDown = 21;
    public const int SymUp = 33;
    public const int SymDown = 32;
    public const int Night = 43;
    public const int Day = 44;
    public const int SideHigh = 45;
    public const int SideCenter = 46;
    public const int SideLow = 47;
    public const int BrtPress = 48;
    public const int BrtCcw = 49;
    public const int BrtCw = 50;

    /// <summary>OSB bezel HID indices in clockwise visual order (left → bottom → right → top).</summary>
    public static IReadOnlyList<int> PeripheralHidIndices { get; } = BuildPeripheral();

    public static PhysicalInputId ToPhysicalInputId(int hidIndex) =>
        new(ResolveControlId(hidIndex));

    public static int? TryGetHidIndex(PhysicalInputId id)
    {
        foreach (var (hid, controlId) in AllMappings())
        {
            if (string.Equals(controlId, id.Value, StringComparison.OrdinalIgnoreCase))
            {
                return hid;
            }
        }

        return null;
    }

    public static bool IsPeripheralOsb(int hidIndex) =>
        (hidIndex is >= LeftFirst and <= LeftLast)
        || (hidIndex is >= BottomFirst and <= BottomLast)
        || (hidIndex is >= RightLast and <= RightFirst)
        || (hidIndex is >= TopLast and <= TopFirst);

    public static string DefaultSpecialLabel(int hidIndex) => hidIndex switch
    {
        Night => "Mode nuit",
        Day => "Mode jour",
        SymUp => "Symb +",
        SymDown => "Symb -",
        GainUp => "Gain +",
        GainDown => "Gain -",
        ContUp => "Contraste +",
        ContDown => "Contraste -",
        BrtPress => "Écran On / Off",
        BrtCcw => "Luminosité -",
        BrtCw => "Luminosité +",
        SideHigh => "Switch bas · CIV",
        SideCenter => "Switch centre · N/A",
        SideLow => "Switch haut · MIL",
        _ => $"HID {hidIndex}",
    };

    public static IReadOnlyList<(int HidIndex, string ControlId, string DefaultLabel)> SpecialControls { get; } =
    [
        (Night, CarrierAceControlIds.Button(CarrierAceButton.Ngt), DefaultSpecialLabel(Night)),
        (Day, CarrierAceControlIds.Button(CarrierAceButton.Day), DefaultSpecialLabel(Day)),
        (SymUp, CarrierAceControlIds.Button(CarrierAceButton.SymUp), DefaultSpecialLabel(SymUp)),
        (SymDown, CarrierAceControlIds.Button(CarrierAceButton.SymDown), DefaultSpecialLabel(SymDown)),
        (GainUp, CarrierAceControlIds.Button(CarrierAceButton.GainUp), DefaultSpecialLabel(GainUp)),
        (GainDown, CarrierAceControlIds.Button(CarrierAceButton.GainDown), DefaultSpecialLabel(GainDown)),
        (ContUp, CarrierAceControlIds.Button(CarrierAceButton.ContUp), DefaultSpecialLabel(ContUp)),
        (ContDown, CarrierAceControlIds.Button(CarrierAceButton.ContDown), DefaultSpecialLabel(ContDown)),
        (BrtPress, CarrierAceControlIds.BrightnessButton, DefaultSpecialLabel(BrtPress)),
        (BrtCcw, CarrierAceControlIds.BrightnessEncoderCcw, DefaultSpecialLabel(BrtCcw)),
        (BrtCw, CarrierAceControlIds.BrightnessEncoderCw, DefaultSpecialLabel(BrtCw)),
        (SideHigh, CarrierAceControlIds.SideSwitch, DefaultSpecialLabel(SideHigh)),
        (SideCenter, CarrierAceControlIds.SideSwitch, DefaultSpecialLabel(SideCenter)),
        (SideLow, CarrierAceControlIds.SideSwitch, DefaultSpecialLabel(SideLow)),
    ];

    private static string ResolveControlId(int hidIndex) => hidIndex switch
    {
        >= LeftFirst and <= LeftLast => CarrierAceControlIds.Button(CarrierAceButton.Left1 + (hidIndex - LeftFirst)),
        >= BottomFirst and <= BottomLast =>
            CarrierAceControlIds.Button(CarrierAceButton.Bottom1 + (hidIndex - BottomFirst)),
        // Right: HID 31 (top) → Right1 … HID 23 (bottom) → Right9
        >= RightLast and <= RightFirst =>
            CarrierAceControlIds.Button(CarrierAceButton.Right1 + (RightFirst - hidIndex)),
        // Top: HID 42 (left) → Top1 … HID 34 (right) → Top9
        >= TopLast and <= TopFirst =>
            CarrierAceControlIds.Button(CarrierAceButton.Top1 + (TopFirst - hidIndex)),
        GainUp => CarrierAceControlIds.Button(CarrierAceButton.GainUp),
        GainDown => CarrierAceControlIds.Button(CarrierAceButton.GainDown),
        ContUp => CarrierAceControlIds.Button(CarrierAceButton.ContUp),
        ContDown => CarrierAceControlIds.Button(CarrierAceButton.ContDown),
        SymUp => CarrierAceControlIds.Button(CarrierAceButton.SymUp),
        SymDown => CarrierAceControlIds.Button(CarrierAceButton.SymDown),
        Night => CarrierAceControlIds.Button(CarrierAceButton.Ngt),
        Day => CarrierAceControlIds.Button(CarrierAceButton.Day),
        BrtPress => CarrierAceControlIds.BrightnessButton,
        BrtCcw => CarrierAceControlIds.BrightnessEncoderCcw,
        BrtCw => CarrierAceControlIds.BrightnessEncoderCw,
        SideHigh or SideCenter or SideLow => CarrierAceControlIds.SideSwitch,
        _ => throw new ArgumentOutOfRangeException(nameof(hidIndex), hidIndex, "Unknown CarrierAce HID index."),
    };

    private static IEnumerable<(int Hid, string ControlId)> AllMappings()
    {
        for (var hid = LeftFirst; hid <= LeftLast; hid++)
        {
            yield return (hid, ResolveControlId(hid));
        }

        for (var hid = BottomFirst; hid <= BottomLast; hid++)
        {
            yield return (hid, ResolveControlId(hid));
        }

        for (var hid = RightFirst; hid >= RightLast; hid--)
        {
            yield return (hid, ResolveControlId(hid));
        }

        for (var hid = TopFirst; hid >= TopLast; hid--)
        {
            yield return (hid, ResolveControlId(hid));
        }

        foreach (var special in SpecialControls)
        {
            yield return (special.HidIndex, special.ControlId);
        }
    }

    private static IReadOnlyList<int> BuildPeripheral()
    {
        var list = new List<int>(PeripheralSlotCount);
        for (var hid = LeftFirst; hid <= LeftLast; hid++)
        {
            list.Add(hid);
        }

        for (var hid = BottomFirst; hid <= BottomLast; hid++)
        {
            list.Add(hid);
        }

        for (var hid = RightFirst; hid >= RightLast; hid--)
        {
            list.Add(hid);
        }

        for (var hid = TopFirst; hid >= TopLast; hid--)
        {
            list.Add(hid);
        }

        return list;
    }
}
