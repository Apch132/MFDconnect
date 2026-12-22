using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>One position-driven regional inventory shared by all displays.</summary>
public sealed class CivilAirportSource : ICivilAirportSource,ICivilAirportFeed
{
    private readonly object _gate=new();
    private int _epoch;
    private double _lat=double.NaN,_lon=double.NaN,_anchorLat=double.NaN,_anchorLon=double.NaN;
    private CivilAirportSnapshot _snapshot=new([],"NO AIRPORT DATA",null);
    public CivilAirportSnapshot Snapshot { get { lock(_gate) return _snapshot; } }
    public CivilAirportDemand? Demand
    {
        get { lock(_gate) return CivilFlightPlan.Position(_lat,_lon) ? new(_epoch,_lat,_lon):null; }
    }
    public void Position(double latitude,double longitude)
    {
        if(!CivilFlightPlan.Position(latitude,longitude)) return;
        lock(_gate)
        {
            if(latitude==_lat && longitude==_lon) return;
            if(!CivilFlightPlan.Position(_anchorLat,_anchorLon) ||
                CivilFlightPlan.Inverse(_anchorLat,_anchorLon,latitude,longitude).Nm>25)
            {
                _epoch++;
                _anchorLat=latitude; _anchorLon=longitude;
                _snapshot=_snapshot with {Status="AIRPORTS LOADING"};
            }
            _lat=latitude; _lon=longitude;
        }
    }
    public void Reset()
    {
        lock(_gate) { _epoch++; _lat=_lon=_anchorLat=_anchorLon=double.NaN; _snapshot=new([],"NO AIRPORT DATA",null); }
    }
    public void Publish(int epoch,CivilAirportSnapshot snapshot)
    {
        lock(_gate)
            if(epoch==_epoch && CivilFlightPlan.Position(_lat,_lon)) _snapshot=snapshot;
    }
}
