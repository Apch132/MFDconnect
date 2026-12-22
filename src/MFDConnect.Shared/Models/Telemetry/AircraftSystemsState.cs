using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Typed multi-domain systems bag published alongside the aircraft kernel (009.5).
/// Optional on snapshots — Fake / older paths may leave it null.
/// </summary>
public sealed record AircraftSystemsState(
    AircraftFuelSystems Fuel,
    AircraftElectricalSystems Electrical,
    AircraftHydraulicPressurizationSystems Systems,
    AircraftGearBrakesSystems GearBrakes,
    AircraftAutopilotSystems Autopilot,
    AircraftRadioSystems Radios,
    AircraftLightingSystems Lighting,
    AircraftWeightBalanceSystems Weight,
    AircraftSimulatorStatusSystems Simulator,
    AircraftGroundOperationsSystems Ground,
    AircraftFlightDynamicsExtras Dynamics);

public sealed record AircraftFuelSystems(
    TelemetryValue<double> TotalQuantityGallons,
    TelemetryValue<double> TotalCapacityGallons,
    TelemetryValue<double> TotalWeightPounds,
    TelemetryValue<double> PercentFull,
    TelemetryValue<double> LeftMainLevel,
    TelemetryValue<double> RightMainLevel,
    TelemetryValue<double> CenterLevel,
    // 009.7A trailing fields
    TelemetryValue<double> SelectedQuantityGallons,
    TelemetryValue<double> TotalFlowPoundsPerHour,
    TelemetryValue<double> LeftMainQuantity,
    TelemetryValue<double> RightMainQuantity,
    TelemetryValue<double> CenterQuantity,
    TelemetryValue<int> Crossfeed,
    TelemetryValue<bool> AnyFuelPumpOn,
    TelemetryValue<bool> UnlimitedFuelMode);

public sealed record AircraftElectricalSystems(
    TelemetryValue<bool> MasterBattery,
    TelemetryValue<bool> AvionicsMaster,
    TelemetryValue<bool> Alternator,
    TelemetryValue<double> BatteryVoltage,
    TelemetryValue<double> MainBusVoltage,
    TelemetryValue<bool> ExternalPowerOn,
    TelemetryValue<bool> ExternalPowerAvailable,
    // 010.2G trailing cell
    TelemetryValue<double> BatteryLoad);

public sealed record AircraftHydraulicPressurizationSystems(
    TelemetryValue<double> HydraulicPressure,
    TelemetryValue<double> CabinAltitudeFeet,
    TelemetryValue<double> PressureDifferential,
    TelemetryValue<double> OxygenPercent,
    // 010.2G trailing cell
    TelemetryValue<double> HydraulicReservoirPct,
    TelemetryValue<bool> HydraulicPumpSwitch = default);

public sealed record AircraftGearBrakesSystems(
    TelemetryValue<bool> GearHandleDown,
    TelemetryValue<double> GearCenterPosition,
    TelemetryValue<double> GearLeftPosition,
    TelemetryValue<double> GearRightPosition,
    TelemetryValue<bool> ParkingBrakeSet,
    TelemetryValue<bool> AntiskidActive,
    // 010.2G trailing cells
    TelemetryValue<double> BrakeLeftPct,
    TelemetryValue<double> BrakeRightPct,
    TelemetryValue<int> GearWarning = default);

public sealed record AircraftAutopilotSystems(
    TelemetryValue<bool> Master,
    TelemetryValue<bool> FlightDirector,
    TelemetryValue<bool> HeadingLock,
    TelemetryValue<double> SelectedHeadingDegrees,
    TelemetryValue<bool> AltitudeLock,
    TelemetryValue<double> SelectedAltitudeFeet,
    TelemetryValue<bool> ApproachHold,
    TelemetryValue<bool> AutothrottleArm,
    // 009.8 trailing cells
    TelemetryValue<bool> VerticalHold,
    TelemetryValue<double> SelectedVerticalSpeedFpm,
    TelemetryValue<bool> AirspeedHold,
    TelemetryValue<double> SelectedAirspeedKnots,
    TelemetryValue<bool> MachHold,
    TelemetryValue<bool> Nav1Lock,
    TelemetryValue<bool> GlideslopeHold,
    TelemetryValue<bool> Backcourse = default,
    TelemetryValue<bool> YawDamper = default,
    TelemetryValue<double> MachTarget = default);

public sealed record AircraftRadioSystems(
    TelemetryValue<double> Com1ActiveMhz,
    TelemetryValue<double> Com1StandbyMhz,
    TelemetryValue<double> Nav1ActiveMhz,
    TelemetryValue<int> TransponderCode,
    TelemetryValue<string> GpsNextWaypoint,
    TelemetryValue<double> GpsDistanceNm,
    TelemetryValue<double> GpsCrossTrackNm,
    // 009.8 trailing cells
    TelemetryValue<double> Com2ActiveMhz,
    TelemetryValue<double> Com2StandbyMhz,
    TelemetryValue<double> Nav1StandbyMhz,
    TelemetryValue<double> Nav2ActiveMhz,
    TelemetryValue<double> AdfActiveKhz,
    TelemetryValue<int> TransponderState,
    TelemetryValue<double> NavDmeNm,
    // 009.9 trailing cells — HSI / NAV instrument crumbs
    TelemetryValue<double> NavObsDegrees,
    TelemetryValue<double> NavCdi,
    TelemetryValue<double> NavGsi,
    TelemetryValue<double> GpsWpBearingDegrees,
    TelemetryValue<double> GpsWpDesiredTrackDegrees,
    TelemetryValue<double> Nav2StandbyMhz = default,
    TelemetryValue<bool> TransponderIdent = default,
    TelemetryValue<bool> NavHasDme = default,
    TelemetryValue<int> NavToFrom = default,
    TelemetryValue<double> GpsCdiNeedle = default,
    TelemetryValue<double> GpsNextLatitude = default, TelemetryValue<double> GpsNextLongitude = default);

public sealed record AircraftLightingSystems(
    TelemetryValue<bool> Navigation,
    TelemetryValue<bool> Beacon,
    TelemetryValue<bool> Strobe,
    TelemetryValue<bool> Landing,
    TelemetryValue<bool> Taxi,
    TelemetryValue<bool> Panel);

public sealed record AircraftWeightBalanceSystems(
    TelemetryValue<double> TotalWeightPounds,
    TelemetryValue<double> CgPercent,
    TelemetryValue<double> EmptyWeightPounds,
    TelemetryValue<double> MaxGrossWeightPounds);

public sealed record AircraftSimulatorStatusSystems(
    TelemetryValue<double> SimulationRate,
    TelemetryValue<bool> SlewActive,
    TelemetryValue<bool> SimDisabled,
    TelemetryValue<int> CrashFlag);

public sealed record AircraftGroundOperationsSystems(
    TelemetryValue<bool> PushbackAttached,
    TelemetryValue<bool> PushbackAvailable,
    TelemetryValue<double> ExitOpenPercent,
    TelemetryValue<bool> ExternalPowerOn);

public sealed record AircraftFlightDynamicsExtras(
    TelemetryValue<double> Mach,
    TelemetryValue<double> AngleOfAttackDegrees,
    TelemetryValue<double> GForce,
    TelemetryValue<double> TurnCoordinatorBall,
    TelemetryValue<double> FlapsHandlePercent,
    TelemetryValue<double> SpoilersHandlePercent);
