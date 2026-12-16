namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Stable physical control identifiers for CarrierAce MFD C.
/// Used by event emission and function bindings — not HID usage numbers.
/// </summary>
public static class CarrierAceControlIds
{
    public const string SideSwitch = "carrierace.side-switch";
    public const string UnknownSliderField = "carrierace.unknown-slider-field";

    public const string BrightnessButton = "carrierace.brt.press";
    public const string BrightnessEncoderCcw = "carrierace.brt.ccw";
    public const string BrightnessEncoderCw = "carrierace.brt.cw";

    public static string Button(CarrierAceButton button) =>
        $"carrierace.button.{button.ToString().ToLowerInvariant()}";
}
