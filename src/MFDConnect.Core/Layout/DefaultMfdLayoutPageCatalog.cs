using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Official page → sub-page → function catalogue for the MFD layout model.
/// Functions are never offered outside their owning page.
/// </summary>
public sealed class DefaultMfdLayoutPageCatalog : IMfdLayoutPageCatalog
{
    private readonly MfdLayoutPageCatalog _catalog;

    public DefaultMfdLayoutPageCatalog()
    {
        _catalog = Build();
    }

    public MfdLayoutPageCatalog Catalog => _catalog;

    public IReadOnlyList<MfdLayoutFunctionCatalogEntry> GetFunctionsForPage(
        string pageId,
        string? subPageId = null)
    {
        if (!_catalog.TryGetPage(pageId, out var page))
        {
            return Array.Empty<MfdLayoutFunctionCatalogEntry>();
        }

        if (page.RuntimePageKey == MfdPageKey.Map && subPageId is not null)
        {
            if (!MapOsbMenus.Scopes().Contains(subPageId)) return [];
            return MapOsbMenus.Choices(subPageId)
                .Select(a => new MfdLayoutFunctionCatalogEntry("mfd." + a.ActionId, a.Label, subPageId)).ToArray();
        }

        if (string.IsNullOrWhiteSpace(subPageId))
        {
            return page.EffectiveFunctions
                .Concat(page.EffectiveSubPages.SelectMany(s => s.EffectiveFunctions))
                .Where(f => f.IsEnabled)
                .ToList();
        }

        var sub = page.EffectiveSubPages.FirstOrDefault(s =>
            string.Equals(s.SubPageId, subPageId, StringComparison.OrdinalIgnoreCase));
        if (sub is null)
        {
            return page.EffectiveFunctions
                .Where(f => f.IsEnabled
                            && string.Equals(f.SubPageId, subPageId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return sub.EffectiveFunctions.Where(f => f.IsEnabled).ToList();
    }

    public bool IsFunctionAllowed(string pageId, string functionId, string? subPageId = null)
    {
        if (!_catalog.TryGetPage(pageId, out var page) || !page.IsEnabled) return false;
        if (page.RuntimePageKey == MfdPageKey.Map && subPageId is not null)
            return MapOsbMenus.Scopes().Contains(subPageId) &&
                (functionId == MfdOsbRoutes.EmptyFunction || GetFunctionsForPage(pageId, subPageId).Any(f => f.FunctionId == functionId));
        return (functionId == MfdOsbRoutes.EmptyFunction && subPageId is null && page.RuntimePageKey is not null)
            || _catalog.IsPageFunctionAllowed(pageId, functionId, subPageId);
    }

    public static MfdLayoutPageCatalog Build()
    {
        var pages = new List<MfdLayoutPageCatalogEntry>
        {
            Page("page.hud", "HUD", "HUD", MfdNavigationFunctionIds.PageHud, MfdPageKey.Hud, 1,
                Fn(MfdNavigationFunctionIds.HudFlir, "FLIR")),
            Page("page.engine", "ENGINE", "ENG", MfdNavigationFunctionIds.PageEngine, MfdPageKey.Engine, 2,
                Fn(MfdNavigationFunctionIds.Engine1, "ENG1"),
                Fn(MfdNavigationFunctionIds.Engine2, "ENG2"),
                Fn(MfdNavigationFunctionIds.Engine3, "ENG3"),
                Fn(MfdNavigationFunctionIds.Engine4, "ENG4"),
                Fn(MfdNavigationFunctionIds.EngineSystems, "SYS")),
            Page("page.info", "INFO", "INFO", MfdNavigationFunctionIds.PageInfo, MfdPageKey.Info, 3,
                Fn(MfdNavigationFunctionIds.InfoOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.InfoSession, "SESSION"),
                Fn(MfdNavigationFunctionIds.InfoAircraft, "AIRCRAFT"),
                Fn(MfdNavigationFunctionIds.InfoCollector, "COLLECTOR"),
                Fn(MfdNavigationFunctionIds.InfoSystems, "SYSTEMS"),
                Fn(MfdNavigationFunctionIds.InfoAvailability, "AVAIL"),
                Fn(MfdNavigationFunctionIds.InfoCapabilities, "CAPS"),
                Fn(MfdNavigationFunctionIds.InfoNextGroup, "NEXT GRP"),
                Fn(MfdNavigationFunctionIds.InfoPrevGroup, "PREV GRP"),
                Fn(MfdNavigationFunctionIds.InfoBagProbe, "BAG PROBE"),
                Fn(MfdNavigationFunctionIds.InfoDumpTelemetryBag, "DUMP BAG")),
            Page("page.fuel", "FUEL", "FUEL", MfdNavigationFunctionIds.PageFuel, MfdPageKey.Fuel, 4,
                Fn(MfdNavigationFunctionIds.FuelOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.FuelTanks, "TANKS"),
                Fn(MfdNavigationFunctionIds.FuelFlow, "FLOW"),
                Fn(MfdNavigationFunctionIds.FuelRange, "RANGE"),
                Fn(MfdNavigationFunctionIds.FuelStatus, "STATUS")),
            Page("page.electrical", "ELECTRICAL", "ELEC", MfdNavigationFunctionIds.PageElectrical, MfdPageKey.Electrical, 5,
                Fn(MfdNavigationFunctionIds.ElecOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.ElecSources, "SOURCES"),
                Fn(MfdNavigationFunctionIds.ElecBuses, "BUSES"),
                Fn(MfdNavigationFunctionIds.ElecStatus, "STATUS")),
            Page("page.hydraulics", "HYDRAULICS", "HYD", MfdNavigationFunctionIds.PageHydraulics, MfdPageKey.Hydraulics, 6,
                Fn(MfdNavigationFunctionIds.HydOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.HydCircuits, "CIRCUITS"),
                Fn(MfdNavigationFunctionIds.HydStatus, "STATUS")),
            Page("page.gear", "GEAR", "GEAR", MfdNavigationFunctionIds.PageGear, MfdPageKey.Gear, 7,
                Fn(MfdNavigationFunctionIds.GearOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.GearGear, "GEAR"),
                Fn(MfdNavigationFunctionIds.GearBrakes, "BRAKES"),
                Fn(MfdNavigationFunctionIds.GearStatus, "STATUS")),
            Page("page.radios", "RADIOS", "RADIO", MfdNavigationFunctionIds.PageRadios, MfdPageKey.Radios, 8,
                Fn(MfdNavigationFunctionIds.RadioOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.RadioCom, "COM"),
                Fn(MfdNavigationFunctionIds.RadioNav, "NAV"),
                Fn(MfdNavigationFunctionIds.RadioXpdr, "XPDR"),
                Fn(MfdNavigationFunctionIds.RadioStatus, "STATUS")),
            Page("page.autopilot", "AUTOPILOT", "AP", MfdNavigationFunctionIds.PageAutopilot, MfdPageKey.Autopilot, 9,
                Fn(MfdNavigationFunctionIds.ApOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.ApModes, "MODES"),
                Fn(MfdNavigationFunctionIds.ApTargets, "TARGETS"),
                Fn(MfdNavigationFunctionIds.ApStatus, "STATUS")),
            Page("page.hsi", "HSI / NAV", "HSI", MfdNavigationFunctionIds.PageHsi, MfdPageKey.Hsi, 10,
                Fn(MfdNavigationFunctionIds.NavOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.NavHsi, "HSI"),
                Fn(MfdNavigationFunctionIds.NavNavigation, "NAV"),
                Fn(MfdNavigationFunctionIds.NavCdi, "CDI"),
                Fn(MfdNavigationFunctionIds.NavWaypoint, "WPT"),
                Fn(MfdNavigationFunctionIds.NavWind, "WIND"),
                Fn(MfdNavigationFunctionIds.NavStatus, "STATUS")),
            Page("page.environment", "RADAR", "RDR", MfdNavigationFunctionIds.PageEnvironment, MfdPageKey.Radar, 11,
                Fn(MfdNavigationFunctionIds.RadarWeather, "WXR"),
                Fn(MfdNavigationFunctionIds.RadarTerrain, "TERR"),
                Fn(MfdNavigationFunctionIds.RadarIncrease, "RNG+"),
                Fn(MfdNavigationFunctionIds.RadarDecrease, "RNG-"),
                Fn(MfdNavigationFunctionIds.RadarBack, "RTN")),
            Page("page.weather", "WEATHER", "WX", MfdNavigationFunctionIds.PageWeather, MfdPageKey.Environment, 12,
                Fn(MfdNavigationFunctionIds.EnvOverview, "OVERVIEW"),
                Fn(MfdNavigationFunctionIds.EnvAtmosphere, "ATMOS"),
                Fn(MfdNavigationFunctionIds.EnvWind, "WIND"),
                Fn(MfdNavigationFunctionIds.EnvWeather, "WEATHER"),
                Fn(MfdNavigationFunctionIds.EnvTime, "TIME"),
                Fn(MfdNavigationFunctionIds.EnvStatus, "STATUS")),
            Page("page.checklist", "CHECKLIST", "CHK", MfdNavigationFunctionIds.PageChecklist, MfdPageKey.Checklist, 13,
                Fn(MfdNavigationFunctionIds.ChecklistList, "LIST"),
                Fn(MfdNavigationFunctionIds.ChecklistActive, "ACTIVE"),
                Fn(MfdNavigationFunctionIds.ChecklistStatus, "STATUS"),
                Fn(MfdNavigationFunctionIds.ChecklistSelect, "SELECT"),
                Fn(MfdNavigationFunctionIds.ChecklistStart, "START"),
                Fn(MfdNavigationFunctionIds.ChecklistComplete, "COMPLETE"),
                Fn(MfdNavigationFunctionIds.ChecklistSkip, "SKIP"),
                Fn(MfdNavigationFunctionIds.ChecklistPrevious, "PREV"),
                Fn(MfdNavigationFunctionIds.ChecklistReset, "RESET"),
                Fn(MfdNavigationFunctionIds.ChecklistUp, "UP"),
                Fn(MfdNavigationFunctionIds.ChecklistDown, "DOWN")),
            Page("page.map", "MAP", "MAP", MfdNavigationFunctionIds.PageMap, MfdPageKey.Map, 14,
                Fn(MfdNavigationFunctionIds.MapReload, "RELOAD"),
                Fn(MfdNavigationFunctionIds.MapFollow, "FOLLOW"),
                Fn(MfdNavigationFunctionIds.MapFree, "FREE"),
                Fn(MfdNavigationFunctionIds.MapRecenter, "RECENTER"),
                Fn(MfdNavigationFunctionIds.MapTrailToggle, "TRAIL"),
                Fn(MfdNavigationFunctionIds.MapTrailClear, "CLR TRAIL"),
                Fn(MfdNavigationFunctionIds.MapStatus, "STATUS")),
            Page("page.settings", "SETTINGS", "SET", MfdNavigationFunctionIds.PageSettings, MfdPageKey.Settings, 15,
                Fn(MfdNavigationFunctionIds.SettingsUp, "UP"),
                Fn(MfdNavigationFunctionIds.SettingsDown, "DOWN"),
                Fn(MfdNavigationFunctionIds.SettingsSelect, "SELECT"),
                Fn(MfdNavigationFunctionIds.SettingsBack, "BACK"),
                Fn(MfdNavigationFunctionIds.SettingsInc, "INC"),
                Fn(MfdNavigationFunctionIds.SettingsDec, "DEC"),
                Fn(MfdNavigationFunctionIds.SettingsValidate, "OK"),
                Fn(MfdNavigationFunctionIds.SettingsCancel, "CANCEL")),
            Page("page.hardware", "HARDWARE", "HW", MfdNavigationFunctionIds.PageHardware, MfdPageKey.Hardware, 16,
                Fn(MfdNavigationFunctionIds.HardwareUp, "UP"),
                Fn(MfdNavigationFunctionIds.HardwareDown, "DOWN"),
                Fn(MfdNavigationFunctionIds.HardwareSelect, "SELECT"),
                Fn(MfdNavigationFunctionIds.HardwareBack, "BACK"),
                Fn(MfdNavigationFunctionIds.HardwareRefresh, "REFRESH"),
                Fn(MfdNavigationFunctionIds.AxisBrightness, "BRIGHTNESS"),
                Fn(MfdNavigationFunctionIds.SwitchMode, "MODE"),
                Fn(MfdNavigationFunctionIds.HwEncoderInc, "ENC INC")),
            Page("page.diagnostics", "DIAGNOSTICS", "DIAG", MfdNavigationFunctionIds.PageDiagnostics, null, 17,
                isAssignable: false),
        };

        return new MfdLayoutPageCatalog(
            pages,
            [
                MfdNavigationFunctionIds.Home,
                MfdNavigationFunctionIds.Back,
            ]);
    }

    private static MfdLayoutPageCatalogEntry Page(
        string pageId,
        string displayName,
        string shortLabel,
        string pageFunctionId,
        MfdPageKey? runtimePageKey,
        int order,
        params MfdLayoutFunctionCatalogEntry[] functions) =>
        Page(pageId, displayName, shortLabel, pageFunctionId, runtimePageKey, order, isAssignable: true, functions);

    private static MfdLayoutPageCatalogEntry Page(
        string pageId,
        string displayName,
        string shortLabel,
        string pageFunctionId,
        MfdPageKey? runtimePageKey,
        int order,
        bool isAssignable,
        params MfdLayoutFunctionCatalogEntry[] functions) =>
        new(
            PageId: pageId,
            DisplayName: displayName,
            ShortLabel: shortLabel,
            PageFunctionId: pageFunctionId,
            RuntimePageKey: runtimePageKey,
            Functions: functions,
            Order: order,
            IsAssignableAsMainPage: isAssignable);

    private static MfdLayoutFunctionCatalogEntry Fn(string functionId, string displayName) =>
        new(functionId, displayName);
}
