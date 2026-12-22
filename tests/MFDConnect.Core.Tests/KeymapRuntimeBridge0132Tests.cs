using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Core.Keymap;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>013.2 — HID → Keymap → Builder Runtime bridge.</summary>
public sealed class KeymapRuntimeBridge0132Tests
{
    [Fact]
    public void Physical_press_uses_the_active_menu_on_the_same_key()
    {
        using var h = CreateHarness();
        var layout = MFDConnect.Core.Layout.DefaultMfdLayoutDefinitionFactory.Create();
        var key = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom9));
        var scoped = layout with { FunctionAssignments = [
            new(new("main"), key, "page.map", MapActionIds.MfdOpenOverlays, MapActionIds.Contexts.Main),
            new(new("sub"), key, "page.map", "mfd.map.overlays.next", MapActionIds.Contexts.Overlays)] };
        h.Profiles.ReplaceDefinition(new MFDConnect.Core.Layout.MfdLayoutProjector().Project(scoped));
        h.PublishPress(CarrierAceButton.Left7);
        var engine = (EmptyContextualActions)h.Navigation.ContextualActions;
        engine.OsbContextId = MapActionIds.Contexts.Main;
        h.PublishPress(CarrierAceButton.Bottom9);
        Assert.Equal(MapActionIds.MfdOpenOverlays, engine.Last);
        engine.OsbContextId = MapActionIds.Contexts.Overlays;
        h.Bus.Publish(FakeCarrierAceHidEventFactory.Press(key, h.DeviceId, sequenceNumber: 2));
        Assert.Equal("mfd.map.overlays.next", engine.Last);
    }

    [Fact]
    public void ProductInfo_Is_0_13_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdCore_RegistersKeymapRuntimeBridgeServices()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(IPhysicalInputAdapter));
        Assert.Contains(services, d => d.ServiceType == typeof(IKeymapRuntimeInputBridge));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdOsbNavigationBridge));
        Assert.Contains(services, d => d.ServiceType == typeof(KeymapRuntimeBridgeDiagnosticsTracker));
    }

    [Fact]
    public void PhysicalInputAdapter_MapsAll49CatalogueEntries()
    {
        var adapter = new PhysicalInputAdapter();
        foreach (var descriptor in CarrierAcePhysicalInputCatalog.Create())
        {
            HardwareInputEvent evt = descriptor.Kind switch
            {
                PhysicalInputKind.Axis => FakeCarrierAceHidEventFactory.Axis(100, 0.1),
                PhysicalInputKind.Switch3Position => FakeCarrierAceHidEventFactory.Switch(SwitchLogicalPosition.Position1),
                _ when descriptor.Id.Value == CarrierAceControlIds.BrightnessEncoderCw =>
                    FakeCarrierAceHidEventFactory.Encoder(EncoderDirection.Clockwise),
                _ when descriptor.Id.Value == CarrierAceControlIds.BrightnessEncoderCcw =>
                    FakeCarrierAceHidEventFactory.Encoder(EncoderDirection.CounterClockwise),
                _ => FakeCarrierAceHidEventFactory.Press(descriptor.Id),
            };

            Assert.True(adapter.TryNormalize(evt, out var normalized), descriptor.Id.Value);
            Assert.Equal(descriptor.Id, normalized.PhysicalInputId);
            Assert.Equal(descriptor.Kind, normalized.InputKind);
        }
    }

    [Fact]
    public void PhysicalInputAdapter_RejectsUnknownControlId()
    {
        var adapter = new PhysicalInputAdapter();
        var unknown = new ButtonPressedEvent(
            DeviceId: "d",
            ControlId: "carrierace.button.not-a-real-id",
            TimestampUtc: DateTimeOffset.UtcNow,
            SequenceNumber: 1,
            Source: "test",
            RawHidIndex: 99);

        Assert.False(adapter.TryNormalize(unknown, out _));
    }

    [Fact]
    public void PhysicalInputAdapter_DistinguishesPressReleaseAxisSwitch()
    {
        var adapter = new PhysicalInputAdapter();
        var id = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));

        Assert.True(adapter.TryNormalize(FakeCarrierAceHidEventFactory.Press(id), out var press));
        Assert.Equal(FunctionTriggerKind.Press, press.Trigger);

        Assert.True(adapter.TryNormalize(FakeCarrierAceHidEventFactory.Release(id), out var release));
        Assert.Equal(FunctionTriggerKind.Release, release.Trigger);

        Assert.True(adapter.TryNormalize(FakeCarrierAceHidEventFactory.Axis(0, 0), out var axis));
        Assert.Equal(FunctionTriggerKind.Axis, axis.Trigger);
        Assert.Equal(PhysicalInputKind.Axis, axis.InputKind);
        Assert.Equal(0d, axis.AxisNormalizedValue);

        Assert.True(adapter.TryNormalize(
            FakeCarrierAceHidEventFactory.Switch(SwitchLogicalPosition.Position3),
            out var sw));
        Assert.Equal(FunctionTriggerKind.SwitchPosition, sw.Trigger);
        Assert.Equal(SwitchLogicalPosition.Position3, sw.SwitchPosition);
    }

    [Fact]
    public void FakeHid_CatalogueSmoke_Emits49DeterministicEvents()
    {
        var events = FakeCarrierAceHidEventFactory.CreateCatalogueSmokeEvents();
        Assert.Equal(49, events.Count);
        Assert.Equal(49, events.Select(e => e.ControlId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Bridge_KeymapPress_DispatchesBuilderNavigation()
    {
        using var harness = CreateHarness();

        harness.PublishPress(CarrierAceButton.Left1);

        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        Assert.Equal(KeymapDispatchStatus.Dispatched, harness.Bridge.Diagnostics.LastDispatchStatus);
        Assert.Equal(MfdNavigationFunctionIds.PageHud, harness.Bridge.Diagnostics.LastResolvedFunctionId);
        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Left1),
            harness.Bridge.Diagnostics.LastPhysicalInputId);
        Assert.True(harness.Bridge.Diagnostics.ResolvedCount >= 1);
    }

    [Fact]
    public void Bridge_HomeAndBack_UseKeymapBindings()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        // Top9 BACK → HOME (not stack pop to prior module).
        harness.PublishPress(CarrierAceButton.Top9);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);

        // Left2 from HOME → Engine; Left2 from a domain page must not open Engine.
        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Engine, harness.Navigation.CurrentPage);
        harness.PublishPress(CarrierAceButton.Top1);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_FromHud_Left2_DoesNotNavigateToEngine()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        Assert.NotEqual(MfdPageKey.Engine, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_Release_DoesNotDispatch()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Release(
            new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left2)),
            harness.DeviceId));

        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        Assert.Equal(KeymapDispatchStatus.SkippedRelease, harness.Bridge.Diagnostics.LastDispatchStatus);
    }

    [Fact]
    public void Bridge_UnknownPhysical_IsUnresolved()
    {
        using var harness = CreateHarness();
        harness.Bus.Publish(new ButtonPressedEvent(
            DeviceId: harness.DeviceId,
            ControlId: "carrierace.button.ghost",
            TimestampUtc: DateTimeOffset.UtcNow,
            SequenceNumber: 42,
            Source: "test",
            RawHidIndex: null));

        Assert.Equal(KeymapDispatchStatus.SkippedUnknownPhysical, harness.Bridge.Diagnostics.LastDispatchStatus);
        Assert.True(harness.Bridge.Diagnostics.UnresolvedCount >= 1);
    }

    [Fact]
    public void Dedicated_display_commands_route_to_the_active_instance_without_navigation()
    {
        using var h = CreateHarness();
        h.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Map, h.Navigation.CurrentPage);
        h.PublishPress(CarrierAceButton.Ngt);
        Assert.True(h.Navigation.DisplayState.IsNight);
        Assert.Equal(40, h.Navigation.DisplayState.Brightness);
        h.Bus.Publish(FakeCarrierAceHidEventFactory.Encoder(EncoderDirection.Clockwise, h.DeviceId));
        Assert.Equal(45, h.Navigation.DisplayState.Brightness);
        h.PublishPress(CarrierAceButton.ContDown);
        Assert.Equal(95, h.Navigation.DisplayState.Contrast);
        h.PublishPress(CarrierAceButton.SymDown);
        Assert.Equal(95, h.Navigation.DisplayState.SymbolIntensity);
        var power = new PhysicalInputId(CarrierAceControlIds.BrightnessButton);
        h.Bus.Publish(FakeCarrierAceHidEventFactory.Press(power, h.DeviceId, sequenceNumber: 45));
        Assert.False(h.Navigation.DisplayState.IsPowered);
        h.Bus.Publish(FakeCarrierAceHidEventFactory.Release(power, h.DeviceId));
        Assert.False(h.Navigation.DisplayState.IsPowered);
        h.Bus.Publish(FakeCarrierAceHidEventFactory.Press(power, h.DeviceId, sequenceNumber: 46));
        Assert.True(h.Navigation.DisplayState.IsPowered);
        h.PublishPress(CarrierAceButton.GainUp);
        Assert.Equal(KeymapDispatchStatus.ObservedOnly, h.Bridge.Diagnostics.LastDispatchStatus);
        Assert.Equal(MfdPageKey.Map, h.Navigation.CurrentPage);
        h.PublishPress(CarrierAceButton.Top9);
        Assert.Equal(MfdPageKey.Home, h.Navigation.CurrentPage);
        Assert.Equal(45, h.Navigation.DisplayState.Brightness);
    }

    [Fact]
    public void Bridge_Axis_Unbound_IsObservedOnly()
    {
        using var harness = CreateHarness();
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Axis(32768, 0.5, harness.DeviceId));

        Assert.Equal(KeymapDispatchStatus.ObservedOnly, harness.Bridge.Diagnostics.LastDispatchStatus);
        Assert.Equal(CarrierAceControlIds.UnknownSliderField, harness.Bridge.Diagnostics.LastPhysicalInputId);
        Assert.Contains("norm=0.5", harness.Bridge.Diagnostics.LastInputValue, StringComparison.Ordinal);
    }

    [Fact]
    public void Bridge_Switch_Unbound_IsObservedOnly()
    {
        using var harness = CreateHarness();
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Switch(
            SwitchLogicalPosition.Position1,
            harness.DeviceId));

        Assert.Equal(KeymapDispatchStatus.ObservedOnly, harness.Bridge.Diagnostics.LastDispatchStatus);
        Assert.Equal(CarrierAceControlIds.SideSwitch, harness.Bridge.Diagnostics.LastPhysicalInputId);
        Assert.Equal("Position1", harness.Bridge.Diagnostics.LastInputValue);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_Disarm_SkipsDispatch()
    {
        using var harness = CreateHarness();
        harness.Bridge.Disarm();
        Assert.False(harness.Bridge.IsArmed);

        harness.PublishPress(CarrierAceButton.Left2);

        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
        Assert.Equal(KeymapDispatchStatus.SkippedNoSession, harness.Bridge.Diagnostics.LastDispatchStatus);

        harness.Bridge.Arm();
        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Engine, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_Dispose_UnsubscribesFromBus()
    {
        using var harness = CreateHarness();
        var bridge = harness.Bridge;
        ((IDisposable)bridge).Dispose();

        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_DuplicateSequence_DoesNotDoubleDispatch()
    {
        using var harness = CreateHarness();
        var press = FakeCarrierAceHidEventFactory.Press(
            CarrierAceButton.Left1,
            harness.DeviceId,
            sequenceNumber: 7);

        harness.Bus.Publish(press);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.Navigation.Navigate(MfdPageKey.Home);
        harness.Bus.Publish(press);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Bridge_DeviceLifecycle_UpdatesHidDiagnostics()
    {
        using var harness = CreateHarness();
        harness.Bus.Publish(new DeviceConnectedEvent(
            harness.DeviceId,
            DateTimeOffset.UtcNow,
            1,
            "test"));
        Assert.True(harness.Bridge.Diagnostics.HidConnected);

        harness.Bus.Publish(new DeviceFaultedEvent(
            harness.DeviceId,
            DateTimeOffset.UtcNow,
            2,
            "test",
            "read failed"));
        Assert.False(harness.Bridge.Diagnostics.HidConnected);
        Assert.Equal("read failed", harness.Bridge.Diagnostics.LastHidError);

        harness.Bus.Publish(new DeviceDisconnectedEvent(
            harness.DeviceId,
            DateTimeOffset.UtcNow,
            3,
            "test"));
        Assert.Equal(KeymapDispatchStatus.DeviceDisconnected, harness.Bridge.Diagnostics.LastDispatchStatus);
    }

    [Fact]
    public void Bridge_Diagnostics_ExposeActiveProfile()
    {
        using var harness = CreateHarness();
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, harness.Bridge.Diagnostics.ActiveProfileId);
    }

    [Fact]
    public void DiagnosticService_IncludesKeymapBridge()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        _ = provider.GetRequiredService<IKeymapRuntimeInputBridge>();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        Assert.Contains(diagnostics.GetServiceStatuses(), s => s.Name == "KeymapBridge");
    }

    [Fact]
    public void CoreKeymap_HasNoUiAssemblyReference()
    {
        var core = typeof(PhysicalInputAdapter).Assembly;
        Assert.DoesNotContain(core.GetReferencedAssemblies(), a =>
            a.Name is "MFDConnect.UI" or "Microsoft.UI.Xaml");
    }

    [Fact]
    public void Map_before_provider_registration_keeps_local_builder_tokens()
    {
        using var h = CreateHarness();
        string? invoked = null;
        h.Navigation.PageActionInvoked += (_, action) => invoked = action;
        h.PublishPress(CarrierAceButton.Left7);
        h.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Map, h.Navigation.CurrentPage);
        Assert.Equal(MapActionIds.Status, invoked);
    }

    [Fact]
    public void Legacy_weather_shortcut_opens_the_weather_section()
    {
        using var h = CreateHarness();
        var layout = MFDConnect.Core.Layout.DefaultMfdLayoutDefinitionFactory.Create();
        var legacy = layout with { PageAssignments = [.. layout.PageAssignments,
            new(new("wx"), new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom9)),
                "page.weather", MfdNavigationFunctionIds.PageWeather)] };
        h.Profiles.ReplaceDefinition(new MFDConnect.Core.Layout.MfdLayoutProjector().Project(legacy));
        string? invoked = null;
        h.Navigation.PageActionInvoked += (_, action) => invoked = action;
        h.PublishPress(CarrierAceButton.Bottom9);
        Assert.Equal(MfdPageKey.Environment, h.Navigation.CurrentPage);
        Assert.Equal(EnvironmentSystemsActionIds.Weather, invoked);
    }

    [Fact]
    public void Moved_map_does_not_resurrect_on_the_released_button()
    {
        using var h = CreateHarness();
        var layout = MFDConnect.Core.Layout.DefaultMfdLayoutDefinitionFactory.Create();
        var moved = layout with
        {
            PageAssignments = layout.PageAssignments.Select(p => p.PageId == "page.map"
                ? p with { PhysicalInputId = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom9)) }
                : p).ToArray()
        };
        h.Profiles.ReplaceDefinition(new MFDConnect.Core.Layout.MfdLayoutProjector().Project(moved));
        h.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Home, h.Navigation.CurrentPage);
        h.PublishPress(CarrierAceButton.Bottom9);
        Assert.Equal(MfdPageKey.Map, h.Navigation.CurrentPage);
    }

    [Theory]
    [InlineData(CarrierAceButton.Right5, MfdPageKey.Autopilot)]
    [InlineData(CarrierAceButton.Right6, MfdPageKey.Radar)]
    [InlineData(CarrierAceButton.Right7, MfdPageKey.Environment)]
    public void Missing_home_routes_reach_the_module_and_return(CarrierAceButton button, MfdPageKey page)
    {
        using var h = CreateHarness();
        h.PublishPress(button);
        Assert.Equal(page, h.Navigation.CurrentPage);
        h.PublishPress(CarrierAceButton.Top9);
        Assert.Equal(MfdPageKey.Home, h.Navigation.CurrentPage);
    }

    private static Harness CreateHarness(string deviceId = "device-keymap-0132")
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        var provider = services.BuildServiceProvider();

        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var instanceId = configuration.Current.Instances[0].Id;
        var hardwareId = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD",
            "MFD",
            AssociationMode.Manual,
            deviceId));
        configuration.AssociateHardware(instanceId, hardwareId);

        var registry = provider.GetRequiredService<IMfdNavigationEndpointRegistry>();
        var bus = provider.GetRequiredService<IHardwareInputBus>();
        var bridge = provider.GetRequiredService<IKeymapRuntimeInputBridge>();
        bridge.Arm();
        var navigation = new StubMfdNavigationService();
        registry.Register(instanceId.Value, navigation);

        return new Harness(provider, bus, navigation, deviceId, bridge);
    }

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _provider;

        public Harness(
            ServiceProvider provider,
            IHardwareInputBus bus,
            StubMfdNavigationService navigation,
            string deviceId,
            IKeymapRuntimeInputBridge bridge)
        {
            _provider = provider;
            Bus = bus;
            Navigation = navigation;
            DeviceId = deviceId;
            Bridge = bridge;
        }

        public IKeymapRuntimeProfileManager Profiles => _provider.GetRequiredService<IKeymapRuntimeProfileManager>();

        public IHardwareInputBus Bus { get; }

        public StubMfdNavigationService Navigation { get; }

        public string DeviceId { get; }

        public IKeymapRuntimeInputBridge Bridge { get; }

        public void PublishPress(CarrierAceButton button) =>
            Bus.Publish(FakeCarrierAceHidEventFactory.Press(button, DeviceId));

        public void Dispose() => _provider.Dispose();
    }

    /// <summary>Minimal Runtime navigation stub — HOME-only module open (016.4A).</summary>
    private sealed class StubMfdNavigationService : IMfdNavigationService, IMfdDisplayControlEndpoint
    {
        public MfdPageKey CurrentPage { get; private set; } = MfdContextualNavigationRules.GlobalHomePage;

        public MfdPageFamily CurrentFamily => MfdPageFamily.Selection;

        public bool CanGoBack => CurrentPage != MfdContextualNavigationRules.GlobalHomePage;

        public IReadOnlyList<MfdPageDescriptor> Catalog { get; } = [];

        public MfdDisplayState DisplayState { get; private set; } = new();
        public event EventHandler? DisplayStateChanged;
        public bool TryInvokeDisplayControl(string functionId)
        {
            if (!MFDConnect.Core.Navigation.MfdDisplayControls.TryApply(DisplayState, functionId, out var next)) return false;
            DisplayState = next;
            DisplayStateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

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
        public string? OsbContextId { get; set; }
        public string? Last { get; private set; }
        public bool TryInvoke(string actionId)
        {
            if (OsbContextId is null) return false;
            Last = actionId;
            return true;
        }
    }
}
