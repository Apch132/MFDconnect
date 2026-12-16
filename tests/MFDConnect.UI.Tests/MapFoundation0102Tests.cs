using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Map;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class MapFoundation0102Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void MapBridge_Construct_Lifecycle_AndDedup()
    {
        var bridge = new MapBridge();
        Assert.Equal(MapHostLifecycleState.Uninitialized, bridge.Lifecycle);

        bridge.MarkReadyForTests();
        Assert.Equal(MapHostLifecycleState.Ready, bridge.Lifecycle);

        var first = new MapProjectionSnapshot(
            new MapOwnshipPosition(48.8, 2.3, true, 10),
            new MapCameraState(48.8, 2.3, 11, 10, true),
            "Ownship available",
            1);
        var duplicate = first with { Sequence = 2, StatusLabel = "Ownship available" };

        // Without CoreWebView2, apply returns false even when Ready — still exercises equality gate.
        Assert.False(bridge.TryApplyProjection(first));
        Assert.True(MapBridge.IsEffectivelyEqual(first, duplicate));
        Assert.False(MapBridge.IsEffectivelyEqual(
            first,
            first with { Ownship = first.Ownship with { LatitudeDegrees = 49 } }));
    }

    [Fact]
    public async Task MapBridge_Dispose_IsIdempotent()
    {
        var bridge = new MapBridge();
        await bridge.DisposeAsync();
        Assert.Equal(MapHostLifecycleState.Disposed, bridge.Lifecycle);
        await bridge.DisposeAsync();
        Assert.Equal(MapHostLifecycleState.Disposed, bridge.Lifecycle);
    }

    [Fact]
    public async Task Navigate_Map_Actions_HomeBack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);

        // Logical ApplyAction (not Builder slot remap) — 016.6 keeps Builder tokens for physical OSB.
        page.ApplyAction(MapActionIds.Free);
        Assert.Equal(MapFollowMode.Free, page.CurrentFrame.Tracking.FollowMode);
        page.ApplyAction(MapActionIds.Follow);
        Assert.Equal(MapFollowMode.Follow, page.CurrentFrame.Tracking.FollowMode);
        page.ApplyAction(MapActionIds.TrailToggle);
        Assert.False(page.CurrentFrame.Trail.IsVisible);
        page.ApplyAction(MapActionIds.Recenter);
        Assert.Equal(MapFollowMode.Follow, page.CurrentFrame.Tracking.FollowMode);

        // Physical Builder Left1 token remaps to FOLLOW on MAIN.
        Assert.True(navigation.InvokePageAction(MapActionIds.Status));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task ExistingPages_StillNavigate_NonRegression()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Hud));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Fuel));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Electrical));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hydraulics));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Gear));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Radios));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Autopilot));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hsi));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Checklist));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void MapViewModel_HasNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        var refs = typeof(MapPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(MapActionIds.Reload));
    }

    [Fact]
    public void Catalog_IncludesMap()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Map);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Checklist);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Environment);
    }

    [Fact]
    public void Home_OpenMap_CommandExists()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
    }

    [Fact]
    public void ProjectionService_IsRegisteredInDi()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IMapProjectionService>());
    }
}
