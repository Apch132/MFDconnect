namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Stable function identifiers for MFD navigation (OSB → <see cref="Contracts.IMfdNavigationService"/>).
/// Reserved ids prepare future pages without requiring UI/hardware coupling.
/// </summary>
public static class MfdNavigationFunctionIds
{
    public const string Home = "mfd.nav.home";
    public const string Back = "mfd.nav.back";

    public const string HudFlir = "mfd.hud.flir";
    public const string PageHud = "mfd.page.hud";
    public const string PageEngine = "mfd.page.engine";
    public const string PageInfo = "mfd.page.info";
    public const string PageFuel = "mfd.page.fuel";
    public const string PageElectrical = "mfd.page.electrical";
    public const string PageHydraulics = "mfd.page.hydraulics";
    public const string PageGear = "mfd.page.gear";
    public const string PageRadios = "mfd.page.radios";
    public const string PageAutopilot = "mfd.page.autopilot";

    // Reserved for 009.x / 010+ — bridge ignores until catalogue marks them available.
    public const string PageWeather = "mfd.page.weather";
    public const string PageEnvironment = "mfd.page.environment";
    public const string PageChecklist = "mfd.page.checklist";
    public const string PageHsi = "mfd.page.hsi";
    public const string PageMap = "mfd.page.map";
    public const string PageSettings = "mfd.page.settings";
    public const string PageHardware = "mfd.page.hardware";
    public const string PageDiagnostics = "mfd.page.diagnostics";

    // SETTINGS contextual actions (010.3)
    public const string SettingsUp = "mfd.settings.up";
    public const string SettingsDown = "mfd.settings.down";
    public const string SettingsSelect = "mfd.settings.select";
    public const string SettingsBack = "mfd.settings.back";
    public const string SettingsInc = "mfd.settings.inc";
    public const string SettingsDec = "mfd.settings.dec";
    public const string SettingsValidate = "mfd.settings.validate";
    public const string SettingsCancel = "mfd.settings.cancel";

    // HARDWARE contextual actions (010.4)
    public const string HardwareUp = "mfd.hardware.up";
    public const string HardwareDown = "mfd.hardware.down";
    public const string HardwareSelect = "mfd.hardware.select";
    public const string HardwareBack = "mfd.hardware.back";
    public const string HardwareRefresh = "mfd.hardware.refresh";

    // INFO / SIM STATUS contextual sections (009.6)
    public const string InfoOverview = "mfd.info.overview";
    public const string InfoSession = "mfd.info.session";
    public const string InfoAircraft = "mfd.info.aircraft";
    public const string InfoCollector = "mfd.info.collector";
    public const string InfoSystems = "mfd.info.systems";
    public const string InfoAvailability = "mfd.info.availability";
    public const string InfoCapabilities = "mfd.info.capabilities";
    public const string InfoNextGroup = "mfd.info.next-group";
    public const string InfoPrevGroup = "mfd.info.prev-group";
    /// <summary>TEMPORARY (016.7.1A) — ValueBag / residual probe section.</summary>
    public const string InfoBagProbe = "mfd.info.bag-probe";
    /// <summary>TEMPORARY (016.7.1A) — dump telemetry bag to Diagnostics folder.</summary>
    public const string InfoDumpTelemetryBag = "mfd.info.dump-telemetry-bag";

    // FUEL contextual sections (009.7 / 009.7A)
    public const string FuelOverview = "mfd.fuel.overview";
    public const string FuelTanks = "mfd.fuel.tanks";
    public const string FuelFlow = "mfd.fuel.flow";
    public const string FuelRange = "mfd.fuel.range";
    public const string FuelStatus = "mfd.fuel.status";

    // ELECTRICAL contextual sections (009.7)
    public const string ElecOverview = "mfd.elec.overview";
    public const string ElecSources = "mfd.elec.sources";
    public const string ElecBuses = "mfd.elec.buses";
    public const string ElecStatus = "mfd.elec.status";

    // HYDRAULICS contextual sections (009.7)
    public const string HydOverview = "mfd.hyd.overview";
    public const string HydCircuits = "mfd.hyd.circuits";
    public const string HydStatus = "mfd.hyd.status";

    // GEAR contextual sections (009.7)
    public const string GearOverview = "mfd.gear.overview";
    public const string GearGear = "mfd.gear.gear";
    public const string GearBrakes = "mfd.gear.brakes";
    public const string GearStatus = "mfd.gear.status";

    // RADIO contextual sections (009.8)
    public const string RadioOverview = "mfd.radio.overview";
    public const string RadioCom = "mfd.radio.com";
    public const string RadioNav = "mfd.radio.nav";
    public const string RadioXpdr = "mfd.radio.xpdr";
    public const string RadioStatus = "mfd.radio.status";

    // AUTOPILOT contextual sections (009.8)
    public const string ApOverview = "mfd.ap.overview";
    public const string ApModes = "mfd.ap.modes";
    public const string ApTargets = "mfd.ap.targets";
    public const string ApStatus = "mfd.ap.status";

    // HSI / NAVIGATION contextual sections (009.9)
    public const string NavOverview = "mfd.nav.overview";
    public const string NavHsi = "mfd.nav.hsi";
    public const string NavNavigation = "mfd.nav.navigation";
    public const string NavCdi = "mfd.nav.cdi";
    public const string NavWaypoint = "mfd.nav.waypoint";
    public const string NavWind = "mfd.nav.wind";
    public const string NavStatus = "mfd.nav.status";

    // ENVIRONMENT contextual sections (010.0)
    public const string Engine1 = "mfd.engine.1";
    public const string Engine2 = "mfd.engine.2";
    public const string Engine3 = "mfd.engine.3";
    public const string Engine4 = "mfd.engine.4";
    public const string EngineSystems = "mfd.engine.systems";
    public const string RadarWeather = "mfd.radar.weather";
    public const string RadarTerrain = "mfd.radar.terrain";
    public const string RadarIncrease = "mfd.radar.increase";
    public const string RadarDecrease = "mfd.radar.decrease";
    public const string RadarBack = "mfd.radar.back";

    public const string EnvOverview = "mfd.env.overview";
    public const string EnvAtmosphere = "mfd.env.atmosphere";
    public const string EnvWind = "mfd.env.wind";
    public const string EnvWeather = "mfd.env.weather";
    public const string EnvTime = "mfd.env.time";
    public const string EnvStatus = "mfd.env.status";

    // CHECKLIST contextual sections / actions (010.1)
    public const string ChecklistList = "mfd.checklist.list";
    public const string ChecklistActive = "mfd.checklist.active";
    public const string ChecklistStatus = "mfd.checklist.status";
    public const string ChecklistSelect = "mfd.checklist.select";
    public const string ChecklistStart = "mfd.checklist.start";
    public const string ChecklistComplete = "mfd.checklist.complete";
    public const string ChecklistSkip = "mfd.checklist.skip";
    public const string ChecklistPrevious = "mfd.checklist.previous";
    public const string ChecklistReset = "mfd.checklist.reset";
    public const string ChecklistUp = "mfd.checklist.up";
    public const string ChecklistDown = "mfd.checklist.down";

    // MAP contextual actions (010.2 / 011.0)
    public const string MapReload = "mfd.map.reload";
    public const string MapFollow = "mfd.map.follow";
    public const string MapFree = "mfd.map.free";
    public const string MapRecenter = "mfd.map.recenter";
    public const string MapTrailToggle = "mfd.map.trail.toggle";
    public const string MapTrailClear = "mfd.map.trail.clear";
    public const string MapStatus = "mfd.map.status";

    // Physical display controls (017): logical, global, independent of OSB navigation.
    public const string GainUp = "mfd.hw.display.gain.up";
    public const string GainDown = "mfd.hw.display.gain.down";
    public const string ContrastUp = "mfd.hw.display.contrast.up";
    public const string ContrastDown = "mfd.hw.display.contrast.down";
    public const string SymbolsUp = "mfd.hw.display.symbols.up";
    public const string SymbolsDown = "mfd.hw.display.symbols.down";
    public const string DayMode = "mfd.hw.display.day";
    public const string NightMode = "mfd.hw.display.night";
    public const string BrightnessUp = "mfd.hw.display.brightness.up";
    public const string BrightnessDown = "mfd.hw.display.brightness.down";
    public const string DisplayPower = "mfd.hw.display.power.toggle";

    // Hardware axis / switch / encoder reserved FunctionIds (013.4+)
    // Compatible with PhysicalInputKind.Axis / Switch3Position validation rules.
    public const string AxisBrightness = "mfd.axis.brightness";
    public const string SwitchMode = "mfd.switch.mode";
    public const string HwEncoderInc = "mfd.hw.encoder.inc";
}
