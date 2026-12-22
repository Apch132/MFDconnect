using MFDConnect.Shared.Contracts;

namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Global SimVar catalogue (009.4 foundations · 009.5 real multi-domain coverage).
/// Camera is excluded. Adding SimVars here must not require page changes.
/// </summary>
public sealed class SimVarCatalog : ISimVarCatalog
{
    public static SimVarCatalog Default { get; } = new();

    private readonly IReadOnlyDictionary<string, SimVarDefinition> _byId;
    private readonly IReadOnlyList<SimVarDefinition> _all;
    private readonly IReadOnlyList<SimVarFunctionalGroup> _groups;

    public SimVarCatalog()
        : this(CreateSeed())
    {
    }

    public SimVarCatalog(IEnumerable<SimVarDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        _all = definitions.ToArray();
        if (_all.Count == 0)
        {
            throw new ArgumentException("Catalogue must contain at least one definition.", nameof(definitions));
        }

        var map = new Dictionary<string, SimVarDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in _all)
        {
            if (string.IsNullOrWhiteSpace(definition.Id))
            {
                throw new ArgumentException("SimVar definition id is required.");
            }

            if (string.IsNullOrWhiteSpace(definition.SimVarName))
            {
                throw new ArgumentException($"SimVar name required for '{definition.Id}'.");
            }

            if (!map.TryAdd(definition.Id, definition))
            {
                throw new ArgumentException($"Duplicate SimVar id '{definition.Id}'.");
            }
        }

        _byId = map;
        _groups = Enum.GetValues<SimVarFunctionalGroup>();
    }

    public IReadOnlyList<SimVarDefinition> All => _all;

    public IReadOnlyList<SimVarFunctionalGroup> Groups => _groups;

    public bool TryGet(string id, out SimVarDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return _byId.TryGetValue(id, out definition!);
    }

    public IReadOnlyList<SimVarDefinition> ByGroup(SimVarFunctionalGroup group) =>
        _all.Where(d => d.Group == group).ToArray();

    public IReadOnlyList<SimVarDefinition> ByCadence(SimVarCollectionCadence cadence) =>
        _all.Where(d => d.Cadence == cadence).ToArray();

    public IReadOnlyList<SimVarDefinition> DuePeriodic(
        DateTimeOffset utcNow,
        IReadOnlyDictionary<string, DateTimeOffset> lastCollectedUtcById)
    {
        ArgumentNullException.ThrowIfNull(lastCollectedUtcById);

        var due = new List<SimVarDefinition>();
        foreach (var definition in _all)
        {
            var period = SimVarCadenceSchedule.PeriodOf(definition.Cadence);
            if (period is null)
            {
                continue;
            }

            if (!lastCollectedUtcById.TryGetValue(definition.Id, out var last))
            {
                due.Add(definition);
                continue;
            }

            if (utcNow - last >= period.Value)
            {
                due.Add(definition);
            }
        }

        return due;
    }

    private static IReadOnlyList<SimVarDefinition> CreateSeed()
    {
        var list = new List<SimVarDefinition>(220);

        // --- Aircraft identity / configuration (OnAircraftChanged) ---
        list.AddRange(
        [
            Def(SimVarIds.AircraftTitle, "TITLE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Aircraft title / livery name."),
            Def(SimVarIds.AtcId, "ATC ID", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "ATC callsign / registration."),
            Def(SimVarIds.AtcModel, "ATC MODEL", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "ATC model code."),
            Def(SimVarIds.AtcType, "ATC TYPE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "ATC type code."),
            Def(SimVarIds.AircraftCategory, "CATEGORY", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Aircraft category (Airplane / Helicopter / …)."),
            Def(SimVarIds.NumberOfEngines, "NUMBER OF ENGINES", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.OnAircraftChanged,
                optional: false, "Engine channel count for indexed reads."),
            Def(SimVarIds.EngineType, "ENGINE TYPE", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "0 piston · 1 jet · 5 turboprop · 3 helo."),
            Def(SimVarIds.EmptyWeight, "EMPTY WEIGHT", "pounds", SimVarValueKind.Double,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Empty weight."),
            Def(SimVarIds.MaxGrossWeight, "MAX GROSS WEIGHT", "pounds", SimVarValueKind.Double,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Maximum gross weight."),
            Def(SimVarIds.WingSpan, "WING SPAN", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Wingspan."),
        ]);

        // --- Flight dynamics (supplementary SimVars; core pose/speed from Aircraft API) ---
        list.AddRange(
        [
            Def(SimVarIds.Mach, "AIRSPEED MACH", "mach", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Realtime,
                optional: true, "Mach number."),
            Def(SimVarIds.AngleOfAttack, "INCIDENCE ALPHA", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Realtime,
                optional: true, "Angle of attack."),
            Def(SimVarIds.GForce, "G FORCE", "GForce", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Fast,
                optional: true, "Load factor."),
            Def(SimVarIds.AccelerationBodyZ, "ACCELERATION BODY Z", "feet per second squared", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Fast,
                optional: true, "Longitudinal body acceleration."),
            Def(SimVarIds.TurnCoordinatorBall, "TURN COORDINATOR BALL", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Fast,
                optional: true, "Slip / skid ball."),
            Def(SimVarIds.RelativeWindVelocityBodyX, "RELATIVE WIND VELOCITY BODY X", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Normal,
                optional: true, "Relative wind body X."),
            Def(SimVarIds.RelativeWindVelocityBodyY, "RELATIVE WIND VELOCITY BODY Y", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Normal,
                optional: true, "Relative wind body Y."),
            Def(SimVarIds.RelativeWindVelocityBodyZ, "RELATIVE WIND VELOCITY BODY Z", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Normal,
                optional: true, "Relative wind body Z."),
            Def(SimVarIds.AbsoluteTime, "ABSOLUTE TIME", "seconds", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightDynamics, SimVarCollectionCadence.Slow,
                optional: true, "Absolute simulation time."),
        ]);

        // --- Instruments ---
        list.AddRange(
        [
            Def(SimVarIds.IndicatedAltitude, "INDICATED ALTITUDE", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.Instruments, SimVarCollectionCadence.Realtime,
                optional: true, "Indicated altitude."),
            Def(SimVarIds.RadioHeight, "RADIO HEIGHT", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.Instruments, SimVarCollectionCadence.Realtime,
                optional: true, "Radio / AGL height."),
            Def(SimVarIds.PressureAltitude, "PRESSURE ALTITUDE", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.Instruments, SimVarCollectionCadence.Fast,
                optional: true, "Pressure altitude."),
            Def(SimVarIds.KohlsmanSettingMb, "KOHLSMAN SETTING MB", "millibars", SimVarValueKind.Double,
                SimVarFunctionalGroup.Instruments, SimVarCollectionCadence.Normal,
                optional: true, "Altimeter setting (MB)."),
        ]);

        // --- Weather / environment ---
        list.AddRange(
        [
            Def(SimVarIds.AmbientTemperature, "AMBIENT TEMPERATURE", "celsius", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Outside air temperature."),
            Def(SimVarIds.SeaLevelPressure, "SEA LEVEL PRESSURE", "millibars", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "QNH / sea-level pressure."),
            Def(SimVarIds.AmbientWindVelocity, "AMBIENT WIND VELOCITY", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Normal,
                optional: true, "Ambient wind speed."),
            Def(SimVarIds.AmbientWindDirection, "AMBIENT WIND DIRECTION", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Normal,
                optional: true, "Ambient wind direction true."),
            Def(SimVarIds.AmbientWindX, "AMBIENT WIND X", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Normal,
                optional: true, "Wind component X."),
            Def(SimVarIds.AmbientWindY, "AMBIENT WIND Y", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Normal,
                optional: true, "Wind component Y."),
            Def(SimVarIds.AmbientWindZ, "AMBIENT WIND Z", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Normal,
                optional: true, "Wind component Z."),
            Def(SimVarIds.AmbientVisibility, "AMBIENT VISIBILITY", "meters", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Visibility."),
            Def(SimVarIds.AmbientPrecipRate, "AMBIENT PRECIP RATE", "millimeters of water", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Precipitation rate."),
            Def(SimVarIds.AmbientPrecipState, "AMBIENT PRECIP STATE", "mask", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Precipitation state mask."),
            Def(SimVarIds.AmbientInCloud, "AMBIENT IN CLOUD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "In cloud."),
            Def(SimVarIds.StructuralIcePct, "STRUCTURAL ICE PCT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Structural ice percent."),
            Def(SimVarIds.LocalTime, "LOCAL TIME", "seconds", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Local time of day (seconds)."),
            Def(SimVarIds.ZuluTime, "ZULU TIME", "seconds", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeatherEnvironment, SimVarCollectionCadence.Slow,
                optional: true, "Zulu time of day (seconds)."),
        ]);

        // --- Flight controls ---
        list.AddRange(
        [
            Def(SimVarIds.ElevatorPosition, "ELEVATOR POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Realtime,
                optional: true, "Elevator surface position."),
            Def(SimVarIds.AileronPosition, "AILERON POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Realtime,
                optional: true, "Aileron surface position."),
            Def(SimVarIds.RudderPosition, "RUDDER POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Realtime,
                optional: true, "Rudder surface position."),
            Def(SimVarIds.YokeXPosition, "YOKE X POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Realtime,
                optional: true, "Yoke / stick X."),
            Def(SimVarIds.YokeYPosition, "YOKE Y POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Realtime,
                optional: true, "Yoke / stick Y."),
            Def(SimVarIds.ElevatorTrimPosition, "ELEVATOR TRIM POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Fast,
                optional: true, "Elevator trim position."),
            Def(SimVarIds.AileronTrimPct, "AILERON TRIM PCT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Fast,
                optional: true, "Aileron trim percent."),
            Def(SimVarIds.RudderTrimPct, "RUDDER TRIM PCT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Fast,
                optional: true, "Rudder trim percent."),
            Def(SimVarIds.FlapsHandlePct, "FLAPS HANDLE PERCENT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Flaps handle percent."),
            Def(SimVarIds.FlapsLeftPct, "TRAILING EDGE FLAPS LEFT PERCENT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Left flaps percent."),
            Def(SimVarIds.FlapsRightPct, "TRAILING EDGE FLAPS RIGHT PERCENT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Right flaps percent."),
            Def(SimVarIds.SpoilersHandlePct, "SPOILERS HANDLE POSITION", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Spoilers / speedbrake handle."),
            Def(SimVarIds.SpoilersArmed, "SPOILERS ARMED", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Spoilers armed."),
            Def(SimVarIds.BrakeLeftPct, "BRAKE LEFT POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Fast,
                optional: true, "Left brake position."),
            Def(SimVarIds.BrakeRightPct, "BRAKE RIGHT POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Fast,
                optional: true, "Right brake position."),
            Def(SimVarIds.ParkingBrake, "BRAKE PARKING POSITION", "position", SimVarValueKind.Double,
                SimVarFunctionalGroup.FlightControls, SimVarCollectionCadence.Normal,
                optional: true, "Parking brake position."),
        ]);

        // --- Engines (indexed Fast + identity OnAircraftChanged above) ---
        list.AddRange(
        [
            Indexed(SimVarIds.GeneralEngRpm, "GENERAL ENG RPM:{n}", "rpm", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.PreferPowerOrThrottle,
                "GENERAL ENG RPM / piston & turboprop regime."),
            Indexed(SimVarIds.TurbEngN1, "TURB ENG N1:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.PreferPowerOrThrottle,
                "Turbine N1 percent."),
            Indexed(SimVarIds.TurbEngN2, "TURB ENG N2:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.None,
                "Turbine N2 percent."),
            Indexed(SimVarIds.GeneralEngCombustion, "GENERAL ENG COMBUSTION:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.None,
                "Engine combustion / ACTIVE."),
            Indexed(SimVarIds.GeneralEngThrottle, "GENERAL ENG THROTTLE LEVER POSITION:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.PreferPowerOrThrottle,
                "Throttle lever position percent."),
            Indexed(SimVarIds.EngFuelFlowPph, "ENG FUEL FLOW PPH:{n}", "pounds per hour", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Fuel flow pounds per hour."),
            // 016.7.1C — requested in psi, matching AircraftEngineChannel.OilPressurePsi and the
            // "PSI" label on the piston layout. The previous "psf" request fed a psi-labelled
            // gauge with a value 144× too large.
            Indexed(SimVarIds.GeneralEngOilPressure, "GENERAL ENG OIL PRESSURE:{n}", "psi", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Oil pressure."),
            Indexed(SimVarIds.GeneralEngOilTemp, "GENERAL ENG OIL TEMPERATURE:{n}", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Oil temperature."),
            Indexed(SimVarIds.EngExhaustGasTemp, "ENG EXHAUST GAS TEMPERATURE:{n}", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "EGT."),
            // 016.7.1C — requested in rankine so the value matches the IttRankine field and the
            // Rankine→°C conversion applied downstream. Requesting celsius produced an ITT / TOT
            // reading that was converted a second time.
            Indexed(SimVarIds.TurbEngItt, "TURB ENG ITT:{n}", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "ITT / TOT."),
            Indexed(SimVarIds.RecipEngManifoldPressure, "RECIP ENG MANIFOLD PRESSURE:{n}", "inHg", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Manifold pressure."),
            Indexed(SimVarIds.TurbEngTorque, "TURB ENG MAX TORQUE PERCENT:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Turbine torque percent."),
            Indexed(SimVarIds.PropRpm, "PROP RPM:{n}", "rpm", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.None,
                "Propeller RPM."),
            Indexed(SimVarIds.GeneralEngMixture, "GENERAL ENG MIXTURE LEVER POSITION:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Mixture lever percent."),
            Indexed(SimVarIds.ConditionDetent, "TURB ENG CONDITION LEVER POSITION:{n}", "enum", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow,
                "engine", SimVarFallbackStrategy.None,
                "Turboprop idle selector detent where configured."),
            Indexed(SimVarIds.GeneralEngPropellerLever, "GENERAL ENG PROPELLER LEVER POSITION:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Propeller lever percent."),
            Indexed(SimVarIds.TurbEngAfterburner, "TURB ENG AFTERBURNER:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Afterburner active."),
            Indexed(SimVarIds.TurbEngReverseNozzlePct, "TURB ENG REVERSE NOZZLE PERCENT:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Reverse nozzle percent."),
            // 016.7.1C — per-engine CHT for the piston layout. SimConnect exposes one CHT per
            // engine, not one per cylinder, so the piston layout labels the bars by engine.
            Indexed(SimVarIds.RecipEngCylinderHeadTemp, "RECIP ENG CYLINDER HEAD TEMPERATURE:{n}", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Cylinder head temperature."),
        ]);

        // --- Fuel ---
        list.AddRange(
        [
            Def(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Total fuel quantity."),
            Def(SimVarIds.FuelTotalCapacity, "FUEL TOTAL CAPACITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Total fuel capacity."),
            Def(SimVarIds.FuelTotalWeight, "FUEL TOTAL QUANTITY WEIGHT", "pounds", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Total fuel weight."),
            Def(SimVarIds.FuelSelectedQuantity, "FUEL SELECTED QUANTITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Selected tank quantity."),
            Def(SimVarIds.FuelTankCenterLevel, "FUEL TANK CENTER LEVEL", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Center tank level."),
            Def(SimVarIds.FuelTankLeftMainLevel, "FUEL TANK LEFT MAIN LEVEL", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Left main tank level."),
            Def(SimVarIds.FuelTankRightMainLevel, "FUEL TANK RIGHT MAIN LEVEL", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Right main tank level."),
            Def(SimVarIds.FuelTankCenterQuantity, "FUEL TANK CENTER QUANTITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Center tank quantity."),
            Def(SimVarIds.FuelTankLeftMainQuantity, "FUEL TANK LEFT MAIN QUANTITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Left main tank quantity."),
            Def(SimVarIds.FuelTankRightMainQuantity, "FUEL TANK RIGHT MAIN QUANTITY", "gallons", SimVarValueKind.Double,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Right main tank quantity."),
            Def(SimVarIds.FuelCrossfeed, "FUEL CROSS FEED", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                optional: true, "Fuel crossfeed."),
            Indexed(SimVarIds.EngFuelPumpOn, "GENERAL ENG FUEL PUMP ON:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Normal,
                "engine", SimVarFallbackStrategy.None,
                "Engine fuel pump on."),
        ]);

        // --- Electrical ---
        list.AddRange(
        [
            Def(SimVarIds.ElectricalMasterBattery, "ELECTRICAL MASTER BATTERY", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Master battery."),
            Def(SimVarIds.AvionicsMaster, "AVIONICS MASTER SWITCH", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Avionics master."),
            Def(SimVarIds.Alternator, "GENERAL ENG MASTER ALTERNATOR", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Master alternator."),
            Def(SimVarIds.ElectricalBatteryVoltage, "ELECTRICAL BATTERY VOLTAGE", "volts", SimVarValueKind.Double,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Battery voltage."),
            Def(SimVarIds.ElectricalBatteryLoad, "ELECTRICAL BATTERY LOAD", "amperes", SimVarValueKind.Double,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Battery load."),
            Def(SimVarIds.ElectricalMainBusVoltage, "ELECTRICAL MAIN BUS VOLTAGE", "volts", SimVarValueKind.Double,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Main bus voltage."),
            Def(SimVarIds.ElectricalAvionicsBusVoltage, "ELECTRICAL AVIONICS BUS VOLTAGE", "volts", SimVarValueKind.Double,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Normal,
                optional: true, "Avionics bus voltage."),
            Def(SimVarIds.ExternalPowerOn, "EXTERNAL POWER ON", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Slow,
                optional: true, "External power on."),
            Def(SimVarIds.ExternalPowerAvailable, "EXTERNAL POWER AVAILABLE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Slow,
                optional: true, "External power available."),
            Def(SimVarIds.ApuGeneratorSwitch, "APU GENERATOR SWITCH", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Slow,
                optional: true, "APU generator switch."),
            Def(SimVarIds.ApuGeneratorActive, "APU GENERATOR ACTIVE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Electrical, SimVarCollectionCadence.Slow,
                optional: true, "APU generator active."),
        ]);

        // --- Hydraulic / pneumatic / pressurization ---
        list.AddRange(
        [
            Def(SimVarIds.HydraulicPressure, "HYDRAULIC PRESSURE:1", "psf", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Normal,
                optional: true, "Hydraulic pressure circuit 1."),
            Def(SimVarIds.HydraulicReservoirPct, "HYDRAULIC RESERVOIR PERCENT:1", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Slow,
                optional: true, "Hydraulic reservoir percent."),
            Def(SimVarIds.BleedAirSourceControl, "BLEED AIR SOURCE CONTROL", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Slow,
                optional: true, "Bleed air source."),
            Def(SimVarIds.CabinAltitude, "PRESSURIZATION CABIN ALTITUDE", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Normal,
                optional: true, "Cabin altitude."),
            Def(SimVarIds.CabinPressure, "PRESSURIZATION CABIN ALTITUDE GOAL", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Slow,
                optional: true, "Cabin altitude goal."),
            Def(SimVarIds.PressureDiff, "PRESSURIZATION PRESSURE DIFFERENTIAL", "psf", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Normal,
                optional: true, "Cabin pressure differential."),
            Def(SimVarIds.OxygenTotalPct, "OXYGEN TOTAL PERCENTAGE", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.OnDemand,
                optional: true, "Unresolved legacy name rejected by MSFS. No documented generic oxygen percentage. Diagnostic only."),
        ]);

        // --- Gear / brakes ---
        list.AddRange(
        [
            Def(SimVarIds.GearHandlePosition, "GEAR HANDLE POSITION", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Normal,
                optional: true, "Gear handle."),
            Def(SimVarIds.GearCenterPosition, "GEAR CENTER POSITION", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Nose / center gear position."),
            Def(SimVarIds.GearLeftPosition, "GEAR LEFT POSITION", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Left gear position."),
            Def(SimVarIds.GearRightPosition, "GEAR RIGHT POSITION", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Right gear position."),
            Def(SimVarIds.GearCenterIsOnGround, "GEAR IS ON GROUND:0", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Center gear weight-on-wheels."),
            Def(SimVarIds.GearLeftIsOnGround, "GEAR IS ON GROUND:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Left gear weight-on-wheels."),
            Def(SimVarIds.GearRightIsOnGround, "GEAR IS ON GROUND:2", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Fast,
                optional: true, "Right gear weight-on-wheels."),
            Def(SimVarIds.GearEmergencyHandle, "GEAR EMERGENCY HANDLE POSITION", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Slow,
                optional: true, "Emergency gear handle."),
            Def(SimVarIds.AntiskidBrakesActive, "ANTISKID BRAKES ACTIVE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Slow,
                optional: true, "Anti-skid active."),
            Def(SimVarIds.AutoBrakeSwitch, "AUTO BRAKE SWITCH CB", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Slow,
                optional: true, "Autobrake switch."),
        ]);

        // --- Autopilot ---
        list.AddRange(
        [
            Def(SimVarIds.AutopilotMaster, "AUTOPILOT MASTER", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Autopilot master."),
            Def(SimVarIds.AutopilotFlightDirector, "AUTOPILOT FLIGHT DIRECTOR ACTIVE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Flight director."),
            Def(SimVarIds.AutopilotHeadingLock, "AUTOPILOT HEADING LOCK", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Heading hold."),
            Def(SimVarIds.AutopilotHeadingLockDir, "AUTOPILOT HEADING LOCK DIR", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Selected heading."),
            Def(SimVarIds.AutopilotAltitudeLock, "AUTOPILOT ALTITUDE LOCK", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Altitude hold."),
            Def(SimVarIds.AutopilotAltitudeLockVar, "AUTOPILOT ALTITUDE LOCK VAR", "feet", SimVarValueKind.Double,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Selected altitude."),
            Def(SimVarIds.AutopilotVerticalHold, "AUTOPILOT VERTICAL HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Vertical speed hold."),
            Def(SimVarIds.AutopilotVerticalHoldVar, "AUTOPILOT VERTICAL HOLD VAR", "feet/minute", SimVarValueKind.Double,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Selected vertical speed."),
            Def(SimVarIds.AutopilotAirspeedHold, "AUTOPILOT AIRSPEED HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Airspeed hold."),
            Def(SimVarIds.AutopilotAirspeedHoldVar, "AUTOPILOT AIRSPEED HOLD VAR", "knots", SimVarValueKind.Double,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Selected airspeed."),
            Def(SimVarIds.AutopilotMachHold, "AUTOPILOT MACH HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Mach hold."),
            Def(SimVarIds.AutopilotNav1Lock, "AUTOPILOT NAV1 LOCK", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "NAV lock."),
            Def(SimVarIds.AutopilotApproachHold, "AUTOPILOT APPROACH HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Approach hold."),
            Def(SimVarIds.AutopilotGlideslopeHold, "AUTOPILOT GLIDESLOPE HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Glideslope hold."),
            Def(SimVarIds.AutothrottleActive, "AUTOPILOT THROTTLE ARM", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Normal,
                optional: true, "Autothrottle arm."),
        ]);

        // --- Navigation ---
        list.AddRange(
        [
            Def(SimVarIds.GpsDrivesNav1, "GPS DRIVES NAV1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "Source for the NAV1 indicator."),
            Def(SimVarIds.GpsCdiNeedle, "GPS CDI NEEDLE", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "GPS-scaled lateral deflection (-127 to 127)."),
            Def(SimVarIds.GpsWpNextId, "GPS WP NEXT ID", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Slow,
                optional: true, "Next GPS waypoint."),
            Def(SimVarIds.GpsWpNextLat, "GPS WP NEXT LAT", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Slow,
                optional: true, "Next WP latitude."),
            Def(SimVarIds.GpsWpNextLon, "GPS WP NEXT LON", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Slow,
                optional: true, "Next WP longitude."),
            Def(SimVarIds.GpsWpDistance, "GPS WP DISTANCE", "nautical miles", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "Distance to next WP."),
            Def(SimVarIds.GpsWpBearing, "GPS WP BEARING", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "Bearing to next WP."),
            Def(SimVarIds.GpsWpDesiredTrack, "GPS WP DESIRED TRACK", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "Desired track."),
            Def(SimVarIds.GpsWpCrossTrack, "GPS WP CROSS TRK", "nautical miles", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "Cross-track error."),
            Def(SimVarIds.NavObs, "NAV OBS:1", "degrees", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 OBS."),
            Def(SimVarIds.NavCdi, "NAV CDI:1", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Fast,
                optional: true, "NAV1 CDI deflection."),
            Def(SimVarIds.NavGsi, "NAV GSI:1", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Fast,
                optional: true, "NAV1 GSI deflection."),
            Def(SimVarIds.NavHasLocalizer, "NAV HAS LOCALIZER:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 has localizer."),
            Def(SimVarIds.NavHasGlideSlope, "NAV HAS GLIDE SLOPE:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 has glideslope."),
            Def(SimVarIds.NavDme, "NAV DME:1", "nautical miles", SimVarValueKind.Double,
                SimVarFunctionalGroup.Navigation, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 DME."),
        ]);

        // --- Radios ---
        list.AddRange(
        [
            Def(SimVarIds.ComActiveFrequency, "COM ACTIVE FREQUENCY:1", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "COM1 active."),
            Def(SimVarIds.ComStandbyFrequency, "COM STANDBY FREQUENCY:1", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "COM1 standby."),
            Def(SimVarIds.Com2ActiveFrequency, "COM ACTIVE FREQUENCY:2", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "COM2 active."),
            Def(SimVarIds.Com2StandbyFrequency, "COM STANDBY FREQUENCY:2", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "COM2 standby."),
            Def(SimVarIds.Nav1ActiveFrequency, "NAV ACTIVE FREQUENCY:1", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 active."),
            Def(SimVarIds.Nav1StandbyFrequency, "NAV STANDBY FREQUENCY:1", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "NAV1 standby."),
            Def(SimVarIds.UnlimitedFuel, "UNLIMITED FUEL", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Fuel, SimVarCollectionCadence.Slow,
                optional: true, "UNLIMITED FUEL (read only)."),
            Def(SimVarIds.Backcourse, "AUTOPILOT BACKCOURSE HOLD", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Slow,
                optional: true, "AUTOPILOT BACKCOURSE HOLD (read only)."),
            Def(SimVarIds.YawDamper, "AUTOPILOT YAW DAMPER", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Slow,
                optional: true, "AUTOPILOT YAW DAMPER (read only)."),
            Def(SimVarIds.MachTarget, "AUTOPILOT MACH HOLD VAR", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Autopilot, SimVarCollectionCadence.Slow,
                optional: true, "AUTOPILOT MACH HOLD VAR (read only)."),
            Def(SimVarIds.Nav2StandbyMhz, "NAV STANDBY FREQUENCY:2", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "NAV STANDBY FREQUENCY:2 (read only)."),
            Def(SimVarIds.TransponderIdent, "TRANSPONDER IDENT:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "TRANSPONDER IDENT:1 (read only)."),
            Def(SimVarIds.NavHasDme, "NAV HAS DME:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "NAV HAS DME:1 (read only)."),
            Def(SimVarIds.NavToFrom, "NAV TOFROM:1", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "NAV TOFROM:1 (read only)."),
            Def(SimVarIds.HydraulicPumpSwitch, "HYDRAULIC SWITCH:1", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimVarCollectionCadence.Slow,
                optional: true, "HYDRAULIC SWITCH:1 (read only)."),
            Def(SimVarIds.GearWarning, "GEAR WARNING:0", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.GearBrakes, SimVarCollectionCadence.Slow,
                optional: true, "GEAR WARNING:0 (read only)."),
            Def(SimVarIds.Nav2ActiveFrequency, "NAV ACTIVE FREQUENCY:2", "MHz", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "NAV2 active."),
            Def(SimVarIds.AdfActiveFrequency, "ADF ACTIVE FREQUENCY:1", "Frequency ADF BCD32", SimVarValueKind.Double,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Normal,
                optional: true, "ADF1 active."),
            Def(SimVarIds.TransponderCode, "TRANSPONDER CODE:1", "BCO16", SimVarValueKind.Int32,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "Transponder code."),
            Def(SimVarIds.TransponderState, "TRANSPONDER STATE:1", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.Radios, SimVarCollectionCadence.Slow,
                optional: true, "Transponder state."),
        ]);

        // --- Lighting ---
        list.AddRange(
        [
            Def(SimVarIds.LightNav, "LIGHT NAV", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Navigation lights."),
            Def(SimVarIds.LightBeacon, "LIGHT BEACON", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Beacon."),
            Def(SimVarIds.LightStrobe, "LIGHT STROBE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Strobe."),
            Def(SimVarIds.LightLanding, "LIGHT LANDING", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Landing lights."),
            Def(SimVarIds.LightTaxi, "LIGHT TAXI", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Taxi light."),
            Def(SimVarIds.LightPanel, "LIGHT PANEL", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Panel lights."),
            Def(SimVarIds.LightCabin, "LIGHT CABIN", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Cabin lights."),
            Def(SimVarIds.LightLogo, "LIGHT LOGO", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Logo light."),
            Def(SimVarIds.LightWing, "LIGHT WING", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Wing lights."),
            Def(SimVarIds.LightRecognition, "LIGHT RECOGNITION", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Lighting, SimVarCollectionCadence.Slow,
                optional: true, "Recognition lights."),
        ]);

        // --- Weight / payload / CG ---
        list.AddRange(
        [
            Def(SimVarIds.TotalWeight, "TOTAL WEIGHT", "pounds", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.Normal,
                optional: true, "Total weight."),
            Def(SimVarIds.CgPercent, "CG PERCENT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.Slow,
                optional: true, "CG percent MAC."),
            // Official MSFS names are CG AFT/FWD LIMIT (not CG MAX *). Wrong names → UnrecognizedId (010.2D).
            Def(SimVarIds.CgAftLimit, "CG AFT LIMIT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "CG aft limit (MSFS: CG AFT LIMIT)."),
            Def(SimVarIds.CgFwdLimit, "CG FWD LIMIT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "CG forward limit (MSFS: CG FWD LIMIT). Catalog typo CG MAX FWD LIMIT removed 010.2D."),
            Def(SimVarIds.PayloadStationCount, "PAYLOAD STATION COUNT", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Payload station count."),
            Indexed(SimVarIds.PayloadStationWeight, "PAYLOAD STATION WEIGHT:{n}", "pounds", SimVarValueKind.Double,
                SimVarFunctionalGroup.WeightPayloadCg, SimVarCollectionCadence.Slow,
                "payload", SimVarFallbackStrategy.None,
                "Payload station weight."),
        ]);

        // --- Simulator state / session ---
        list.AddRange(
        [
            Def(SimVarIds.SimulationRate, "SIMULATION RATE", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.SimulatorStateSession, SimVarCollectionCadence.Slow,
                optional: true, "Simulation rate."),
            Def(SimVarIds.SimDisabled, "SIM DISABLED", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.SimulatorStateSession, SimVarCollectionCadence.Slow,
                optional: true, "Simulation disabled / paused-like."),
            Def(SimVarIds.SlewActive, "IS SLEW ACTIVE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.SimulatorStateSession, SimVarCollectionCadence.Slow,
                optional: true, "Slew mode."),
            Def(SimVarIds.CrashFlag, "CRASH FLAG", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.SimulatorStateSession, SimVarCollectionCadence.Slow,
                optional: true, "Crash state."),
            Def(SimVarIds.AircraftLoaded, "TITLE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.SimulatorStateSession, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Loaded aircraft title fingerprint."),
        ]);

        // --- ATC / traffic (standard accessible only) ---
        list.AddRange(
        [
            Def(SimVarIds.AtcAirline, "ATC AIRLINE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AtcTraffic, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "ATC airline."),
            Def(SimVarIds.AtcFlightNumber, "ATC FLIGHT NUMBER", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AtcTraffic, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "ATC flight number."),
            Def(SimVarIds.AtcHeavy, "ATC HEAVY", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.AtcTraffic, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Heavy category."),
        ]);

        // --- Helicopter (capability-gated in collector) ---
        list.AddRange(
        [
            Def(SimVarIds.RotorRpmPct, "ROTOR RPM PCT:0", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Helicopter, SimVarCollectionCadence.Fast,
                optional: true, "Rotor RPM percent."),
            Def(SimVarIds.CollectivePosition, "COLLECTIVE POSITION", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Helicopter, SimVarCollectionCadence.Fast,
                optional: true, "Collective position."),
            Def(SimVarIds.TailRotorBladePitchPct, "TAIL ROTOR BLADE PITCH PCT", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Helicopter, SimVarCollectionCadence.Fast,
                optional: true, "Tail rotor pitch."),
            Def(SimVarIds.RotorBrakeActive, "ROTOR BRAKE ACTIVE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Helicopter, SimVarCollectionCadence.Normal,
                optional: true, "Rotor brake."),
        ]);

        // --- Glider (capability-gated) ---
        list.AddRange(
        [
            Def(SimVarIds.DesignSpoilersAvailable, "SPOILER AVAILABLE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Glider, SimVarCollectionCadence.OnAircraftChanged,
                optional: true, "Spoilers available (glider SA)."),
        ]);

        // --- Balloon / special (capability-gated) ---
        list.AddRange(
        [
            Def(SimVarIds.BalloonValve, "BALLOON VALVE PCT OPEN", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.BalloonSpecialAircraft, SimVarCollectionCadence.Normal,
                optional: true, "Balloon valve."),
            Def(SimVarIds.BalloonBurner, "BURNER FUEL PRESSURE", "psf", SimVarValueKind.Double,
                SimVarFunctionalGroup.BalloonSpecialAircraft, SimVarCollectionCadence.Normal,
                optional: true, "Balloon burner fuel pressure."),
        ]);

        // --- Ground operations ---
        list.AddRange(
        [
            Def(SimVarIds.PushbackAttached, "PUSHBACK ATTACHED", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Pushback attached."),
            Def(SimVarIds.PushbackAvailable, "PUSHBACK AVAILABLE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Pushback available."),
            Def(SimVarIds.PushbackWaitFlag, "PUSHBACK WAIT", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Pushback waiting."),
            Def(SimVarIds.CanopyOpen, "CANOPY OPEN", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Canopy open percent."),
            Def(SimVarIds.ExitOpen, "EXIT OPEN:0", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Primary exit open percent."),
            Def(SimVarIds.InteractivePointOpen, "INTERACTIVE POINT OPEN:0", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.GroundOperationsServices, SimVarCollectionCadence.Slow,
                optional: true, "Interactive point 0 open."),
        ]);

        // --- Failures (OnDemand + a few Slow for SA) ---
        list.AddRange(
        [
            Def(SimVarIds.PartialPanelAdf, "PARTIAL PANEL ADF", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel ADF failure."),
            Def(SimVarIds.PartialPanelAirspeed, "PARTIAL PANEL AIRSPEED", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel airspeed."),
            Def(SimVarIds.PartialPanelAltimeter, "PARTIAL PANEL ALTIMETER", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel altimeter."),
            Def(SimVarIds.PartialPanelAttitude, "PARTIAL PANEL ATTITUDE", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel attitude."),
            Def(SimVarIds.PartialPanelComm, "PARTIAL PANEL COMM", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel COMM."),
            Def(SimVarIds.PartialPanelCompass, "PARTIAL PANEL COMPASS", "enum", SimVarValueKind.Int32,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.OnDemand,
                optional: true, "Partial panel compass."),
            Indexed(SimVarIds.EngineFailed, "ENG FAILED:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.FailuresWearDamage, SimVarCollectionCadence.Fast,
                "engine", SimVarFallbackStrategy.None,
                "Engine failed flag."),
        ]);

        list.AddRange(
        [
            Indexed(SimVarIds.Fire, "ENG ON FIRE:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "ENG ON FIRE."),
            Indexed(SimVarIds.GeneralFailed, "GENERAL ENG FAILED:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "GENERAL ENG FAILED."),
            Indexed(SimVarIds.Starting, "GENERAL ENG STARTER ACTIVE:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "GENERAL ENG STARTER ACTIVE."),
            Indexed(SimVarIds.Igniting, "TURB ENG IS IGNITING:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "TURB ENG IS IGNITING."),
            Indexed(SimVarIds.OilQuantity, "ENG OIL QUANTITY:{n}", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, "engine", SimVarFallbackStrategy.None, "ENG OIL QUANTITY."),
            Indexed(SimVarIds.OilLeaked, "GENERAL ENG OIL LEAKED PERCENT:{n}", "percent", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, "engine", SimVarFallbackStrategy.None, "GENERAL ENG OIL LEAKED PERCENT."),
            Indexed(SimVarIds.FuelPressure, "GENERAL ENG FUEL PRESSURE:{n}", "psi", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "GENERAL ENG FUEL PRESSURE."),
            Indexed(SimVarIds.Vibration, "ENG VIBRATION:{n}", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "ENG VIBRATION."),
            Indexed(SimVarIds.TurbineVibration, "TURB ENG VIBRATION:{n}", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "TURB ENG VIBRATION."),
            Indexed(SimVarIds.BladeAngle, "PROP BETA:{n}", "radians", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "PROP BETA."),
            Indexed(SimVarIds.Feathered, "PROP FEATHERED:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "PROP FEATHERED."),
            Indexed(SimVarIds.ReverseEngaged, "GENERAL ENG REVERSE THRUST ENGAGED:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "GENERAL ENG REVERSE THRUST ENGAGED."),
            Indexed(SimVarIds.PrimaryNozzle, "TURB ENG PRIMARY NOZZLE PERCENT:{n}", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, "engine", SimVarFallbackStrategy.None, "TURB ENG PRIMARY NOZZLE PERCENT."),
            Indexed(SimVarIds.MagLeft, "RECIP ENG LEFT MAGNETO:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "RECIP ENG LEFT MAGNETO."),
            Indexed(SimVarIds.MagRight, "RECIP ENG RIGHT MAGNETO:{n}", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "RECIP ENG RIGHT MAGNETO."),
            Indexed(SimVarIds.Transmission16K, "ENG TRANSMISSION PRESSURE:{n}", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, "engine", SimVarFallbackStrategy.None, "ENG TRANSMISSION PRESSURE."),
            Indexed(SimVarIds.TurbineTemp16K, "ENG TURBINE TEMPERATURE:{n}", "number", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, "engine", SimVarFallbackStrategy.None, "ENG TURBINE TEMPERATURE."),
            Def(SimVarIds.RotorTemperature, "ROTOR TEMPERATURE", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, true, "ROTOR TEMPERATURE."),
            Def(SimVarIds.MainRotorSpeed, "ROTOR RPM:0", "rpm", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, true, "ROTOR RPM:0."),
            Def(SimVarIds.SecondRotorSpeed, "ROTOR RPM:1", "rpm", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, true, "ROTOR RPM:1."),
            Def(SimVarIds.ApuSpeed, "APU PCT RPM", "percent over 100", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Normal, true, "APU PCT RPM."),
            Def(SimVarIds.OilWarning, "WARNING OIL PRESSURE", "bool", SimVarValueKind.Bool,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Fast, true, "WARNING OIL PRESSURE."),
            Def(SimVarIds.MaxOilRankine, "MAX OIL TEMPERATURE", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, true, "MAX OIL TEMPERATURE."),
            Def(SimVarIds.MaxEgtRankine, "MAX EGT", "rankine", SimVarValueKind.Double,
                SimVarFunctionalGroup.Engines, SimVarCollectionCadence.Slow, true, "MAX EGT."),
        ]);
        return list;
    }

    private static SimVarDefinition Def(
        string id,
        string simVar,
        string unit,
        SimVarValueKind kind,
        SimVarFunctionalGroup group,
        SimVarCollectionCadence cadence,
        bool optional,
        string description) =>
        new(
            Id: id,
            SimVarName: simVar,
            Unit: unit,
            ValueKind: kind,
            Group: group,
            Cadence: cadence,
            IsOptional: optional,
            DiagnosticDescription: description);

    private static SimVarDefinition Indexed(
        string id,
        string template,
        string unit,
        SimVarValueKind kind,
        SimVarFunctionalGroup group,
        SimVarCollectionCadence cadence,
        string slotName,
        SimVarFallbackStrategy fallback,
        string description) =>
        new(
            Id: id,
            SimVarName: template,
            Unit: unit,
            ValueKind: kind,
            Group: group,
            Cadence: cadence,
            IsOptional: true,
            IsIndexed: true,
            IndexSlotName: slotName,
            Fallback: fallback,
            DiagnosticDescription: description);
}
