using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Default V1 Builder catalogue — declarative mirror of provisional MFD pages (009–010)
/// including contextual OSB actions (012.2). Titles / zones / widgets describe composition;
/// HID mapping remains Keymap (013).
/// </summary>
public static class DefaultBuilderDefinitionFactory
{
    public const string DefinitionStableId = "mfdconnect-builder-default-v1";
    public const string RootPageId = "page.home";

    public static BuilderDefinition Create()
    {
        var actions = CreateActions();
        var pages = CreatePages();
        return new BuilderDefinition(
            Id: new BuilderDefinitionId(DefinitionStableId),
            DisplayName: "MFDConnect default Builder V1",
            SchemaVersion: BuilderDefinition.CurrentSchemaVersion,
            RootPageId: new BuilderPageId(RootPageId),
            Pages: pages,
            Actions: actions,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["catalogue"] = "embedded-default-v1",
                ["module"] = "012.5",
            });
    }

    private static IReadOnlyList<BuilderActionDefinition> CreateActions()
    {
        var list = new List<BuilderActionDefinition>
        {
            new(
                Id: new BuilderActionId("action.nav.home"),
                Label: "HOME",
                Kind: BuilderActionKind.GoHome,
                FunctionId: MfdNavigationFunctionIds.Home),
            new(
                Id: new BuilderActionId("action.nav.back"),
                Label: "BACK",
                Kind: BuilderActionKind.GoBack,
                FunctionId: MfdNavigationFunctionIds.Back),
            Nav("action.page.hud", "HUD", MfdNavigationFunctionIds.PageHud, "page.hud"),
            Nav("action.page.engine", "ENGINE", MfdNavigationFunctionIds.PageEngine, "page.engine"),
            Nav("action.page.info", "INFO", MfdNavigationFunctionIds.PageInfo, "page.info"),
            Nav("action.page.fuel", "FUEL", MfdNavigationFunctionIds.PageFuel, "page.fuel"),
            Nav("action.page.elec", "ELEC", MfdNavigationFunctionIds.PageElectrical, "page.electrical"),
            Nav("action.page.hyd", "HYD", MfdNavigationFunctionIds.PageHydraulics, "page.hydraulics"),
            Nav("action.page.gear", "GEAR", MfdNavigationFunctionIds.PageGear, "page.gear"),
            Nav("action.page.radios", "RADIO", MfdNavigationFunctionIds.PageRadios, "page.radios"),
            Nav("action.page.ap", "AP", MfdNavigationFunctionIds.PageAutopilot, "page.autopilot"),
            Nav("action.page.hsi", "HSI", MfdNavigationFunctionIds.PageHsi, "page.hsi"),
            Nav("action.page.env", "RDR", MfdNavigationFunctionIds.PageEnvironment, "page.environment"),
            Nav("action.page.weather", "WX", MfdNavigationFunctionIds.PageWeather, "page.weather"),
            Nav("action.page.checklist", "CHECKLIST", MfdNavigationFunctionIds.PageChecklist, "page.checklist"),
            Nav("action.page.map", "MAP", MfdNavigationFunctionIds.PageMap, "page.map"),
            Nav("action.page.settings", "SETTINGS", MfdNavigationFunctionIds.PageSettings, "page.settings"),
            Nav("action.page.hardware", "HARDWARE", MfdNavigationFunctionIds.PageHardware, "page.hardware"),

            Local("action.engine.1", "ENG1", MfdNavigationFunctionIds.Engine1, MfdNavigationFunctionIds.Engine1),
            Local("action.engine.2", "ENG2", MfdNavigationFunctionIds.Engine2, MfdNavigationFunctionIds.Engine2),
            Local("action.engine.3", "ENG3", MfdNavigationFunctionIds.Engine3, MfdNavigationFunctionIds.Engine3),
            Local("action.engine.4", "ENG4", MfdNavigationFunctionIds.Engine4, MfdNavigationFunctionIds.Engine4),
            Local("action.engine.systems", "SYS", MfdNavigationFunctionIds.EngineSystems, MfdNavigationFunctionIds.EngineSystems),
            // Preserve the historic focus action for stored definitions.
            Local("action.hud.flir", "FLIR", HudActionIds.Flir, MfdNavigationFunctionIds.HudFlir),
            Local("action.hud.refresh", "REFRESH", "hud.refresh-chrome"),
            LocalOption("action.engine.focus", "FOCUS", "engine.cycle-focus", stateKey: "engine.focus"),

            // INFO
            Local("action.info.overview", "OVERVIEW", SimStatusActionIds.Overview, MfdNavigationFunctionIds.InfoOverview),
            Local("action.info.session", "SESSION", SimStatusActionIds.Session, MfdNavigationFunctionIds.InfoSession),
            Local("action.info.aircraft", "AIRCRAFT", SimStatusActionIds.Aircraft, MfdNavigationFunctionIds.InfoAircraft),
            Local("action.info.collector", "COLLECTOR", SimStatusActionIds.Collector, MfdNavigationFunctionIds.InfoCollector),
            Local("action.info.systems", "SYSTEMS", SimStatusActionIds.Systems, MfdNavigationFunctionIds.InfoSystems),
            Local("action.info.avail", "AVAIL", SimStatusActionIds.Availability, MfdNavigationFunctionIds.InfoAvailability),
            Local("action.info.caps", "CAPS", SimStatusActionIds.Capabilities, MfdNavigationFunctionIds.InfoCapabilities),
            Local("action.info.next-group", "NEXT GRP", SimStatusActionIds.NextGroup, MfdNavigationFunctionIds.InfoNextGroup),
            Local("action.info.prev-group", "PREV GRP", SimStatusActionIds.PrevGroup, MfdNavigationFunctionIds.InfoPrevGroup),
            // TEMPORARY 016.7.1A
            Local("action.info.bag-probe", "BAG PROBE", SimStatusActionIds.BagProbe, MfdNavigationFunctionIds.InfoBagProbe),
            Local("action.info.dump-bag", "DUMP BAG", SimStatusActionIds.DumpTelemetryBag, MfdNavigationFunctionIds.InfoDumpTelemetryBag),

            // FUEL
            Local("action.fuel.overview", "OVERVIEW", FuelSystemsActionIds.Overview, MfdNavigationFunctionIds.FuelOverview),
            Local("action.fuel.tanks", "TANKS", FuelSystemsActionIds.Tanks, MfdNavigationFunctionIds.FuelTanks),
            Local("action.fuel.flow", "FLOW", FuelSystemsActionIds.Flow, MfdNavigationFunctionIds.FuelFlow),
            Local("action.fuel.range", "RANGE", FuelSystemsActionIds.Range, MfdNavigationFunctionIds.FuelRange),
            Local("action.fuel.status", "STATUS", FuelSystemsActionIds.Status, MfdNavigationFunctionIds.FuelStatus),

            // ELECTRICAL
            Local("action.elec.overview", "OVERVIEW", ElectricalSystemsActionIds.Overview, MfdNavigationFunctionIds.ElecOverview),
            Local("action.elec.sources", "SOURCES", ElectricalSystemsActionIds.Sources, MfdNavigationFunctionIds.ElecSources),
            Local("action.elec.buses", "BUSES", ElectricalSystemsActionIds.Buses, MfdNavigationFunctionIds.ElecBuses),
            Local("action.elec.status", "STATUS", ElectricalSystemsActionIds.Status, MfdNavigationFunctionIds.ElecStatus),

            // HYDRAULICS
            Local("action.hyd.overview", "OVERVIEW", HydraulicsSystemsActionIds.Overview, MfdNavigationFunctionIds.HydOverview),
            Local("action.hyd.circuits", "CIRCUITS", HydraulicsSystemsActionIds.Circuits, MfdNavigationFunctionIds.HydCircuits),
            Local("action.hyd.status", "STATUS", HydraulicsSystemsActionIds.Status, MfdNavigationFunctionIds.HydStatus),

            // GEAR
            Local("action.gear.overview", "OVERVIEW", GearSystemsActionIds.Overview, MfdNavigationFunctionIds.GearOverview),
            Local("action.gear.gear", "GEAR", GearSystemsActionIds.Gear, MfdNavigationFunctionIds.GearGear),
            Local("action.gear.brakes", "BRAKES", GearSystemsActionIds.Brakes, MfdNavigationFunctionIds.GearBrakes),
            Local("action.gear.status", "STATUS", GearSystemsActionIds.Status, MfdNavigationFunctionIds.GearStatus),

            // RADIOS
            Local("action.radio.overview", "OVERVIEW", RadiosSystemsActionIds.Overview, MfdNavigationFunctionIds.RadioOverview),
            Local("action.radio.com", "COM", RadiosSystemsActionIds.Com, MfdNavigationFunctionIds.RadioCom),
            Local("action.radio.nav", "NAV", RadiosSystemsActionIds.Nav, MfdNavigationFunctionIds.RadioNav),
            Local("action.radio.xpdr", "XPDR", RadiosSystemsActionIds.Xpdr, MfdNavigationFunctionIds.RadioXpdr),
            Local("action.radio.status", "STATUS", RadiosSystemsActionIds.Status, MfdNavigationFunctionIds.RadioStatus),

            // AUTOPILOT
            Local("action.ap.overview", "OVERVIEW", AutopilotSystemsActionIds.Overview, MfdNavigationFunctionIds.ApOverview),
            Local("action.ap.modes", "MODES", AutopilotSystemsActionIds.Modes, MfdNavigationFunctionIds.ApModes),
            Local("action.ap.targets", "TARGETS", AutopilotSystemsActionIds.Targets, MfdNavigationFunctionIds.ApTargets),
            Local("action.ap.status", "STATUS", AutopilotSystemsActionIds.Status, MfdNavigationFunctionIds.ApStatus),

            // HSI / NAV
            Local("action.nav.overview", "OVERVIEW", NavigationSystemsActionIds.Overview, MfdNavigationFunctionIds.NavOverview),
            Local("action.nav.hsi", "HSI", NavigationSystemsActionIds.Hsi, MfdNavigationFunctionIds.NavHsi),
            Local("action.nav.navigation", "NAVIGATION", NavigationSystemsActionIds.Navigation, MfdNavigationFunctionIds.NavNavigation),
            Local("action.nav.cdi", "CDI", NavigationSystemsActionIds.Cdi, MfdNavigationFunctionIds.NavCdi),
            Local("action.nav.waypoint", "WAYPOINT", NavigationSystemsActionIds.Waypoint, MfdNavigationFunctionIds.NavWaypoint),
            Local("action.nav.wind", "WIND", NavigationSystemsActionIds.Wind, MfdNavigationFunctionIds.NavWind),
            Local("action.nav.status", "STATUS", NavigationSystemsActionIds.Status, MfdNavigationFunctionIds.NavStatus),

            Local("action.radar.weather", "WXR", MfdNavigationFunctionIds.RadarWeather, MfdNavigationFunctionIds.RadarWeather),
            Local("action.radar.terrain", "TERR", MfdNavigationFunctionIds.RadarTerrain, MfdNavigationFunctionIds.RadarTerrain),
            Local("action.radar.increase", "RNG+", MfdNavigationFunctionIds.RadarIncrease, MfdNavigationFunctionIds.RadarIncrease),
            Local("action.radar.decrease", "RNG-", MfdNavigationFunctionIds.RadarDecrease, MfdNavigationFunctionIds.RadarDecrease),
            Local("action.radar.back", "RTN", MfdNavigationFunctionIds.RadarBack, MfdNavigationFunctionIds.RadarBack),

            // ENVIRONMENT
            Local("action.env.overview", "OVERVIEW", EnvironmentSystemsActionIds.Overview, MfdNavigationFunctionIds.EnvOverview),
            Local("action.env.atmosphere", "ATMOSPHERE", EnvironmentSystemsActionIds.Atmosphere, MfdNavigationFunctionIds.EnvAtmosphere),
            Local("action.env.wind", "WIND", EnvironmentSystemsActionIds.Wind, MfdNavigationFunctionIds.EnvWind),
            Local("action.env.weather", "WEATHER", EnvironmentSystemsActionIds.Weather, MfdNavigationFunctionIds.EnvWeather),
            Local("action.env.time", "TIME", EnvironmentSystemsActionIds.Time, MfdNavigationFunctionIds.EnvTime),
            Local("action.env.status", "STATUS", EnvironmentSystemsActionIds.Status, MfdNavigationFunctionIds.EnvStatus),

            // CHECKLIST
            Local("action.checklist.open", "OPEN", ChecklistActionIds.Open),
            Local("action.checklist.list", "LIST", ChecklistActionIds.List, MfdNavigationFunctionIds.ChecklistList),
            Local("action.checklist.active", "ACTIVE", ChecklistActionIds.Active, MfdNavigationFunctionIds.ChecklistActive),
            Local("action.checklist.status", "STATUS", ChecklistActionIds.Status, MfdNavigationFunctionIds.ChecklistStatus),
            Local("action.checklist.up", "UP", ChecklistActionIds.Up, MfdNavigationFunctionIds.ChecklistUp),
            Local("action.checklist.down", "DOWN", ChecklistActionIds.Down, MfdNavigationFunctionIds.ChecklistDown),
            Local("action.checklist.select", "SELECT", ChecklistActionIds.Select, MfdNavigationFunctionIds.ChecklistSelect),
            Local("action.checklist.start", "START", ChecklistActionIds.Start, MfdNavigationFunctionIds.ChecklistStart),
            Local("action.checklist.complete", "COMPLETE", ChecklistActionIds.Complete, MfdNavigationFunctionIds.ChecklistComplete),
            Local("action.checklist.skip", "SKIP", ChecklistActionIds.Skip, MfdNavigationFunctionIds.ChecklistSkip),
            Local("action.checklist.previous", "PREV", ChecklistActionIds.Previous, MfdNavigationFunctionIds.ChecklistPrevious),
            Local("action.checklist.reset", "RESET", ChecklistActionIds.Reset, MfdNavigationFunctionIds.ChecklistReset),

            // MAP
            Local("action.map.open", "OPEN", MapActionIds.Open),
            Local("action.map.status", "STATUS", MapActionIds.Status, MfdNavigationFunctionIds.MapStatus),
            Local("action.map.follow", "FOLLOW", MapActionIds.Follow, MfdNavigationFunctionIds.MapFollow),
            Local("action.map.free", "FREE", MapActionIds.Free, MfdNavigationFunctionIds.MapFree),
            Local("action.map.recenter", "RECENTER", MapActionIds.Recenter, MfdNavigationFunctionIds.MapRecenter),
            Local("action.map.trail", "TRAIL", MapActionIds.TrailToggle, MfdNavigationFunctionIds.MapTrailToggle, BuilderActionKind.Option, "map.trail"),
            Local("action.map.trail-clear", "CLR TRL", MapActionIds.TrailClear, MfdNavigationFunctionIds.MapTrailClear),
            Local("action.map.reload", "RELOAD", MapActionIds.Reload, MfdNavigationFunctionIds.MapReload),
            LocalOption("action.map.north-up", "N UP", MapActionIds.ToggleNorthUp, "mfd." + MapActionIds.ToggleNorthUp, "map.orientation"),

            // SETTINGS
            Local("action.settings.open", "OPEN", SettingsActionIds.Open),
            Local("action.settings.up", "UP", SettingsActionIds.Up, MfdNavigationFunctionIds.SettingsUp),
            Local("action.settings.down", "DOWN", SettingsActionIds.Down, MfdNavigationFunctionIds.SettingsDown),
            Local("action.settings.select", "SELECT", SettingsActionIds.Select, MfdNavigationFunctionIds.SettingsSelect),
            Local("action.settings.back", "BACK", SettingsActionIds.Back, MfdNavigationFunctionIds.SettingsBack),
            Local("action.settings.inc", "INC", SettingsActionIds.Increment, MfdNavigationFunctionIds.SettingsInc),
            Local("action.settings.dec", "DEC", SettingsActionIds.Decrement, MfdNavigationFunctionIds.SettingsDec),
            Local("action.settings.validate", "VALIDATE", SettingsActionIds.Validate, MfdNavigationFunctionIds.SettingsValidate),
            Local("action.settings.cancel", "CANCEL", SettingsActionIds.Cancel, MfdNavigationFunctionIds.SettingsCancel),
            Local("action.settings.display", "DISPLAY", SettingsActionIds.Display),
            Local("action.settings.hud", "HUD", SettingsActionIds.Hud),
            Local("action.settings.map", "MAP", SettingsActionIds.Map),
            Local("action.settings.units", "UNITS", SettingsActionIds.Units),
            Local("action.settings.aircraft", "AIRCRAFT", SettingsActionIds.Aircraft),
            Local("action.settings.diag", "DIAG", SettingsActionIds.Diagnostics),
            Local("action.settings.about", "ABOUT", SettingsActionIds.About),

            // HARDWARE
            Local("action.hardware.open", "OPEN", HardwareRuntimeActionIds.Open),
            Local("action.hardware.up", "UP", HardwareRuntimeActionIds.Up, MfdNavigationFunctionIds.HardwareUp),
            Local("action.hardware.down", "DOWN", HardwareRuntimeActionIds.Down, MfdNavigationFunctionIds.HardwareDown),
            Local("action.hardware.select", "SELECT", HardwareRuntimeActionIds.Select, MfdNavigationFunctionIds.HardwareSelect),
            Local("action.hardware.back", "BACK", HardwareRuntimeActionIds.Back, MfdNavigationFunctionIds.HardwareBack),
            Local("action.hardware.refresh", "REFRESH", HardwareRuntimeActionIds.Refresh, MfdNavigationFunctionIds.HardwareRefresh),
            Local("action.hardware.mfd", "MFD", HardwareRuntimeActionIds.Mfd),
            Local("action.hardware.display", "D1", HardwareRuntimeActionIds.Display),
            Local("action.hardware.inputs", "INPUTS", HardwareRuntimeActionIds.Inputs),
            Local("action.hardware.diag", "DIAG", HardwareRuntimeActionIds.Diagnostics),
        };

        return list;
    }

    private static IReadOnlyList<BuilderPageDefinition> CreatePages() =>
    [
        Page(
            "page.home",
            "HOME",
            "HOME",
            0,
            MfdPageKey.Home,
            MfdPageFamily.Action,
            isEntrypoint: true,
            widgetKind: BuilderWidgetKind.NavigationChrome,
            osb:
            [
                Osb("home.osb.top1", BuilderOsbEdge.Top, 1, "HOME", "action.nav.home"),
                Osb("home.osb.top9", BuilderOsbEdge.Top, 9, "BACK", "action.nav.back"),
                Osb("home.osb.left1", BuilderOsbEdge.Left, 1, "HUD", "action.page.hud"),
                Osb("home.osb.left2", BuilderOsbEdge.Left, 2, "ENGINE", "action.page.engine"),
                Osb("home.osb.left3", BuilderOsbEdge.Left, 3, "INFO", "action.page.info"),
                Osb("home.osb.left4", BuilderOsbEdge.Left, 4, "HSI", "action.page.hsi"),
                Osb("home.osb.left5", BuilderOsbEdge.Left, 5, "RADIO", "action.page.radios"),
                Osb("home.osb.left6", BuilderOsbEdge.Left, 6, "CHECKLIST", "action.page.checklist"),
                Osb("home.osb.left7", BuilderOsbEdge.Left, 7, "MAP", "action.page.map"),
                Osb("home.osb.left8", BuilderOsbEdge.Left, 8, "SETTINGS", "action.page.settings"),
                Osb("home.osb.left9", BuilderOsbEdge.Left, 9, "HARDWARE", "action.page.hardware"),
                Osb("home.osb.right1", BuilderOsbEdge.Right, 1, "FUEL", "action.page.fuel"),
                Osb("home.osb.right2", BuilderOsbEdge.Right, 2, "ELEC", "action.page.elec"),
                Osb("home.osb.right3", BuilderOsbEdge.Right, 3, "HYD", "action.page.hyd"),
                Osb("home.osb.right4", BuilderOsbEdge.Right, 4, "GEAR", "action.page.gear"),
                Osb("home.osb.right5", BuilderOsbEdge.Right, 5, "AP", "action.page.ap"),
                Osb("home.osb.right6", BuilderOsbEdge.Right, 6, "RDR", "action.page.env"),
                Osb("home.osb.right7", BuilderOsbEdge.Right, 7, "WX", "action.page.weather"),
            ]),
        Page("page.hud", "HUD", "HUD", 1, MfdPageKey.Hud, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.TelemetryPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "REFRESH", "action.hud.refresh"),
                Osb("ctx.bottom5", BuilderOsbEdge.Bottom, 5, "FLIR", "action.hud.flir"))),
        Page("page.engine", "ENGINE", "ENGINE", 2, MfdPageKey.Engine, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "ENG1", "action.engine.1"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "ENG2", "action.engine.2"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "ENG3", "action.engine.3"),
                Osb("ctx.left7", BuilderOsbEdge.Left, 7, "ENG4", "action.engine.4"),
                Osb("ctx.right1", BuilderOsbEdge.Right, 1, "SYS", "action.engine.systems"))),
        Page("page.info", "INFO", "INFO", 3, MfdPageKey.Info, MfdPageFamily.Selection,
            widgetKind: BuilderWidgetKind.StatusStrip,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.info.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "SESSION", "action.info.session"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "AIRCRAFT", "action.info.aircraft"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "COLLECTOR", "action.info.collector"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "SYSTEMS", "action.info.systems"),
                Osb("ctx.left6", BuilderOsbEdge.Left, 6, "AVAIL", "action.info.avail"),
                Osb("ctx.left7", BuilderOsbEdge.Left, 7, "CAPS", "action.info.caps"),
                Osb("ctx.right1", BuilderOsbEdge.Right, 1, "NEXT GRP", "action.info.next-group"),
                Osb("ctx.right2", BuilderOsbEdge.Right, 2, "PREV GRP", "action.info.prev-group"),
                // TEMPORARY 016.7.1A — remove after engine-chain triage
                Osb("ctx.right3", BuilderOsbEdge.Right, 3, "BAG PROBE", "action.info.bag-probe"),
                Osb("ctx.right4", BuilderOsbEdge.Right, 4, "DUMP BAG", "action.info.dump-bag"))),
        Page("page.fuel", "FUEL", "FUEL", 4, MfdPageKey.Fuel, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.fuel.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "TANKS", "action.fuel.tanks"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "FLOW", "action.fuel.flow"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "RANGE", "action.fuel.range"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "STATUS", "action.fuel.status"))),
        Page("page.electrical", "ELECTRICAL", "ELEC", 5, MfdPageKey.Electrical, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.elec.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "SOURCES", "action.elec.sources"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "BUSES", "action.elec.buses"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "STATUS", "action.elec.status"))),
        Page("page.hydraulics", "HYDRAULICS", "HYD", 6, MfdPageKey.Hydraulics, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.hyd.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "CIRCUITS", "action.hyd.circuits"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "STATUS", "action.hyd.status"))),
        Page("page.gear", "GEAR / BRAKES", "GEAR", 7, MfdPageKey.Gear, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.gear.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "GEAR", "action.gear.gear"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "BRAKES", "action.gear.brakes"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "STATUS", "action.gear.status"))),
        Page("page.radios", "RADIOS", "RADIO", 8, MfdPageKey.Radios, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.radio.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "COM", "action.radio.com"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "NAV", "action.radio.nav"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "XPDR", "action.radio.xpdr"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "STATUS", "action.radio.status"))),
        Page("page.autopilot", "AUTOPILOT", "AP", 9, MfdPageKey.Autopilot, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.SystemsPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.ap.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "MODES", "action.ap.modes"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "TARGETS", "action.ap.targets"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "STATUS", "action.ap.status"))),
        Page("page.hsi", "HSI / NAV", "HSI", 10, MfdPageKey.Hsi, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.TelemetryPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.nav.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "HSI", "action.nav.hsi"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "NAVIGATION", "action.nav.navigation"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "CDI", "action.nav.cdi"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "WAYPOINT", "action.nav.waypoint"),
                Osb("ctx.left6", BuilderOsbEdge.Left, 6, "WIND", "action.nav.wind"),
                Osb("ctx.left7", BuilderOsbEdge.Left, 7, "STATUS", "action.nav.status"))),
        Page("page.environment", "RADAR", "RDR", 11, MfdPageKey.Radar, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.TelemetryPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "WXR", "action.radar.weather"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "TERR", "action.radar.terrain"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "RNG+", "action.radar.increase"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "RNG-", "action.radar.decrease"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "RTN", "action.radar.back"))),
        Page("page.weather", "WEATHER", "WX", 16, MfdPageKey.Environment, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.TelemetryPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "OVERVIEW", "action.env.overview"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "ATMOSPHERE", "action.env.atmosphere"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "WIND", "action.env.wind"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "WEATHER", "action.env.weather"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "TIME", "action.env.time"),
                Osb("ctx.left6", BuilderOsbEdge.Left, 6, "STATUS", "action.env.status"))),
        Page("page.checklist", "CHECKLIST", "CHK", 12, MfdPageKey.Checklist, MfdPageFamily.Selection,
            widgetKind: BuilderWidgetKind.ChecklistPanel,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "LIST", "action.checklist.list"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "ACTIVE", "action.checklist.active"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "STATUS", "action.checklist.status"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "UP", "action.checklist.up"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "DOWN", "action.checklist.down"),
                Osb("ctx.left6", BuilderOsbEdge.Left, 6, "SELECT", "action.checklist.select"),
                Osb("ctx.right1", BuilderOsbEdge.Right, 1, "START", "action.checklist.start"),
                Osb("ctx.right2", BuilderOsbEdge.Right, 2, "COMPLETE", "action.checklist.complete"),
                Osb("ctx.right3", BuilderOsbEdge.Right, 3, "SKIP", "action.checklist.skip"),
                Osb("ctx.right4", BuilderOsbEdge.Right, 4, "PREV", "action.checklist.previous"),
                Osb("ctx.right5", BuilderOsbEdge.Right, 5, "RESET", "action.checklist.reset"))),
        Page("page.map", "MAP", "MAP", 13, MfdPageKey.Map, MfdPageFamily.Action,
            widgetKind: BuilderWidgetKind.MapHost,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "STATUS", "action.map.status"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "FOLLOW", "action.map.follow"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "FREE", "action.map.free"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "RECENTER", "action.map.recenter"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "TRAIL", "action.map.trail"),
                Osb("ctx.left6", BuilderOsbEdge.Left, 6, "CLR TRL", "action.map.trail-clear"),
                Osb("ctx.left7", BuilderOsbEdge.Left, 7, "RELOAD", "action.map.reload"),
                Osb("ctx.right1", BuilderOsbEdge.Right, 1, "N UP", "action.map.north-up"))),
        Page("page.settings", "SETTINGS", "SET", 14, MfdPageKey.Settings, MfdPageFamily.Selection,
            widgetKind: BuilderWidgetKind.SettingsMenu,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "UP", "action.settings.up"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "DOWN", "action.settings.down"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "SELECT", "action.settings.select"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "BACK", "action.settings.back"),
                Osb("ctx.right1", BuilderOsbEdge.Right, 1, "INC", "action.settings.inc"),
                Osb("ctx.right2", BuilderOsbEdge.Right, 2, "DEC", "action.settings.dec"),
                Osb("ctx.right3", BuilderOsbEdge.Right, 3, "VALIDATE", "action.settings.validate"),
                Osb("ctx.right4", BuilderOsbEdge.Right, 4, "CANCEL", "action.settings.cancel"))),
        Page("page.hardware", "HARDWARE", "HW", 15, MfdPageKey.Hardware, MfdPageFamily.Selection,
            widgetKind: BuilderWidgetKind.HardwareObserve,
            osb: WithChrome(
                Osb("ctx.left1", BuilderOsbEdge.Left, 1, "UP", "action.hardware.up"),
                Osb("ctx.left2", BuilderOsbEdge.Left, 2, "DOWN", "action.hardware.down"),
                Osb("ctx.left3", BuilderOsbEdge.Left, 3, "SELECT", "action.hardware.select"),
                Osb("ctx.left4", BuilderOsbEdge.Left, 4, "BACK", "action.hardware.back"),
                Osb("ctx.left5", BuilderOsbEdge.Left, 5, "REFRESH", "action.hardware.refresh"))),
    ];

    private static IReadOnlyList<BuilderOsbSlotDefinition> WithChrome(
        params BuilderOsbSlotDefinition[] contextual) =>
        GlobalChrome().Concat(contextual).ToArray();

    private static IReadOnlyList<BuilderOsbSlotDefinition> GlobalChrome() =>
    [
        Osb("chrome.top1", BuilderOsbEdge.Top, 1, "HOME", "action.nav.home"),
        Osb("chrome.top9", BuilderOsbEdge.Top, 9, "BACK", "action.nav.back"),
    ];

    private static BuilderPageDefinition Page(
        string id,
        string title,
        string shortLabel,
        int order,
        MfdPageKey runtimeKey,
        MfdPageFamily family,
        BuilderWidgetKind widgetKind,
        IReadOnlyList<BuilderOsbSlotDefinition> osb,
        bool isEntrypoint = false)
    {
        var zoneId = new BuilderContentZoneId($"{id}.zone.main");
        return new BuilderPageDefinition(
            Id: new BuilderPageId(id),
            Title: title,
            ShortLabel: shortLabel,
            Order: order,
            IsEnabled: true,
            IsEntrypoint: isEntrypoint,
            Family: family,
            RuntimePageKey: runtimeKey,
            ContentZones:
            [
                new BuilderContentZoneDefinition(
                    zoneId,
                    BuilderContentZoneKind.Main,
                    "Main",
                    Order: 0),
            ],
            Widgets:
            [
                new BuilderWidgetDefinition(
                    new BuilderWidgetId($"{id}.widget.main"),
                    widgetKind,
                    zoneId,
                    title,
                    Order: 0),
            ],
            OsbSlots: PrefixOsb(id, osb));
    }

    private static IReadOnlyList<BuilderOsbSlotDefinition> PrefixOsb(
        string pageId,
        IReadOnlyList<BuilderOsbSlotDefinition> slots)
    {
        if (pageId == RootPageId)
        {
            return slots;
        }

        return slots
            .Select(s => s with { Id = new BuilderOsbSlotId($"{pageId}.{s.Id.Value}") })
            .ToArray();
    }

    private static BuilderActionDefinition Nav(
        string id,
        string label,
        string functionId,
        string targetPageId) =>
        new(
            Id: new BuilderActionId(id),
            Label: label,
            Kind: BuilderActionKind.NavigatePage,
            FunctionId: functionId,
            TargetPageId: new BuilderPageId(targetPageId));

    private static BuilderActionDefinition Local(
        string id,
        string label,
        string pageActionId,
        string? functionId = null) =>
        new(
            Id: new BuilderActionId(id),
            Label: label,
            Kind: BuilderActionKind.Direct,
            FunctionId: functionId,
            PageActionId: pageActionId);

    private static BuilderActionDefinition Local(
        string id,
        string label,
        string pageActionId,
        string functionId,
        BuilderActionKind kind,
        string? stateKey) =>
        new(
            Id: new BuilderActionId(id),
            Label: label,
            Kind: kind,
            FunctionId: functionId,
            PageActionId: pageActionId,
            StateKey: stateKey);

    private static BuilderActionDefinition LocalOption(
        string id,
        string label,
        string pageActionId,
        string? functionId = null,
        string? stateKey = null) =>
        new(
            Id: new BuilderActionId(id),
            Label: label,
            Kind: BuilderActionKind.Option,
            FunctionId: functionId,
            PageActionId: pageActionId,
            StateKey: stateKey);

    private static BuilderOsbSlotDefinition Osb(
        string id,
        BuilderOsbEdge edge,
        int index,
        string title,
        string actionId) =>
        new(
            Id: new BuilderOsbSlotId(id),
            Edge: edge,
            Index: index,
            Title: title,
            ActionId: new BuilderActionId(actionId));
}
