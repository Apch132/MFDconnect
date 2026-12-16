using MFDConnect.Shared.Models.Map;
using System.Collections.Immutable;

namespace MFDConnect.Core.Map;

// A window can hide route and weather overlays without mutating the shared acquisition or route.
public sealed class RouteVisibility
{
    private bool? _plan, _points, _weather, _traffic;
    private bool? _navigation=false;
    public string TraceId { get; } = Guid.NewGuid().ToString("N")[..8];
    private long _revision, _filterRevision;
    public bool Ai { get; private set; } = true;
    public bool Multi { get; private set; } = true;
    public bool Unknown { get; private set; } = true;
    public bool HasAi { get; private set; }
    public bool HasMulti { get; private set; }
    private MapOverlayRenderPayload? _input, _output;
    private long _cachedRevision=-1;

    public void Toggle(TrafficOrigin origin)
    {
        switch (origin)
        {
            case TrafficOrigin.Ai or TrafficOrigin.Injected when HasAi: Ai=!Ai; break;
            case TrafficOrigin.Multiplayer when HasMulti: Multi=!Multi; break;
            case TrafficOrigin.Unknown: Unknown=!Unknown; break;
            default: return;
        }
        _filterRevision++;
    }

    private static TrafficOrigin Origin(MapOverlayGeoFeature f) =>
        f.Properties?.GetValueOrDefault("origin") switch
        {
            "Ai" => TrafficOrigin.Ai, "Injected" => TrafficOrigin.Injected,
            "Multiplayer" => TrafficOrigin.Multiplayer, _ => TrafficOrigin.Unknown
        };

    private MapOverlayRenderPayload Filter(MapOverlayRenderPayload item)
    {
        if (_input?.Revision==item.Revision && _cachedRevision==_filterRevision && _output!=null)
            return _output with { IsVisible=item.IsVisible };
        _input=item;
        _cachedRevision=_filterRevision;
        HasAi=item.Features.Any(f=>Origin(f) is TrafficOrigin.Ai or TrafficOrigin.Injected);
        HasMulti=item.Features.Any(f=>Origin(f)==TrafficOrigin.Multiplayer);
        var selected=Ai && Multi && Unknown ? item.Features : item.Features.Where(f=>Origin(f) switch
        {
            TrafficOrigin.Ai or TrafficOrigin.Injected => Ai,
            TrafficOrigin.Multiplayer => Multi,
            _ => Unknown
        }).ToImmutableArray();
        if (TrafficTrace.Enabled)
            TrafficTrace.Write($"filter win={TraceId} rev={item.Revision} mask={_filterRevision} " +
                $"input={item.Features.Length} kept={selected.Length} " +
                $"ai={selected.Count(f=>Origin(f)==TrafficOrigin.Ai)} injected={selected.Count(f=>Origin(f)==TrafficOrigin.Injected)} " +
                $"multi={selected.Count(f=>Origin(f)==TrafficOrigin.Multiplayer)} unknown={selected.Count(f=>Origin(f)==TrafficOrigin.Unknown)}");
        _output=item with { Features=selected, Revision=unchecked(item.Revision*65537 + _filterRevision) };
        return _output;
    }
    public void Set(string id,bool visible)
    {
        if(id==MapOverlayIds.FlightPlan) _plan=visible;
        else if(id==MapOverlayIds.Waypoint) _points=visible;
        else if(id==MapOverlayIds.Weather) _weather=visible;
        else if(id==MapOverlayIds.Traffic) _traffic=visible;
        else if(id==MapOverlayIds.Navigation) _navigation=visible;
        else throw new ArgumentOutOfRangeException(nameof(id));
        _revision++;
    }
    private bool? Visible(string id) => id switch
    {
        MapOverlayIds.FlightPlan=>_plan, MapOverlayIds.Waypoint=>_points, MapOverlayIds.Weather=>_weather, MapOverlayIds.Traffic=>_traffic, MapOverlayIds.Navigation=>_navigation, _=>null
    };
    public MapRuntimeFrame Apply(MapRuntimeFrame frame)
    {
        if (frame.OverlayRender is null) HasAi=HasMulti=false;
        var stack=frame.Overlays;
        var descriptors=stack.Overlays;
        for(int i=0;i<descriptors.Length;i++)
        {
            var item=descriptors[i];
            if (Visible(item.OverlayId) is bool show && item.IsVisible!=show)
                descriptors=descriptors.SetItem(i,item with { IsVisible=show && item.IsEnabled });
        }
        var batch=frame.OverlayRender;
        if(batch!=null)
        {
            var data=batch.Payloads;
            for(int i=0;i<data.Length;i++)
            {
                var item=data[i];
                if (item.OverlayId==MapOverlayIds.Traffic)
                    data=data.SetItem(i,item=Filter(item));
                if(Visible(item.OverlayId) is bool show && item.IsVisible!=show)
                    data=data.SetItem(i,item with { IsVisible=show });
            }
            batch=batch with {Payloads=data};
        }
        return frame with {Overlays=new(descriptors,unchecked(stack.Revision*397+_revision)),OverlayRender=batch};
    }
}
