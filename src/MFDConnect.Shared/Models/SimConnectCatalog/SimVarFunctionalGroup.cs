namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Functional families for the global SimConnect catalogue (009.4).
/// Camera is intentionally excluded from the product catalogue.
/// </summary>
public enum SimVarFunctionalGroup
{
    FlightDynamics = 0,
    FlightControls = 1,
    Engines = 2,
    Fuel = 3,
    Electrical = 4,
    HydraulicPneumaticPressurization = 5,
    GearBrakes = 6,
    Autopilot = 7,
    Navigation = 8,
    Radios = 9,
    Instruments = 10,
    WeatherEnvironment = 11,
    Lighting = 12,
    AircraftIdentityConfiguration = 13,
    WeightPayloadCg = 14,
    SimulatorStateSession = 15,
    AtcTraffic = 16,
    Helicopter = 17,
    Glider = 18,
    BalloonSpecialAircraft = 19,
    GroundOperationsServices = 20,
    FailuresWearDamage = 21,
}
