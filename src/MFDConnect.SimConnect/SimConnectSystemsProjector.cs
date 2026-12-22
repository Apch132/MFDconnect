using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect;

/// <summary>
/// Typed systems sample projected from the catalogue value bag (009.5 / 009.7A).
/// Missing doubles are <see cref="double.NaN"/>; missing strings and bools are null.
/// </summary>
internal sealed record SimConnectSystemsSample(
    DateTimeOffset CapturedAtUtc,
    // Fuel
    double FuelTotalQuantity,
    double FuelTotalCapacity,
    double FuelTotalWeight,
    double FuelPercentFull,
    double FuelLeftMainLevel,
    double FuelRightMainLevel,
    double FuelCenterLevel,
    // Electrical
    bool? ElectricalMasterBattery,
    bool? AvionicsMaster,
    bool? Alternator,
    double BatteryVoltage,
    double MainBusVoltage,
    bool? ExternalPowerOn,
    bool? ExternalPowerAvailable,
    // Hydraulic / pressurization
    double HydraulicPressure,
    double CabinAltitudeFeet,
    double PressureDifferential,
    double OxygenPercent,
    // Gear / brakes
    bool? GearHandleDown,
    double GearCenterPosition,
    double GearLeftPosition,
    double GearRightPosition,
    bool? ParkingBrakeSet,
    bool? AntiskidActive,
    // Autopilot
    bool? AutopilotMaster,
    bool? FlightDirector,
    bool? HeadingLock,
    double SelectedHeadingDegrees,
    bool? AltitudeLock,
    double SelectedAltitudeFeet,
    bool? ApproachHold,
    bool? AutothrottleArm,
    // Radios / navigation
    double Com1ActiveMhz,
    double Com1StandbyMhz,
    double Nav1ActiveMhz,
    int? TransponderCode,
    string? GpsNextWaypoint,
    double GpsDistanceNm,
    double GpsCrossTrackNm,
    // Lighting
    bool? LightNavigation,
    bool? LightBeacon,
    bool? LightStrobe,
    bool? LightLanding,
    bool? LightTaxi,
    bool? LightPanel,
    // Weight / balance
    double TotalWeightPounds,
    double CgPercent,
    double EmptyWeightPounds,
    double MaxGrossWeightPounds,
    // Simulator status
    double SimulationRate,
    bool? SlewActive,
    bool? SimDisabled,
    int? CrashFlag,
    // Ground operations
    bool? PushbackAttached,
    bool? PushbackAvailable,
    double ExitOpenPercent,
    // Flight dynamics extras
    double Mach,
    double AngleOfAttackDegrees,
    double GForce,
    double TurnCoordinatorBall,
    double FlapsHandlePercent,
    double SpoilersHandlePercent,
    // Fuel extensions (009.7A) — trailing additive fields
    double FuelSelectedQuantity = double.NaN,
    double FuelTotalFlowPph = double.NaN,
    double FuelLeftMainQuantity = double.NaN,
    double FuelRightMainQuantity = double.NaN,
    double FuelCenterQuantity = double.NaN,
    int? FuelCrossfeed = null,
    bool? AnyFuelPumpOn = null,
    /// <summary>Always null — no reliable SimVar; UnlimitedFuel remains Unknown.</summary>
    bool? UnlimitedFuel = null,
    // Autopilot / radios extensions (009.8)
    bool? VerticalHold = null,
    double SelectedVerticalSpeedFpm = double.NaN,
    bool? AirspeedHold = null,
    double SelectedAirspeedKnots = double.NaN,
    bool? MachHold = null,
    bool? Nav1Lock = null,
    bool? GlideslopeHold = null,
    double Com2ActiveMhz = double.NaN,
    double Com2StandbyMhz = double.NaN,
    double Nav1StandbyMhz = double.NaN,
    double Nav2ActiveMhz = double.NaN,
    double AdfActiveKhz = double.NaN,
    int? TransponderState = null,
    double NavDmeNm = double.NaN,
    // HSI / NAV instrument crumbs (009.9)
    double NavObsDegrees = double.NaN,
    double NavCdi = double.NaN,
    double NavGsi = double.NaN,
    double GpsWpBearingDegrees = double.NaN,
    double GpsWpDesiredTrackDegrees = double.NaN,
    // Electrical / gear / hydraulics quick wins (010.2G) — trailing additive fields
    bool? Backcourse = null,
    bool? YawDamper = null,
    double MachTarget = double.NaN,
    double Nav2StandbyMhz = double.NaN,
    bool? TransponderIdent = null,
    bool? NavHasDme = null,
    int? NavToFrom = null,
    bool? HydraulicPumpSwitch = null,
    int? GearWarning = null,
    double BatteryLoad = double.NaN,
    double BrakeLeftPct = double.NaN,
    double BrakeRightPct = double.NaN,
    double HydraulicReservoirPct = double.NaN,
    bool? GpsDrivesNav1 = null,
    double GpsCdiNeedle = double.NaN,
    double GpsNextLatitude = double.NaN, double GpsNextLongitude = double.NaN);

/// <summary>
/// Projects a <see cref="SimConnectCatalogValueBag"/> into a typed systems sample
/// suitable for RawSystemsFrame / <c>AircraftSystemsState</c> mapping.
/// </summary>
internal static class SimConnectSystemsProjector
{
    /// <summary>
    /// Reads known <see cref="SimVarIds"/> from the bag. Missing doubles become NaN;
    /// missing strings and bools become null.
    /// </summary>
    public static SimConnectSystemsSample FromBag(SimConnectCatalogValueBag bag, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(bag);

        var fuelQty = ReadDouble(bag, SimVarIds.FuelTotalQuantity);
        var fuelCap = ReadDouble(bag, SimVarIds.FuelTotalCapacity);
        var percentFull = double.IsFinite(fuelQty) && double.IsFinite(fuelCap) && fuelCap > 0.0
            ? 100.0 * fuelQty / fuelCap
            : double.NaN;

        return new SimConnectSystemsSample(
            CapturedAtUtc: at,
            FuelTotalQuantity: fuelQty,
            FuelTotalCapacity: fuelCap,
            FuelTotalWeight: ReadDouble(bag, SimVarIds.FuelTotalWeight),
            FuelPercentFull: percentFull,
            FuelLeftMainLevel: ReadDouble(bag, SimVarIds.FuelTankLeftMainLevel),
            FuelRightMainLevel: ReadDouble(bag, SimVarIds.FuelTankRightMainLevel),
            FuelCenterLevel: ReadDouble(bag, SimVarIds.FuelTankCenterLevel),
            ElectricalMasterBattery: ReadBool(bag, SimVarIds.ElectricalMasterBattery),
            AvionicsMaster: ReadBool(bag, SimVarIds.AvionicsMaster),
            Alternator: ReadBool(bag, SimVarIds.Alternator),
            BatteryVoltage: ReadDouble(bag, SimVarIds.ElectricalBatteryVoltage),
            MainBusVoltage: ReadDouble(bag, SimVarIds.ElectricalMainBusVoltage),
            ExternalPowerOn: ReadBool(bag, SimVarIds.ExternalPowerOn),
            ExternalPowerAvailable: ReadBool(bag, SimVarIds.ExternalPowerAvailable),
            HydraulicPressure: ReadDouble(bag, SimVarIds.HydraulicPressure),
            CabinAltitudeFeet: ReadDouble(bag, SimVarIds.CabinAltitude),
            PressureDifferential: ReadDouble(bag, SimVarIds.PressureDiff),
            OxygenPercent: ReadDouble(bag, SimVarIds.OxygenTotalPct),
            GearHandleDown: ReadBool(bag, SimVarIds.GearHandlePosition),
            GearCenterPosition: ReadDouble(bag, SimVarIds.GearCenterPosition),
            GearLeftPosition: ReadDouble(bag, SimVarIds.GearLeftPosition),
            GearRightPosition: ReadDouble(bag, SimVarIds.GearRightPosition),
            ParkingBrakeSet: ReadParkingBrake(bag),
            AntiskidActive: ReadBool(bag, SimVarIds.AntiskidBrakesActive),
            AutopilotMaster: ReadBool(bag, SimVarIds.AutopilotMaster),
            FlightDirector: ReadBool(bag, SimVarIds.AutopilotFlightDirector),
            HeadingLock: ReadBool(bag, SimVarIds.AutopilotHeadingLock),
            SelectedHeadingDegrees: ReadDouble(bag, SimVarIds.AutopilotHeadingLockDir),
            AltitudeLock: ReadBool(bag, SimVarIds.AutopilotAltitudeLock),
            SelectedAltitudeFeet: ReadDouble(bag, SimVarIds.AutopilotAltitudeLockVar),
            ApproachHold: ReadBool(bag, SimVarIds.AutopilotApproachHold),
            AutothrottleArm: ReadBool(bag, SimVarIds.AutothrottleActive),
            Com1ActiveMhz: ReadDouble(bag, SimVarIds.ComActiveFrequency),
            Com1StandbyMhz: ReadDouble(bag, SimVarIds.ComStandbyFrequency),
            Nav1ActiveMhz: ReadDouble(bag, SimVarIds.Nav1ActiveFrequency),
            TransponderCode: ReadInt32(bag, SimVarIds.TransponderCode),
            GpsNextWaypoint: ReadString(bag, SimVarIds.GpsWpNextId),
            GpsDistanceNm: ReadDouble(bag, SimVarIds.GpsWpDistance),
            GpsCrossTrackNm: ReadDouble(bag, SimVarIds.GpsWpCrossTrack),
            LightNavigation: ReadBool(bag, SimVarIds.LightNav),
            LightBeacon: ReadBool(bag, SimVarIds.LightBeacon),
            LightStrobe: ReadBool(bag, SimVarIds.LightStrobe),
            LightLanding: ReadBool(bag, SimVarIds.LightLanding),
            LightTaxi: ReadBool(bag, SimVarIds.LightTaxi),
            LightPanel: ReadBool(bag, SimVarIds.LightPanel),
            TotalWeightPounds: ReadDouble(bag, SimVarIds.TotalWeight),
            CgPercent: ReadDouble(bag, SimVarIds.CgPercent),
            EmptyWeightPounds: ReadDouble(bag, SimVarIds.EmptyWeight),
            MaxGrossWeightPounds: ReadDouble(bag, SimVarIds.MaxGrossWeight),
            SimulationRate: ReadDouble(bag, SimVarIds.SimulationRate),
            SlewActive: ReadBool(bag, SimVarIds.SlewActive),
            SimDisabled: ReadBool(bag, SimVarIds.SimDisabled),
            CrashFlag: ReadInt32(bag, SimVarIds.CrashFlag),
            PushbackAttached: ReadBool(bag, SimVarIds.PushbackAttached),
            PushbackAvailable: ReadBool(bag, SimVarIds.PushbackAvailable),
            ExitOpenPercent: ReadDouble(bag, SimVarIds.ExitOpen),
            Mach: ReadDouble(bag, SimVarIds.Mach),
            AngleOfAttackDegrees: ReadDouble(bag, SimVarIds.AngleOfAttack),
            GForce: ReadDouble(bag, SimVarIds.GForce),
            TurnCoordinatorBall: ReadDouble(bag, SimVarIds.TurnCoordinatorBall),
            FlapsHandlePercent: ReadDouble(bag, SimVarIds.FlapsHandlePct),
            SpoilersHandlePercent: ReadDouble(bag, SimVarIds.SpoilersHandlePct),
            FuelSelectedQuantity: ReadDouble(bag, SimVarIds.FuelSelectedQuantity),
            FuelTotalFlowPph: AggregateFuelFlowPph(bag),
            FuelLeftMainQuantity: ReadDouble(bag, SimVarIds.FuelTankLeftMainQuantity),
            FuelRightMainQuantity: ReadDouble(bag, SimVarIds.FuelTankRightMainQuantity),
            FuelCenterQuantity: ReadDouble(bag, SimVarIds.FuelTankCenterQuantity),
            FuelCrossfeed: ReadInt32(bag, SimVarIds.FuelCrossfeed),
            AnyFuelPumpOn: ReadAnyFuelPumpOn(bag),
            UnlimitedFuel: ReadBool(bag, SimVarIds.UnlimitedFuel),
            VerticalHold: ReadBool(bag, SimVarIds.AutopilotVerticalHold),
            SelectedVerticalSpeedFpm: ReadDouble(bag, SimVarIds.AutopilotVerticalHoldVar),
            AirspeedHold: ReadBool(bag, SimVarIds.AutopilotAirspeedHold),
            SelectedAirspeedKnots: ReadDouble(bag, SimVarIds.AutopilotAirspeedHoldVar),
            MachHold: ReadBool(bag, SimVarIds.AutopilotMachHold),
            Nav1Lock: ReadBool(bag, SimVarIds.AutopilotNav1Lock),
            GlideslopeHold: ReadBool(bag, SimVarIds.AutopilotGlideslopeHold),
            Com2ActiveMhz: ReadDouble(bag, SimVarIds.Com2ActiveFrequency),
            Com2StandbyMhz: ReadDouble(bag, SimVarIds.Com2StandbyFrequency),
            Nav1StandbyMhz: ReadDouble(bag, SimVarIds.Nav1StandbyFrequency),
            Nav2ActiveMhz: ReadDouble(bag, SimVarIds.Nav2ActiveFrequency),
            AdfActiveKhz: ReadDouble(bag, SimVarIds.AdfActiveFrequency),
            TransponderState: ReadInt32(bag, SimVarIds.TransponderState),
            NavDmeNm: ReadDouble(bag, SimVarIds.NavDme),
            NavObsDegrees: ReadDouble(bag, SimVarIds.NavObs),
            NavCdi: ReadDouble(bag, SimVarIds.NavCdi),
            NavGsi: ReadDouble(bag, SimVarIds.NavGsi),
            GpsWpBearingDegrees: ReadDouble(bag, SimVarIds.GpsWpBearing),
            GpsWpDesiredTrackDegrees: ReadDouble(bag, SimVarIds.GpsWpDesiredTrack),
            Backcourse: ReadBool(bag, SimVarIds.Backcourse),
            YawDamper: ReadBool(bag, SimVarIds.YawDamper),
            MachTarget: ReadDouble(bag, SimVarIds.MachTarget),
            Nav2StandbyMhz: ReadDouble(bag, SimVarIds.Nav2StandbyMhz),
            TransponderIdent: ReadBool(bag, SimVarIds.TransponderIdent),
            NavHasDme: ReadBool(bag, SimVarIds.NavHasDme),
            NavToFrom: ReadInt32(bag, SimVarIds.NavToFrom),
            HydraulicPumpSwitch: ReadBool(bag, SimVarIds.HydraulicPumpSwitch),
            GearWarning: ReadInt32(bag, SimVarIds.GearWarning),
            BatteryLoad: ReadDouble(bag, SimVarIds.ElectricalBatteryLoad),
            BrakeLeftPct: ReadDouble(bag, SimVarIds.BrakeLeftPct),
            BrakeRightPct: ReadDouble(bag, SimVarIds.BrakeRightPct),
            HydraulicReservoirPct: ReadDouble(bag, SimVarIds.HydraulicReservoirPct),
            GpsDrivesNav1: ReadBool(bag, SimVarIds.GpsDrivesNav1),
            GpsCdiNeedle: ReadDouble(bag, SimVarIds.GpsCdiNeedle),
            GpsNextLatitude: ReadDouble(bag, SimVarIds.GpsWpNextLat),
            GpsNextLongitude: ReadDouble(bag, SimVarIds.GpsWpNextLon));
    }

    /// <summary>
    /// Sums ENG FUEL FLOW PPH channels 1..MaxEngines. Only finite ≥ 0 samples count;
    /// when none are present the aggregate is <see cref="double.NaN"/>.
    /// </summary>
    private static double AggregateFuelFlowPph(SimConnectCatalogValueBag bag)
    {
        var sum = 0.0;
        var any = false;
        for (var channel = 1; channel <= SimVarIndexLimits.Default.MaxEngines; channel++)
        {
            if (!bag.TryGet(SimVarIds.EngFuelFlowPph, out var cached, channel)
                || cached.TimedOut
                || cached.Value is null)
            {
                continue;
            }

            var sample = CoerceFiniteDouble(cached.Value);
            if (!double.IsFinite(sample) || sample < 0.0)
            {
                continue;
            }

            sum += sample;
            any = true;
        }

        return any ? sum : double.NaN;
    }

    private static bool? ReadAnyFuelPumpOn(SimConnectCatalogValueBag bag)
    {
        bool? any = null;
        for (var channel = 1; channel <= SimVarIndexLimits.Default.MaxEngines; channel++)
        {
            var on = ReadBool(bag, SimVarIds.EngFuelPumpOn, channel);
            if (on is null)
            {
                continue;
            }

            any = (any ?? false) || on.Value;
        }

        return any;
    }

    private static double ReadDouble(SimConnectCatalogValueBag bag, string id, int? channelIndex = null)
    {
        if (!bag.TryGet(id, out var cached, channelIndex) || cached.TimedOut || cached.Value is null)
        {
            return double.NaN;
        }

        return CoerceFiniteDouble(cached.Value);
    }

    private static double CoerceFiniteDouble(object value) =>
        value switch
        {
            double d when double.IsFinite(d) => d,
            float f when double.IsFinite(f) => f,
            int i => i,
            long l => l,
            bool b => b ? 1.0 : 0.0,
            _ => double.NaN,
        };

    private static bool? ReadBool(SimConnectCatalogValueBag bag, string id, int? channelIndex = null)
    {
        if (!bag.TryGet(id, out var cached, channelIndex) || cached.TimedOut || cached.Value is null)
        {
            return null;
        }

        return cached.Value switch
        {
            bool b => b,
            double d when double.IsFinite(d) => d >= 0.5,
            float f when double.IsFinite(f) => f >= 0.5f,
            int i => i != 0,
            _ => null,
        };
    }

    private static string? ReadString(SimConnectCatalogValueBag bag, string id)
    {
        if (!bag.TryGet(id, out var cached)
            || cached.TimedOut
            || cached.Value is not string s
            || string.IsNullOrWhiteSpace(s))
        {
            return null;
        }

        return s;
    }

    private static int? ReadInt32(SimConnectCatalogValueBag bag, string id)
    {
        var d = ReadDouble(bag, id);
        return double.IsFinite(d) ? (int)Math.Round(d) : null;
    }

    /// <summary>
    /// PARKING BRAKE is typically a position (0..1). Treat ≥ 0.5 as set when numeric;
    /// also accept a bool encoding.
    /// </summary>
    private static bool? ReadParkingBrake(SimConnectCatalogValueBag bag)
    {
        if (!bag.TryGet(SimVarIds.ParkingBrake, out var cached) || cached.TimedOut || cached.Value is null)
        {
            return null;
        }

        return cached.Value switch
        {
            bool b => b,
            double d when double.IsFinite(d) => d >= 0.5,
            float f when double.IsFinite(f) => f >= 0.5f,
            int i => i != 0,
            _ => null,
        };
    }
}
