using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect.Acquisition;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.SimConnect;

/// <summary>Maps a session sample into the shared raw frame (honest Absent for missing fields).</summary>
internal static class SimConnectRawFrameBuilder
{
    public static RawTelemetryFrame ToFrame(long sequence, SimConnectAircraftSample sample, string sessionTitle)
    {
        ArgumentNullException.ThrowIfNull(sample);
        var at = sample.CapturedAtUtc;
        var times = sample.Times;
        var engines = sample.Engines ?? Array.Empty<SimConnectEngineSample>();

        RawTelemetryValue<int> engineCount = sample.EngineCount is { } count
            ? RawTelemetryValue<int>.Received(count, at)
            : RawTelemetryValue<int>.Absent();

        var powerChannels = new RawTelemetryValue<double>[engines.Count];
        var throttleChannels = new RawTelemetryValue<double>[engines.Count];
        var combustionChannels = new RawTelemetryValue<bool>[engines.Count];
        var detailChannels = new RawEngineChannelDetail[engines.Count];
        for (var i = 0; i < engines.Count; i++)
        {
            var eng = engines[i];
            powerChannels[i] = DoubleOrAbsent(eng.PowerNormalized, at);
            throttleChannels[i] = DoubleOrAbsent(eng.ThrottleNormalized, at);
            combustionChannels[i] = eng.Combustion is { } comb
                ? RawTelemetryValue<bool>.Received(comb >= 0.5, at)
                : RawTelemetryValue<bool>.Absent();
            string powerId = eng.N1Percent > 0.5 || !(eng.Rpm > 0) && double.IsFinite(eng.N1Percent)
                ? SimVarIds.TurbEngN1 : SimVarIds.GeneralEngRpm;
            powerChannels[i] = Stamp(times, powerChannels[i], powerId, i + 1);
            throttleChannels[i] = Stamp(times, throttleChannels[i], SimVarIds.GeneralEngThrottle, i + 1);
            combustionChannels[i] = Stamp(times, combustionChannels[i], SimVarIds.GeneralEngCombustion, i + 1);
            detailChannels[i] = new RawEngineChannelDetail(
                N1Percent: Stamp(times, DoubleOrAbsent(eng.N1Percent, at), SimVarIds.TurbEngN1, i + 1),
                N2Percent: Stamp(times, DoubleOrAbsent(eng.N2Percent, at), SimVarIds.TurbEngN2, i + 1),
                Rpm: Stamp(times, DoubleOrAbsent(eng.Rpm, at), SimVarIds.GeneralEngRpm, i + 1),
                EgtRankine: Stamp(times, DoubleOrAbsent(eng.EgtRankine, at), SimVarIds.EngExhaustGasTemp, i + 1),
                IttRankine: Stamp(times, DoubleOrAbsent(eng.IttRankine, at), SimVarIds.TurbEngItt, i + 1),
                TorquePercent: Stamp(times, DoubleOrAbsent(eng.TorquePercent, at), SimVarIds.TurbEngTorque, i + 1),
                ManifoldPressureInHg: Stamp(times, DoubleOrAbsent(eng.ManifoldPressureInHg, at), SimVarIds.RecipEngManifoldPressure, i + 1),
                MixtureNormalized: Stamp(times, DoubleOrAbsent(eng.MixtureNormalized, at), SimVarIds.GeneralEngMixture, i + 1),
                OilPressurePsi: Stamp(times, DoubleOrAbsent(eng.OilPressurePsi, at), SimVarIds.GeneralEngOilPressure, i + 1),
                OilTemperatureRankine: Stamp(times, DoubleOrAbsent(eng.OilTemperatureRankine, at), SimVarIds.GeneralEngOilTemp, i + 1),
                PropRpm: Stamp(times, DoubleOrAbsent(eng.PropRpm, at), SimVarIds.PropRpm, i + 1),
                PropLeverNormalized: Stamp(times, DoubleOrAbsent(eng.PropLeverNormalized, at), SimVarIds.GeneralEngPropellerLever, i + 1),
                Afterburner: Stamp(times, BoolOrAbsent(eng.Afterburner is { } ab ? ab >= 0.5 : null, at), SimVarIds.TurbEngAfterburner, i + 1),
                ChtRankine: Stamp(times, DoubleOrAbsent(eng.ChtRankine, at), SimVarIds.RecipEngCylinderHeadTemp, i + 1),
                FuelFlowPph: Stamp(times, DoubleOrAbsent(eng.FuelFlowPph, at), SimVarIds.EngFuelFlowPph, i + 1))
            {
                Fire = Stamp(times, BoolOrAbsent(double.IsFinite(eng.Fire) ? eng.Fire != 0 : null, at), SimVarIds.Fire, i + 1),
                EngineFailed = Stamp(times, BoolOrAbsent(double.IsFinite(eng.EngineFailed) ? eng.EngineFailed != 0 : null, at), SimVarIds.EngineFailed, i + 1),
                GeneralFailed = Stamp(times, BoolOrAbsent(double.IsFinite(eng.GeneralFailed) ? eng.GeneralFailed != 0 : null, at), SimVarIds.GeneralFailed, i + 1),
                Starting = Stamp(times, BoolOrAbsent(double.IsFinite(eng.Starting) ? eng.Starting != 0 : null, at), SimVarIds.Starting, i + 1),
                Igniting = Stamp(times, BoolOrAbsent(double.IsFinite(eng.Igniting) ? eng.Igniting != 0 : null, at), SimVarIds.Igniting, i + 1),
                OilQuantity = Stamp(times, DoubleOrAbsent(eng.OilQuantity, at), SimVarIds.OilQuantity, i + 1),
                OilLeaked = Stamp(times, DoubleOrAbsent(eng.OilLeaked, at), SimVarIds.OilLeaked, i + 1),
                FuelPressure = Stamp(times, DoubleOrAbsent(eng.FuelPressure, at), SimVarIds.FuelPressure, i + 1),
                Vibration = Stamp(times, DoubleOrAbsent(eng.Vibration, at), SimVarIds.Vibration, i + 1),
                TurbineVibration = Stamp(times, DoubleOrAbsent(eng.TurbineVibration, at), SimVarIds.TurbineVibration, i + 1),
                BladeAngle = Stamp(times, DoubleOrAbsent(eng.BladeAngle, at), SimVarIds.BladeAngle, i + 1),
                Feathered = Stamp(times, BoolOrAbsent(double.IsFinite(eng.Feathered) ? eng.Feathered != 0 : null, at), SimVarIds.Feathered, i + 1),
                ReverseEngaged = Stamp(times, BoolOrAbsent(double.IsFinite(eng.ReverseEngaged) ? eng.ReverseEngaged != 0 : null, at), SimVarIds.ReverseEngaged, i + 1),
                PrimaryNozzle = Stamp(times, DoubleOrAbsent(eng.PrimaryNozzle, at), SimVarIds.PrimaryNozzle, i + 1),
                MagLeft = Stamp(times, BoolOrAbsent(double.IsFinite(eng.MagLeft) ? eng.MagLeft != 0 : null, at), SimVarIds.MagLeft, i + 1),
                MagRight = Stamp(times, BoolOrAbsent(double.IsFinite(eng.MagRight) ? eng.MagRight != 0 : null, at), SimVarIds.MagRight, i + 1),
                Transmission16K = Stamp(times, DoubleOrAbsent(eng.Transmission16K, at), SimVarIds.Transmission16K, i + 1),
                TurbineTemp16K = Stamp(times, DoubleOrAbsent(eng.TurbineTemp16K, at), SimVarIds.TurbineTemp16K, i + 1),
                RotorTemperature = Stamp(times, DoubleOrAbsent(eng.RotorTemperature, at), SimVarIds.RotorTemperature),
                MainRotorSpeed = Stamp(times, DoubleOrAbsent(eng.MainRotorSpeed, at), SimVarIds.MainRotorSpeed),
                SecondRotorSpeed = Stamp(times, DoubleOrAbsent(eng.SecondRotorSpeed, at), SimVarIds.SecondRotorSpeed),
                ApuSpeed = Stamp(times, DoubleOrAbsent(eng.ApuSpeed, at), SimVarIds.ApuSpeed),
                OilWarning = Stamp(times, BoolOrAbsent(double.IsFinite(eng.OilWarning) ? eng.OilWarning != 0 : null, at), SimVarIds.OilWarning),
                MaxOilRankine = Stamp(times, DoubleOrAbsent(eng.MaxOilRankine, at), SimVarIds.MaxOilRankine),
                Category = Stamp(times, StringOrAbsent(eng.Category, at), SimVarIds.AircraftCategory),
                MaxEgtRankine = Stamp(times, DoubleOrAbsent(eng.MaxEgtRankine, at), SimVarIds.MaxEgtRankine),
                ConditionDetent = Stamp(times, DoubleOrAbsent(eng.ConditionDetent, at), SimVarIds.ConditionDetent, i + 1)
            };
        }

        // Legacy single cells: engine 1 when present, else sample throttle / absent power.
        var primaryThrottle = engines.Count > 0
            ? throttleChannels[0]
            : DoubleOrAbsent(sample.ThrottleNormalized, at);
        var primaryPower = engines.Count > 0
            ? powerChannels[0]
            : RawTelemetryValue<double>.Absent();

        RawTelemetryValue<int>? engineType = sample.EngineType is { } et
            ? RawTelemetryValue<int>.Received(et, at)
            : null;

        return new RawTelemetryFrame(
            FrameSequence: sequence,
            SourceTimestampUtc: at,
            SimulatorPresent: true,
            SessionTitle: RawTelemetryValue<string>.Received(sessionTitle, at),
            AircraftTitle: Stamp(times, StringOrAbsent(sample.Title, at), SimVarIds.AircraftTitle),
            AtcId: Stamp(times, StringOrAbsent(sample.AtcId, at), SimVarIds.AtcId),
            IsReplay: RawTelemetryValue<bool>.Unsupported(),
            ZuluTime: Clock(times, MapSimClock(sample.AbsoluteTimeSeconds, sample.ZuluTimeSeconds, utc: true, at), SimVarIds.ZuluTime),
            LocalTime: Clock(times, MapSimClock(sample.AbsoluteTimeSeconds, sample.LocalTimeSeconds, utc: false, at, sample.ZuluTimeSeconds), SimVarIds.LocalTime),
            LatitudeDegrees: Stamp(times, DoubleOrInvalid(sample.LatitudeDegrees, at), SimVarIds.Latitude),
            LongitudeDegrees: Stamp(times, DoubleOrInvalid(sample.LongitudeDegrees, at), SimVarIds.Longitude),
            AltitudeFeet: Stamp(times, DoubleOrInvalid(sample.AltitudeFeet, at), SimVarIds.AltitudeAglOrMsl),
            PitchDegrees: Stamp(times, DoubleOrInvalid(sample.PitchDegrees, at), SimVarIds.Pitch),
            BankDegrees: Stamp(times, DoubleOrInvalid(sample.BankDegrees, at), SimVarIds.Bank),
            HeadingTrueDegrees: Stamp(times, DoubleOrInvalid(sample.HeadingTrueDegrees, at), SimVarIds.HeadingTrue),
            HeadingMagneticDegrees: Stamp(times, DoubleOrInvalid(sample.HeadingMagneticDegrees, at), SimVarIds.HeadingMagnetic),
            IndicatedAirspeedKnots: Stamp(times, DoubleOrInvalid(sample.IndicatedAirspeedKnots, at), SimVarIds.IndicatedAirspeed),
            TrueAirspeedKnots: Stamp(times, DoubleOrInvalid(sample.TrueAirspeedKnots, at), SimVarIds.TrueAirspeed),
            GroundSpeedKnots: Stamp(times, DoubleOrInvalid(sample.GroundSpeedKnots, at), SimVarIds.GroundSpeed),
            VerticalSpeedFeetPerMinute: Stamp(times, DoubleOrInvalid(sample.VerticalSpeedFeetPerMinute, at), SimVarIds.VerticalSpeed),
            IndicatedAltitudeFeet: Stamp(times, DoubleOrInvalid(sample.IndicatedAltitudeFeet, at), SimVarIds.IndicatedAltitude),
            RadioAltitudeFeet: Stamp(times, DoubleOrInvalid(sample.RadioAltitudeFeet, at), SimVarIds.RadioHeight),
            PressureAltitudeFeet: Stamp(times, DoubleOrAbsent(sample.PressureAltitudeFeet, at), SimVarIds.PressureAltitude),
            WindVelocityKnots: Stamp(times, DoubleOrAbsent(sample.WindVelocityKnots, at), SimVarIds.AmbientWindVelocity),
            WindDirectionDegreesTrue: Stamp(times, DoubleOrAbsent(sample.WindDirectionDegreesTrue, at), SimVarIds.AmbientWindDirection),
            AmbientTemperatureCelsius: Stamp(times, DoubleOrAbsent(sample.AmbientTemperatureCelsius, at), SimVarIds.AmbientTemperature),
            SeaLevelPressureMillibars: Stamp(times, DoubleOrAbsent(sample.SeaLevelPressureMillibars, at), SimVarIds.SeaLevelPressure),
            OnGround: Stamp(times, times != null || sample.HasMotion ? RawTelemetryValue<bool>.Received(sample.OnGround, at) : RawTelemetryValue<bool>.Absent(), SimVarIds.OnGround),
            EngineCount: Stamp(times, engineCount, SimVarIds.NumberOfEngines),
            ThrottleNormalized: primaryThrottle,
            EngineRpmOrN1Normalized: primaryPower,
            ElevatorNormalized: Stamp(times, DoubleOrAbsent(sample.ElevatorNormalized, at), SimVarIds.ElevatorPosition),
            AileronNormalized: Stamp(times, DoubleOrAbsent(sample.AileronNormalized, at), SimVarIds.AileronPosition),
            RudderNormalized: Stamp(times, DoubleOrAbsent(sample.RudderNormalized, at), SimVarIds.RudderPosition),
            ElevatorTrimNormalized: Stamp(times, DoubleOrAbsent(sample.ElevatorTrimNormalized, at), SimVarIds.ElevatorTrimPosition),
            NextWaypointIdent: Stamp(times, StringOrAbsent(sample.NextWaypointIdent, at), SimVarIds.GpsWpNextId),
            DistanceToWaypointNauticalMiles: Stamp(times, DoubleOrAbsent(sample.DistanceToWaypointNauticalMiles, at), SimVarIds.GpsWpDistance),
            GpsModeLabel: sample.Systems?.GpsDrivesNav1 is bool gps
                ? Stamp(times, RawTelemetryValue<string>.Received(gps ? "GPS" : "NAV1", at), SimVarIds.GpsDrivesNav1)
                : RawTelemetryValue<string>.Unsupported(),
            EnginePowerChannels: powerChannels,
            EngineThrottleChannels: throttleChannels,
            EngineCombustionChannels: combustionChannels,
            EngineGroupLabel: sample.EngineGroupLabel,
            Systems: sample.Systems is null ? null : ToSystemsFrame(sample.Systems, at, times),
            AltimeterSettingMillibars: Stamp(times, DoubleOrAbsent(sample.AltimeterSettingMillibars, at), SimVarIds.KohlsmanSettingMb),
            WindXKnots: Stamp(times, DoubleOrAbsent(sample.WindXKnots, at), SimVarIds.AmbientWindX),
            WindYKnots: Stamp(times, DoubleOrAbsent(sample.WindYKnots, at), SimVarIds.AmbientWindY),
            WindZKnots: Stamp(times, DoubleOrAbsent(sample.WindZKnots, at), SimVarIds.AmbientWindZ),
            VisibilityMeters: Stamp(times, DoubleOrAbsent(sample.VisibilityMeters, at), SimVarIds.AmbientVisibility),
            PrecipRate: Stamp(times, DoubleOrAbsent(sample.PrecipRate, at), SimVarIds.AmbientPrecipRate),
            PrecipState: Stamp(times, DoubleOrAbsent(sample.PrecipState, at), SimVarIds.AmbientPrecipState),
            InCloud: Stamp(times, BoolOrAbsent(sample.InCloud, at), SimVarIds.AmbientInCloud),
            StructuralIcePercent: Stamp(times, DoubleOrAbsent(sample.StructuralIcePercent, at), SimVarIds.StructuralIcePct),
            EngineType: Stamp(times, engineType ?? RawTelemetryValue<int>.Absent(), SimVarIds.EngineType),
            EngineDetailChannels: detailChannels,
            ApuGeneratorSwitch: Stamp(times, BoolOrAbsent(sample.ApuGeneratorSwitch, at), SimVarIds.ApuGeneratorSwitch),
            ApuGeneratorActive: Stamp(times, BoolOrAbsent(sample.ApuGeneratorActive, at), SimVarIds.ApuGeneratorActive),
            RotorRpmPct: Stamp(times, DoubleOrAbsent(sample.RotorRpmPct, at), SimVarIds.RotorRpmPct),
            TailRotorPitchPct: Stamp(times, DoubleOrAbsent(sample.TailRotorPitchPct, at), SimVarIds.TailRotorBladePitchPct));
    }

    /// <summary>
    /// Builds DateTimeOffset from ABSOLUTE TIME + LOCAL/ZULU seconds-of-day when available.
    /// Absent when neither clock source is present — never invents midnight zeros.
    /// </summary>
    private static RawTelemetryValue<DateTimeOffset> MapSimClock(
        double absoluteSeconds,
        double timeOfDaySeconds,
        bool utc,
        DateTimeOffset capturedAt, double zuluSeconds = double.NaN)
    {
        DateTimeOffset? fromAbsolute = null;
        if (double.IsFinite(absoluteSeconds) && TryFromAbsoluteTime(absoluteSeconds, out var absDto))
        {
            fromAbsolute = absDto;
        }

        if (double.IsFinite(timeOfDaySeconds))
        {
            var tod = TimeSpan.FromSeconds(ModSecondsOfDay(timeOfDaySeconds));
            if (fromAbsolute is { } abs)
            {
                // LOCAL and ZULU share a packet. ABSOLUTE TIME may arrive on
                // another frame. Never pass a fractional-minute offset or a UTC
                // DateTime with a non-zero offset to DateTimeOffset.
                var zulu = !utc && double.IsFinite(zuluSeconds)
                    ? TimeSpan.FromSeconds(ModSecondsOfDay(zuluSeconds)) : abs.TimeOfDay;
                var offset = utc ? TimeSpan.Zero : tod - zulu;
                if (offset > TimeSpan.FromHours(14)) offset -= TimeSpan.FromDays(1);
                if (offset < TimeSpan.FromHours(-14)) offset += TimeSpan.FromDays(1);
                offset = TimeSpan.FromMinutes(Math.Round(offset.TotalMinutes));
                try
                {
                    var date = abs.ToOffset(offset).Date;
                    var local = new DateTimeOffset(date.Add(tod), offset);
                    if (local - abs > TimeSpan.FromHours(12)) local = local.AddDays(-1);
                    else if (abs - local > TimeSpan.FromHours(12)) local = local.AddDays(1);
                    return RawTelemetryValue<DateTimeOffset>.Received(local, capturedAt);
                }
                catch (ArgumentException) { return RawTelemetryValue<DateTimeOffset>.Invalid(capturedAt); }
            }

            // Time-of-day only: anchor on capture UTC date (honest partial clock).
            var baseDate = capturedAt.UtcDateTime.Date;
            return utc
                ? RawTelemetryValue<DateTimeOffset>.Received(
                    new DateTimeOffset(baseDate.Add(tod), TimeSpan.Zero),
                    capturedAt)
                : RawTelemetryValue<DateTimeOffset>.Received(
                    new DateTimeOffset(baseDate.Add(tod), capturedAt.Offset),
                    capturedAt);
        }

        if (fromAbsolute is { } onlyAbs && utc)
        {
            return RawTelemetryValue<DateTimeOffset>.Received(onlyAbs, capturedAt);
        }

        return RawTelemetryValue<DateTimeOffset>.Absent();
    }

    private static bool TryFromAbsoluteTime(double absoluteSeconds, out DateTimeOffset dto)
    {
        dto = default;
        // MSFS ABSOLUTE TIME: seconds since 00:00 Jan 1 year 0000 (proleptic leap year).
        // .NET DateTime starts at year 1 → subtract 366 days.
        const double SecondsInYear0000 = 31_622_400.0;
        try
        {
            var utc = new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                .AddSeconds(absoluteSeconds - SecondsInYear0000);
            if (utc.Year is < 1 or > 9999)
            {
                return false;
            }

            dto = new DateTimeOffset(utc);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static double ModSecondsOfDay(double seconds)
    {
        var s = seconds % 86_400.0;
        if (s < 0)
        {
            s += 86_400.0;
        }

        return s;
    }

    private static RawSystemsFrame ToSystemsFrame(SimConnectSystemsSample s, DateTimeOffset at, NativeTimes? times) =>
        new(
            FuelTotalQuantityGallons: Stamp(times, DoubleOrAbsent(s.FuelTotalQuantity, at), SimVarIds.FuelTotalQuantity),
            FuelTotalCapacityGallons: Stamp(times, DoubleOrAbsent(s.FuelTotalCapacity, at), SimVarIds.FuelTotalCapacity),
            FuelTotalWeightPounds: Stamp(times, DoubleOrAbsent(s.FuelTotalWeight, at), SimVarIds.FuelTotalWeight),
            FuelPercentFull: Stamp(times, DoubleOrAbsent(s.FuelPercentFull, at), SimVarIds.FuelTotalQuantity),
            FuelLeftMainLevel: Stamp(times, DoubleOrAbsent(s.FuelLeftMainLevel, at), SimVarIds.FuelTankLeftMainLevel),
            FuelRightMainLevel: Stamp(times, DoubleOrAbsent(s.FuelRightMainLevel, at), SimVarIds.FuelTankRightMainLevel),
            FuelCenterLevel: Stamp(times, DoubleOrAbsent(s.FuelCenterLevel, at), SimVarIds.FuelTankCenterLevel),
            MasterBattery: Stamp(times, BoolOrAbsent(s.ElectricalMasterBattery, at), SimVarIds.ElectricalMasterBattery),
            AvionicsMaster: Stamp(times, BoolOrAbsent(s.AvionicsMaster, at), SimVarIds.AvionicsMaster),
            Alternator: Stamp(times, BoolOrAbsent(s.Alternator, at), SimVarIds.Alternator),
            BatteryVoltage: Stamp(times, DoubleOrAbsent(s.BatteryVoltage, at), SimVarIds.ElectricalBatteryVoltage),
            MainBusVoltage: Stamp(times, DoubleOrAbsent(s.MainBusVoltage, at), SimVarIds.ElectricalMainBusVoltage),
            ExternalPowerOn: Stamp(times, BoolOrAbsent(s.ExternalPowerOn, at), SimVarIds.ExternalPowerOn),
            ExternalPowerAvailable: Stamp(times, BoolOrAbsent(s.ExternalPowerAvailable, at), SimVarIds.ExternalPowerAvailable),
            HydraulicPressure: Stamp(times, DoubleOrAbsent(s.HydraulicPressure, at), SimVarIds.HydraulicPressure),
            CabinAltitudeFeet: Stamp(times, DoubleOrAbsent(s.CabinAltitudeFeet, at), SimVarIds.CabinAltitude),
            PressureDifferential: Stamp(times, DoubleOrAbsent(s.PressureDifferential, at), SimVarIds.PressureDiff),
            OxygenPercent: Stamp(times, DoubleOrAbsent(s.OxygenPercent, at), SimVarIds.OxygenTotalPct),
            GearHandleDown: Stamp(times, BoolOrAbsent(s.GearHandleDown, at), SimVarIds.GearHandlePosition),
            GearCenterPosition: Stamp(times, DoubleOrAbsent(s.GearCenterPosition, at), SimVarIds.GearCenterPosition),
            GearLeftPosition: Stamp(times, DoubleOrAbsent(s.GearLeftPosition, at), SimVarIds.GearLeftPosition),
            GearRightPosition: Stamp(times, DoubleOrAbsent(s.GearRightPosition, at), SimVarIds.GearRightPosition),
            ParkingBrakeSet: Stamp(times, BoolOrAbsent(s.ParkingBrakeSet, at), SimVarIds.ParkingBrake),
            AntiskidActive: Stamp(times, BoolOrAbsent(s.AntiskidActive, at), SimVarIds.AntiskidBrakesActive),
            AutopilotMaster: Stamp(times, BoolOrAbsent(s.AutopilotMaster, at), SimVarIds.AutopilotMaster),
            FlightDirector: Stamp(times, BoolOrAbsent(s.FlightDirector, at), SimVarIds.AutopilotFlightDirector),
            HeadingLock: Stamp(times, BoolOrAbsent(s.HeadingLock, at), SimVarIds.AutopilotHeadingLock),
            SelectedHeadingDegrees: Stamp(times, DoubleOrAbsent(s.SelectedHeadingDegrees, at), SimVarIds.AutopilotHeadingLockDir),
            AltitudeLock: Stamp(times, BoolOrAbsent(s.AltitudeLock, at), SimVarIds.AutopilotAltitudeLock),
            SelectedAltitudeFeet: Stamp(times, DoubleOrAbsent(s.SelectedAltitudeFeet, at), SimVarIds.AutopilotAltitudeLockVar),
            ApproachHold: Stamp(times, BoolOrAbsent(s.ApproachHold, at), SimVarIds.AutopilotApproachHold),
            AutothrottleArm: Stamp(times, BoolOrAbsent(s.AutothrottleArm, at), SimVarIds.AutothrottleActive),
            Com1ActiveMhz: Stamp(times, DoubleOrAbsent(s.Com1ActiveMhz, at), SimVarIds.ComActiveFrequency),
            Com1StandbyMhz: Stamp(times, DoubleOrAbsent(s.Com1StandbyMhz, at), SimVarIds.ComStandbyFrequency),
            Nav1ActiveMhz: Stamp(times, DoubleOrAbsent(s.Nav1ActiveMhz, at), SimVarIds.Nav1ActiveFrequency),
            TransponderCode: Stamp(times, IntOrAbsent(s.TransponderCode, at), SimVarIds.TransponderCode),
            GpsNextWaypoint: Stamp(times, StringOrAbsent(s.GpsNextWaypoint, at), SimVarIds.GpsWpNextId),
            GpsDistanceNm: Stamp(times, DoubleOrAbsent(s.GpsDistanceNm, at), SimVarIds.GpsWpDistance),
            GpsCrossTrackNm: Stamp(times, DoubleOrAbsent(s.GpsCrossTrackNm, at), SimVarIds.GpsWpCrossTrack),
            LightNavigation: Stamp(times, BoolOrAbsent(s.LightNavigation, at), SimVarIds.LightNav),
            LightBeacon: Stamp(times, BoolOrAbsent(s.LightBeacon, at), SimVarIds.LightBeacon),
            LightStrobe: Stamp(times, BoolOrAbsent(s.LightStrobe, at), SimVarIds.LightStrobe),
            LightLanding: Stamp(times, BoolOrAbsent(s.LightLanding, at), SimVarIds.LightLanding),
            LightTaxi: Stamp(times, BoolOrAbsent(s.LightTaxi, at), SimVarIds.LightTaxi),
            LightPanel: Stamp(times, BoolOrAbsent(s.LightPanel, at), SimVarIds.LightPanel),
            TotalWeightPounds: Stamp(times, DoubleOrAbsent(s.TotalWeightPounds, at), SimVarIds.TotalWeight),
            CgPercent: Stamp(times, DoubleOrAbsent(s.CgPercent, at), SimVarIds.CgPercent),
            EmptyWeightPounds: Stamp(times, DoubleOrAbsent(s.EmptyWeightPounds, at), SimVarIds.EmptyWeight),
            MaxGrossWeightPounds: Stamp(times, DoubleOrAbsent(s.MaxGrossWeightPounds, at), SimVarIds.MaxGrossWeight),
            SimulationRate: Stamp(times, DoubleOrAbsent(s.SimulationRate, at), SimVarIds.SimulationRate),
            SlewActive: Stamp(times, BoolOrAbsent(s.SlewActive, at), SimVarIds.SlewActive),
            SimDisabled: Stamp(times, BoolOrAbsent(s.SimDisabled, at), SimVarIds.SimDisabled),
            CrashFlag: Stamp(times, IntOrAbsent(s.CrashFlag, at), SimVarIds.CrashFlag),
            PushbackAttached: Stamp(times, BoolOrAbsent(s.PushbackAttached, at), SimVarIds.PushbackAttached),
            PushbackAvailable: Stamp(times, BoolOrAbsent(s.PushbackAvailable, at), SimVarIds.PushbackAvailable),
            ExitOpenPercent: Stamp(times, DoubleOrAbsent(s.ExitOpenPercent, at), SimVarIds.ExitOpen),
            Mach: Stamp(times, DoubleOrAbsent(s.Mach, at), SimVarIds.Mach),
            AngleOfAttackDegrees: Stamp(times, DoubleOrAbsent(s.AngleOfAttackDegrees, at), SimVarIds.AngleOfAttack),
            GForce: Stamp(times, DoubleOrAbsent(s.GForce, at), SimVarIds.GForce),
            TurnCoordinatorBall: Stamp(times, DoubleOrAbsent(s.TurnCoordinatorBall, at), SimVarIds.TurnCoordinatorBall),
            FlapsHandlePercent: Stamp(times, DoubleOrAbsent(s.FlapsHandlePercent, at), SimVarIds.FlapsHandlePct),
            SpoilersHandlePercent: Stamp(times, DoubleOrAbsent(s.SpoilersHandlePercent, at), SimVarIds.SpoilersHandlePct),
            FuelSelectedQuantityGallons: Stamp(times, DoubleOrAbsent(s.FuelSelectedQuantity, at), SimVarIds.FuelSelectedQuantity),
            FuelTotalFlowPoundsPerHour: Aggregate(times, DoubleOrAbsent(s.FuelTotalFlowPph, at), SimVarIds.EngFuelFlowPph),
            FuelLeftMainQuantityGallons: Stamp(times, DoubleOrAbsent(s.FuelLeftMainQuantity, at), SimVarIds.FuelTankLeftMainQuantity),
            FuelRightMainQuantityGallons: Stamp(times, DoubleOrAbsent(s.FuelRightMainQuantity, at), SimVarIds.FuelTankRightMainQuantity),
            FuelCenterQuantityGallons: Stamp(times, DoubleOrAbsent(s.FuelCenterQuantity, at), SimVarIds.FuelTankCenterQuantity),
            FuelCrossfeed: Stamp(times, IntOrAbsent(s.FuelCrossfeed, at), SimVarIds.FuelCrossfeed),
            AnyFuelPumpOn: Aggregate(times, BoolOrAbsent(s.AnyFuelPumpOn, at), SimVarIds.EngFuelPumpOn),
            // No reliable SimVar — stay Absent / Unknown (never invent).
            UnlimitedFuel: Stamp(times, BoolOrAbsent(s.UnlimitedFuel, at), SimVarIds.UnlimitedFuel),
            VerticalHold: Stamp(times, BoolOrAbsent(s.VerticalHold, at), SimVarIds.AutopilotVerticalHold),
            SelectedVerticalSpeedFpm: Stamp(times, DoubleOrAbsent(s.SelectedVerticalSpeedFpm, at), SimVarIds.AutopilotVerticalHoldVar),
            AirspeedHold: Stamp(times, BoolOrAbsent(s.AirspeedHold, at), SimVarIds.AutopilotAirspeedHold),
            SelectedAirspeedKnots: Stamp(times, DoubleOrAbsent(s.SelectedAirspeedKnots, at), SimVarIds.AutopilotAirspeedHoldVar),
            MachHold: Stamp(times, BoolOrAbsent(s.MachHold, at), SimVarIds.AutopilotMachHold),
            Nav1Lock: Stamp(times, BoolOrAbsent(s.Nav1Lock, at), SimVarIds.AutopilotNav1Lock),
            GlideslopeHold: Stamp(times, BoolOrAbsent(s.GlideslopeHold, at), SimVarIds.AutopilotGlideslopeHold),
            Com2ActiveMhz: Stamp(times, DoubleOrAbsent(s.Com2ActiveMhz, at), SimVarIds.Com2ActiveFrequency),
            Com2StandbyMhz: Stamp(times, DoubleOrAbsent(s.Com2StandbyMhz, at), SimVarIds.Com2StandbyFrequency),
            Nav1StandbyMhz: Stamp(times, DoubleOrAbsent(s.Nav1StandbyMhz, at), SimVarIds.Nav1StandbyFrequency),
            Nav2ActiveMhz: Stamp(times, DoubleOrAbsent(s.Nav2ActiveMhz, at), SimVarIds.Nav2ActiveFrequency),
            AdfActiveKhz: Stamp(times, DoubleOrAbsent(s.AdfActiveKhz, at), SimVarIds.AdfActiveFrequency),
            TransponderState: Stamp(times, IntOrAbsent(s.TransponderState, at), SimVarIds.TransponderState),
            NavDmeNm: Stamp(times, DoubleOrAbsent(s.NavDmeNm, at), SimVarIds.NavDme),
            NavObsDegrees: Stamp(times, DoubleOrAbsent(s.NavObsDegrees, at), SimVarIds.NavObs),
            NavCdi: Stamp(times, DoubleOrAbsent(s.NavCdi, at), SimVarIds.NavCdi),
            NavGsi: Stamp(times, DoubleOrAbsent(s.NavGsi, at), SimVarIds.NavGsi),
            GpsWpBearingDegrees: Stamp(times, DoubleOrAbsent(s.GpsWpBearingDegrees, at), SimVarIds.GpsWpBearing),
            GpsWpDesiredTrackDegrees: Stamp(times, DoubleOrAbsent(s.GpsWpDesiredTrackDegrees, at), SimVarIds.GpsWpDesiredTrack),
            Backcourse: Stamp(times, BoolOrAbsent(s.Backcourse, at), SimVarIds.Backcourse),
            YawDamper: Stamp(times, BoolOrAbsent(s.YawDamper, at), SimVarIds.YawDamper),
            MachTarget: Stamp(times, DoubleOrAbsent(s.MachTarget, at), SimVarIds.MachTarget),
            Nav2StandbyMhz: Stamp(times, DoubleOrAbsent(s.Nav2StandbyMhz, at), SimVarIds.Nav2StandbyMhz),
            TransponderIdent: Stamp(times, BoolOrAbsent(s.TransponderIdent, at), SimVarIds.TransponderIdent),
            NavHasDme: Stamp(times, BoolOrAbsent(s.NavHasDme, at), SimVarIds.NavHasDme),
            GpsCdiNeedle: Stamp(times, DoubleOrAbsent(s.GpsCdiNeedle, at), SimVarIds.GpsCdiNeedle),
            GpsNextLatitude: Stamp(times, DoubleOrAbsent(s.GpsNextLatitude, at), SimVarIds.GpsWpNextLat),
            GpsNextLongitude: Stamp(times, DoubleOrAbsent(s.GpsNextLongitude, at), SimVarIds.GpsWpNextLon),
            NavToFrom: Stamp(times, IntOrAbsent(s.NavToFrom, at), SimVarIds.NavToFrom),
            HydraulicPumpSwitch: Stamp(times, BoolOrAbsent(s.HydraulicPumpSwitch, at), SimVarIds.HydraulicPumpSwitch),
            GearWarning: Stamp(times, IntOrAbsent(s.GearWarning, at), SimVarIds.GearWarning),
            BatteryLoad: Stamp(times, DoubleOrAbsent(s.BatteryLoad, at), SimVarIds.ElectricalBatteryLoad),
            BrakeLeftPct: Stamp(times, DoubleOrAbsent(s.BrakeLeftPct, at), SimVarIds.BrakeLeftPct),
            BrakeRightPct: Stamp(times, DoubleOrAbsent(s.BrakeRightPct, at), SimVarIds.BrakeRightPct),
            HydraulicReservoirPct: Stamp(times, DoubleOrAbsent(s.HydraulicReservoirPct, at), SimVarIds.HydraulicReservoirPct));

    private static RawTelemetryValue<T> Stamp<T>(NativeTimes? times, RawTelemetryValue<T> value,
        string id, int? channel = null) => times?.Stamp(value, id, channel) ?? value;

    private static RawTelemetryValue<T> Aggregate<T>(NativeTimes? times, RawTelemetryValue<T> value,
        string id) => times?.Aggregate(value, id) ?? value;

    private static RawTelemetryValue<DateTimeOffset> Clock(NativeTimes? times, RawTelemetryValue<DateTimeOffset> value,
        string id) => times?.ClockValue(value, id) ?? value;

    private static RawTelemetryValue<string> StringOrAbsent(string? value, DateTimeOffset at) =>
        string.IsNullOrWhiteSpace(value)
            ? RawTelemetryValue<string>.Absent()
            : RawTelemetryValue<string>.Received(value, at);

    private static RawTelemetryValue<double> DoubleOrInvalid(double value, DateTimeOffset at) =>
        double.IsFinite(value)
            ? RawTelemetryValue<double>.Received(value, at)
            : RawTelemetryValue<double>.Invalid(at);

    private static RawTelemetryValue<double> DoubleOrAbsent(double value, DateTimeOffset at) =>
        double.IsFinite(value)
            ? RawTelemetryValue<double>.Received(value, at)
            : RawTelemetryValue<double>.Absent();

    private static RawTelemetryValue<bool> BoolOrAbsent(bool? value, DateTimeOffset at) =>
        value is { } b
            ? RawTelemetryValue<bool>.Received(b, at)
            : RawTelemetryValue<bool>.Absent();

    private static RawTelemetryValue<int> IntOrAbsent(int? value, DateTimeOffset at) =>
        value is { } i
            ? RawTelemetryValue<int>.Received(i, at)
            : RawTelemetryValue<int>.Absent();
}
