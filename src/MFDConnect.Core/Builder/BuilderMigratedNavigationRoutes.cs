using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Function ids whose Runtime OSB dispatch is owned by the Builder catalogue (012.1 navigation + 012.2 contextual).
/// </summary>
public static class BuilderMigratedNavigationRoutes
{
    /// <summary>
    /// Function ids whose Runtime dispatch must go through <see cref="Shared.Contracts.IBuilderNavigationService"/> —
    /// no parallel hard-coded NavigatePage / InvokePageAction branch in the OSB bridge.
    /// </summary>
    public static IReadOnlySet<string> PageNavigationFunctionIds { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            MfdNavigationFunctionIds.Home,
            MfdNavigationFunctionIds.Back,
            MfdNavigationFunctionIds.PageHud,
            MfdNavigationFunctionIds.PageEngine,
            MfdNavigationFunctionIds.PageInfo,
            MfdNavigationFunctionIds.PageFuel,
            MfdNavigationFunctionIds.PageElectrical,
            MfdNavigationFunctionIds.PageHydraulics,
            MfdNavigationFunctionIds.PageGear,
            MfdNavigationFunctionIds.PageRadios,
            MfdNavigationFunctionIds.PageAutopilot,
            MfdNavigationFunctionIds.PageHsi,
            MfdNavigationFunctionIds.PageEnvironment,
            MfdNavigationFunctionIds.PageWeather,
            MfdNavigationFunctionIds.PageChecklist,
            MfdNavigationFunctionIds.PageMap,
            MfdNavigationFunctionIds.PageSettings,
            MfdNavigationFunctionIds.PageHardware,
        };

    /// <summary>Contextual Direct/Option function ids migrated into Builder definitions (012.2).</summary>
    public static IReadOnlySet<string> ContextualFunctionIds { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            MfdNavigationFunctionIds.HudFlir,
            MfdNavigationFunctionIds.InfoOverview,
            MfdNavigationFunctionIds.InfoSession,
            MfdNavigationFunctionIds.InfoAircraft,
            MfdNavigationFunctionIds.InfoCollector,
            MfdNavigationFunctionIds.InfoSystems,
            MfdNavigationFunctionIds.InfoAvailability,
            MfdNavigationFunctionIds.InfoCapabilities,
            MfdNavigationFunctionIds.InfoBagProbe,
            MfdNavigationFunctionIds.InfoDumpTelemetryBag,
            MfdNavigationFunctionIds.InfoNextGroup,
            MfdNavigationFunctionIds.InfoPrevGroup,
            MfdNavigationFunctionIds.FuelOverview,
            MfdNavigationFunctionIds.FuelTanks,
            MfdNavigationFunctionIds.FuelFlow,
            MfdNavigationFunctionIds.FuelRange,
            MfdNavigationFunctionIds.FuelStatus,
            MfdNavigationFunctionIds.ElecOverview,
            MfdNavigationFunctionIds.ElecSources,
            MfdNavigationFunctionIds.ElecBuses,
            MfdNavigationFunctionIds.ElecStatus,
            MfdNavigationFunctionIds.HydOverview,
            MfdNavigationFunctionIds.HydCircuits,
            MfdNavigationFunctionIds.HydStatus,
            MfdNavigationFunctionIds.GearOverview,
            MfdNavigationFunctionIds.GearGear,
            MfdNavigationFunctionIds.GearBrakes,
            MfdNavigationFunctionIds.GearStatus,
            MfdNavigationFunctionIds.RadioOverview,
            MfdNavigationFunctionIds.RadioCom,
            MfdNavigationFunctionIds.RadioNav,
            MfdNavigationFunctionIds.RadioXpdr,
            MfdNavigationFunctionIds.RadioStatus,
            MfdNavigationFunctionIds.ApOverview,
            MfdNavigationFunctionIds.ApModes,
            MfdNavigationFunctionIds.ApTargets,
            MfdNavigationFunctionIds.ApStatus,
            MfdNavigationFunctionIds.NavOverview,
            MfdNavigationFunctionIds.NavHsi,
            MfdNavigationFunctionIds.NavNavigation,
            MfdNavigationFunctionIds.NavCdi,
            MfdNavigationFunctionIds.NavWaypoint,
            MfdNavigationFunctionIds.NavWind,
            MfdNavigationFunctionIds.NavStatus,
            MfdNavigationFunctionIds.Engine1,
            MfdNavigationFunctionIds.Engine2,
            MfdNavigationFunctionIds.Engine3,
            MfdNavigationFunctionIds.Engine4,
            MfdNavigationFunctionIds.EngineSystems,
            MfdNavigationFunctionIds.RadarWeather,
            MfdNavigationFunctionIds.RadarTerrain,
            MfdNavigationFunctionIds.RadarIncrease,
            MfdNavigationFunctionIds.RadarDecrease,
            MfdNavigationFunctionIds.RadarBack,
            MfdNavigationFunctionIds.EnvOverview,
            MfdNavigationFunctionIds.EnvAtmosphere,
            MfdNavigationFunctionIds.EnvWind,
            MfdNavigationFunctionIds.EnvWeather,
            MfdNavigationFunctionIds.EnvTime,
            MfdNavigationFunctionIds.EnvStatus,
            MfdNavigationFunctionIds.ChecklistList,
            MfdNavigationFunctionIds.ChecklistActive,
            MfdNavigationFunctionIds.ChecklistStatus,
            MfdNavigationFunctionIds.ChecklistSelect,
            MfdNavigationFunctionIds.ChecklistStart,
            MfdNavigationFunctionIds.ChecklistComplete,
            MfdNavigationFunctionIds.ChecklistSkip,
            MfdNavigationFunctionIds.ChecklistPrevious,
            MfdNavigationFunctionIds.ChecklistReset,
            MfdNavigationFunctionIds.ChecklistUp,
            MfdNavigationFunctionIds.ChecklistDown,
            MfdNavigationFunctionIds.MapReload,
            MfdNavigationFunctionIds.MapFollow,
            MfdNavigationFunctionIds.MapFree,
            MfdNavigationFunctionIds.MapRecenter,
            MfdNavigationFunctionIds.MapTrailToggle,
            MfdNavigationFunctionIds.MapTrailClear,
            MfdNavigationFunctionIds.MapStatus,
            MfdNavigationFunctionIds.SettingsUp,
            MfdNavigationFunctionIds.SettingsDown,
            MfdNavigationFunctionIds.SettingsSelect,
            MfdNavigationFunctionIds.SettingsBack,
            MfdNavigationFunctionIds.SettingsInc,
            MfdNavigationFunctionIds.SettingsDec,
            MfdNavigationFunctionIds.SettingsValidate,
            MfdNavigationFunctionIds.SettingsCancel,
            MfdNavigationFunctionIds.HardwareUp,
            MfdNavigationFunctionIds.HardwareDown,
            MfdNavigationFunctionIds.HardwareSelect,
            MfdNavigationFunctionIds.HardwareBack,
            MfdNavigationFunctionIds.HardwareRefresh,
        };

    public static IReadOnlySet<string> AllMigratedFunctionIds { get; } =
        new HashSet<string>(
            PageNavigationFunctionIds.Concat(ContextualFunctionIds),
            StringComparer.OrdinalIgnoreCase);

    public static bool IsMigrated(string functionId) =>
        !string.IsNullOrWhiteSpace(functionId) && AllMigratedFunctionIds.Contains(functionId);

    public static bool IsContextual(string functionId) =>
        !string.IsNullOrWhiteSpace(functionId) && ContextualFunctionIds.Contains(functionId);
}
