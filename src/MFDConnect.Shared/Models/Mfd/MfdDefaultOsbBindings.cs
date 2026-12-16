using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Default OSB → navigation function bindings (CarrierAce main bezel).
/// User <see cref="FunctionBindingConfiguration"/> entries override the same physical command.
/// </summary>
public static class MfdDefaultOsbBindings
{
    /// <summary>
    /// Top1 = HOME · Top9 = BACK · Left1 = HUD · Left2 = ENGINE · Left3 = INFO.
    /// Left4 = HSI · Left5 = RADIO.
    /// Left6 = CHECKLIST · Left7 = MAP · Left8 = SETTINGS · Left9 = HARDWARE —
    /// temporary development OSB allocations pending Keymap Builder (013); not final bezel map.
    /// Right1–Right4 = FUEL / ELEC / HYD / GEAR (009.7).
    /// </summary>
    public static IReadOnlyList<FunctionBindingConfiguration> Create() =>
    [
        Bind("mfd-default-home", MfdNavigationFunctionIds.Home, CarrierAceButton.Top1),
        Bind("mfd-default-back", MfdNavigationFunctionIds.Back, CarrierAceButton.Top9),
        Bind("mfd-default-hud", MfdNavigationFunctionIds.PageHud, CarrierAceButton.Left1),
        Bind("mfd-default-engine", MfdNavigationFunctionIds.PageEngine, CarrierAceButton.Left2),
        Bind("mfd-default-info", MfdNavigationFunctionIds.PageInfo, CarrierAceButton.Left3),
        Bind("mfd-default-hsi", MfdNavigationFunctionIds.PageHsi, CarrierAceButton.Left4),
        Bind("mfd-default-radios", MfdNavigationFunctionIds.PageRadios, CarrierAceButton.Left5),
        Bind("mfd-default-checklist", MfdNavigationFunctionIds.PageChecklist, CarrierAceButton.Left6),
        Bind("mfd-default-map", MfdNavigationFunctionIds.PageMap, CarrierAceButton.Left7),
        Bind("mfd-default-settings", MfdNavigationFunctionIds.PageSettings, CarrierAceButton.Left8),
        Bind("mfd-default-hardware", MfdNavigationFunctionIds.PageHardware, CarrierAceButton.Left9),
        Bind("mfd-default-fuel", MfdNavigationFunctionIds.PageFuel, CarrierAceButton.Right1),
        Bind("mfd-default-elec", MfdNavigationFunctionIds.PageElectrical, CarrierAceButton.Right2),
        Bind("mfd-default-hyd", MfdNavigationFunctionIds.PageHydraulics, CarrierAceButton.Right3),
        Bind("mfd-default-gear", MfdNavigationFunctionIds.PageGear, CarrierAceButton.Right4),
        Bind("mfd-default-autopilot", MfdNavigationFunctionIds.PageAutopilot, CarrierAceButton.Right5),
        Bind("mfd-default-environment", MfdNavigationFunctionIds.PageEnvironment, CarrierAceButton.Right6),
        Bind("mfd-default-weather", MfdNavigationFunctionIds.PageWeather, CarrierAceButton.Right7),
    ];

    private static FunctionBindingConfiguration Bind(
        string stableId,
        string functionId,
        CarrierAceButton button) =>
        new(
            Id: new FunctionBindingId(stableId),
            FunctionId: functionId,
            PhysicalCommandId: CarrierAceControlIds.Button(button));
}
