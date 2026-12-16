namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Hardware recognition category (008.6C).
/// Physical MFD candidates are distinct from other simulation peripherals.
/// </summary>
public enum HardwareClassification
{
    /// <summary>Strong multi-signal physical MFD recognition — reserved for measured proof beyond profile match.</summary>
    Confirmed = 0,

    /// <summary>Supported physical MFD unit usable by MFDConnect (CarrierAce MFD C today).</summary>
    PhysicalMfd = 1,

    /// <summary>Simulation peripheral (throttle, stick, rudder, …) — visible, not MFD-associable.</summary>
    SimulationPeripheral = 2,

    /// <summary>HID unrelated to flight-sim hardware — hidden from the primary Hardware list.</summary>
    IrrelevantHid = 3,

    /// <summary>Unavailable or unsuitable.</summary>
    Unsupported = 4,
}
