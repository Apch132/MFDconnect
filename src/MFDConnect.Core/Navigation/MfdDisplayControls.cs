using MFDConnect.Shared.Models.Mfd;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Navigation;

/// <summary>Pure display command reducer. GAIN is unavailable until a real sensor exposes it.</summary>
public static class MfdDisplayControls
{
    public static bool IsControl(string functionId) => functionId is
        GainUp or GainDown or ContrastUp or ContrastDown or SymbolsUp or SymbolsDown
        or DayMode or NightMode or BrightnessUp or BrightnessDown or DisplayPower;

    public static bool TryApply(MfdDisplayState current, string functionId, out MfdDisplayState next)
    {
        next = current;
        if (!IsControl(functionId) || functionId is GainUp or GainDown)
            return false;

        next = functionId switch
        {
            DayMode => current with { IsNight = false },
            NightMode => current with { IsNight = true },
            DisplayPower => current with { IsPowered = !current.IsPowered },
            BrightnessUp => AdjustBrightness(current, 5),
            BrightnessDown => AdjustBrightness(current, -5),
            ContrastUp => current with { Contrast = Math.Clamp(current.Contrast + 5, 65, 100) },
            ContrastDown => current with { Contrast = Math.Clamp(current.Contrast - 5, 65, 100) },
            SymbolsUp => current with { SymbolIntensity = Math.Clamp(current.SymbolIntensity + 5, 25, 100) },
            SymbolsDown => current with { SymbolIntensity = Math.Clamp(current.SymbolIntensity - 5, 25, 100) },
            _ => current
        };
        return true;
    }

    private static MfdDisplayState AdjustBrightness(MfdDisplayState state, int delta) =>
        state.IsNight
            ? state with { NightBrightness = Math.Clamp(state.NightBrightness + delta, 10, 100) }
            : state with { DayBrightness = Math.Clamp(state.DayBrightness + delta, 10, 100) };
}
