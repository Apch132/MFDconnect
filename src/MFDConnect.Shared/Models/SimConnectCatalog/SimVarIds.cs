namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>Stable business identifiers for catalogue SimVars (009.4 / 009.5).</summary>
public static class SimVarIds
{
    public const string Fire = "engines.fire";
    public const string GeneralFailed = "engines.generalfailed";
    public const string Starting = "engines.starting";
    public const string Igniting = "engines.igniting";
    public const string OilQuantity = "engines.oilquantity";
    public const string OilLeaked = "engines.oilleaked";
    public const string FuelPressure = "engines.fuelpressure";
    public const string Vibration = "engines.vibration";
    public const string TurbineVibration = "engines.turbinevibration";
    public const string BladeAngle = "engines.bladeangle";
    public const string Feathered = "engines.feathered";
    public const string ReverseEngaged = "engines.reverseengaged";
    public const string PrimaryNozzle = "engines.primarynozzle";
    public const string MagLeft = "engines.magleft";
    public const string MagRight = "engines.magright";
    public const string Transmission16K = "engines.transmission16k";
    public const string TurbineTemp16K = "engines.turbinetemp16k";
    public const string RotorTemperature = "engines.rotortemperature";
    public const string MainRotorSpeed = "engines.mainrotorspeed";
    public const string SecondRotorSpeed = "engines.secondrotorspeed";
    public const string ApuSpeed = "engines.apuspeed";
    public const string OilWarning = "engines.oilwarning";
    public const string MaxOilRankine = "engines.maxoilrankine";
    public const string MaxEgtRankine = "engines.maxegtrankine";
    public const string UnlimitedFuel = "fuel.unlimitedfuel";
    public const string Backcourse = "autopilot.backcourse";
    public const string YawDamper = "autopilot.yawdamper";
    public const string MachTarget = "autopilot.machtarget";
    public const string Nav2StandbyMhz = "radios.nav2standbymhz";
    public const string TransponderIdent = "radios.transponderident";
    public const string NavHasDme = "radios.navhasdme";
    public const string NavToFrom = "radios.navtofrom";
    public const string HydraulicPumpSwitch = "hydraulicpneumaticpressurization.hydraulicpumpswitch";
    public const string GearWarning = "gearbrakes.gearwarning";
    public const string ConditionDetent = "engine.condition-detent";
    // Aircraft identity / configuration
    public const string AircraftTitle = "aircraft.title";
    public const string AtcId = "aircraft.atc-id";
    public const string AtcModel = "aircraft.atc-model";
    public const string AtcType = "aircraft.atc-type";
    public const string AircraftCategory = "aircraft.category";
    public const string NumberOfEngines = "engines.count";
    public const string EngineType = "engines.type";
    public const string EmptyWeight = "aircraft.empty-weight";
    public const string MaxGrossWeight = "aircraft.max-gross-weight";
    public const string WingSpan = "aircraft.wing-span";

    // Flight dynamics
    public const string Latitude = "flight.latitude";
    public const string Longitude = "flight.longitude";
    public const string AltitudeAglOrMsl = "flight.altitude";
    public const string Pitch = "flight.pitch";
    public const string Bank = "flight.bank";
    public const string HeadingTrue = "flight.heading-true";
    public const string HeadingMagnetic = "flight.heading-magnetic";
    public const string IndicatedAirspeed = "flight.ias";
    public const string TrueAirspeed = "flight.tas";
    public const string GroundSpeed = "flight.gs";
    public const string VerticalSpeed = "flight.vs";
    public const string Mach = "flight.mach";
    public const string AngleOfAttack = "flight.aoa";
    public const string SpoilersLeft = "flight.spoilers-left";
    public const string SpoilersRight = "flight.spoilers-right";
    public const string GForce = "flight.gforce";
    public const string AccelerationBodyZ = "flight.accel-body-z";
    public const string RelativeWindVelocityBodyX = "flight.rel-wind-x";
    public const string RelativeWindVelocityBodyY = "flight.rel-wind-y";
    public const string RelativeWindVelocityBodyZ = "flight.rel-wind-z";
    public const string TurnCoordinatorBall = "flight.turn-coordinator-ball";
    public const string OnGround = "flight.on-ground";
    public const string AbsoluteTime = "instruments.absolute-time";

    // Instruments / altitude
    public const string IndicatedAltitude = "instruments.indicated-altitude";
    public const string RadioHeight = "instruments.radio-height";
    public const string PressureAltitude = "instruments.pressure-altitude";
    public const string KohlsmanSettingMb = "instruments.kohlsman-mb";

    // Weather / environment
    public const string AmbientTemperature = "weather.ambient-temperature";
    public const string SeaLevelPressure = "weather.sea-level-pressure";
    public const string AmbientWindVelocity = "weather.wind-velocity";
    public const string AmbientWindDirection = "weather.wind-direction";
    public const string AmbientWindX = "weather.wind-x";
    public const string AmbientWindY = "weather.wind-y";
    public const string AmbientWindZ = "weather.wind-z";
    public const string AmbientVisibility = "weather.visibility";
    public const string AmbientPrecipRate = "weather.precip-rate";
    public const string AmbientPrecipState = "weather.precip-state";
    public const string AmbientInCloud = "weather.in-cloud";
    public const string StructuralIcePct = "weather.structural-ice-pct";
    public const string LocalTime = "weather.local-time";
    public const string ZuluTime = "weather.zulu-time";

    // Flight controls
    public const string ElevatorPosition = "controls.elevator";
    public const string AileronPosition = "controls.aileron";
    public const string RudderPosition = "controls.rudder";
    public const string ElevatorTrimPosition = "controls.elevator-trim";
    public const string AileronTrimPct = "controls.aileron-trim-pct";
    public const string RudderTrimPct = "controls.rudder-trim-pct";
    public const string FlapsHandlePct = "controls.flaps-handle-pct";
    public const string FlapsLeftPct = "controls.flaps-left-pct";
    public const string FlapsRightPct = "controls.flaps-right-pct";
    public const string SpoilersHandlePct = "controls.spoilers-handle-pct";
    public const string SpoilersArmed = "controls.spoilers-armed";
    public const string YokeXPosition = "controls.yoke-x";
    public const string YokeYPosition = "controls.yoke-y";
    public const string BrakeLeftPct = "controls.brake-left-pct";
    public const string BrakeRightPct = "controls.brake-right-pct";
    public const string ParkingBrake = "controls.parking-brake";

    // Engines (indexed)
    public const string GeneralEngRpm = "engines.general-rpm";
    public const string TurbEngN1 = "engines.turb-n1";
    public const string TurbEngN2 = "engines.turb-n2";
    public const string GeneralEngCombustion = "engines.combustion";
    public const string GeneralEngThrottle = "engines.throttle";
    public const string EngFuelFlowPph = "engines.fuel-flow-pph";
    public const string GeneralEngOilPressure = "engines.oil-pressure";
    public const string GeneralEngOilTemp = "engines.oil-temp";
    public const string EngExhaustGasTemp = "engines.egt";
    public const string TurbEngItt = "engines.itt";
    public const string RecipEngManifoldPressure = "engines.manifold-pressure";
    public const string TurbEngTorque = "engines.torque";
    public const string PropRpm = "engines.prop-rpm";
    public const string GeneralEngMixture = "engines.mixture";
    public const string GeneralEngPropellerLever = "engines.prop-lever";
    public const string TurbEngAfterburner = "engines.afterburner";
    public const string TurbEngReverseNozzlePct = "engines.reverse-nozzle-pct";
    public const string RecipEngCylinderHeadTemp = "engines.cht";

    // Fuel
    public const string FuelTotalQuantity = "fuel.total-quantity";
    public const string FuelTotalCapacity = "fuel.total-capacity";
    public const string FuelTotalWeight = "fuel.total-weight";
    public const string FuelSelectedQuantity = "fuel.selected-quantity";
    public const string FuelTankCenterLevel = "fuel.tank-center-level";
    public const string FuelTankLeftMainLevel = "fuel.tank-left-main-level";
    public const string FuelTankRightMainLevel = "fuel.tank-right-main-level";
    public const string FuelTankCenterQuantity = "fuel.tank-center-quantity";
    public const string FuelTankLeftMainQuantity = "fuel.tank-left-main-quantity";
    public const string FuelTankRightMainQuantity = "fuel.tank-right-main-quantity";
    public const string FuelPump = "fuel.pump";
    public const string FuelCrossfeed = "fuel.crossfeed";
    public const string EngFuelPumpOn = "fuel.eng-pump-on";

    // Electrical
    public const string ElectricalMasterBattery = "electrical.master-battery";
    public const string AvionicsMaster = "electrical.avionics-master";
    public const string Alternator = "electrical.alternator";
    public const string ElectricalBatteryVoltage = "electrical.battery-voltage";
    public const string ElectricalBatteryLoad = "electrical.battery-load";
    public const string ElectricalMainBusVoltage = "electrical.main-bus-voltage";
    public const string ElectricalAvionicsBusVoltage = "electrical.avionics-bus-voltage";
    public const string ExternalPowerOn = "electrical.external-power-on";
    public const string ExternalPowerAvailable = "electrical.external-power-available";
    public const string ApuGeneratorSwitch = "electrical.apu-generator-switch";
    public const string ApuGeneratorActive = "electrical.apu-generator-active";

    // Hydraulic / pneumatic / pressurization
    public const string HydraulicPressure = "systems.hydraulic-pressure";
    public const string HydraulicReservoirPct = "systems.hydraulic-reservoir-pct";
    public const string BleedAirSourceControl = "systems.bleed-air-source";
    public const string CabinAltitude = "systems.cabin-altitude";
    public const string CabinPressure = "systems.cabin-pressure";
    public const string PressureDiff = "systems.pressure-diff";
    public const string OxygenTotalPct = "systems.oxygen-total-pct";

    // Gear / brakes
    public const string GearHandlePosition = "gear.handle-position";
    public const string GearCenterPosition = "gear.center-position";
    public const string GearLeftPosition = "gear.left-position";
    public const string GearRightPosition = "gear.right-position";
    public const string GearCenterIsOnGround = "gear.center-on-ground";
    public const string GearLeftIsOnGround = "gear.left-on-ground";
    public const string GearRightIsOnGround = "gear.right-on-ground";
    public const string GearEmergencyHandle = "gear.emergency-handle";
    public const string AntiskidBrakesActive = "gear.antiskid-active";
    public const string AutoBrakeSwitch = "gear.autobrake-switch";

    // Autopilot
    public const string AutopilotMaster = "autopilot.master";
    public const string AutopilotFlightDirector = "autopilot.flight-director";
    public const string AutopilotHeadingLock = "autopilot.heading-lock";
    public const string AutopilotHeadingLockDir = "autopilot.heading-lock-dir";
    public const string AutopilotAltitudeLock = "autopilot.altitude-lock";
    public const string AutopilotAltitudeLockVar = "autopilot.altitude-lock-var";
    public const string AutopilotVerticalHold = "autopilot.vertical-hold";
    public const string AutopilotVerticalHoldVar = "autopilot.vertical-hold-var";
    public const string AutopilotAirspeedHold = "autopilot.airspeed-hold";
    public const string AutopilotAirspeedHoldVar = "autopilot.airspeed-hold-var";
    public const string AutopilotMachHold = "autopilot.mach-hold";
    public const string AutopilotNav1Lock = "autopilot.nav1-lock";
    public const string AutopilotApproachHold = "autopilot.approach-hold";
    public const string AutopilotGlideslopeHold = "autopilot.glideslope-hold";
    public const string AutothrottleActive = "autopilot.autothrottle-active";

    // Navigation / radios
    public const string GpsDrivesNav1 = "navigation.gps-drives-nav1";
    public const string GpsCdiNeedle = "navigation.gps-cdi-needle";
    public const string GpsWpNextId = "navigation.gps-wp-next-id";
    public const string GpsWpNextLat = "navigation.gps-wp-next-lat";
    public const string GpsWpNextLon = "navigation.gps-wp-next-lon";
    public const string GpsWpDistance = "navigation.gps-wp-distance";
    public const string GpsWpBearing = "navigation.gps-wp-bearing";
    public const string GpsWpDesiredTrack = "navigation.gps-wp-desired-track";
    public const string GpsWpCrossTrack = "navigation.gps-wp-cross-track";
    public const string NavObs = "navigation.nav-obs";
    public const string NavCdi = "navigation.nav-cdi";
    public const string NavGsi = "navigation.nav-gsi";
    public const string NavHasLocalizer = "navigation.nav-has-localizer";
    public const string NavHasGlideSlope = "navigation.nav-has-glideslope";
    public const string NavDme = "navigation.nav-dme";
    public const string ComActiveFrequency = "radios.com1-active";
    public const string ComStandbyFrequency = "radios.com1-standby";
    public const string Com2ActiveFrequency = "radios.com2-active";
    public const string Com2StandbyFrequency = "radios.com2-standby";
    public const string Nav1ActiveFrequency = "radios.nav1-active";
    public const string Nav1StandbyFrequency = "radios.nav1-standby";
    public const string Nav2ActiveFrequency = "radios.nav2-active";
    public const string AdfActiveFrequency = "radios.adf-active";
    public const string TransponderCode = "radios.transponder-code";
    public const string TransponderState = "radios.transponder-state";

    // Lighting
    public const string LightNav = "lighting.nav";
    public const string LightBeacon = "lighting.beacon";
    public const string LightStrobe = "lighting.strobe";
    public const string LightLanding = "lighting.landing";
    public const string LightTaxi = "lighting.taxi";
    public const string LightPanel = "lighting.panel";
    public const string LightCabin = "lighting.cabin";
    public const string LightLogo = "lighting.logo";
    public const string LightWing = "lighting.wing";
    public const string LightRecognition = "lighting.recognition";

    // Weight / payload / CG
    public const string TotalWeight = "weight.total";
    public const string TotalWeightKg = "weight.total-kg";
    public const string CgPercent = "weight.cg-percent";
    public const string CgAftLimit = "weight.cg-aft-limit";
    public const string CgFwdLimit = "weight.cg-fwd-limit";
    public const string PayloadStationWeight = "weight.payload-station";
    public const string PayloadStationCount = "weight.payload-station-count";

    // Simulator state / session
    public const string SimulationRate = "sim.simulation-rate";
    public const string SimDisabled = "sim.disabled";
    public const string SimOnGround = "sim.on-ground";
    public const string SlewActive = "sim.slew-active";
    public const string CrashFlag = "sim.crash-flag";
    public const string AircraftLoaded = "sim.aircraft-loaded";

    // ATC / traffic
    public const string AtcAirline = "atc.airline";
    public const string AtcFlightNumber = "atc.flight-number";
    public const string AtcHeavy = "atc.heavy";

    // Helicopter / glider / balloon
    public const string RotorRpmPct = "helicopter.rotor-rpm-pct";
    public const string CollectivePosition = "helicopter.collective";
    public const string TailRotorBladePitchPct = "helicopter.tail-rotor-pitch-pct";
    public const string RotorBrakeActive = "helicopter.rotor-brake";
    public const string DesignSpoilersAvailable = "glider.spoilers-available";
    public const string BalloonValve = "balloon.valve";
    public const string BalloonBurner = "balloon.burner";

    // Ground operations
    public const string PushbackAttached = "ground.pushback-attached";
    public const string PushbackAvailable = "ground.pushback-available";
    public const string PushbackWaitFlag = "ground.pushback-wait";
    public const string InteractivePointOpen = "ground.interactive-point-open";
    public const string CanopyOpen = "ground.canopy-open";
    public const string ExitOpen = "ground.exit-open";
    public const string JetwayMoving = "ground.jetway-moving";

    // Failures / wear / damage
    public const string PartialPanelAdf = "failures.partial-panel-adf";
    public const string PartialPanelAirspeed = "failures.partial-panel-airspeed";
    public const string PartialPanelAltimeter = "failures.partial-panel-altimeter";
    public const string PartialPanelAttitude = "failures.partial-panel-attitude";
    public const string PartialPanelComm = "failures.partial-panel-comm";
    public const string PartialPanelCompass = "failures.partial-panel-compass";
    public const string EngineFailed = "failures.engine-failed";
    public const string StructuralDeiceSurface = "failures.structural-deice";
}
