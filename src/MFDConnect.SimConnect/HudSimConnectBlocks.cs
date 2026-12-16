using System.Runtime.InteropServices;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// HUD-critical SimConnect data blocks (016.3F / 016.3G).
/// Rules proven by 016.3G blackout:
/// - public <see cref="double"/> fields only (FloatDouble) — never mix bool/INT32 into a double struct;
/// - declaration order = AddToDataDefinition order;
/// - default sequential packing (no Pack=1);
/// - units that MSFS accepts as FloatDouble (no "bool" unit inside these structs).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct HudRealtimeBlock
{
    [SimConnect("PLANE PITCH DEGREES", "degrees", SimConnectDataType.FloatDouble)]
    public double PitchDegrees;

    [SimConnect("PLANE BANK DEGREES", "degrees", SimConnectDataType.FloatDouble)]
    public double BankDegrees;

    [SimConnect("PLANE HEADING DEGREES TRUE", "degrees", SimConnectDataType.FloatDouble)]
    public double HeadingTrueDegrees;

    [SimConnect("PLANE HEADING DEGREES MAGNETIC", "degrees", SimConnectDataType.FloatDouble)]
    public double HeadingMagneticDegrees;

    [SimConnect("AIRSPEED INDICATED", "knots", SimConnectDataType.FloatDouble)]
    public double IndicatedAirspeedKnots;

    [SimConnect("AIRSPEED TRUE", "knots", SimConnectDataType.FloatDouble)]
    public double TrueAirspeedKnots;

    [SimConnect("PLANE ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
    public double AltitudeFeet;

    [SimConnect("INDICATED ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
    public double IndicatedAltitudeFeet;

    [SimConnect("VERTICAL SPEED", "feet per minute", SimConnectDataType.FloatDouble)]
    public double VerticalSpeedFeetPerMinute;

    [SimConnect("INCIDENCE ALPHA", "degrees", SimConnectDataType.FloatDouble)]
    public double AngleOfAttackDegrees;

    [SimConnect("G FORCE", "Gforce", SimConnectDataType.FloatDouble)]
    public double GForce;

    [SimConnect("PLANE LATITUDE", "degrees", SimConnectDataType.FloatDouble)]
    public double LatitudeDegrees;

    [SimConnect("PLANE LONGITUDE", "degrees", SimConnectDataType.FloatDouble)]
    public double LongitudeDegrees;
}

/// <summary>Fast HUD instruments — FloatDouble only (AP/AT stay on residual scalar catalogue).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct HudFastBlock
{
    [SimConnect("GROUND VELOCITY", "knots", SimConnectDataType.FloatDouble)]
    public double GroundSpeedKnots;

    [SimConnect("AIRSPEED MACH", "mach", SimConnectDataType.FloatDouble)]
    public double Mach;

    [SimConnect("RADIO HEIGHT", "feet", SimConnectDataType.FloatDouble)]
    public double RadioHeightFeet;

    [SimConnect("PLANE ALT ABOVE GROUND", "feet", SimConnectDataType.FloatDouble)]
    public double AltitudeAboveGroundFeet;

    [SimConnect("PRESSURE ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
    public double PressureAltitudeFeet;
}

/// <summary>Environment / clocks — FloatDouble only; optional (must not gate Realtime).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct HudEnvironmentBlock
{
    [SimConnect("AMBIENT WIND VELOCITY", "knots", SimConnectDataType.FloatDouble)]
    public double WindVelocityKnots;

    [SimConnect("AMBIENT WIND DIRECTION", "degrees", SimConnectDataType.FloatDouble)]
    public double WindDirectionDegreesTrue;

    [SimConnect("AMBIENT TEMPERATURE", "celsius", SimConnectDataType.FloatDouble)]
    public double AmbientTemperatureCelsius;

    [SimConnect("SEA LEVEL PRESSURE", "millibars", SimConnectDataType.FloatDouble)]
    public double SeaLevelPressureMillibars;

    [SimConnect("LOCAL TIME", "seconds", SimConnectDataType.FloatDouble)]
    public double LocalTimeSeconds;

    [SimConnect("ZULU TIME", "seconds", SimConnectDataType.FloatDouble)]
    public double ZuluTimeSeconds;
}

/// <summary>
/// Minimal Realtime probe used when the full block fails (016.3G isolation).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct HudRealtimeMinimalBlock
{
    [SimConnect("PLANE PITCH DEGREES", "degrees", SimConnectDataType.FloatDouble)]
    public double PitchDegrees;

    [SimConnect("PLANE BANK DEGREES", "degrees", SimConnectDataType.FloatDouble)]
    public double BankDegrees;

    [SimConnect("PLANE HEADING DEGREES TRUE", "degrees", SimConnectDataType.FloatDouble)]
    public double HeadingTrueDegrees;

    [SimConnect("AIRSPEED INDICATED", "knots", SimConnectDataType.FloatDouble)]
    public double IndicatedAirspeedKnots;

    [SimConnect("INDICATED ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
    public double IndicatedAltitudeFeet;
}
