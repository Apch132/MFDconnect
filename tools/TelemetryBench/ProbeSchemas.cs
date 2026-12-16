using System.Reflection;
using System.Runtime.InteropServices;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace Bench;

// Public visibility is intentional. The historical internal schemas remain untouched.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct Altitude
{
    [SimConnect("PLANE ALTITUDE", "feet", SimConnectDataType.FloatDouble)]
    public double Feet;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeRealtime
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

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeFast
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

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeEnvironment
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

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeEngine
{
    [SimConnect("GENERAL ENG RPM:1", "rpm", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("TURB ENG N1:1", "percent", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeFuel
{
    [SimConnect("FUEL TOTAL QUANTITY", "gallons", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("FUEL TOTAL CAPACITY", "gallons", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeElectrical
{
    [SimConnect("ELECTRICAL BATTERY VOLTAGE", "volts", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("ELECTRICAL MAIN BUS VOLTAGE", "volts", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeHydraulic
{
    [SimConnect("HYDRAULIC PRESSURE:1", "psf", SimConnectDataType.FloatDouble)]
    public double Value0;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeGear
{
    [SimConnect("GEAR LEFT POSITION", "percent over 100", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("GEAR CENTER POSITION", "percent over 100", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeControls
{
    [SimConnect("ELEVATOR POSITION", "position", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("AILERON POSITION", "position", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeRadio
{
    [SimConnect("COM ACTIVE FREQUENCY:1", "MHz", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("NAV ACTIVE FREQUENCY:1", "MHz", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeAutopilot
{
    [SimConnect("AUTOPILOT HEADING LOCK DIR", "degrees", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("AUTOPILOT ALTITUDE LOCK VAR", "feet", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeNavigation
{
    [SimConnect("NAV OBS:1", "degrees", SimConnectDataType.FloatDouble)]
    public double Value0;
    [SimConnect("NAV CDI:1", "number", SimConnectDataType.FloatDouble)]
    public double Value1;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeLights
{
    [SimConnect("LIGHT BEACON", "bool", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeIdentity
{
    [SimConnect("EMPTY WEIGHT", "pounds", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeWeight
{
    [SimConnect("TOTAL WEIGHT", "pounds", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeSession
{
    [SimConnect("SIMULATION RATE", "number", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeAtc
{
    [SimConnect("ATC HEAVY", "bool", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeRotor
{
    [SimConnect("ROTOR RPM PCT:0", "percent over 100", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeGlider
{
    [SimConnect("SPOILER AVAILABLE", "bool", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeBalloon
{
    [SimConnect("BALLOON VALVE PCT OPEN", "percent over 100", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeGround
{
    [SimConnect("PUSHBACK ATTACHED", "bool", SimConnectDataType.FloatDouble)]
    public double Value;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct ProbeFailures
{
    [SimConnect("ENG FAILED:1", "number", SimConnectDataType.FloatDouble)]
    public double Value;
}

internal sealed record Block(uint Id, string Name, Type Payload, SimConnectPeriod Period)
{
    internal static readonly Block[] All =
    [
        new(1, "altitude", typeof(Altitude), SimConnectPeriod.VisualFrame),
        new(2, "rt", typeof(ProbeRealtime), SimConnectPeriod.VisualFrame),
        new(3, "fast", typeof(ProbeFast), SimConnectPeriod.VisualFrame),
        new(4, "env", typeof(ProbeEnvironment), SimConnectPeriod.Second),
        new(5, "engine", typeof(ProbeEngine), SimConnectPeriod.VisualFrame),
        new(6, "fuel", typeof(ProbeFuel), SimConnectPeriod.Second),
        new(7, "electrical", typeof(ProbeElectrical), SimConnectPeriod.Second),
        new(8, "hydraulic", typeof(ProbeHydraulic), SimConnectPeriod.Second),
        new(9, "gear", typeof(ProbeGear), SimConnectPeriod.VisualFrame),
        new(10, "controls", typeof(ProbeControls), SimConnectPeriod.VisualFrame),
        new(11, "radio", typeof(ProbeRadio), SimConnectPeriod.Second),
        new(12, "ap", typeof(ProbeAutopilot), SimConnectPeriod.Second),
        new(13, "nav", typeof(ProbeNavigation), SimConnectPeriod.VisualFrame)
    ];

    // Keep legacy "all" at twelve blocks for comparisons with previous archives.
    internal static readonly Block[] Extended =
    [
        .. All[1..],
        new(14, "lights", typeof(ProbeLights), SimConnectPeriod.Second),
        new(15, "identity", typeof(ProbeIdentity), SimConnectPeriod.Second),
        new(16, "weight", typeof(ProbeWeight), SimConnectPeriod.Second),
        new(17, "session", typeof(ProbeSession), SimConnectPeriod.Second),
        new(18, "atc", typeof(ProbeAtc), SimConnectPeriod.Second),
        new(19, "rotor", typeof(ProbeRotor), SimConnectPeriod.Second),
        new(20, "glider", typeof(ProbeGlider), SimConnectPeriod.Second),
        new(21, "balloon", typeof(ProbeBalloon), SimConnectPeriod.Second),
        new(22, "ground", typeof(ProbeGround), SimConnectPeriod.Second),
        new(23, "failures", typeof(ProbeFailures), SimConnectPeriod.Second),
    ];

    internal SimConnectAttribute[] Fields { get; } = Attributes(Payload);
    internal int Size => Fields.Length * sizeof(double);
    internal bool Slow => Period == SimConnectPeriod.Second;
    private static SimConnectAttribute[] Attributes(Type t) => t.GetFields(BindingFlags.Instance | BindingFlags.Public)
        .OrderBy(f => f.MetadataToken).Select(f => f.GetCustomAttribute<SimConnectAttribute>()!).ToArray();

    internal static Block[] Select(string scenario) => scenario switch
    {
        "all" => All[1..],
        "catalogue" => Extended,
        "trio" => All[1..4],
        "internal" => [new(2, "internal", typeof(HudRealtimeBlock), SimConnectPeriod.VisualFrame)],
        _ => All.Take(1).Concat(Extended).Where(x => x.Name == scenario).ToArray()
    };

    internal static void Verify()
    {
        var catalogue = MFDConnect.Shared.Models.SimConnectCatalog.SimVarCatalog.Default.All;
        var names = Extended.SelectMany(b => b.Fields).Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var uncovered = catalogue.GroupBy(d => d.Group)
            .Where(g => !g.Any(d => names.Contains(d.SimVarName.Replace("{n}", "1")))).Select(g => g.Key);
        if (uncovered.Any() || Extended.Length != 22 || Extended.DistinctBy(b => b.Id).Count() != 22
            || Extended.DistinctBy(b => b.Name).Count() != 22)
            throw new InvalidDataException("Invalid extended schema. Missing groups: " + string.Join(", ", uncovered));
        foreach (var b in All.Take(1).Concat(Extended))
        {
            if (Marshal.SizeOf(b.Payload) != b.Size || b.Fields.Any(f => f.DataType != SimConnectDataType.FloatDouble))
                throw new InvalidDataException(b.Name);
            foreach (var kind in new[] { "Reader", "Writer" })
                typeof(SimConnectClient).Assembly.GetType($"SimConnect.NET.SimVar.Internal.SimVarField{kind}Factory", true)!
                    .GetMethod("Build")!.MakeGenericMethod(b.Payload).Invoke(null, [null]);
        }
        var original = new[] { typeof(HudRealtimeBlock), typeof(HudFastBlock), typeof(HudEnvironmentBlock) };
        for (int i = 0; i < original.Length; i++)
        {
            static object Key(SimConnectAttribute f) => (f.Name, f.Unit, f.DataType);
            if (!Attributes(original[i]).Select(Key).SequenceEqual(All[i + 1].Fields.Select(Key)))
                throw new InvalidDataException($"Schema drift: {original[i].Name}");
        }
    }
}
