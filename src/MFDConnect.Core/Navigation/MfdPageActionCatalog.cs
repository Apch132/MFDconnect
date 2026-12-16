using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>
/// Phase-1 contextual action surfaces + residual function→intent resolution.
/// HOME / BACK / page hops and migrated contextual FunctionIds are owned by Builder (012.1 / 012.2).
/// <see cref="ForPage"/> remains available for tests / residual dual registration
/// (see <c>BuilderTemporaryGateways</c>). Runtime UI OSB chrome must not consume it (012.3).
/// </summary>
public sealed class MfdPageActionCatalog : IMfdPageActionCatalog
{
    private readonly IReadOnlyList<MfdPageActionSurface> _surfaces;
    private readonly Dictionary<string, MfdNavigationIntent> _byFunction;

    public MfdPageActionCatalog()
    {
        _surfaces =
        [
            new MfdPageActionSurface(
                MfdPageKey.Home,
                [
                    new MfdPageAction(
                        "home.open-hud",
                        "HUD",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageHud,
                        TargetPage: MfdPageKey.Hud),
                    new MfdPageAction(
                        "home.open-engine",
                        "ENGINE",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageEngine,
                        TargetPage: MfdPageKey.Engine),
                    new MfdPageAction(
                        "home.open-info",
                        "INFO",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageInfo,
                        TargetPage: MfdPageKey.Info),
                    new MfdPageAction(
                        "home.open-fuel",
                        "FUEL",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageFuel,
                        TargetPage: MfdPageKey.Fuel),
                    new MfdPageAction(
                        "home.open-elec",
                        "ELEC",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageElectrical,
                        TargetPage: MfdPageKey.Electrical),
                    new MfdPageAction(
                        "home.open-hyd",
                        "HYD",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageHydraulics,
                        TargetPage: MfdPageKey.Hydraulics),
                    new MfdPageAction(
                        "home.open-gear",
                        "GEAR",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageGear,
                        TargetPage: MfdPageKey.Gear),
                    new MfdPageAction(
                        "home.open-radio",
                        "RADIO",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageRadios,
                        TargetPage: MfdPageKey.Radios),
                    new MfdPageAction(
                        "home.open-ap",
                        "AP",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageAutopilot,
                        TargetPage: MfdPageKey.Autopilot),
                    new MfdPageAction(
                        "home.open-hsi",
                        "HSI / NAV",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageHsi,
                        TargetPage: MfdPageKey.Hsi),
                    new MfdPageAction(
                        "home.open-env",
                        "RDR",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageEnvironment,
                        TargetPage: MfdPageKey.Radar),
                    new MfdPageAction(
                        "home.open-weather",
                        "WX",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageWeather,
                        TargetPage: MfdPageKey.Environment),
                    new MfdPageAction(
                        "home.open-checklist",
                        "CHECKLIST",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageChecklist,
                        TargetPage: MfdPageKey.Checklist),
                    new MfdPageAction(
                        "home.open-map",
                        "MAP",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageMap,
                        TargetPage: MfdPageKey.Map),
                    new MfdPageAction(
                        "home.open-settings",
                        "SETTINGS",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageSettings,
                        TargetPage: MfdPageKey.Settings),
                    new MfdPageAction(
                        "home.open-hardware",
                        "HARDWARE",
                        MfdPageActionKind.NavigatePage,
                        FunctionId: MfdNavigationFunctionIds.PageHardware,
                        TargetPage: MfdPageKey.Hardware),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Hud,
                [
                    new MfdPageAction(
                        "hud.refresh-chrome",
                        "REFRESH",
                        MfdPageActionKind.Direct),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Engine,
                [
                    new MfdPageAction(
                        "engine.cycle-focus",
                        "FOCUS",
                        MfdPageActionKind.Option),
                    new MfdPageAction(MfdNavigationFunctionIds.Engine1, "ENG1", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.Engine1),
                    new MfdPageAction(MfdNavigationFunctionIds.Engine2, "ENG2", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.Engine2),
                    new MfdPageAction(MfdNavigationFunctionIds.Engine3, "ENG3", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.Engine3),
                    new MfdPageAction(MfdNavigationFunctionIds.Engine4, "ENG4", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.Engine4),
                    new MfdPageAction(MfdNavigationFunctionIds.EngineSystems, "SYS", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.EngineSystems),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Info,
                [
                    new MfdPageAction(
                        SimStatusActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoOverview),
                    new MfdPageAction(
                        SimStatusActionIds.Session,
                        "SESSION",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoSession),
                    new MfdPageAction(
                        SimStatusActionIds.Aircraft,
                        "AIRCRAFT",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoAircraft),
                    new MfdPageAction(
                        SimStatusActionIds.Collector,
                        "COLLECTOR",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoCollector),
                    new MfdPageAction(
                        SimStatusActionIds.Systems,
                        "SYSTEMS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoSystems),
                    new MfdPageAction(
                        SimStatusActionIds.Availability,
                        "AVAIL",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoAvailability),
                    new MfdPageAction(
                        SimStatusActionIds.Capabilities,
                        "CAPS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoCapabilities),
                    new MfdPageAction(
                        SimStatusActionIds.NextGroup,
                        "NEXT GRP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoNextGroup),
                    new MfdPageAction(
                        SimStatusActionIds.PrevGroup,
                        "PREV GRP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoPrevGroup),
                    // TEMPORARY 016.7.1A — bag / residual probe
                    new MfdPageAction(
                        SimStatusActionIds.BagProbe,
                        "BAG PROBE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoBagProbe),
                    new MfdPageAction(
                        SimStatusActionIds.DumpTelemetryBag,
                        "DUMP BAG",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.InfoDumpTelemetryBag),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Fuel,
                [
                    new MfdPageAction(
                        FuelSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.FuelOverview),
                    new MfdPageAction(
                        FuelSystemsActionIds.Tanks,
                        "TANKS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.FuelTanks),
                    new MfdPageAction(
                        FuelSystemsActionIds.Flow,
                        "FLOW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.FuelFlow),
                    new MfdPageAction(
                        FuelSystemsActionIds.Range,
                        "RANGE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.FuelRange),
                    new MfdPageAction(
                        FuelSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.FuelStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Electrical,
                [
                    new MfdPageAction(
                        ElectricalSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ElecOverview),
                    new MfdPageAction(
                        ElectricalSystemsActionIds.Sources,
                        "SOURCES",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ElecSources),
                    new MfdPageAction(
                        ElectricalSystemsActionIds.Buses,
                        "BUSES",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ElecBuses),
                    new MfdPageAction(
                        ElectricalSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ElecStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Hydraulics,
                [
                    new MfdPageAction(
                        HydraulicsSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HydOverview),
                    new MfdPageAction(
                        HydraulicsSystemsActionIds.Circuits,
                        "CIRCUITS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HydCircuits),
                    new MfdPageAction(
                        HydraulicsSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HydStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Gear,
                [
                    new MfdPageAction(
                        GearSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.GearOverview),
                    new MfdPageAction(
                        GearSystemsActionIds.Gear,
                        "GEAR",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.GearGear),
                    new MfdPageAction(
                        GearSystemsActionIds.Brakes,
                        "BRAKES",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.GearBrakes),
                    new MfdPageAction(
                        GearSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.GearStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Radios,
                [
                    new MfdPageAction(
                        RadiosSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.RadioOverview),
                    new MfdPageAction(
                        RadiosSystemsActionIds.Com,
                        "COM",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.RadioCom),
                    new MfdPageAction(
                        RadiosSystemsActionIds.Nav,
                        "NAV",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.RadioNav),
                    new MfdPageAction(
                        RadiosSystemsActionIds.Xpdr,
                        "XPDR",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.RadioXpdr),
                    new MfdPageAction(
                        RadiosSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.RadioStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Autopilot,
                [
                    new MfdPageAction(
                        AutopilotSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ApOverview),
                    new MfdPageAction(
                        AutopilotSystemsActionIds.Modes,
                        "MODES",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ApModes),
                    new MfdPageAction(
                        AutopilotSystemsActionIds.Targets,
                        "TARGETS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ApTargets),
                    new MfdPageAction(
                        AutopilotSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ApStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Hsi,
                [
                    new MfdPageAction(
                        NavigationSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavOverview),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Hsi,
                        "HSI",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavHsi),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Navigation,
                        "NAVIGATION",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavNavigation),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Cdi,
                        "CDI",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavCdi),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Waypoint,
                        "WAYPOINT",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavWaypoint),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Wind,
                        "WIND",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavWind),
                    new MfdPageAction(
                        NavigationSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.NavStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Radar,
                [
                    new MfdPageAction(MfdNavigationFunctionIds.RadarWeather, "WXR", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.RadarWeather),
                    new MfdPageAction(MfdNavigationFunctionIds.RadarTerrain, "TERR", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.RadarTerrain),
                    new MfdPageAction(MfdNavigationFunctionIds.RadarIncrease, "RNG+", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.RadarIncrease),
                    new MfdPageAction(MfdNavigationFunctionIds.RadarDecrease, "RNG-", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.RadarDecrease),
                    new MfdPageAction(MfdNavigationFunctionIds.RadarBack, "RTN", MfdPageActionKind.Direct, FunctionId: MfdNavigationFunctionIds.RadarBack),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Environment,
                [
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Overview,
                        "OVERVIEW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvOverview),
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Atmosphere,
                        "ATMOSPHERE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvAtmosphere),
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Wind,
                        "WIND",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvWind),
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Weather,
                        "WEATHER",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvWeather),
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Time,
                        "TIME",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvTime),
                    new MfdPageAction(
                        EnvironmentSystemsActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.EnvStatus),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Checklist,
                [
                    new MfdPageAction(
                        ChecklistActionIds.Open,
                        "OPEN",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        ChecklistActionIds.List,
                        "LIST",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistList),
                    new MfdPageAction(
                        ChecklistActionIds.Active,
                        "ACTIVE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistActive),
                    new MfdPageAction(
                        ChecklistActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistStatus),
                    new MfdPageAction(
                        ChecklistActionIds.Up,
                        "UP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistUp),
                    new MfdPageAction(
                        ChecklistActionIds.Down,
                        "DOWN",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistDown),
                    new MfdPageAction(
                        ChecklistActionIds.Select,
                        "SELECT",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistSelect),
                    new MfdPageAction(
                        ChecklistActionIds.Start,
                        "START",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistStart),
                    new MfdPageAction(
                        ChecklistActionIds.Complete,
                        "COMPLETE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistComplete),
                    new MfdPageAction(
                        ChecklistActionIds.Skip,
                        "SKIP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistSkip),
                    new MfdPageAction(
                        ChecklistActionIds.Previous,
                        "PREV",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistPrevious),
                    new MfdPageAction(
                        ChecklistActionIds.Reset,
                        "RESET",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.ChecklistReset),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Map,
                [
                    new MfdPageAction(
                        MapActionIds.Open,
                        "OPEN",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        MapActionIds.Status,
                        "STATUS",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapStatus),
                    new MfdPageAction(
                        MapActionIds.Follow,
                        "FOLLOW",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapFollow),
                    new MfdPageAction(
                        MapActionIds.Free,
                        "FREE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapFree),
                    new MfdPageAction(
                        MapActionIds.Recenter,
                        "RECENTER",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapRecenter),
                    new MfdPageAction(
                        MapActionIds.TrailToggle,
                        "TRAIL",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapTrailToggle),
                    new MfdPageAction(
                        MapActionIds.TrailClear,
                        "CLR TRL",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapTrailClear),
                    new MfdPageAction(
                        MapActionIds.Reload,
                        "RELOAD",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.MapReload),
                    new MfdPageAction(
                        MapActionIds.ToggleNorthUp,
                        "N UP",
                        MfdPageActionKind.Direct,
                        FunctionId: "mfd." + MapActionIds.ToggleNorthUp),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Settings,
                [
                    new MfdPageAction(
                        SettingsActionIds.Open,
                        "OPEN",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Up,
                        "UP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsUp),
                    new MfdPageAction(
                        SettingsActionIds.Down,
                        "DOWN",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsDown),
                    new MfdPageAction(
                        SettingsActionIds.Select,
                        "SELECT",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsSelect),
                    new MfdPageAction(
                        SettingsActionIds.Back,
                        "BACK",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsBack),
                    new MfdPageAction(
                        SettingsActionIds.Increment,
                        "INC",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsInc),
                    new MfdPageAction(
                        SettingsActionIds.Decrement,
                        "DEC",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsDec),
                    new MfdPageAction(
                        SettingsActionIds.Validate,
                        "VALIDATE",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsValidate),
                    new MfdPageAction(
                        SettingsActionIds.Cancel,
                        "CANCEL",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.SettingsCancel),
                    new MfdPageAction(
                        SettingsActionIds.Display,
                        "DISPLAY",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Hud,
                        "HUD",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Map,
                        "MAP",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Units,
                        "UNITS",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Aircraft,
                        "AIRCRAFT",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.Diagnostics,
                        "DIAG",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        SettingsActionIds.About,
                        "ABOUT",
                        MfdPageActionKind.Direct),
                ]),
            new MfdPageActionSurface(
                MfdPageKey.Hardware,
                [
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Open,
                        "OPEN",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Up,
                        "UP",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HardwareUp),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Down,
                        "DOWN",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HardwareDown),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Select,
                        "SELECT",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HardwareSelect),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Back,
                        "BACK",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HardwareBack),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Refresh,
                        "REFRESH",
                        MfdPageActionKind.Direct,
                        FunctionId: MfdNavigationFunctionIds.HardwareRefresh),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Mfd,
                        "MFD",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Display,
                        "D1",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Inputs,
                        "INPUTS",
                        MfdPageActionKind.Direct),
                    new MfdPageAction(
                        HardwareRuntimeActionIds.Diagnostics,
                        "DIAG",
                        MfdPageActionKind.Direct),
                ]),
        ];

        foreach (var surface in _surfaces)
        {
            surface.EnsureHardwareFree();
        }

        _byFunction = new Dictionary<string, MfdNavigationIntent>(StringComparer.OrdinalIgnoreCase)
        {
            // Temporary dual registration for residual TryResolve / ForPage consumers.
            // Active OSB dispatch prefers IBuilderNavigationService for migrated ids (012.1 / 012.2).
            [MfdContextualNavigationRules.GlobalHomeFunctionId] =
                new MfdNavigationIntent(MfdNavigationIntentKind.GoHome, MfdContextualNavigationRules.GlobalHomePage),
            [MfdContextualNavigationRules.GlobalBackFunctionId] =
                new MfdNavigationIntent(MfdNavigationIntentKind.GoBack),
            [MfdNavigationFunctionIds.PageHud] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Hud),
            [MfdNavigationFunctionIds.PageEngine] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Engine),
            [MfdNavigationFunctionIds.PageInfo] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Info),
            [MfdNavigationFunctionIds.PageFuel] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Fuel),
            [MfdNavigationFunctionIds.PageElectrical] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Electrical),
            [MfdNavigationFunctionIds.PageHydraulics] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Hydraulics),
            [MfdNavigationFunctionIds.PageGear] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Gear),
            [MfdNavigationFunctionIds.PageRadios] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Radios),
            [MfdNavigationFunctionIds.PageAutopilot] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Autopilot),
            [MfdNavigationFunctionIds.PageHsi] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Hsi),
            [MfdNavigationFunctionIds.PageEnvironment] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Radar),
            [MfdNavigationFunctionIds.PageWeather] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Environment),
            [MfdNavigationFunctionIds.PageChecklist] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Checklist),
            [MfdNavigationFunctionIds.PageMap] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Map),
            [MfdNavigationFunctionIds.PageSettings] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Settings),
            [MfdNavigationFunctionIds.PageHardware] =
                new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, MfdPageKey.Hardware),
        };

        foreach (var surface in _surfaces)
        {
            foreach (var action in surface.Actions)
            {
                if (string.IsNullOrWhiteSpace(action.FunctionId))
                {
                    continue;
                }

                if (MfdContextualNavigationRules.LooksLikePhysicalButtonId(action.FunctionId))
                {
                    throw new InvalidOperationException(
                        $"Function id '{action.FunctionId}' looks like a physical button id.");
                }

                _byFunction[action.FunctionId] = action.Kind switch
                {
                    MfdPageActionKind.NavigatePage =>
                        new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, action.TargetPage, action.ActionId),
                    MfdPageActionKind.OpenSubPage =>
                        new MfdNavigationIntent(MfdNavigationIntentKind.NavigatePage, action.TargetPage, action.ActionId),
                    _ =>
                        new MfdNavigationIntent(MfdNavigationIntentKind.InvokePageAction, action.TargetPage, action.ActionId),
                };
            }
        }
    }

    public IReadOnlyList<MfdPageActionSurface> Surfaces => _surfaces;

    public MfdPageActionSurface? ForPage(MfdPageKey page) =>
        _surfaces.FirstOrDefault(s => s.Page == page);

    public bool TryResolveFunction(string functionId, out MfdNavigationIntent intent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionId);

        if (MfdContextualNavigationRules.LooksLikePhysicalButtonId(functionId))
        {
            intent = new MfdNavigationIntent(MfdNavigationIntentKind.None);
            return false;
        }

        return _byFunction.TryGetValue(functionId, out intent!);
    }
}
