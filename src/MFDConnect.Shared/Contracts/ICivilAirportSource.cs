using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>Shared, position-driven airport facilities for the current simulator session.</summary>
public interface ICivilAirportSource
{
    CivilAirportSnapshot Snapshot { get; }
}
public interface ICivilAirportFeed
{
    void Position(double latitude,double longitude);
    CivilAirportDemand? Demand { get; }
    void Publish(int epoch,CivilAirportSnapshot snapshot);
    void Reset();
}
