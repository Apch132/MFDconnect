using System.Collections.Immutable;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure, deterministic projection from the 006 kernel snapshot to the 007 domain aggregate.
/// Preserves per-field <see cref="TelemetryValue{T}"/> honesty — never invents values.
/// </summary>
public static class AircraftStateProjector
{
    public static DomainAircraftState Project(
        AircraftStateSnapshot snapshot,
        SimulatorConnectionState connectionState,
        DateTimeOffset? publishedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var published = publishedAtUtc ?? DateTimeOffset.UtcNow;
        var assessment = AircraftDegradationPolicy.Evaluate(connectionState, snapshot);

        return new DomainAircraftState(
            Metadata: new AircraftStateMetadata(
                Sequence: snapshot.Metadata.Sequence,
                PublishedAtUtc: published,
                SourceCapturedAtUtc: snapshot.Metadata.CapturedAtUtc,
                SourceTimestampUtc: snapshot.Metadata.SourceTimestampUtc,
                SourcePublishHz: snapshot.Metadata.SourcePublishHz)
            {
                AcquisitionGeneration = snapshot.Metadata.AcquisitionGeneration,
                MotionSequence = snapshot.Metadata.MotionSequence
            },
            Meta: new AircraftStateMeta(
                connectionState,
                assessment.Availability,
                assessment.Degradation),
            Identity: new AircraftIdentity(
                snapshot.Session.Title,
                snapshot.Session.AircraftTitle,
                snapshot.Session.AtcId,
                snapshot.Session.IsReplay),
            Time: new AircraftTime(
                snapshot.Time.ZuluTime,
                snapshot.Time.LocalTime),
            Attitude: new AircraftAttitude(
                snapshot.Position.PitchDegrees,
                snapshot.Position.BankDegrees,
                snapshot.Position.HeadingTrueDegrees,
                snapshot.Position.HeadingMagneticDegrees),
            Position: new AircraftPosition(
                snapshot.Position.LatitudeDegrees,
                snapshot.Position.LongitudeDegrees,
                snapshot.Position.AltitudeFeet),
            Speeds: new AircraftSpeedGroup(
                snapshot.Speeds.IndicatedAirspeedKnots,
                snapshot.Speeds.TrueAirspeedKnots,
                snapshot.Speeds.GroundSpeedKnots,
                snapshot.Speeds.VerticalSpeedFeetPerMinute),
            Altitude: new AircraftAltitudeGroup(
                snapshot.Altitude.IndicatedAltitudeFeet,
                snapshot.Altitude.RadioAltitudeFeet,
                snapshot.Altitude.PressureAltitudeFeet),
            Environment: new AircraftEnvironmentGroup(
                snapshot.Environment.WindVelocityKnots,
                snapshot.Environment.WindDirectionDegreesTrue,
                snapshot.Environment.AmbientTemperatureCelsius,
                snapshot.Environment.SeaLevelPressureMillibars,
                snapshot.Environment.AltimeterSettingMillibars,
                snapshot.Environment.WindXKnots,
                snapshot.Environment.WindYKnots,
                snapshot.Environment.WindZKnots,
                snapshot.Environment.VisibilityMeters,
                snapshot.Environment.PrecipRate,
                snapshot.Environment.PrecipState,
                snapshot.Environment.InCloud,
                snapshot.Environment.StructuralIcePercent),
            FlightPhase: new AircraftPhase(snapshot.FlightPhase.SurfaceState),
            Engines: new AircraftEngines(
                snapshot.Engines.EngineCount,
                snapshot.Engines.GenericPowerNormalized.ToImmutableArray(),
                snapshot.Engines.CombustionOrEmpty.ToImmutableArray(),
                snapshot.Engines.ThrottleOrEmpty.ToImmutableArray(),
                snapshot.Engines.EngineGroupLabel,
                snapshot.Engines.EngineType,
                snapshot.Engines.ChannelsOrEmpty.ToImmutableArray(),
                snapshot.Engines.Apu,
                snapshot.Engines.RotorRpmPct,
                snapshot.Engines.TailRotorPitchPct),
            FlightControls: new AircraftFlightControls(
                snapshot.FlightControls.ElevatorNormalized,
                snapshot.FlightControls.AileronNormalized,
                snapshot.FlightControls.RudderNormalized,
                snapshot.FlightControls.ElevatorTrimNormalized),
            Navigation: new AircraftNavigation(
                snapshot.Navigation.NextWaypointIdent,
                snapshot.Navigation.DistanceToWaypointNauticalMiles,
                snapshot.Navigation.GpsModeLabel),
            Systems: ProjectSystems(snapshot.Systems));
    }

    private static AircraftSystems? ProjectSystems(AircraftSystemsState? systems)
    {
        if (systems is null)
        {
            return null;
        }

        return new AircraftSystems(
            Fuel: new AircraftFuel(
                systems.Fuel.TotalQuantityGallons,
                systems.Fuel.TotalCapacityGallons,
                systems.Fuel.TotalWeightPounds,
                systems.Fuel.PercentFull,
                systems.Fuel.LeftMainLevel,
                systems.Fuel.RightMainLevel,
                systems.Fuel.CenterLevel,
                systems.Fuel.SelectedQuantityGallons,
                systems.Fuel.TotalFlowPoundsPerHour,
                systems.Fuel.LeftMainQuantity,
                systems.Fuel.RightMainQuantity,
                systems.Fuel.CenterQuantity,
                systems.Fuel.Crossfeed,
                systems.Fuel.AnyFuelPumpOn,
                systems.Fuel.UnlimitedFuelMode),
            Electrical: new AircraftElectrical(
                systems.Electrical.MasterBattery,
                systems.Electrical.AvionicsMaster,
                systems.Electrical.Alternator,
                systems.Electrical.BatteryVoltage,
                systems.Electrical.MainBusVoltage,
                systems.Electrical.ExternalPowerOn,
                systems.Electrical.ExternalPowerAvailable,
                systems.Electrical.BatteryLoad),
            Hydraulics: new AircraftSystemsHydraulics(
                systems.Systems.HydraulicPressure,
                systems.Systems.CabinAltitudeFeet,
                systems.Systems.PressureDifferential,
                systems.Systems.OxygenPercent,
                systems.Systems.HydraulicReservoirPct,
                systems.Systems.HydraulicPumpSwitch),
            GearBrakes: new AircraftGearBrakes(
                systems.GearBrakes.GearHandleDown,
                systems.GearBrakes.GearCenterPosition,
                systems.GearBrakes.GearLeftPosition,
                systems.GearBrakes.GearRightPosition,
                systems.GearBrakes.ParkingBrakeSet,
                systems.GearBrakes.AntiskidActive,
                systems.GearBrakes.BrakeLeftPct,
                systems.GearBrakes.BrakeRightPct,
                systems.GearBrakes.GearWarning),
            Autopilot: new AircraftAutopilot(
                systems.Autopilot.Master,
                systems.Autopilot.FlightDirector,
                systems.Autopilot.HeadingLock,
                systems.Autopilot.SelectedHeadingDegrees,
                systems.Autopilot.AltitudeLock,
                systems.Autopilot.SelectedAltitudeFeet,
                systems.Autopilot.ApproachHold,
                systems.Autopilot.AutothrottleArm,
                systems.Autopilot.VerticalHold,
                systems.Autopilot.SelectedVerticalSpeedFpm,
                systems.Autopilot.AirspeedHold,
                systems.Autopilot.SelectedAirspeedKnots,
                systems.Autopilot.MachHold,
                systems.Autopilot.Nav1Lock,
                systems.Autopilot.GlideslopeHold,
                systems.Autopilot.Backcourse,
                systems.Autopilot.YawDamper,
                systems.Autopilot.MachTarget),
            Radios: new AircraftRadios(
                systems.Radios.Com1ActiveMhz,
                systems.Radios.Com1StandbyMhz,
                systems.Radios.Nav1ActiveMhz,
                systems.Radios.TransponderCode,
                systems.Radios.GpsNextWaypoint,
                systems.Radios.GpsDistanceNm,
                systems.Radios.GpsCrossTrackNm,
                systems.Radios.Com2ActiveMhz,
                systems.Radios.Com2StandbyMhz,
                systems.Radios.Nav1StandbyMhz,
                systems.Radios.Nav2ActiveMhz,
                systems.Radios.AdfActiveKhz,
                systems.Radios.TransponderState,
                systems.Radios.NavDmeNm,
                systems.Radios.NavObsDegrees,
                systems.Radios.NavCdi,
                systems.Radios.NavGsi,
                systems.Radios.GpsWpBearingDegrees,
                systems.Radios.GpsWpDesiredTrackDegrees,
                systems.Radios.Nav2StandbyMhz,
                systems.Radios.TransponderIdent,
                systems.Radios.NavHasDme,
                systems.Radios.NavToFrom,
                systems.Radios.GpsCdiNeedle, systems.Radios.GpsNextLatitude, systems.Radios.GpsNextLongitude),
            Lighting: new AircraftLighting(
                systems.Lighting.Navigation,
                systems.Lighting.Beacon,
                systems.Lighting.Strobe,
                systems.Lighting.Landing,
                systems.Lighting.Taxi,
                systems.Lighting.Panel),
            Weight: new AircraftWeightBalance(
                systems.Weight.TotalWeightPounds,
                systems.Weight.CgPercent,
                systems.Weight.EmptyWeightPounds,
                systems.Weight.MaxGrossWeightPounds),
            Simulator: new AircraftSimulatorStatus(
                systems.Simulator.SimulationRate,
                systems.Simulator.SlewActive,
                systems.Simulator.SimDisabled,
                systems.Simulator.CrashFlag),
            Ground: new AircraftGroundOperations(
                systems.Ground.PushbackAttached,
                systems.Ground.PushbackAvailable,
                systems.Ground.ExitOpenPercent,
                systems.Ground.ExternalPowerOn),
            Dynamics: new AircraftDynamicsExtras(
                systems.Dynamics.Mach,
                systems.Dynamics.AngleOfAttackDegrees,
                systems.Dynamics.GForce,
                systems.Dynamics.TurnCoordinatorBall,
                systems.Dynamics.FlapsHandlePercent,
                systems.Dynamics.SpoilersHandlePercent));
    }

    /// <summary>
    /// Recomputes only aggregate <see cref="AircraftStateMeta"/> after a connection transition.
    /// Field cells and sequence metadata are preserved unchanged.
    /// </summary>
    public static DomainAircraftState RebindMeta(
        DomainAircraftState state,
        SimulatorConnectionState connectionState,
        DateTimeOffset? publishedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        var assessment = AircraftDegradationPolicy.Evaluate(connectionState, state);
        var published = publishedAtUtc ?? DateTimeOffset.UtcNow;

        return state with
        {
            Metadata = state.Metadata with { PublishedAtUtc = published },
            Meta = new AircraftStateMeta(
                connectionState,
                assessment.Availability,
                assessment.Degradation),
        };
    }
}
