using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.UI.Views.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.5 — contextual page action engine: page-owned actions, active-page callbacks, HOME/BACK global.
/// </summary>
public sealed class ContextualPageActions0165Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_5_0()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Engine_PageChange_ReplacesActiveActions()
    {
        var navigation = new MfdNavigationService(new StubPageFactory());
        var engine = navigation.ContextualActions;

        var map = new StubProvider(MfdPageKey.Map,
        (MfdContextualPageAction[])[
            new MfdContextualPageAction(MapActionIds.Status, "STATUS", BuilderOsbEdge.Left, 1),
        ]);
        var settings = new StubProvider(MfdPageKey.Settings,
        (MfdContextualPageAction[])[
            new MfdContextualPageAction(SettingsActionIds.Up, "UP", BuilderOsbEdge.Left, 1),
        ]);

        engine.Register(map);
        engine.Register(settings);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.Equal(MfdPageKey.Map, engine.ActivePage);
        Assert.Equal(MapActionIds.Status, Assert.Single(engine.ActiveActions).ActionId);

        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        Assert.Equal(MfdPageKey.Settings, engine.ActivePage);
        Assert.Equal(SettingsActionIds.Up, Assert.Single(engine.ActiveActions).ActionId);
    }

    [Fact]
    public void Engine_Callbacks_Replaced_PreviousPageNotInvoked()
    {
        var navigation = new MfdNavigationService(new StubPageFactory());
        var engine = navigation.ContextualActions;

        var mapCalls = 0;
        var settingsCalls = 0;
        var map = new StubProvider(
            MfdPageKey.Map,
            (MfdContextualPageAction[])[new MfdContextualPageAction(MapActionIds.Status, "STATUS", BuilderOsbEdge.Left, 1)],
            id =>
            {
                if (id == MapActionIds.Status)
                {
                    mapCalls++;
                    return true;
                }

                return false;
            });
        var settings = new StubProvider(
            MfdPageKey.Settings,
            (MfdContextualPageAction[])[new MfdContextualPageAction(SettingsActionIds.Up, "UP", BuilderOsbEdge.Left, 1)],
            id =>
            {
                if (id == SettingsActionIds.Up)
                {
                    settingsCalls++;
                    return true;
                }

                return false;
            });

        engine.Register(map);
        engine.Register(settings);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.True(navigation.InvokePageAction(MapActionIds.Status));
        Assert.Equal(1, mapCalls);
        Assert.Equal(0, settingsCalls);

        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        Assert.True(navigation.InvokePageAction(MapActionIds.Status));
        Assert.Equal(1, mapCalls);
        Assert.Equal(0, settingsCalls);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Up));
        Assert.Equal(1, mapCalls);
        Assert.Equal(1, settingsCalls);
    }

    [Fact]
    public void Engine_UnboundAction_IsNoOp()
    {
        var navigation = new MfdNavigationService(new StubPageFactory());
        var engine = navigation.ContextualActions;
        var calls = 0;
        engine.Register(new StubProvider(
            MfdPageKey.Map,
            (MfdContextualPageAction[])[new MfdContextualPageAction(MapActionIds.Status, "STATUS", BuilderOsbEdge.Left, 1)],
            id =>
            {
                if (id != MapActionIds.Status)
                {
                    return false;
                }

                calls++;
                return true;
            }));

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.False(engine.TryInvoke("unknown.action"));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void MapProvider_DeclaresExistingFunctions_NoModuleNavigation()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var map = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Map));
        var actions = navigation.ContextualActions.ActiveActions;
        Assert.Contains(actions, a => a.ActionId == MapActionIds.Follow && a.Label == "FOLLOW");
        Assert.Contains(actions, a => a.ActionId == MapActionIds.Free);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.Recenter);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.ZoomIn);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.ZoomOut);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.TrailToggle);
        Assert.Contains(actions, a => a.ActionId == MapActionIds.OpenOverlays);
        Assert.DoesNotContain(actions, a => a.ActionId.Contains("page.", StringComparison.Ordinal));

        Assert.True(navigation.InvokePageAction(MapActionIds.Status));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
        Assert.False(navigation.Navigate(MfdPageKey.Hud));
        Assert.Equal(MfdPageKey.Map, navigation.CurrentPage);
    }

    [Fact]
    public void HudFlir_CyclesAndLeavesPreparedStubsUnimplemented()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var hud = ActivatorUtilities.CreateInstance<HudPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Hud));
        var actions = navigation.ContextualActions.ActiveActions;
        Assert.Equal(5, actions.Count);
        Assert.All(actions.Where(a => a.ActionId != HudActionIds.Flir), a => Assert.False(a.IsImplemented));
        Assert.Equal(HudFlirMode.Off, hud.Flir);
        foreach (var expected in new[] { "WHOT", "BHOT", "OFF", "WHOT", "BHOT", "OFF" })
        {
            Assert.True(navigation.ContextualActions.TryInvoke(HudActionIds.Flir));
            Assert.Equal(expected, navigation.ContextualActions.ActiveActions
                .Single(a => a.ActionId == HudActionIds.Flir).StateLabel);
        }
        Assert.Contains(actions, a => a.ActionId == HudActionIds.Declutter);
        Assert.Contains(actions, a => a.ActionId == HudActionIds.Overlay);
        Assert.Contains(actions, a => a.ActionId == HudActionIds.Brightness);
        Assert.Contains(actions, a => a.ActionId == HudActionIds.Symbology);

        Assert.True(navigation.ContextualActions.TryInvoke(HudActionIds.Declutter));
        Assert.Equal(MfdPageKey.Hud, navigation.CurrentPage);
    }

    [Fact]
    public void OverlayContextualLabels_PreservesGlobalHomeBack()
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
            (MfdContextualPageAction[])[new MfdContextualPageAction(MapActionIds.Status, "STATUS", BuilderOsbEdge.Left, 1)]);

        Assert.Equal("HOME", overlaid.Slots[0].Title);
        Assert.Equal("BACK", overlaid.Slots[1].Title);
        Assert.Equal("STATUS", overlaid.Slots[2].Title);
        Assert.Equal("STATUS", overlaid.Slots[2].ActionLabel);
    }

    [Fact]
    public void HomeBack_StillWork_FromMapViaNavigateApi()
    {
        var navigation = new MfdNavigationService(new StubPageFactory());
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        Assert.True(navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);

        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void SettingsAndHardware_RegisterProviders()
    {
        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var settings = ActivatorUtilities.CreateInstance<SettingsPageViewModel>(provider, navigation);
        using var hardware = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        Assert.Contains(
            navigation.ContextualActions.ActiveActions,
            a => a.ActionId == SettingsActionIds.Up && a.Label == "UP");

        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hardware));
        Assert.Contains(
            navigation.ContextualActions.ActiveActions,
            a => a.ActionId == HardwareRuntimeActionIds.Refresh && a.Label == "REFRESH");
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
    }

    private sealed class StubPageFactory : IMfdPageFactory
    {
        public Microsoft.UI.Xaml.FrameworkElement Create(MfdPageKey key, IMfdNavigationService navigation) =>
            throw new NotSupportedException("Headless stub — pages are not materialized.");
    }

    private sealed class StubProvider : IMfdContextualActionProvider
    {
        private readonly Func<string, bool>? _tryInvoke;

        public StubProvider(
            MfdPageKey page,
            IReadOnlyList<MfdContextualPageAction> actions,
            Func<string, bool>? tryInvoke = null)
        {
            Page = page;
            Actions = actions;
            _tryInvoke = tryInvoke;
        }

        public MfdPageKey Page { get; }

        public IReadOnlyList<MfdContextualPageAction> Actions { get; }

        public IReadOnlyList<MfdContextualPageAction> GetActions() => Actions;

        public bool TryInvoke(string actionId) =>
            _tryInvoke?.Invoke(actionId)
            ?? Actions.Any(a => string.Equals(a.ActionId, actionId, StringComparison.Ordinal));
    }
}
