namespace MFDConnect.Shared.Models.Mfd;

// Projected ENGINE values consumed by native controls; no telemetry or service dependency.
public enum EngineTone { Unknown, Neutral, Active, Caution, Warning }
public readonly record struct EngineMeter(string Label, double? Value, string Unit, int Scale, int Digits = 0);
public readonly record struct EngineFlag(string Label, string Value, EngineTone Tone = EngineTone.Neutral);
public sealed record EngineSummary(string State, EngineTone Tone, EngineMeter Power, string[] Alerts);
public sealed record EngineMotion(double? Low, double? High, double? Prop, double? Rotor, double? SecondaryRotor,
    double? Pitch, double? NozzleThrust, double? TailPitch, bool? Feather, bool? Burning, bool? Afterburner, double? HeatC, bool Fire);
public sealed record EngineMonitorPresentation(PropulsionFamily Family, int Selected, EngineMeter[] Main, EngineMeter[] Secondary,
    EngineMeter[] Left, EngineMeter[] Right, EngineFlag[] Flags, EngineSummary[] Summary, EngineMotion Motion,
    bool? OilWarning);
