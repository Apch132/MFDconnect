using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Fuel;

namespace MFDConnect.Core.Aircraft;

/// <summary>Sliding-window fuel consumption options (009.7A).</summary>
public sealed class FuelConsumptionOptions
{
    public TimeSpan ShortWindow { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan StabilizedWindow { get; init; } = TimeSpan.FromSeconds(180);

    public TimeSpan MinObservationForEndurance { get; init; } = TimeSpan.FromSeconds(20);

    public double MinGroundSpeedKnotsForRange { get; init; } = 30.0;

    /// <summary>Reject flow samples above this threshold (pounds per hour).</summary>
    public double MaxPlausibleFlowPph { get; init; } = 50_000.0;
}

/// <summary>
/// Point-in-time consumption averages + range estimate. Does not mutate AircraftState.
/// </summary>
public sealed record FuelConsumptionSnapshot(
    DateTimeOffset UpdatedAt,
    double? InstantFlowPoundsPerHour,
    double? ShortAverageFlowPoundsPerHour,
    double? StabilizedAverageFlowPoundsPerHour,
    double? GroundSpeedAverageKnots,
    TimeSpan SampleDuration,
    FuelRangeEstimate RangeEstimate);

/// <summary>
/// Observes AircraftState publishes and maintains sliding fuel-flow / GS averages (009.7A).
/// </summary>
public interface IFuelConsumptionTracker : IDisposable
{
    FuelConsumptionSnapshot Snapshot { get; }

    FuelRangeEstimate CurrentEstimate { get; }

    event EventHandler? Changed;

    void Observe(AircraftState state);

    void Reset();
}
