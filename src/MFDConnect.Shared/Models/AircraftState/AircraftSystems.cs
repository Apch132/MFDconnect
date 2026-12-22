using Telemetry = MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.AircraftState;

/// <summary>
/// Domain projection of multi-domain systems (009.5). Mirrors transport
/// <see cref="Telemetry.AircraftSystemsState"/> with the same honesty rules.
/// </summary>
public sealed record AircraftSystems(
    AircraftFuel Fuel,
    AircraftElectrical Electrical,
    AircraftSystemsHydraulics Hydraulics,
    AircraftGearBrakes GearBrakes,
    AircraftAutopilot Autopilot,
    AircraftRadios Radios,
    AircraftLighting Lighting,
    AircraftWeightBalance Weight,
    AircraftSimulatorStatus Simulator,
    AircraftGroundOperations Ground,
    AircraftDynamicsExtras Dynamics);

public sealed record AircraftFuel(
    Telemetry.TelemetryValue<double> TotalQuantityGallons,
    Telemetry.TelemetryValue<double> TotalCapacityGallons,
    Telemetry.TelemetryValue<double> TotalWeightPounds,
    Telemetry.TelemetryValue<double> PercentFull,
    Telemetry.TelemetryValue<double> LeftMainLevel,
    Telemetry.TelemetryValue<double> RightMainLevel,
    Telemetry.TelemetryValue<double> CenterLevel,
    // 009.7A trailing cells
    Telemetry.TelemetryValue<double> SelectedQuantityGallons,
    Telemetry.TelemetryValue<double> TotalFlowPoundsPerHour,
    Telemetry.TelemetryValue<double> LeftMainQuantity,
    Telemetry.TelemetryValue<double> RightMainQuantity,
    Telemetry.TelemetryValue<double> CenterQuantity,
    Telemetry.TelemetryValue<int> Crossfeed,
    Telemetry.TelemetryValue<bool> AnyFuelPumpOn,
    Telemetry.TelemetryValue<bool> UnlimitedFuelMode);

public sealed record AircraftElectrical(
    Telemetry.TelemetryValue<bool> MasterBattery,
    Telemetry.TelemetryValue<bool> AvionicsMaster,
    Telemetry.TelemetryValue<bool> Alternator,
    Telemetry.TelemetryValue<double> BatteryVoltage,
    Telemetry.TelemetryValue<double> MainBusVoltage,
    Telemetry.TelemetryValue<bool> ExternalPowerOn,
    Telemetry.TelemetryValue<bool> ExternalPowerAvailable,
    // 010.2G trailing cell
    Telemetry.TelemetryValue<double> BatteryLoad);

public sealed record AircraftSystemsHydraulics(
    Telemetry.TelemetryValue<double> HydraulicPressure,
    Telemetry.TelemetryValue<double> CabinAltitudeFeet,
    Telemetry.TelemetryValue<double> PressureDifferential,
    Telemetry.TelemetryValue<double> OxygenPercent,
    // 010.2G trailing cell
    Telemetry.TelemetryValue<double> HydraulicReservoirPct,
    Telemetry.TelemetryValue<bool> HydraulicPumpSwitch = default);

public sealed record AircraftGearBrakes(
    Telemetry.TelemetryValue<bool> GearHandleDown,
    Telemetry.TelemetryValue<double> GearCenterPosition,
    Telemetry.TelemetryValue<double> GearLeftPosition,
    Telemetry.TelemetryValue<double> GearRightPosition,
    Telemetry.TelemetryValue<bool> ParkingBrakeSet,
    Telemetry.TelemetryValue<bool> AntiskidActive,
    // 010.2G trailing cells
    Telemetry.TelemetryValue<double> BrakeLeftPct,
    Telemetry.TelemetryValue<double> BrakeRightPct,
    Telemetry.TelemetryValue<int> GearWarning = default);

public sealed record AircraftAutopilot(
    Telemetry.TelemetryValue<bool> Master,
    Telemetry.TelemetryValue<bool> FlightDirector,
    Telemetry.TelemetryValue<bool> HeadingLock,
    Telemetry.TelemetryValue<double> SelectedHeadingDegrees,
    Telemetry.TelemetryValue<bool> AltitudeLock,
    Telemetry.TelemetryValue<double> SelectedAltitudeFeet,
    Telemetry.TelemetryValue<bool> ApproachHold,
    Telemetry.TelemetryValue<bool> AutothrottleArm,
    // 009.8 trailing cells
    Telemetry.TelemetryValue<bool> VerticalHold,
    Telemetry.TelemetryValue<double> SelectedVerticalSpeedFpm,
    Telemetry.TelemetryValue<bool> AirspeedHold,
    Telemetry.TelemetryValue<double> SelectedAirspeedKnots,
    Telemetry.TelemetryValue<bool> MachHold,
    Telemetry.TelemetryValue<bool> Nav1Lock,
    Telemetry.TelemetryValue<bool> GlideslopeHold,
    Telemetry.TelemetryValue<bool> Backcourse = default,
    Telemetry.TelemetryValue<bool> YawDamper = default,
    Telemetry.TelemetryValue<double> MachTarget = default);

public sealed record AircraftRadios(
    Telemetry.TelemetryValue<double> Com1ActiveMhz,
    Telemetry.TelemetryValue<double> Com1StandbyMhz,
    Telemetry.TelemetryValue<double> Nav1ActiveMhz,
    Telemetry.TelemetryValue<int> TransponderCode,
    Telemetry.TelemetryValue<string> GpsNextWaypoint,
    Telemetry.TelemetryValue<double> GpsDistanceNm,
    Telemetry.TelemetryValue<double> GpsCrossTrackNm,
    // 009.8 trailing cells
    Telemetry.TelemetryValue<double> Com2ActiveMhz,
    Telemetry.TelemetryValue<double> Com2StandbyMhz,
    Telemetry.TelemetryValue<double> Nav1StandbyMhz,
    Telemetry.TelemetryValue<double> Nav2ActiveMhz,
    Telemetry.TelemetryValue<double> AdfActiveKhz,
    Telemetry.TelemetryValue<int> TransponderState,
    Telemetry.TelemetryValue<double> NavDmeNm,
    // 009.9 trailing cells — HSI / NAV instrument crumbs
    Telemetry.TelemetryValue<double> NavObsDegrees,
    Telemetry.TelemetryValue<double> NavCdi,
    Telemetry.TelemetryValue<double> NavGsi,
    Telemetry.TelemetryValue<double> GpsWpBearingDegrees,
    Telemetry.TelemetryValue<double> GpsWpDesiredTrackDegrees,
    Telemetry.TelemetryValue<double> Nav2StandbyMhz = default,
    Telemetry.TelemetryValue<bool> TransponderIdent = default,
    Telemetry.TelemetryValue<bool> NavHasDme = default,
    Telemetry.TelemetryValue<int> NavToFrom = default,
    Telemetry.TelemetryValue<double> GpsCdiNeedle = default,
    Telemetry.TelemetryValue<double> GpsNextLatitude = default, Telemetry.TelemetryValue<double> GpsNextLongitude = default);

public sealed record AircraftLighting(
    Telemetry.TelemetryValue<bool> Navigation,
    Telemetry.TelemetryValue<bool> Beacon,
    Telemetry.TelemetryValue<bool> Strobe,
    Telemetry.TelemetryValue<bool> Landing,
    Telemetry.TelemetryValue<bool> Taxi,
    Telemetry.TelemetryValue<bool> Panel);

public sealed record AircraftWeightBalance(
    Telemetry.TelemetryValue<double> TotalWeightPounds,
    Telemetry.TelemetryValue<double> CgPercent,
    Telemetry.TelemetryValue<double> EmptyWeightPounds,
    Telemetry.TelemetryValue<double> MaxGrossWeightPounds);

public sealed record AircraftSimulatorStatus(
    Telemetry.TelemetryValue<double> SimulationRate,
    Telemetry.TelemetryValue<bool> SlewActive,
    Telemetry.TelemetryValue<bool> SimDisabled,
    Telemetry.TelemetryValue<int> CrashFlag);

public sealed record AircraftGroundOperations(
    Telemetry.TelemetryValue<bool> PushbackAttached,
    Telemetry.TelemetryValue<bool> PushbackAvailable,
    Telemetry.TelemetryValue<double> ExitOpenPercent,
    Telemetry.TelemetryValue<bool> ExternalPowerOn);

public sealed record AircraftDynamicsExtras(
    Telemetry.TelemetryValue<double> Mach,
    Telemetry.TelemetryValue<double> AngleOfAttackDegrees,
    Telemetry.TelemetryValue<double> GForce,
    Telemetry.TelemetryValue<double> TurnCoordinatorBall,
    Telemetry.TelemetryValue<double> FlapsHandlePercent,
    Telemetry.TelemetryValue<double> SpoilersHandlePercent);
