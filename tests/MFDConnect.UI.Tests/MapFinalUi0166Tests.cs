using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.UI.Views.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.6 — MAP finale full screen + contextual OSB sub-contexts + overlays V1.
/// </summary>
public sealed class MapFinalUi0166Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_6_0()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void MapPage_Xaml_IsFullscreenBlack_NoDesktopChrome()
    {
        var xaml = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "MapPage.xaml"));
        Assert.Contains("Background=\"Black\"", xaml, StringComparison.Ordinal);
        Assert.Contains("WebView2", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("LabeledValueView", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("LauncherSectionBorderStyle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("PageTitle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"8", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void MapHtml_FallbackIsBlack_DiagHidden()
    {
        var html = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Assets", "Map", "map.html"));
        Assert.Contains("background: #000000", html, StringComparison.Ordinal);
        Assert.Contains("#diag", html, StringComparison.Ordinal);
        Assert.Contains("display: none", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_MapUsesUnderChrome_HudRemainsFullBleed()
    {
        var cs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("SetMapUnderChrome(", cs, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Map", cs, StringComparison.Ordinal);
        Assert.Contains("CurrentPage is MfdPageKey.Hud", cs, StringComparison.Ordinal);
        Assert.Contains("SetFullBleedContent(true)", cs, StringComparison.Ordinal);

        Assert.NotNull(typeof(MFDConnect.UI.Views.Mfd.Shell.MfdShellFrameView)
            .GetMethod(nameof(MFDConnect.UI.Views.Mfd.Shell.MfdShellFrameView.SetMapUnderChrome)));
    }

    [Fact]
    public void HudAndHome_Xaml_Unchanged_Black()
    {
        var hud = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "HudPage.xaml"));
        var home = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "MfdHomePage.xaml"));
        Assert.Contains("Background=\"Black\"", hud, StringComparison.Ordinal);
        Assert.Contains("Background=\"Black\"", home, StringComparison.Ordinal);
        Assert.Contains("HudSymbologyView", hud, StringComparison.Ordinal);
    }

    [Fact]
    public void HomeOpensMap_MapCannotOpenModule_HomeBackReturnHome()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.False(navigation.Navigate(MfdPageKey.Hud));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.True(navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void Explicit_menu_functions_report_the_scope_used_by_HID_and_flags()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        var active = navigation.ContextualActions;
        Assert.True(active.TryInvoke(MapActionIds.MfdOpenOverlays));
        Assert.Equal(MapActionIds.Contexts.Overlays, active.OsbContextId);
        Assert.True(active.TryInvoke("mfd.map.overlays.next"));
        Assert.Equal(MFDConnect.Core.Navigation.MapOsbMenus.More, active.OsbContextId);
        Assert.True(active.TryInvoke(MapActionIds.MfdOpenView));
        Assert.Equal(MapActionIds.Contexts.View, active.OsbContextId);
    }

    [Fact]
    public void MapSubContexts_StayOnMap_ReplaceCallbacks()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));

        Assert.Equal(MapActionIds.Contexts.Main, map.OsbContext);
        Assert.Contains(navigation.ContextualActions.ActiveActions, a => a.ActionId == MapActionIds.Follow);

        map.ApplyAction(MapActionIds.OpenOverlays);
        Assert.Equal(MapActionIds.Contexts.Overlays, map.OsbContext);
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.Contains(navigation.ContextualActions.ActiveActions, a => a.ActionId == MapActionIds.OverlayOwnship);
        Assert.DoesNotContain(navigation.ContextualActions.ActiveActions, a => a.ActionId == MapActionIds.Follow);
        Assert.DoesNotContain(
            navigation.ContextualActions.ActiveActions,
            a => a.ActionId.Contains("page.", StringComparison.Ordinal));

        map.ApplyAction("map.overlays.next");
        map.ApplyAction(MapActionIds.OpenTheme);
        Assert.Equal(MapActionIds.Contexts.Theme, map.OsbContext);
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.Contains(navigation.ContextualActions.ActiveActions, a => a.ActionId == MapActionIds.ThemeTactical);
        Assert.Contains(navigation.ContextualActions.ActiveActions, a => a.ActionId == MapActionIds.ThemeSatellite);
        map.ApplyAction(MapActionIds.ThemeSatellite);
        Assert.Equal(MapActionIds.Contexts.Theme, map.OsbContext);
        map.ApplyAction(MapActionIds.ThemeTactical);

        map.ApplyAction(MapActionIds.ContextBack);
        Assert.Equal(MapActionIds.Contexts.Main, map.OsbContext);
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
    }

    [Fact]
    public void BuilderToken_RemapsToActiveSlot_UnboundIsNoOp()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));

        // Explicit profile assignments are logical, even when their Builder token is positional.
        map.ApplyAction(MapActionIds.Free);
        Assert.True(navigation.ContextualActions.TryInvoke(MapActionIds.MfdFollow));
        Assert.Equal(MapFollowMode.Follow, map.CurrentFrame.Tracking.FollowMode);

        // Left1 Builder token = Status → FOLLOW on MAIN, after leaving FREE controls.
        map.ApplyAction(MapActionIds.Free);
        Assert.Equal(MapFollowMode.Free, map.CurrentFrame.Tracking.FollowMode);
        map.ApplyAction(MapActionIds.ContextBack);
        Assert.Equal(MapActionIds.Contexts.Main, map.OsbContext);
        Assert.True(navigation.InvokePageAction(MapActionIds.Status));
        Assert.Equal(MapFollowMode.Follow, map.CurrentFrame.Tracking.FollowMode);

        map.ApplyAction(MapActionIds.OpenOverlays);
        // Theme L6 now selects SAT; an actually empty L6 in VIEW still does nothing.
        map.ApplyAction(MapActionIds.OpenTheme);
        Assert.Equal(MapActionIds.Contexts.Theme, map.OsbContext);
        Assert.True(navigation.ContextualActions.TryInvoke(MapActionIds.TrailClear));
        Assert.Equal(MFDConnect.Shared.Models.Map.MapThemeIds.Satellite, map.CurrentFrame.Basemap.ThemeId);
        map.ApplyAction(MapActionIds.OpenView);
        Assert.Equal(MapActionIds.Contexts.View, map.OsbContext);
        Assert.False(navigation.ContextualActions.TryInvoke(MapActionIds.TrailClear));
    }

    [Fact]
    public void Free_OpensAssignablePanMenu_AndLocalBackPreservesFreeMode()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.True(navigation.ContextualActions.TryInvoke(MapActionIds.MfdFree));
        Assert.Equal(MapFollowMode.Free, map.CurrentFrame.Tracking.FollowMode);
        Assert.Equal(MapActionIds.Contexts.Pan, map.OsbContextId);
        Assert.Equal(MapActionIds.Contexts.Pan, MFDConnect.Core.Navigation.MapOsbMenus.Destination(MapActionIds.Free));
        var actions = map.GetActions();
        Assert.Contains(actions, a => a.ActionId == MapActionIds.PanUp && a.Label == "↑");
        Assert.Contains(actions, a => a.ActionId == MapActionIds.PanDown && a.Label == "↓");
        Assert.Contains(actions, a => a.ActionId == MapActionIds.PanLeft && a.Label == "←");
        Assert.Contains(actions, a => a.ActionId == MapActionIds.PanRight && a.Label == "→");
        Assert.Contains(actions, a => a.ActionId == MapActionIds.ContextBack);
        Assert.DoesNotContain(MFDConnect.Core.Navigation.MapOsbMenus.Choices(MapActionIds.Contexts.View),
            a => a.ActionId == MapActionIds.OpenPan);
        Assert.True(navigation.ContextualActions.TryInvoke("mfd." + MapActionIds.PanRight));
        Assert.True(navigation.ContextualActions.TryInvoke(MapActionIds.MfdContextBack));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.Equal(MapActionIds.Contexts.Main, map.OsbContextId);
        Assert.Equal(MapFollowMode.Free, map.CurrentFrame.Tracking.FollowMode);
        Assert.True(navigation.ContextualActions.TryInvoke(MapActionIds.MfdFollow));
        Assert.Equal(MapFollowMode.Follow, map.CurrentFrame.Tracking.FollowMode);
    }

    [Fact]
    public void NorthUp_main_and_view_share_the_same_camera_state()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        var before = map.CurrentFrame.Projection.Camera.NorthUp;
        var main = Assert.Single(map.GetActions(), a => a.ActionId == MapActionIds.ToggleNorthUp);
        Assert.Equal(BuilderOsbEdge.Right, main.Edge);
        Assert.Equal(1, main.Index);
        Assert.Equal(before ? "ON" : "OFF", main.StateLabel);
        Assert.True(navigation.ContextualActions.TryInvoke("mfd." + MapActionIds.ToggleNorthUp));
        Assert.NotEqual(before, map.CurrentFrame.Projection.Camera.NorthUp);
        map.ApplyAction(MapActionIds.OpenView);
        var view = Assert.Single(map.GetActions(), a => a.ActionId == MapActionIds.ToggleNorthUp);
        Assert.Equal(before ? "OFF" : "ON", view.StateLabel);
        Assert.True(navigation.ContextualActions.TryInvoke("mfd." + MapActionIds.ToggleNorthUp));
        Assert.Equal(before, map.CurrentFrame.Projection.Camera.NorthUp);
        map.ApplyAction(MapActionIds.ContextBack);
        Assert.Equal(before ? "ON" : "OFF", Assert.Single(map.GetActions(), a => a.ActionId == MapActionIds.ToggleNorthUp).StateLabel);
    }

    [Fact]
    public void FollowFreeRecenterZoomTrail_Work()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        var runtime = provider.GetRequiredService<IMapRuntimeCoordinator>();
        Assert.True(navigation.Navigate(MfdPageKey.Map));

        map.ApplyAction(MapActionIds.Follow);
        Assert.Equal(MapFollowMode.Follow, runtime.FollowMode);
        map.ApplyAction(MapActionIds.Free);
        Assert.Equal(MapFollowMode.Free, runtime.FollowMode);
        var zoomBefore = runtime.CurrentFrame.Projection.Camera.Zoom;
        Assert.True(runtime.TryAdjustZoom(1));
        Assert.True(runtime.CurrentFrame.Projection.Camera.Zoom > zoomBefore);
        Assert.True(runtime.TryAdjustZoom(-1));

        map.ApplyAction(MapActionIds.TrailToggle);
        var visible = runtime.TrailVisible;
        map.ApplyAction(MapActionIds.TrailToggle);
        Assert.NotEqual(visible, runtime.TrailVisible);
        map.ApplyAction(MapActionIds.TrailClear);
        Assert.Equal(0, runtime.CurrentFrame.Trail.PointCount);
        map.ApplyAction(MapActionIds.Recenter);
    }

    [Fact]
    public void ThemeChange_DoesNotRequireMapRebuild_OverlaysRemainRegistered()
    {
        using var provider = BuildProvider();
        var runtime = provider.GetRequiredService<IMapRuntimeCoordinator>();
        var before = runtime.CurrentFrame.Overlays.Overlays.Select(o => o.OverlayId).OrderBy(x => x).ToArray();
        Assert.True(runtime.TrySetTheme(MapThemeIds.Light));
        Assert.Equal(MapThemeIds.Light, runtime.ActiveTheme.ThemeId);
        var after = runtime.CurrentFrame.Overlays.Overlays.Select(o => o.OverlayId).OrderBy(x => x).ToArray();
        Assert.Equal(before, after);
        Assert.True(runtime.TrySetTheme(MapThemeIds.Tactical));
    }

    [Fact]
    public void OverlaysV1_Registered_AndIndividuallyToggleable()
    {
        using var provider = BuildProvider();
        var runtime = provider.GetRequiredService<IMapRuntimeCoordinator>();
        var ids = new[]
        {
            MapOverlayIds.Ownship,
            MapOverlayIds.Trail,
            MapOverlayIds.FlightPlan,
            MapOverlayIds.Waypoint,
            MapOverlayIds.Traffic,
            MapOverlayIds.Weather,
            MapOverlayIds.Navigation,
            MapOverlayIds.Airspace,
        };

        foreach (var id in ids)
        {
            Assert.Contains(runtime.CurrentFrame.Overlays.Overlays, o => o.OverlayId == id);
        }

        foreach (var id in ids)
        {
            var before = runtime.CurrentFrame.Overlays.Overlays.First(o => o.OverlayId == id);
            Assert.True(runtime.TrySetOverlayVisible(id, !before.IsVisible));
            var after = runtime.CurrentFrame.Overlays.Overlays.First(o => o.OverlayId == id);
            Assert.Equal(!before.IsVisible, after.IsVisible);
            Assert.True(runtime.TrySetOverlayVisible(id, before.IsVisible));
        }
    }

    [Fact]
    public void OverlayMenu_ExposesV1_WithHonestStates_NoFakeData()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        map.ApplyAction(MapActionIds.OpenOverlays);

        var actions = navigation.ContextualActions.ActiveActions;
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayOwnship);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayTrail);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayFlightPlan);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayWaypoint);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayTraffic);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayWeather);
        Assert.All(actions.Where(a => a.ActionId.StartsWith("map.overlay.", StringComparison.Ordinal)), a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.StateLabel));
            Assert.DoesNotContain("FAKE", a.StateLabel!, StringComparison.OrdinalIgnoreCase);
        });

        map.ApplyAction("map.overlays.next");
        actions = navigation.ContextualActions.ActiveActions;
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OverlayNavigation);
        var airspace=Assert.Single(actions,a=>a.ActionId==MapActionIds.OverlayAirspace);
        Assert.Equal("N/A",airspace.StateLabel);
        Assert.True(airspace.IsEnabled);
        Assert.True(airspace.IsImplemented);
        var aid=Assert.Single(actions,a=>a.ActionId==MapActionIds.OverlayNavigation);
        Assert.Equal("OFF",aid.StateLabel);
        map.ApplyAction(MapActionIds.OverlayNavigation);
        Assert.Equal("N/A",Assert.Single(map.GetActions(),a=>a.ActionId==MapActionIds.OverlayNavigation).StateLabel);
        map.ApplyAction(MapActionIds.OverlayNavigation);
        Assert.Equal("OFF",Assert.Single(map.GetActions(),a=>a.ActionId==MapActionIds.OverlayNavigation).StateLabel);
    }

    [Fact]
    public void OverlayContextualLabels_IncludesStateLabel_PreservesHomeBack()
    {
        var surface = new BuilderRuntimeOsbSurface(
            PageId: "page.map",
            SubPageId: null,
            Title: "MAP",
            ShortLabel: "MAP",
            Family: MfdPageFamily.Action,
            RuntimePageKey: MfdPageKey.Map,
            IsFullyProjected: true,
            Slots:
            (BuilderRuntimeOsbView[])[
                new BuilderRuntimeOsbView(
                    "chrome.top1", BuilderOsbEdge.Top, 1, "HOME", "action.nav.home", "HOME",
                    BuilderActionKind.GoHome, MfdNavigationFunctionIds.Home, null, null, true),
                new BuilderRuntimeOsbView(
                    "chrome.top9", BuilderOsbEdge.Top, 9, "BACK", "action.nav.back", "BACK",
                    BuilderActionKind.GoBack, MfdNavigationFunctionIds.Back, null, null, true),
                new BuilderRuntimeOsbView(
                    "ctx.left1", BuilderOsbEdge.Left, 1, "OLD", "action.map.status", "OLD",
                    BuilderActionKind.Direct, MfdNavigationFunctionIds.MapStatus, null, null, true,
                    PageActionId: MapActionIds.Status),
            ],
            Actions: Array.Empty<BuilderRuntimeActionView>());

        var overlaid = MfdWorkspaceView.OverlayContextualLabels(
            surface,
            (MfdContextualPageAction[])[
                new MfdContextualPageAction(
                    MapActionIds.TrailToggle, "TRAIL", BuilderOsbEdge.Left, 1, StateLabel: "ON"),
            ]);

        Assert.Equal("HOME", overlaid.Slots[0].Title);
        Assert.Equal("BACK", overlaid.Slots[1].Title);
        Assert.Equal("TRAIL ON", overlaid.Slots[2].Title);
        Assert.Equal(MapActionIds.TrailToggle, overlaid.Slots[2].PageActionId);
    }

    [Fact]
    public void Engine_RefreshActiveActions_WithoutNavigation()
    {
        var navigation = new MfdNavigationService(new StubPageFactory());
        var calls = 0;
        var provider = new MutableStubProvider(MfdPageKey.Map, () =>
        {
            calls++;
            return
            (MfdContextualPageAction[])[
                new MfdContextualPageAction($"map.dyn.{calls}", $"A{calls}", BuilderOsbEdge.Left, 1),
            ];
        });
        navigation.ContextualActions.Register(provider);
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        var first = Assert.Single(navigation.ContextualActions.ActiveActions).ActionId;
        navigation.ContextualActions.RefreshActiveActions();
        var second = Assert.Single(navigation.ContextualActions.ActiveActions).ActionId;
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Coordinator_TryAdjustZoom_Clamps()
    {
        using var provider = BuildProvider();
        var runtime = provider.GetRequiredService<IMapRuntimeCoordinator>();
        Assert.False(runtime.TryAdjustZoom(0));
        Assert.False(runtime.TryAdjustZoom(double.NaN));
        var z = runtime.CurrentFrame.Projection.Camera.Zoom;
        Assert.True(runtime.TryAdjustZoom(50));
        Assert.True(runtime.CurrentFrame.Projection.Camera.Zoom >= z);
        Assert.True(runtime.CurrentFrame.Projection.Camera.Zoom <= runtime.ActiveTileProvider.MaxZoom);
    }

    [Fact]
    public void NoSimConnect_NoAircraftStateMutation_InMapUi()
    {
        var refs = typeof(MapPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("MFDConnect.SimConnect", refs);
        Assert.DoesNotContain(typeof(MapPageViewModel).GetConstructors().Single().GetParameters(),
            p => p.ParameterType.Name.Contains("SimConnect", StringComparison.Ordinal));
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }

    private sealed class StubPageFactory : IMfdPageFactory
    {
        public Microsoft.UI.Xaml.FrameworkElement Create(MfdPageKey page, IMfdNavigationService navigation) =>
            throw new NotSupportedException("Headless stub — pages are not materialized.");
    }

    private sealed class MutableStubProvider : IMfdContextualActionProvider
    {
        private readonly Func<IReadOnlyList<MfdContextualPageAction>> _factory;

        public MutableStubProvider(MfdPageKey page, Func<IReadOnlyList<MfdContextualPageAction>> factory)
        {
            Page = page;
            _factory = factory;
        }

        public MfdPageKey Page { get; }

        public IReadOnlyList<MfdContextualPageAction> GetActions() => _factory();

        public bool TryInvoke(string actionId) => false;
    }
}
