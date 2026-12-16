using MFDConnect.Shared.Presentation;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>In-page FUEL sections (009.7 / 009.7A) — not separate catalogue routes.</summary>
public enum FuelSystemsSection
{
    Overview = 0,
    Tanks = 1,
    Flow = 2,
    Range = 3,
    Status = 4,
}

/// <summary>Stable domain action ids for FUEL (never HID button numbers).</summary>
public static class FuelSystemsActionIds
{
    public const string Overview = "fuel.overview";
    public const string Tanks = "fuel.tanks";
    public const string Flow = "fuel.flow";
    public const string Range = "fuel.range";
    public const string Status = "fuel.status";
}

/// <summary>In-page ELECTRICAL sections (009.7).</summary>
public enum ElectricalSystemsSection
{
    Overview = 0,
    Sources = 1,
    Buses = 2,
    Status = 3,
}

public static class ElectricalSystemsActionIds
{
    public const string Overview = "elec.overview";
    public const string Sources = "elec.sources";
    public const string Buses = "elec.buses";
    public const string Status = "elec.status";
}

/// <summary>In-page HYDRAULICS sections (009.7).</summary>
public enum HydraulicsSystemsSection
{
    Overview = 0,
    Circuits = 1,
    Status = 2,
}

public static class HydraulicsSystemsActionIds
{
    public const string Overview = "hyd.overview";
    public const string Circuits = "hyd.circuits";
    public const string Status = "hyd.status";
}

/// <summary>In-page GEAR sections (009.7).</summary>
public enum GearSystemsSection
{
    Overview = 0,
    Gear = 1,
    Brakes = 2,
    Status = 3,
}

public static class GearSystemsActionIds
{
    public const string Overview = "gear.overview";
    public const string Gear = "gear.gear";
    public const string Brakes = "gear.brakes";
    public const string Status = "gear.status";
}

/// <summary>Projected FUEL presentation model (009.7 / 009.7A).</summary>
public sealed record FuelSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow TotalQuantity,
    SystemsDisplayRow TotalCapacity,
    SystemsDisplayRow PercentFull,
    SystemsDisplayRow UsableQuantity,
    SystemsDisplayRow TotalFlow,
    SystemsDisplayRow Endurance,
    SystemsDisplayRow PumpTransfer,
    IReadOnlyList<SystemsIndexedItem> Tanks,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> FlowRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows,
    // 009.7A
    IReadOnlyList<SystemsDisplayRow> RangeRows,
    SystemsDisplayRow InstantConsumption,
    SystemsDisplayRow AverageShort,
    SystemsDisplayRow AverageStabilized,
    SystemsDisplayRow RangeEstimate);

/// <summary>Projected ELECTRICAL presentation model (009.7).</summary>
public sealed record ElectricalSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow MasterBattery,
    SystemsDisplayRow Alternator,
    SystemsDisplayRow BatteryVoltage,
    SystemsDisplayRow BusVoltage,
    SystemsDisplayRow CurrentLoad,
    SystemsDisplayRow ExternalPower,
    SystemsDisplayRow ExternalAvailable,
    IReadOnlyList<SystemsIndexedItem> Sources,
    IReadOnlyList<SystemsIndexedItem> Buses,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>Projected HYDRAULICS presentation model (009.7).</summary>
public sealed record HydraulicsSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    bool HasAnyCircuit,
    IReadOnlyList<SystemsIndexedItem> Circuits,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>Projected GEAR presentation model (009.7).</summary>
public sealed record GearSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow GlobalState,
    SystemsDisplayRow GearHandle,
    SystemsDisplayRow GearWarning,
    SystemsDisplayRow ParkingBrake,
    SystemsDisplayRow BrakeLeft,
    SystemsDisplayRow BrakeRight,
    SystemsDisplayRow Spoilers,
    SystemsDisplayRow OnGround,
    IReadOnlyList<SystemsIndexedItem> Legs,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> BrakeRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>In-page RADIO sections (009.8) — not separate catalogue routes.</summary>
public enum RadiosSystemsSection
{
    Overview = 0,
    Com = 1,
    Nav = 2,
    Xpdr = 3,
    Status = 4,
}

/// <summary>Stable domain action ids for RADIO (never HID button numbers).</summary>
public static class RadiosSystemsActionIds
{
    public const string Overview = "radio.overview";
    public const string Com = "radio.com";
    public const string Nav = "radio.nav";
    public const string Xpdr = "radio.xpdr";
    public const string Status = "radio.status";
}

/// <summary>In-page AUTOPILOT sections (009.8).</summary>
public enum AutopilotSystemsSection
{
    Overview = 0,
    Modes = 1,
    Targets = 2,
    Status = 3,
}

public static class AutopilotSystemsActionIds
{
    public const string Overview = "ap.overview";
    public const string Modes = "ap.modes";
    public const string Targets = "ap.targets";
    public const string Status = "ap.status";
}

/// <summary>Projected RADIO presentation model (009.8) — ready for future select/swap commands.</summary>
public sealed record RadiosSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow Com1Active,
    SystemsDisplayRow Com1Standby,
    SystemsDisplayRow Com2Active,
    SystemsDisplayRow Com2Standby,
    SystemsDisplayRow Nav1Active,
    SystemsDisplayRow Nav1Standby,
    SystemsDisplayRow Nav2Active,
    SystemsDisplayRow Nav2Standby,
    SystemsDisplayRow Adf,
    SystemsDisplayRow TransponderCode,
    SystemsDisplayRow TransponderIdent,
    SystemsDisplayRow TransponderState,
    SystemsDisplayRow Dme,
    IReadOnlyList<SystemsIndexedItem> ComRadios,
    IReadOnlyList<SystemsIndexedItem> NavRadios,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> XpdrRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>Projected AUTOPILOT presentation model (009.8) — ready for future mode/target commands.</summary>
public sealed record AutopilotSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow Master,
    SystemsDisplayRow FlightDirector,
    SystemsDisplayRow AltitudeHold,
    SystemsDisplayRow VerticalSpeed,
    SystemsDisplayRow AirspeedHold,
    SystemsDisplayRow HeadingHold,
    SystemsDisplayRow NavLock,
    SystemsDisplayRow ApproachHold,
    SystemsDisplayRow Backcourse,
    SystemsDisplayRow YawDamper,
    SystemsDisplayRow Autothrottle,
    SystemsDisplayRow SelectedAltitude,
    SystemsDisplayRow SelectedVerticalSpeed,
    SystemsDisplayRow SelectedHeading,
    SystemsDisplayRow SelectedAirspeed,
    SystemsDisplayRow SelectedMach,
    IReadOnlyList<SystemsIndexedItem> Modes,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> TargetRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>In-page HSI / NAVIGATION sections (009.9) — not separate catalogue routes.</summary>
public enum NavigationSystemsSection
{
    Overview = 0,
    Hsi = 1,
    Navigation = 2,
    Cdi = 3,
    Waypoint = 4,
    Wind = 5,
    Status = 6,
}

/// <summary>Stable domain action ids for HSI / NAVIGATION (never HID button numbers).</summary>
public static class NavigationSystemsActionIds
{
    public const string Overview = "nav.overview";
    public const string Hsi = "nav.hsi";
    public const string Navigation = "nav.navigation";
    public const string Cdi = "nav.cdi";
    public const string Waypoint = "nav.waypoint";
    public const string Wind = "nav.wind";
    public const string Status = "nav.status";
}

/// <summary>
/// Projected HSI / NAVIGATION presentation (009.9).
/// Shaped for future MAP overlay, NAV source select, CRS change, and military nav rose —
/// without requiring those features yet.
/// </summary>
public sealed record NavigationSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow HeadingMagnetic,
    SystemsDisplayRow HeadingTrue,
    SystemsDisplayRow Track,
    SystemsDisplayRow GroundTrack,
    SystemsDisplayRow Bearing,
    SystemsDisplayRow DesiredTrack,
    SystemsDisplayRow SelectedCourse,
    SystemsDisplayRow CdiHorizontal,
    SystemsDisplayRow GsiVertical,
    SystemsDisplayRow ToFrom,
    SystemsDisplayRow Nav1Source,
    SystemsDisplayRow Nav2Source,
    SystemsDisplayRow Dme,
    SystemsDisplayRow WaypointIdent,
    SystemsDisplayRow WaypointDistance,
    SystemsDisplayRow Eta,
    SystemsDisplayRow CrossTrack,
    SystemsDisplayRow WindDirection,
    SystemsDisplayRow WindVelocity,
    SystemsDisplayRow WindCorrection,
    SystemsDisplayRow Drift,
    IReadOnlyList<SystemsIndexedItem> NavSources,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> HsiRows,
    IReadOnlyList<SystemsDisplayRow> NavigationRows,
    IReadOnlyList<SystemsDisplayRow> CdiRows,
    IReadOnlyList<SystemsDisplayRow> WaypointRows,
    IReadOnlyList<SystemsDisplayRow> WindRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);

/// <summary>In-page ENVIRONMENT sections (010.0) — not separate catalogue routes.</summary>
public enum EnvironmentSystemsSection
{
    Overview = 0,
    Atmosphere = 1,
    Wind = 2,
    Weather = 3,
    Time = 4,
    Status = 5,
}

/// <summary>Stable domain action ids for ENVIRONMENT (never HID button numbers).</summary>
public static class EnvironmentSystemsActionIds
{
    public const string Overview = "env.overview";
    public const string Atmosphere = "env.atmosphere";
    public const string Wind = "env.wind";
    public const string Weather = "env.weather";
    public const string Time = "env.time";
    public const string Status = "env.status";
}

/// <summary>
/// Projected ENVIRONMENT presentation (010.0).
/// Prepared for future weather-radar overlay contracts — no MapLibre / radar rendering here.
/// </summary>
public sealed record EnvironmentSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    SystemsDisplayRow OutsideAirTemperature,
    SystemsDisplayRow StaticAirTemperature,
    SystemsDisplayRow SeaLevelPressure,
    SystemsDisplayRow AltimeterSetting,
    SystemsDisplayRow DensityAltitude,
    SystemsDisplayRow WindDirection,
    SystemsDisplayRow WindVelocity,
    SystemsDisplayRow WindX,
    SystemsDisplayRow WindY,
    SystemsDisplayRow WindZ,
    SystemsDisplayRow Gusts,
    SystemsDisplayRow WindCorrection,
    SystemsDisplayRow Visibility,
    SystemsDisplayRow CloudCover,
    SystemsDisplayRow CloudBase,
    SystemsDisplayRow Precipitation,
    SystemsDisplayRow Turbulence,
    SystemsDisplayRow Icing,
    SystemsDisplayRow InCloud,
    SystemsDisplayRow GeneralConditions,
    SystemsDisplayRow ZuluTime,
    SystemsDisplayRow LocalTime,
    SystemsDisplayRow Sunrise,
    SystemsDisplayRow Sunset,
    SystemsDisplayRow DayNight,
    IReadOnlyList<SystemsDisplayRow> OverviewRows,
    IReadOnlyList<SystemsDisplayRow> AtmosphereRows,
    IReadOnlyList<SystemsDisplayRow> WindRows,
    IReadOnlyList<SystemsDisplayRow> WeatherRows,
    IReadOnlyList<SystemsDisplayRow> TimeRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);
