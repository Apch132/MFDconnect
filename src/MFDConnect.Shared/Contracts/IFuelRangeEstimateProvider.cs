using MFDConnect.Shared.Models.Fuel;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Read-only provider of the current fuel range / endurance estimate (009.7A MAP contract).
/// </summary>
public interface IFuelRangeEstimateProvider
{
    FuelRangeEstimate Current { get; }

    event EventHandler? Changed;
}
