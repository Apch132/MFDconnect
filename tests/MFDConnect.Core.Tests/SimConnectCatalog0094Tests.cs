using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.SimConnectCatalog;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>009.4 — global SimVar catalogue, multi-cadence, availability, contextual navigation.</summary>
public sealed class SimConnectCatalog0094Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_9_4()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_ContainsAllFunctionalGroups_ExcludingCamera()
    {
        var catalog = SimVarCatalog.Default;
        foreach (SimVarFunctionalGroup group in Enum.GetValues<SimVarFunctionalGroup>())
        {
            Assert.NotEmpty(catalog.ByGroup(group));
        }

        Assert.DoesNotContain(
            catalog.All,
            d => d.SimVarName.Contains("CAMERA", StringComparison.OrdinalIgnoreCase)
                || d.Id.Contains("camera", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Catalog_GroupsByCadence()
    {
        var catalog = SimVarCatalog.Default;
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.Realtime));
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.Fast));
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.Normal));
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.Slow));
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.OnAircraftChanged));
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.OnDemand));
    }

    [Fact]
    public void DuePeriodic_RespectsCadenceWindows()
    {
        var catalog = SimVarCatalog.Default;
        var last = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

        var first = catalog.DuePeriodic(T0, last);
        Assert.Contains(first, d => d.Cadence == SimVarCollectionCadence.Realtime);
        Assert.Contains(first, d => d.Cadence == SimVarCollectionCadence.Slow);

        foreach (var def in first)
        {
            last[def.Id] = T0;
        }

        var soon = catalog.DuePeriodic(T0 + TimeSpan.FromMilliseconds(60), last);
        Assert.Contains(soon, d => d.Cadence == SimVarCollectionCadence.Realtime);
        Assert.DoesNotContain(soon, d => d.Cadence == SimVarCollectionCadence.Slow);

        var later = catalog.DuePeriodic(T0 + TimeSpan.FromMilliseconds(1100), last);
        Assert.Contains(later, d => d.Cadence == SimVarCollectionCadence.Slow);
    }

    [Fact]
    public void OptionalMissing_BecomesNeverReceived_NotFakeZero()
    {
        var tracker = new SimVarAvailabilityTracker();
        Assert.Empty(tracker.Snapshot);

        var def = SimVarCatalog.Default.TryGet(SimVarIds.AmbientTemperature, out var temperature)
            ? temperature
            : throw new InvalidOperationException();

        var never = SimVarAvailabilityState.NeverReceived(def);
        Assert.Equal(SimVarAvailabilityStatus.NeverReceived, never.Status);
        Assert.False(never.HasLiveSample);
        Assert.Equal("AMBIENT TEMPERATURE", never.SimVarName);
    }

    [Fact]
    public void TimedOut_IsNamedWithBusinessIdAndSimVar()
    {
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveTimedOut(
            SimVarIds.TurbEngN1,
            "TURB ENG N1:1",
            T0,
            channelIndex: 1);

        var state = tracker.Snapshot[$"{SimVarIds.TurbEngN1}#1"];
        Assert.Equal(SimVarAvailabilityStatus.TimedOut, state.Status);
        Assert.Contains(SimVarIds.TurbEngN1, state.FaultDetail, StringComparison.Ordinal);
        Assert.Contains("TURB ENG N1:1", state.FaultDetail, StringComparison.Ordinal);
        Assert.Contains("timed out", state.FaultDetail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PartialGroup_MarksCapabilitiesPartial()
    {
        var catalog = SimVarCatalog.Default;
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveReceived(SimVarIds.GeneralEngRpm, "GENERAL ENG RPM:1", T0, 1);
        tracker.ObserveTimedOut(SimVarIds.TurbEngN1, "TURB ENG N1:1", T0, channelIndex: 1);

        var caps = SimVarAvailabilityTracker.BuildCapabilities(
            catalog,
            tracker.Snapshot,
            aircraftTitle: "C172",
            atcId: "N123",
            engineCount: 1,
            engineType: 0,
            utcNow: T0);

        Assert.Contains(SimVarFunctionalGroup.Engines, caps.PartialGroups);
        Assert.DoesNotContain(SimVarFunctionalGroup.Engines, caps.AvailableGroups);
    }

    [Fact]
    public void AircraftChange_IsDetectedWithoutRestart()
    {
        var before = new AircraftCapabilitySnapshot(
            "C172",
            "N1",
            EngineCount: 1,
            EngineType: 0,
            FuelTankCount: null,
            ElectricalCircuitCount: null,
            PayloadStationCount: null,
            AvailableGroups: new HashSet<SimVarFunctionalGroup>(),
            PartialGroups: new HashSet<SimVarFunctionalGroup>(),
            ObservedAtUtc: T0);

        var after = before with
        {
            AircraftTitle = "A320",
            EngineCount = 2,
            EngineType = 1,
            ObservedAtUtc = T0.AddSeconds(1),
        };
        Assert.True(after.IdentityChanged(before));

        var tracker = new SimVarAvailabilityTracker();
        tracker.UpdateCapabilities(before);
        tracker.UpdateCapabilities(after);
        Assert.Equal(2, tracker.Capabilities.EngineCount);
        Assert.Equal("A320", tracker.Capabilities.AircraftTitle);
    }

    [Fact]
    public void IndexedEngineSimVars_ResolveChannelNames()
    {
        Assert.True(SimVarCatalog.Default.TryGet(SimVarIds.GeneralEngRpm, out var rpm));
        Assert.True(rpm.IsIndexed);
        Assert.Equal("GENERAL ENG RPM:1", rpm.ResolveSimVarName(1));
        Assert.Equal("GENERAL ENG RPM:2", rpm.ResolveSimVarName(2));
        Assert.Contains("engines.general-rpm", rpm.FormatDiagnosticLabel(1), StringComparison.Ordinal);
    }

    [Fact]
    public void Freshness_CanMarkStale()
    {
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveReceived(SimVarIds.IndicatedAltitude, "INDICATED ALTITUDE", T0);
        tracker.ObserveStale(SimVarIds.IndicatedAltitude, "INDICATED ALTITUDE", T0.AddMilliseconds(300));

        var state = tracker.Snapshot[SimVarIds.IndicatedAltitude];
        Assert.Equal(SimVarAvailabilityStatus.Stale, state.Status);
        Assert.True(state.HasLiveSample);
    }

    [Fact]
    public void ContextualNavigation_HomeAndBack_AreGlobal()
    {
        var catalog = new MfdPageActionCatalog();
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Home, out var home));
        Assert.Equal(MfdNavigationIntentKind.GoHome, home.Kind);
        Assert.Equal(MfdPageKey.Home, home.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Back, out var back));
        Assert.Equal(MfdNavigationIntentKind.GoBack, back.Kind);

        Assert.Equal(MfdNavigationFunctionIds.Home, MfdContextualNavigationRules.GlobalHomeFunctionId);
        Assert.Equal(MfdNavigationFunctionIds.Back, MfdContextualNavigationRules.GlobalBackFunctionId);
    }

    [Fact]
    public void ContextualActions_HaveNoHidDependency()
    {
        var catalog = new MfdPageActionCatalog();
        foreach (var surface in catalog.Surfaces)
        {
            surface.EnsureHardwareFree();
            foreach (var action in surface.Actions)
            {
                Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(action.ActionId));
                if (action.FunctionId is not null)
                {
                    Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(action.FunctionId));
                }
            }
        }

        Assert.False(catalog.TryResolveFunction("carrierace.button.top1", out _));
    }

    [Fact]
    public void Dispatcher_BackReturnsHome_HomeClearsToRoot()
    {
        var nav = new FakeNavigation();
        nav.Navigate(MfdPageKey.Hud);
        Assert.False(nav.Navigate(MfdPageKey.Engine));
        Assert.Equal(MfdPageKey.Hud, nav.CurrentPage);

        Assert.True(MfdContextualNavigationDispatcher.Dispatch(
            nav,
            new MfdNavigationIntent(MfdNavigationIntentKind.GoBack)));
        Assert.Equal(MfdPageKey.Home, nav.CurrentPage);
        Assert.False(nav.CanGoBack);

        nav.Navigate(MfdPageKey.Engine);
        Assert.True(MfdContextualNavigationDispatcher.Dispatch(
            nav,
            new MfdNavigationIntent(MfdNavigationIntentKind.GoHome, MfdContextualNavigationRules.GlobalHomePage)));
        Assert.Equal(MfdPageKey.Home, nav.CurrentPage);
        Assert.False(nav.CanGoBack);
    }

    [Fact]
    public void AddMfdCore_RegistersCatalogServices()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<ISimVarCatalog>());
        Assert.NotNull(provider.GetService<ISimVarAvailabilityTracker>());
        Assert.NotNull(provider.GetService<IMfdPageActionCatalog>());
        Assert.Same(SimVarCatalog.Default, provider.GetRequiredService<ISimVarCatalog>());
    }

    private sealed class FakeNavigation : IMfdNavigationService
    {
        public MfdPageKey CurrentPage { get; private set; } = MfdContextualNavigationRules.GlobalHomePage;
        public MfdPageFamily CurrentFamily { get; private set; } = MfdPageFamily.Action;
        public bool CanGoBack => CurrentPage != MfdContextualNavigationRules.GlobalHomePage;
        public IReadOnlyList<MfdPageDescriptor> Catalog { get; } = [];
        public event EventHandler? Navigated;
        public event EventHandler<string>? PageActionInvoked;
        public IMfdContextualActionEngine ContextualActions { get; } = new EmptyContextualActions();

        public bool Navigate(MfdPageKey page)
        {
            page = page == MfdPageKey.Home ? MfdContextualNavigationRules.GlobalHomePage : page;
            if (page == CurrentPage)
            {
                return true;
            }

            if (page != MfdContextualNavigationRules.GlobalHomePage
                && CurrentPage != MfdContextualNavigationRules.GlobalHomePage)
            {
                return false;
            }

            if (page == MfdContextualNavigationRules.GlobalHomePage)
            {
                GoHome();
                return true;
            }

            CurrentPage = page;
            Navigated?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void GoHome()
        {
            CurrentPage = MfdContextualNavigationRules.GlobalHomePage;
            Navigated?.Invoke(this, EventArgs.Empty);
        }

        public bool GoBack()
        {
            if (CurrentPage == MfdContextualNavigationRules.GlobalHomePage)
            {
                return false;
            }

            GoHome();
            return true;
        }

        public bool InvokePageAction(string actionId)
        {
            PageActionInvoked?.Invoke(this, actionId);
            return true;
        }

        public void AttachWorkspace(object workspaceHost)
        {
        }
    }

    private sealed class EmptyContextualActions : IMfdContextualActionEngine
    {
        public MfdPageKey? ActivePage => null;
        public IReadOnlyList<MfdContextualPageAction> ActiveActions { get; } = Array.Empty<MfdContextualPageAction>();
        public event EventHandler? ActiveActionsChanged { add { } remove { } }
        public void Bind(IMfdNavigationService navigation) { }
        public void Register(IMfdContextualActionProvider provider) { }
        public void Unregister(IMfdContextualActionProvider provider) { }
        public void RefreshActiveActions() { }
        public bool TryInvoke(string actionId) => false;
    }
}
