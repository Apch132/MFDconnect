using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class TrafficFeedTests
{
    [Fact]
    public void Shared_surveys_independent_windows_and_last_release()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        var source = Assert.IsType<MapTrafficSource>(provider.GetRequiredService<IMapTrafficSource>());
        var runtime = Assert.IsType<MapRuntimeCoordinator>(provider.GetRequiredService<IMapRuntimeCoordinator>());
        Assert.False(source.IsRequested);
        using var a = runtime.RequestTraffic()!;
        using var b = runtime.RequestTraffic()!;
        var left = new RouteVisibility();
        var right = new RouteVisibility();
        left.Set(MapOverlayIds.Traffic, false);
        right.Set(MapOverlayIds.Traffic, true);
        bool Visible(RouteVisibility view) => view.Apply(runtime.CurrentFrame).Overlays.Overlays
            .Single(d => d.OverlayId == MapOverlayIds.Traffic).IsVisible;
        Assert.False(Visible(left));
        Assert.True(Visible(right));
        string? Flag(RouteVisibility view) => MapOsbMenus.Create(MapActionIds.Contexts.Overlays, 0,
            view.Apply(runtime.CurrentFrame)).Single(a => a.Label == "TFC").StateLabel;
        Assert.Equal("OFF", Flag(left));
        Assert.Equal("N/A", Flag(right));
        a.Dispose();
        a.Dispose();
        Assert.True(source.IsRequested);
        source.PostTraffic([new("1/1",1,2,ObservedAtUtc:DateTimeOffset.UtcNow)]);
        Assert.True(SpinWait.SpinUntil(() => source.Traffic.Contacts.Length == 1, 3000));
        source.PostTraffic(null);
        Assert.True(SpinWait.SpinUntil(() => !source.Traffic.IsAvailable, 3000));
        source.PostTraffic([new("2/1",2,3,ObservedAtUtc:DateTimeOffset.UtcNow)]);
        Assert.True(SpinWait.SpinUntil(() => source.Traffic.IsAvailable, 3000));
        Assert.Equal("2/1",Assert.Single(source.Traffic.Contacts).ContactId);
        b.Dispose();
        Assert.False(source.IsRequested);
        Assert.True(SpinWait.SpinUntil(() => !source.Traffic.IsAvailable, 3000));
    }

    [Fact]
    public void Confirmed_zero_expires()
    {
        var source = new MapTrafficSource();
        using var lease = source.RequestTraffic();
        source.PostTraffic([]);
        Assert.True(SpinWait.SpinUntil(() => source.Traffic.IsAvailable, 3000));
        Assert.Empty(source.Traffic.Contacts);
        source.RefreshFreshness(DateTimeOffset.UtcNow + source.Options.SoftStaleAfter);
        Assert.False(source.Traffic.IsAvailable);
    }

    [Fact]
    public void Age_transition_advances_bridge_revision_once()
    {
        var source=new MapTrafficSource();
        var now=DateTimeOffset.UtcNow;
        source.SetTraffic([new("synthetic",1,1,ObservedAtUtc:now)],now);
        var revision=source.Traffic.Revision;
        source.RefreshFreshness(now+source.Options.SoftStaleAfter);
        Assert.Equal(revision+1,source.Traffic.Revision);
        Assert.Equal(MapOverlayStatus.Degraded,source.Traffic.Status);
        source.RefreshFreshness(now+source.Options.SoftStaleAfter);
        Assert.Equal(revision+1,source.Traffic.Revision);
        source.RefreshFreshness(now+source.Options.ExpireAfter);
        Assert.False(source.Traffic.IsAvailable);
    }

    [Fact]
    public void Synthetic_origin_combinations_filter_one_window_only()
    {
        var services=new ServiceCollection();
        services.AddMfdCore();
        using var provider=services.BuildServiceProvider();
        var source=provider.GetRequiredService<IMapTrafficSource>();
        var runtime=provider.GetRequiredService<IMapRuntimeCoordinator>();
        source.SetTraffic([new("A",1,2,Origin:TrafficOrigin.Ai),
            new("I",2,3,Origin:TrafficOrigin.Injected),new("M",2,4,Origin:TrafficOrigin.Multiplayer),
            new("U",3,5,Tag:"AI")]);
        runtime.Refresh();
        var frame=runtime.CurrentFrame;
        var right=new RouteVisibility();
        MapOverlayRenderPayload Payload(RouteVisibility v)=>v.Apply(frame).OverlayRender!.Payloads
            .Single(p=>p.OverlayId==MapOverlayIds.Traffic);
        for(int mask=0;mask<8;mask++)
        {
            var left=new RouteVisibility();
            var revision=Payload(left).Revision;
            if ((mask&1)!=0) left.Toggle(TrafficOrigin.Ai);
            if ((mask&2)!=0) left.Toggle(TrafficOrigin.Multiplayer);
            if ((mask&4)!=0) left.Toggle(TrafficOrigin.Unknown);
            var result=Payload(left);
            var ids=result.Features.Select(f=>f.FeatureId).ToArray();
            Assert.Equal((mask&1)==0,ids.Contains("A"));
            Assert.Equal((mask&1)==0,ids.Contains("I"));
            Assert.Equal((mask&2)==0,ids.Contains("M"));
            Assert.Equal((mask&4)==0,ids.Contains("U"));
            if(mask!=0) Assert.NotEqual(revision,result.Revision);
            Assert.Equal(4,Payload(right).Features.Length);
        }
        Assert.Equal(4,source.Traffic.Contacts.Length);
    }

    [Fact]
    public void Unclassified_feed_does_not_claim_ai_or_multi()
    {
        var services=new ServiceCollection();
        services.AddMfdCore();
        using var provider=services.BuildServiceProvider();
        var frame=provider.GetRequiredService<IMapRuntimeCoordinator>().CurrentFrame;
        var view=new RouteVisibility();
        var menu=MapOsbMenus.Create(MapOsbMenus.TrafficMenu,0,view.Apply(frame),view);
        Assert.Contains(MapOsbMenus.TrafficMenu,MapOsbMenus.Scopes());
        Assert.Equal(MapOsbMenus.TrafficMenu,MapOsbMenus.Destination(MapActionIds.OverlayTraffic));
        Assert.Equal("N/A",menu.Single(x=>x.Label=="AI").StateLabel);
        Assert.Equal("N/A",menu.Single(x=>x.Label=="MULTI").StateLabel);
        Assert.Equal("ON",menu.Single(x=>x.Label=="UNKNOWN").StateLabel);
        Assert.Equal(MapActionIds.ContextBack,menu.Last().ActionId);
    }
}
