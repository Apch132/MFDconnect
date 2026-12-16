using MFDConnect.Shared.Presentation;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Propulsion family for ENGINE page layout selection (016.7.1).</summary>
public enum PropulsionFamily
{
    Unknown = 0,
    Piston = 1,
    Jet = 2,
    Helicopter = 3,
    Turboprop = 4,
}

/// <summary>Jet power presentation state — AB only when real signal is active.</summary>
public enum JetPowerState
{
    Unknown = 0,
    Idle = 1,
    Military = 2,
    Afterburner = 3,
}

/// <summary>
/// Display scales taken from the frozen ENGINE wireframes (016.7.1C).
/// <para>
/// These are presentation ranges only. They are published as
/// <see cref="EngineGaugeLimitKind.GenericNonNormalized"/> so they stay explicitly separate from
/// aircraft limits, and no caution or warning band is ever derived from them.
/// </para>
/// <para>
/// They live in Shared because both the Core projector and the UI layouts need them: the layouts
/// draw the scale annotations, the projector fills the cells, and the two must agree.
/// </para>
/// </summary>
public static class EngineDisplayScales
{
    public const double PercentMin = 0;
    public const double PercentMax = 100;
    public const double JetEgtMinC = 400;
    public const double JetEgtMaxC = 1600;
    public const double TurbopropIttMinC = 200;
    public const double TurbopropIttMaxC = 1000;
    public const double HelicopterTotMinC = 300;
    public const double HelicopterTotMaxC = 900;
    public const double PistonRpmMin = 0;
    public const double PistonRpmMax = 5000;
    public const double PistonMapMinInHg = 10;
    public const double PistonMapMaxInHg = 60;
    public const double PistonOilPressureMinPsi = 0;
    public const double PistonOilPressureMaxPsi = 100;
    public const double PistonOilTempMinF = 100;
    public const double PistonOilTempMaxF = 300;
    public const double PistonChtMinF = 250;
    public const double PistonChtMaxF = 500;
    public const double PistonEgtMinF = 500;
    public const double PistonEgtMaxF = 2000;
    public const double TurbopropNpMinRpm = 0;
    public const double TurbopropNpMaxRpm = 2200;
}

/// <summary>How gauge scale bands are authorized (016.7.1 honesty).</summary>
public enum EngineGaugeLimitKind
{
    /// <summary>No reliable limits — numeric only, no V/J/R zones.</summary>
    None = 0,
    /// <summary>Generic display scale, explicitly non-normalized (not aircraft limits).</summary>
    GenericNonNormalized = 1,
    /// <summary>Aircraft-specific limits available.</summary>
    AircraftSpecific = 2,
}

/// <summary>Projected gauge cell for ENGINE presentation.</summary>
public sealed record EngineGaugePresentation(
    string Label,
    string Unit,
    string ValueText,
    bool IsAvailable,
    double? Value,
    double? DisplayMinimum,
    double? DisplayMaximum,
    EngineGaugeLimitKind LimitKind,
    bool ShowCautionWarningZones);

/// <summary>Per-engine synthesis row — always visible when N≥2.</summary>
public sealed record EngineSynthesisRow(
    int EngineIndex,
    string Label,
    string PowerText,
    bool IsAvailable,
    bool IsSelected,
    bool HasAnomaly,
    string AnomalyHint);

/// <summary>Warning / caution band item — only from real alerts or reliable limits.</summary>
public sealed record EngineWarningItem(
    string Level,
    string Message,
    int? EngineIndex);

/// <summary>APU presentation — never counted as propulsive engine.</summary>
public sealed record EngineApuPresentation(
    bool IsPresent,
    string StatusText,
    bool IsAvailable);

/// <summary>Active engine detail for the selected propulsive channel.</summary>
public sealed record EngineActiveDetail(
    int EngineIndex,
    JetPowerState JetPowerState,
    bool AfterburnerActive,
    bool AfterburnerSignalAvailable,
    bool FeatherVisual,
    bool ConditionLeverAvailable,
    double? ConditionLeverNormalized,
    bool MixtureAvailable,
    double? MixtureNormalized,
    // Animation drivers (honest; null when unavailable)
    double? N1Percent,
    double? N2Percent,
    double? Rpm,
    double? PropRpm,
    double? ThrottleNormalized,
    double? RotorRpmPct,
    double? TailRotorPitchPct,
    bool TailRotorPitchIsMeasured,
    IReadOnlyList<EngineGaugePresentation> PrimaryGauges,
    IReadOnlyList<EngineGaugePresentation> SecondaryGauges);

/// <summary>
/// Per-engine temperature cells for the piston bar groups (016.7.1C).
/// <para>
/// SimConnect publishes one CHT and one EGT per engine, never per cylinder, so these rows are
/// indexed by engine. The piston layout labels its bars accordingly instead of reproducing the
/// wireframe's six cylinder columns, which would be invented data.
/// </para>
/// </summary>
public sealed record EngineChannelTemperatures(
    int EngineIndex,
    EngineGaugePresentation CylinderHeadTemperature,
    EngineGaugePresentation ExhaustGasTemperature);

/// <summary>Projected ENGINE systems presentation (016.7.1).</summary>
public sealed record EngineSystemsPresentation(
    SystemsFacetStatus Status,
    string StatusLabel,
    PropulsionFamily Family,
    string FamilyLabel,
    int PropulsiveEngineCount,
    int ActiveEngineIndex,
    bool ShowEngineSelector,
    bool ShowSynthesisStrip,
    EngineActiveDetail? Active,
    IReadOnlyList<EngineSynthesisRow> Synthesis,
    IReadOnlyList<EngineWarningItem> Warnings,
    EngineApuPresentation Apu,
    string TitleText,
    IReadOnlyList<EngineChannelTemperatures>? Temperatures = null)
{
    /// <summary>Per-engine temperature rows, empty rather than null.</summary>
    public IReadOnlyList<EngineChannelTemperatures> TemperaturesOrEmpty =>
        Temperatures ?? Array.Empty<EngineChannelTemperatures>();
}

/// <summary>Stable domain action ids for ENGINE (never HID button numbers).</summary>
public static class EngineSystemsActionIds
{
    public const string SelectEngine1 = "engine.select.1";
    public const string SelectEngine2 = "engine.select.2";
    public const string SelectEngine3 = "engine.select.3";
    public const string SelectEngine4 = "engine.select.4";
    public const string NextEngine = "engine.select.next";
    public const string PrevEngine = "engine.select.prev";
}
