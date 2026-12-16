namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Complete functional state of a CarrierAce MFD C.
/// Official contract between the Hardware layer and the rest of the application.
/// Contains no HID report, byte, bit, or offset concepts.
/// </summary>
public sealed class CarrierAceState
{
    private readonly bool[] _buttons;

    public CarrierAceState(
        IReadOnlyList<bool> buttons,
        double sliderNormalized,
        SwitchLogicalPosition sideSwitch,
        bool brightnessButtonPressed = false,
        bool brightnessEncoderCcw = false,
        bool brightnessEncoderCw = false)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        if (buttons.Count != WinWingMfdHardwareExpectations.ButtonCount)
        {
            throw new ArgumentException(
                $"Expected {WinWingMfdHardwareExpectations.ButtonCount} buttons, got {buttons.Count}.",
                nameof(buttons));
        }

        if (double.IsNaN(sliderNormalized) || double.IsInfinity(sliderNormalized))
        {
            throw new ArgumentOutOfRangeException(nameof(sliderNormalized));
        }

        _buttons = new bool[WinWingMfdHardwareExpectations.ButtonCount];
        for (var i = 0; i < _buttons.Length; i++)
        {
            _buttons[i] = buttons[i];
        }

        SliderNormalized = Math.Clamp(sliderNormalized, 0.0, 1.0);
        SideSwitch = sideSwitch;
        BrightnessButtonPressed = brightnessButtonPressed;
        BrightnessEncoderCcw = brightnessEncoderCcw;
        BrightnessEncoderCw = brightnessEncoderCw;
    }

    /// <summary>44 push-button pressed flags, indexed by <see cref="CarrierAceButton"/>.</summary>
    public IReadOnlyList<bool> Buttons => _buttons;

    /// <summary>
    /// Normalized value of the HID descriptor Slider field (logical 0→1).
    /// Observed resting mid-scale (~0.5). <b>Not</b> the BRT incremental encoder —
    /// that encoder is <see cref="BrightnessEncoderCcw"/> / <see cref="BrightnessEncoderCw"/>.
    /// Function of this field remains unknown; exposed for diagnostics / compatibility only.
    /// </summary>
    public double SliderNormalized { get; }

    /// <summary>Side three-position switch.</summary>
    public SwitchLogicalPosition SideSwitch { get; }

    /// <summary>BRT encoder push-button (held while pressed).</summary>
    public bool BrightnessButtonPressed { get; }

    /// <summary>
    /// Raw level of the BRT counter-clockwise pulse line.
    /// Consumers must not treat a sustained high as repeated steps —
    /// emit one step on the rising edge only (idle→high), never on the falling edge.
    /// </summary>
    public bool BrightnessEncoderCcw { get; }

    /// <summary>
    /// Raw level of the BRT clockwise pulse line.
    /// Rising-edge only for step events (idle→high).
    /// </summary>
    public bool BrightnessEncoderCw { get; }

    public bool IsPressed(CarrierAceButton button) => _buttons[(int)button];

    /// <summary>
    /// Resting device: no push-buttons, unknown slider field at hardware center (raw 32768 / 65535),
    /// side switch in middle position, BRT encoder idle.
    /// </summary>
    public static CarrierAceState Resting { get; } = CreateResting();

    /// <summary>Hardware center sample observed at rest for the unknown Slider field.</summary>
    public const ushort RestingSliderRaw = 32768;

    /// <summary>Logical maximum of the unknown HID Slider field (uint16).</summary>
    public const ushort SliderLogicalMaximum = 65535;

    public bool EqualsState(CarrierAceState? other)
    {
        if (other is null)
        {
            return false;
        }

        if (SideSwitch != other.SideSwitch)
        {
            return false;
        }

        if (Math.Abs(SliderNormalized - other.SliderNormalized) > 1e-12)
        {
            return false;
        }

        if (BrightnessButtonPressed != other.BrightnessButtonPressed
            || BrightnessEncoderCcw != other.BrightnessEncoderCcw
            || BrightnessEncoderCw != other.BrightnessEncoderCw)
        {
            return false;
        }

        for (var i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i] != other._buttons[i])
            {
                return false;
            }
        }

        return true;
    }

    private static CarrierAceState CreateResting()
    {
        var buttons = new bool[WinWingMfdHardwareExpectations.ButtonCount];
        var center = RestingSliderRaw / 65535.0;
        return new CarrierAceState(
            buttons,
            sliderNormalized: center,
            SwitchLogicalPosition.Position2,
            brightnessButtonPressed: false,
            brightnessEncoderCcw: false,
            brightnessEncoderCw: false);
    }
}
