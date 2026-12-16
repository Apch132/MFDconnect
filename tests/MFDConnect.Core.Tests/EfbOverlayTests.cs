using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class EfbOverlayTests
{
    [Fact]
    public void Shared_route_independent_flags_and_clear()
    {
        var services=new ServiceCollection();
        services.AddMfdCore();
        using var provider=services.BuildServiceProvider();
        var sink=(IEfbMapSink)provider.GetRequiredService<IMapFlightPlanSource>();
        var runtime=provider.GetRequiredService<IMapRuntimeCoordinator>();
        var left=new RouteVisibility();
        var right=new RouteVisibility();
        left.Set(MapOverlayIds.FlightPlan,false);
        right.Set(MapOverlayIds.Waypoint,false);
        string? Flag(RouteVisibility view,string label)=>MapOsbMenus.Create(MapActionIds.Contexts.Overlays,0,
            view.Apply(runtime.CurrentFrame)).Single(a=>a.Label==label).StateLabel;
        Assert.Equal("N/A",Flag(right,"FPL"));
        Assert.Equal("N/A",Flag(left,"WX"));
        left.Set(MapOverlayIds.Weather,false);
        Assert.Equal("OFF",Flag(left,"WX"));
        Assert.Equal("N/A",Flag(right,"WX"));
        sink.ReplaceRoute([new(1,[new("A",1,2),new("B",3,4)])],[new("A",1,2),new("B",3,4)],"READY");
        Assert.Equal("ON",Flag(right,"FPL"));
        Assert.Equal("OFF",Flag(left,"WX"));
        Assert.Equal("N/A",Flag(right,"WX"));
        Assert.Equal("OFF",Flag(left,"FPL"));
        Assert.Equal("ON",Flag(left,"WPT"));
        Assert.Equal("OFF",Flag(right,"WPT"));
        sink.ReplaceRoute([],[],"EMPTY");
        Assert.Equal("N/A",Flag(left,"WPT"));
        Assert.Equal("OFF",Flag(left,"FPL"));
        Assert.All(runtime.CurrentFrame.OverlayRender!.Payloads.Where(x=>x.OverlayId is MapOverlayIds.Waypoint or MapOverlayIds.FlightPlan),
            p=>Assert.Empty(p.Features));
    }
}
