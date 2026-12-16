namespace MFDConnect.Shared.Models.Fuel;

/// <summary>
/// Knowledge of simulator unlimited-fuel mode.
/// Remains <see cref="Unknown"/> until a reliable SimVar exists — never invent.
/// </summary>
public enum UnlimitedFuelKnowledge
{
    Unknown = 0,
    Unlimited = 1,
    Limited = 2,
}

/// <summary>
/// Stable MAP / page contract for fuel endurance and range (009.7A).
/// Independent of UI smoothing — values come from <c>IFuelRangeEstimateProvider</c>.
/// </summary>
public sealed record FuelRangeEstimate(
    bool IsAvailable,
    TimeSpan? Endurance,
    double? RangeNauticalMiles,
    string Basis,
    string Confidence,
    TimeSpan SampleDuration,
    bool IsUnlimitedFuel,
    DateTimeOffset UpdatedAt,
    UnlimitedFuelKnowledge UnlimitedKnowledge)
{
    public static FuelRangeEstimate Unavailable(
        DateTimeOffset updatedAt,
        TimeSpan sampleDuration = default,
        UnlimitedFuelKnowledge unlimitedKnowledge = UnlimitedFuelKnowledge.Unknown) =>
        new(
            IsAvailable: false,
            Endurance: null,
            RangeNauticalMiles: null,
            Basis: FuelRangeEstimateBasis.None,
            Confidence: FuelRangeEstimateConfidence.None,
            SampleDuration: sampleDuration,
            IsUnlimitedFuel: false,
            UpdatedAt: updatedAt,
            UnlimitedKnowledge: unlimitedKnowledge);

    public static FuelRangeEstimate Unlimited(
        DateTimeOffset updatedAt,
        TimeSpan sampleDuration) =>
        new(
            IsAvailable: false,
            Endurance: null,
            RangeNauticalMiles: null,
            Basis: FuelRangeEstimateBasis.None,
            Confidence: FuelRangeEstimateConfidence.None,
            SampleDuration: sampleDuration,
            IsUnlimitedFuel: true,
            UpdatedAt: updatedAt,
            UnlimitedKnowledge: UnlimitedFuelKnowledge.Unlimited);
}

/// <summary>Basis strings for <see cref="FuelRangeEstimate.Basis"/>.</summary>
public static class FuelRangeEstimateBasis
{
    public const string None = "none";
    public const string Instant = "instant";
    public const string AvgShort = "avg-short";
    public const string AvgStabilized = "avg-stabilized";
}

/// <summary>Confidence strings for <see cref="FuelRangeEstimate.Confidence"/>.</summary>
public static class FuelRangeEstimateConfidence
{
    public const string None = "None";
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";
    public const string Estimated = "Estimated";
}
