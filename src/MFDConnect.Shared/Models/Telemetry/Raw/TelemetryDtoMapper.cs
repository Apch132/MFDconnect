using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Pure raw-frame → Shared DTO mapper. No mutable global state, no UI, no SDK.
/// Reused by the Fake provider and the SimConnect adapter.
/// </summary>
internal static class TelemetryDtoMapper
{
    public static AircraftStateSnapshot Map(
        RawTelemetryFrame frame,
        long publishSequence,
        DateTimeOffset capturedAtUtc,
        double? publishHz,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (publishSequence < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(publishSequence));
        }

        if (freshnessWindow <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(freshnessWindow));
        }

        var normalized = RawTelemetryNormalizer.Normalize(frame);

        TelemetryValue<T> MapCell<T>(RawTelemetryValue<T> raw) =>
            MapValue(raw, freshnessNowUtc, freshnessWindow);

        TelemetryValue<AircraftSurfaceState> surface = MapSurface(normalized.OnGround, freshnessNowUtc, freshnessWindow);

        var engines = MapEngines(normalized, freshnessNowUtc, freshnessWindow);

        return new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(
                Sequence: publishSequence,
                CapturedAtUtc: capturedAtUtc,
                SourceTimestampUtc: normalized.SourceTimestampUtc,
                SourcePublishHz: publishHz),
            Session: new SimulatorSessionIdentity(
                MapCell(normalized.SessionTitle),
                MapCell(normalized.AircraftTitle),
                MapCell(normalized.AtcId),
                MapCell(normalized.IsReplay)),
            Time: new SimulatorTimeData(
                MapCell(normalized.ZuluTime),
                MapCell(normalized.LocalTime)),
            Position: new AircraftPositionOrientation(
                MapCell(normalized.LatitudeDegrees),
                MapCell(normalized.LongitudeDegrees),
                MapCell(normalized.AltitudeFeet),
                MapCell(normalized.PitchDegrees),
                MapCell(normalized.BankDegrees),
                MapCell(normalized.HeadingTrueDegrees),
                MapCell(normalized.HeadingMagneticDegrees)),
            Speeds: new AircraftSpeeds(
                MapCell(normalized.IndicatedAirspeedKnots),
                MapCell(normalized.TrueAirspeedKnots),
                MapCell(normalized.GroundSpeedKnots),
                MapCell(normalized.VerticalSpeedFeetPerMinute)),
            Altitude: new AircraftAltitude(
                MapCell(normalized.IndicatedAltitudeFeet),
                MapCell(normalized.RadioAltitudeFeet),
                MapCell(normalized.PressureAltitudeFeet)),
            Environment: new AircraftEnvironment(
                MapCell(normalized.WindVelocityKnots),
                MapCell(normalized.WindDirectionDegreesTrue),
                MapCell(normalized.AmbientTemperatureCelsius),
                MapCell(normalized.SeaLevelPressureMillibars),
                MapCell(OrAbsent(normalized.AltimeterSettingMillibars)),
                MapCell(OrAbsent(normalized.WindXKnots)),
                MapCell(OrAbsent(normalized.WindYKnots)),
                MapCell(OrAbsent(normalized.WindZKnots)),
                MapCell(OrAbsent(normalized.VisibilityMeters)),
                MapCell(OrAbsent(normalized.PrecipRate)),
                MapCell(OrAbsent(normalized.PrecipState)),
                MapCell(OrAbsent(normalized.InCloud)),
                MapCell(OrAbsent(normalized.StructuralIcePercent))),
            FlightPhase: new AircraftFlightPhase(surface),
            Engines: engines,
            FlightControls: new AircraftFlightControlsGeneric(
                MapCell(normalized.ElevatorNormalized),
                MapCell(normalized.AileronNormalized),
                MapCell(normalized.RudderNormalized),
                MapCell(normalized.ElevatorTrimNormalized)),
            Navigation: new AircraftBasicNavigation(
                MapCell(normalized.NextWaypointIdent),
                MapCell(normalized.DistanceToWaypointNauticalMiles),
                MapCell(normalized.GpsModeLabel)),
            Systems: MapSystems(normalized.Systems, freshnessNowUtc, freshnessWindow));
    }

    internal static AircraftSystemsState? MapSystems(
        RawSystemsFrame? systems,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow)
    {
        if (systems is null)
        {
            return null;
        }

        TelemetryValue<T> MapCell<T>(RawTelemetryValue<T> raw) =>
            MapValue(raw, freshnessNowUtc, freshnessWindow);

        return new AircraftSystemsState(
            Fuel: new AircraftFuelSystems(
                MapCell(systems.FuelTotalQuantityGallons),
                MapCell(systems.FuelTotalCapacityGallons),
                MapCell(systems.FuelTotalWeightPounds),
                MapCell(systems.FuelPercentFull),
                MapCell(systems.FuelLeftMainLevel),
                MapCell(systems.FuelRightMainLevel),
                MapCell(systems.FuelCenterLevel),
                MapCell(systems.FuelSelectedQuantityGallons),
                MapCell(systems.FuelTotalFlowPoundsPerHour),
                MapCell(systems.FuelLeftMainQuantityGallons),
                MapCell(systems.FuelRightMainQuantityGallons),
                MapCell(systems.FuelCenterQuantityGallons),
                MapCell(systems.FuelCrossfeed),
                MapCell(systems.AnyFuelPumpOn),
                MapCell(systems.UnlimitedFuel)),
            Electrical: new AircraftElectricalSystems(
                MapCell(systems.MasterBattery),
                MapCell(systems.AvionicsMaster),
                MapCell(systems.Alternator),
                MapCell(systems.BatteryVoltage),
                MapCell(systems.MainBusVoltage),
                MapCell(systems.ExternalPowerOn),
                MapCell(systems.ExternalPowerAvailable),
                MapCell(systems.BatteryLoad)),
            Systems: new AircraftHydraulicPressurizationSystems(
                MapCell(systems.HydraulicPressure),
                MapCell(systems.CabinAltitudeFeet),
                MapCell(systems.PressureDifferential),
                MapCell(systems.OxygenPercent),
                MapCell(systems.HydraulicReservoirPct),
                MapCell(systems.HydraulicPumpSwitch)),
            GearBrakes: new AircraftGearBrakesSystems(
                MapCell(systems.GearHandleDown),
                MapCell(systems.GearCenterPosition),
                MapCell(systems.GearLeftPosition),
                MapCell(systems.GearRightPosition),
                MapCell(systems.ParkingBrakeSet),
                MapCell(systems.AntiskidActive),
                MapCell(systems.BrakeLeftPct),
                MapCell(systems.BrakeRightPct),
                MapCell(systems.GearWarning)),
            Autopilot: new AircraftAutopilotSystems(
                MapCell(systems.AutopilotMaster),
                MapCell(systems.FlightDirector),
                MapCell(systems.HeadingLock),
                MapCell(systems.SelectedHeadingDegrees),
                MapCell(systems.AltitudeLock),
                MapCell(systems.SelectedAltitudeFeet),
                MapCell(systems.ApproachHold),
                MapCell(systems.AutothrottleArm),
                MapCell(systems.VerticalHold),
                MapCell(systems.SelectedVerticalSpeedFpm),
                MapCell(systems.AirspeedHold),
                MapCell(systems.SelectedAirspeedKnots),
                MapCell(systems.MachHold),
                MapCell(systems.Nav1Lock),
                MapCell(systems.GlideslopeHold),
                MapCell(systems.Backcourse),
                MapCell(systems.YawDamper),
                MapCell(systems.MachTarget)),
            Radios: new AircraftRadioSystems(
                MapCell(systems.Com1ActiveMhz),
                MapCell(systems.Com1StandbyMhz),
                MapCell(systems.Nav1ActiveMhz),
                MapCell(systems.TransponderCode),
                MapCell(systems.GpsNextWaypoint),
                MapCell(systems.GpsDistanceNm),
                MapCell(systems.GpsCrossTrackNm),
                MapCell(systems.Com2ActiveMhz),
                MapCell(systems.Com2StandbyMhz),
                MapCell(systems.Nav1StandbyMhz),
                MapCell(systems.Nav2ActiveMhz),
                MapCell(systems.AdfActiveKhz),
                MapCell(systems.TransponderState),
                MapCell(systems.NavDmeNm),
                MapCell(systems.NavObsDegrees),
                MapCell(systems.NavCdi),
                MapCell(systems.NavGsi),
                MapCell(systems.GpsWpBearingDegrees),
                MapCell(systems.GpsWpDesiredTrackDegrees),
                MapCell(systems.Nav2StandbyMhz),
                MapCell(systems.TransponderIdent),
                MapCell(systems.NavHasDme),
                MapCell(systems.NavToFrom),
                MapCell(OrAbsent(systems.GpsCdiNeedle)),
                MapCell(OrAbsent(systems.GpsNextLatitude)), MapCell(OrAbsent(systems.GpsNextLongitude))),
            Lighting: new AircraftLightingSystems(
                MapCell(systems.LightNavigation),
                MapCell(systems.LightBeacon),
                MapCell(systems.LightStrobe),
                MapCell(systems.LightLanding),
                MapCell(systems.LightTaxi),
                MapCell(systems.LightPanel)),
            Weight: new AircraftWeightBalanceSystems(
                MapCell(systems.TotalWeightPounds),
                MapCell(systems.CgPercent),
                MapCell(systems.EmptyWeightPounds),
                MapCell(systems.MaxGrossWeightPounds)),
            Simulator: new AircraftSimulatorStatusSystems(
                MapCell(systems.SimulationRate),
                MapCell(systems.SlewActive),
                MapCell(systems.SimDisabled),
                MapCell(systems.CrashFlag)),
            Ground: new AircraftGroundOperationsSystems(
                MapCell(systems.PushbackAttached),
                MapCell(systems.PushbackAvailable),
                MapCell(systems.ExitOpenPercent),
                MapCell(systems.ExternalPowerOn)),
            Dynamics: new AircraftFlightDynamicsExtras(
                MapCell(systems.Mach),
                MapCell(systems.AngleOfAttackDegrees),
                MapCell(systems.GForce),
                MapCell(systems.TurnCoordinatorBall),
                MapCell(systems.FlapsHandlePercent),
                MapCell(systems.SpoilersHandlePercent)));
    }

    internal static AircraftEnginesGeneric MapEngines(
        RawTelemetryFrame normalized,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow)
    {
        TelemetryValue<T> MapCell<T>(RawTelemetryValue<T> raw) =>
            MapValue(raw, freshnessNowUtc, freshnessWindow);

        var powerChannels = normalized.EnginePowerChannels;
        var throttleChannels = normalized.EngineThrottleChannels;
        var combustionChannels = normalized.EngineCombustionChannels;
        var detailChannels = normalized.EngineDetailChannels;
        var engineType = MapCell(OrAbsent(normalized.EngineType));

        AircraftEngineChannel[] MapDetails(int count)
        {
            var channels = new AircraftEngineChannel[count];
            for (var i = 0; i < count; i++)
            {
                if (detailChannels is not null && i < detailChannels.Count)
                {
                    var d = detailChannels[i];
                    channels[i] = new AircraftEngineChannel(
                        N1Percent: MapCell(d.N1Percent),
                        N2Percent: MapCell(d.N2Percent),
                        Rpm: MapCell(d.Rpm),
                        EgtRankine: MapCell(d.EgtRankine),
                        IttRankine: MapCell(d.IttRankine),
                        TorquePercent: MapCell(d.TorquePercent),
                        ManifoldPressureInHg: MapCell(d.ManifoldPressureInHg),
                        MixtureNormalized: MapCell(d.MixtureNormalized),
                        OilPressurePsi: MapCell(d.OilPressurePsi),
                        OilTemperatureRankine: MapCell(d.OilTemperatureRankine),
                        PropRpm: MapCell(d.PropRpm),
                        PropLeverNormalized: MapCell(d.PropLeverNormalized),
                        Afterburner: MapCell(d.Afterburner),
                        ChtRankine: MapCell(d.ChtRankine),
                        FuelFlowPph: MapCell(d.FuelFlowPph),
                        ConditionDetent: MapCell(d.ConditionDetent))
                    {
                        Fire = MapCell(d.Fire),
                        EngineFailed = MapCell(d.EngineFailed),
                        GeneralFailed = MapCell(d.GeneralFailed),
                        Starting = MapCell(d.Starting),
                        Igniting = MapCell(d.Igniting),
                        OilQuantity = MapCell(d.OilQuantity),
                        OilLeaked = MapCell(d.OilLeaked),
                        FuelPressure = MapCell(d.FuelPressure),
                        Vibration = MapCell(d.Vibration),
                        TurbineVibration = MapCell(d.TurbineVibration),
                        BladeAngle = MapCell(d.BladeAngle),
                        Feathered = MapCell(d.Feathered),
                        ReverseEngaged = MapCell(d.ReverseEngaged),
                        PrimaryNozzle = MapCell(d.PrimaryNozzle),
                        MagLeft = MapCell(d.MagLeft),
                        MagRight = MapCell(d.MagRight),
                        Transmission16K = MapCell(d.Transmission16K),
                        TurbineTemp16K = MapCell(d.TurbineTemp16K),
                        RotorTemperature = MapCell(d.RotorTemperature),
                        MainRotorSpeed = MapCell(d.MainRotorSpeed),
                        SecondRotorSpeed = MapCell(d.SecondRotorSpeed),
                        ApuSpeed = MapCell(d.ApuSpeed),
                        OilWarning = MapCell(d.OilWarning),
                        MaxOilRankine = MapCell(d.MaxOilRankine),
                        Category = MapCell(d.Category),
                        MaxEgtRankine = MapCell(d.MaxEgtRankine),
                    };
                }
                else
                {
                    channels[i] = AircraftEngineChannel.Empty;
                }
            }

            return channels;
        }

        AircraftApuState? apu = null;
        var apuSwitch = MapCell(OrAbsent(normalized.ApuGeneratorSwitch));
        var apuActive = MapCell(OrAbsent(normalized.ApuGeneratorActive));
        if (apuSwitch.HasValue || apuActive.HasValue)
        {
            apu = new AircraftApuState(apuSwitch, apuActive);
        }

        var rotor = MapCell(OrAbsent(normalized.RotorRpmPct));
        var tail = MapCell(OrAbsent(normalized.TailRotorPitchPct));

        if (powerChannels is { Count: > 0 })
        {
            var powers = new TelemetryValue<double>[powerChannels.Count];
            var throttles = new TelemetryValue<double>[powerChannels.Count];
            var combustions = new TelemetryValue<bool>[powerChannels.Count];

            for (var i = 0; i < powerChannels.Count; i++)
            {
                var power = MapCell(powerChannels[i]);
                var throttle = throttleChannels is not null && i < throttleChannels.Count
                    ? MapCell(throttleChannels[i])
                    : TelemetryValue<double>.NeverReceived();
                powers[i] = PreferPowerOrThrottle(power, throttle);
                throttles[i] = throttle;
                combustions[i] = combustionChannels is not null && i < combustionChannels.Count
                    ? MapCell(combustionChannels[i])
                    : TelemetryValue<bool>.NeverReceived();
            }

            return new AircraftEnginesGeneric(
                MapCell(normalized.EngineCount),
                powers,
                combustions,
                throttles,
                normalized.EngineGroupLabel,
                engineType,
                MapDetails(powerChannels.Count),
                apu,
                rotor,
                tail);
        }

        // Legacy single-channel path (Fake / older frames).
        var legacyPower = MapCell(normalized.EngineRpmOrN1Normalized);
        var legacyThrottle = MapCell(normalized.ThrottleNormalized);
        var preferred = PreferPowerOrThrottle(legacyPower, legacyThrottle);

        IReadOnlyList<TelemetryValue<double>> engines;
        IReadOnlyList<TelemetryValue<double>> throttlesList;
        if (!HasLiveSample(preferred) && !HasLiveSample(legacyThrottle))
        {
            engines = Array.Empty<TelemetryValue<double>>();
            throttlesList = Array.Empty<TelemetryValue<double>>();
        }
        else
        {
            engines = new[] { preferred };
            throttlesList = new[] { legacyThrottle };
        }

        return new AircraftEnginesGeneric(
            MapCell(normalized.EngineCount),
            engines,
            Array.Empty<TelemetryValue<bool>>(),
            throttlesList,
            normalized.EngineGroupLabel,
            engineType,
            MapDetails(engines.Count),
            apu,
            rotor,
            tail);
    }

    /// <summary>
    /// Prefer RPM/N1 when it carries a live sample; otherwise fall back to throttle.
    /// Unsupported / Unavailable / NeverReceived power must not block a live throttle.
    /// </summary>
    internal static TelemetryValue<double> PreferPowerOrThrottle(
        TelemetryValue<double> power,
        TelemetryValue<double> throttle)
    {
        if (HasLiveSample(power))
        {
            return power;
        }

        if (HasLiveSample(throttle))
        {
            return throttle;
        }

        // Preserve the more informative non-live quality (Unsupported over NeverReceived).
        if (power.Quality is not TelemetryValueQuality.NeverReceived)
        {
            return power;
        }

        return throttle;
    }

    private static bool HasLiveSample(TelemetryValue<double> cell) =>
        cell.Quality is TelemetryValueQuality.Current or TelemetryValueQuality.Stale;

    private static RawTelemetryValue<T> OrAbsent<T>(RawTelemetryValue<T>? cell) =>
        cell ?? RawTelemetryValue<T>.Absent();

    internal static TelemetryValue<T> MapValue<T>(
        RawTelemetryValue<T> raw,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow)
    {
        return raw.Presence switch
        {
            RawTelemetryValuePresence.Absent => TelemetryValue<T>.NeverReceived(),
            RawTelemetryValuePresence.Unsupported => TelemetryValue<T>.Unsupported(),
            RawTelemetryValuePresence.TemporarilyUnavailable =>
                TelemetryValue<T>.Unavailable(raw.ReceivedAtUtc),
            RawTelemetryValuePresence.Invalid =>
                TelemetryValue<T>.Unavailable(raw.ReceivedAtUtc),
            RawTelemetryValuePresence.Received => MapReceived(raw.Value, raw.ReceivedAtUtc, freshnessNowUtc, raw.Window ?? freshnessWindow, raw.Clock, raw.Tick),
            _ => TelemetryValue<T>.NeverReceived(),
        };
    }

    private static TelemetryValue<T> MapReceived<T>(
        T value,
        DateTimeOffset? receivedAtUtc,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow, TimeProvider? clock, long tick)
    {
        if (receivedAtUtc is not { } received) return TelemetryValue<T>.Unavailable(null);
        var age = clock?.GetElapsedTime(tick) ?? (freshnessNowUtc - received);
        if (age > freshnessWindow || age < TimeSpan.Zero)
        {
            return TelemetryValue<T>.Stale(value, received);
        }

        return TelemetryValue<T>.Current(value, received);
    }

    private static TelemetryValue<AircraftSurfaceState> MapSurface(
        RawTelemetryValue<bool> onGround,
        DateTimeOffset freshnessNowUtc,
        TimeSpan freshnessWindow)
    {
        return onGround.Presence switch
        {
            RawTelemetryValuePresence.Absent => TelemetryValue<AircraftSurfaceState>.NeverReceived(),
            RawTelemetryValuePresence.Unsupported => TelemetryValue<AircraftSurfaceState>.Unsupported(),
            RawTelemetryValuePresence.TemporarilyUnavailable =>
                TelemetryValue<AircraftSurfaceState>.Unavailable(onGround.ReceivedAtUtc),
            RawTelemetryValuePresence.Invalid =>
                TelemetryValue<AircraftSurfaceState>.Unavailable(onGround.ReceivedAtUtc),
            RawTelemetryValuePresence.Received => MapReceived(
                onGround.Value ? AircraftSurfaceState.OnGround : AircraftSurfaceState.Airborne,
                onGround.ReceivedAtUtc,
                freshnessNowUtc,
                onGround.Window ?? freshnessWindow, onGround.Clock, onGround.Tick),
            _ => TelemetryValue<AircraftSurfaceState>.NeverReceived(),
        };
    }
}
