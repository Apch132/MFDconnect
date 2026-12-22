using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.LayoutBuilder;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Views.Mfd.Shell;
using MFDConnect.UI.Views.Mfd.Pages;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd;

/// <summary>
/// Operational MFD workspace: final shell + Frame.
/// Navigation is driven by <see cref="IMfdOsbNavigationBridge"/> (physical OSB), not on-screen buttons.
/// OSB labels consume <see cref="IBuilderRuntimeCatalog"/> projected surfaces (012.3),
/// with page-declared contextual labels overlaid by <see cref="IMfdContextualActionEngine"/> (016.5).
/// </summary>
public sealed partial class MfdWorkspaceView : UserControl
{
    private readonly IMfdNavigationService _navigation;
    private readonly IMfdNavigationEndpointRegistry _registry;
    private readonly IBuilderRuntimeCatalog _builderCatalog;
    private readonly IBuilderNavigationService _builderNavigation;
    private readonly IKeymapRuntimeCatalog _profile;
    private readonly IKeymapRuntimeProfileManager _profiles;
    private readonly IHardwareInputReaderHost? _readers;
    private readonly ILauncherConfigurationService? _configuration;
    private string? _instanceId;
    private BuilderRuntimeOsbSurface _surface = BuilderRuntimeOsbSurface.Empty;

    public MfdWorkspaceView(
        IMfdNavigationService navigation,
        IMfdNavigationEndpointRegistry registry,
        IBuilderRuntimeCatalog builderCatalog,
        IBuilderNavigationService builderNavigation,
        IKeymapRuntimeCatalog profile,
        IKeymapRuntimeProfileManager profiles,
        IAircraftStateService? aircraft = null,
        IHardwareInputReaderHost? readers = null,
        ILauncherConfigurationService? configuration = null,
        IMapFlightPlanSource? plan = null, IFuelConsumptionTracker? fuel = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _builderCatalog = builderCatalog ?? throw new ArgumentNullException(nameof(builderCatalog));
        _builderNavigation = builderNavigation ?? throw new ArgumentNullException(nameof(builderNavigation));
        _profile = profile;
        _profiles = profiles;
        _readers = readers;
        _configuration = configuration;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RefreshChrome();
    }

    /// <summary>Permanent shell frame hosting page content, OSB labels, overlays, and alerts.</summary>
    public MfdShellFrameView Shell => ShellFrame;

    /// <summary>Last projected OSB surface applied to chrome (tests / diagnostics).</summary>
    public BuilderRuntimeOsbSurface CurrentOsbSurface => _surface;

    /// <summary>Registers this window's navigation endpoint for OSB dispatch.</summary>
    public void BindInstance(string instanceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        if (_instanceId is not null
            && !string.Equals(_instanceId, instanceId, StringComparison.OrdinalIgnoreCase))
        {
            _registry.Unregister(_instanceId, _navigation);
        }

        _instanceId = instanceId.Trim();
        _registry.Register(_instanceId, _navigation);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _navigation.AttachWorkspace(WorkspaceFrame);
        _navigation.Navigated += OnNavigated;
        _navigation.PageActionInvoked += OnCivilPageAction;
        if (_navigation is ICivilEndpoint civil)
        {
            civil.ModeChanged += QueueMode;
            RestoreSelector();
        }
        if (_navigation is IMfdDisplayControlEndpoint display)
        {
            display.DisplayStateChanged += OnDisplayStateChanged;
            ApplyDisplayState();
        }
        _navigation.ContextualActions.ActiveActionsChanged += OnActiveActionsChanged;
        _builderNavigation.LocationChanged += OnBuilderLocationChanged;
        _profiles.ProfileChanged += OnProfileChanged;
        _profiles.ProfileReloaded += OnProfileChanged;
        _profiles.FallbackActivated += OnProfileChanged;
        RefreshChrome();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if(_navInstruments!=null) _navInstruments.NavigationSoftkeysChanged-=RefreshChrome;
        _navInstruments=null;
        _navigation.Navigated -= OnNavigated;
        _navigation.PageActionInvoked -= OnCivilPageAction;
        if (_navigation is ICivilEndpoint civil)
        {
            civil.ModeChanged -= QueueMode;
        }
        if (_navigation is IMfdDisplayControlEndpoint display)
            display.DisplayStateChanged -= OnDisplayStateChanged;
        _navigation.ContextualActions.ActiveActionsChanged -= OnActiveActionsChanged;
        _builderNavigation.LocationChanged -= OnBuilderLocationChanged;
        _profiles.ProfileChanged -= OnProfileChanged;
        _profiles.ProfileReloaded -= OnProfileChanged;
        _profiles.FallbackActivated -= OnProfileChanged;
        if (_instanceId is not null)
        {
            _registry.Unregister(_instanceId, _navigation);
        }
    }


    private void RestoreSelector()
    {
        if (_configuration is null || _readers is null || _instanceId is null) return;
        var cfg = _configuration.Current;
        var position = SwitchLogicalPosition.Unknown;
        foreach (var instance in cfg.Instances.Where(i => i.Id.Value == _instanceId))
        {
            var device = cfg.HardwareTargets.FirstOrDefault(t => t.Id == instance.HardwareTargetId);
            var active = _readers.ActiveReaders;
            var reader = active.FirstOrDefault(r => string.Equals(r.DeviceId, device?.ExternalId,
                StringComparison.OrdinalIgnoreCase));
            if (reader is null && active.Count == 1 && cfg.Instances.Count(i => i.IsEnabled) == 1)
                reader = active[0];
            if (reader?.CurrentSnapshot is { } snapshot)
                foreach (var item in snapshot.Switches)
                    if (item.ControlId == MFDConnect.Shared.Models.Hardware.CarrierAceControlIds.SideSwitch)
                        position = item.Position;
        }
        CivilSettings.Current.Observe(_instanceId, position, true, _registry);
    }

    private void QueueMode() => DispatcherQueue.TryEnqueue(() =>
    {
        if (!IsLoaded) return;
        _navigation.GoHome();
    });


    private void OnDisplayStateChanged(object? sender, EventArgs e) => ApplyDisplayState();

    private void ApplyDisplayState()
    {
        if (_navigation is IMfdDisplayControlEndpoint display)
        {
            ShellFrame.ApplyDisplayState(display.DisplayState, _navigation.CurrentPage);
        }
    }

    private void OnNavigated(object? sender, EventArgs e)
    {
        SyncBuilderLocationFromRuntime();
        RefreshChrome();
        ApplyDisplayState();
    }

    private void OnProfileChanged(object? sender, MFDConnect.Shared.Models.Keymap.KeymapProfileLifecycleEventArgs e) =>

        DispatcherQueue.TryEnqueue(() => { if (IsLoaded) RefreshChrome(); });

    private void OnCivilPageAction(object? sender, string id)
    {
        if (_navigation is not ICivilEndpoint { Civil:true }) return;
        // Let page handlers and their normal-priority UI posts settle first.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (IsLoaded && _navigation is ICivilEndpoint { Civil:true }) RefreshChrome();
        });
    }

    private FlightInstruments? _navInstruments;

    private (bool Available,bool Selected) CivilSoftkeyState(BuilderRuntimeOsbView slot)
    {
        string? id=slot.FunctionId ?? slot.PageActionId;
        if(WorkspaceFrame.Content is FlightInstruments instruments && !instruments.IsSoftkeyAvailable(id))
            return (false,false);
        var live=_navigation.ContextualActions.ActiveActions.FirstOrDefault(a=>
            a.ActionId==slot.PageActionId || a.ActionId==id || "mfd."+a.ActionId==id);
        if (live is { IsEnabled:false } or { IsImplemented:false } or { StateLabel:"N/A" or "N/IMP" })
            return (false,false);
        if (live is { StateLabel:"ON" or "ON*" or "●" }) return (true,true);
        return (true,IsCivilSoftkeySelected(slot,id));
    }

    private bool IsCivilSoftkeySelected(BuilderRuntimeOsbView slot,string? id)
    {
        if (WorkspaceFrame.Content is FlightInstruments instruments)
            return instruments.IsSoftkeySelected(id);

        // Section and engine highlights follow the actual page state, even
        // after remapping a command to a different physical button.
        if (WorkspaceFrame.Content is EnginePage engine)
        {
            if (id==MfdNavigationFunctionIds.EngineSystems) return engine.ViewModel.Systems;
            if (engine.ViewModel.Monitor is { } monitor && !engine.ViewModel.Systems &&
                id=="mfd.engine."+(monitor.Selected+1)) return true;
        }
        if (WorkspaceFrame.Content is RadarPage radar) return radar.IsSoftkeySelected(id);

        string? section=WorkspaceFrame.Content switch
        {
            FuelSystemsPage page=>page.ViewModel.SectionLabel,
            HydraulicsSystemsPage page=>page.ViewModel.SectionLabel,
            ElectricalSystemsPage page=>page.ViewModel.SectionLabel,
            GearSystemsPage page=>page.ViewModel.SectionLabel,
            RadiosSystemsPage page=>page.ViewModel.SectionLabel,
            AutopilotSystemsPage page=>page.ViewModel.SectionLabel,
            NavigationSystemsPage page=>page.ViewModel.SectionLabel,
            ChecklistPage page=>page.ViewModel.SectionLabel,
            _=>null,
        };
        return section!=null && string.Equals(section,slot.ActionLabel ?? slot.Title,StringComparison.OrdinalIgnoreCase);
    }

    private void OnActiveActionsChanged(object? sender, EventArgs e) => RefreshChrome();

    private void OnBuilderLocationChanged(object? sender, EventArgs e) => RefreshChrome();

    private void SyncBuilderLocationFromRuntime()
    {
        if (!_builderCatalog.TryGetPageByRuntimeKey(_navigation.CurrentPage, out var page))
        {
            return;
        }

        var desired = new BuilderNavigationLocation(page.PageId, _builderNavigation.Current.SubPageId);
        if (!string.Equals(_builderNavigation.Current.PageId, page.PageId, StringComparison.Ordinal))
        {
            // Page changed — clear sub-page to avoid an invalid cross-page intermediate surface.
            desired = new BuilderNavigationLocation(page.PageId, SubPageId: null);
        }

        if (!_builderNavigation.Current.EqualsLocation(desired))
        {
            _builderNavigation.SynchronizeLocation(desired);
        }
    }

    private void RefreshChrome()
    {
        var current=IsLoaded && _navigation is ICivilEndpoint { Civil:true } ? WorkspaceFrame.Content as FlightInstruments : null;
        if(_navInstruments!=current)
        {
            if(_navInstruments!=null) _navInstruments.NavigationSoftkeysChanged-=RefreshChrome;
            _navInstruments=current;
            if(current!=null) current.NavigationSoftkeysChanged+=RefreshChrome;
        }
        // 016.3A / 016.4 — HUD only: no OSB placeholders, full-bleed symbology.
        // Prepared HUD stubs stay in the engine but do not alter chrome (016.5).
        // HOME keeps Builder OSB chrome (page.home labels aligned to physical OSBs).
        // 016.6 — MAP: content under OSB, map full screen, contextual labels kept.
        if (_navigation.CurrentPage is MfdPageKey.Hud)
        {
            HudPage? hud = WorkspaceFrame.Content as HudPage;
            BuilderRuntimeOsbSurface layout = BuilderRuntimeOsbSurface.Empty;
            var haveLayout = _builderCatalog.TryGetOsbSurfaceByRuntimeKey(MfdPageKey.Hud, null, out var hudSurface);
            if (haveLayout)
            {
                layout = MfdOsbRoutes.Project(hudSurface, _builderCatalog,
                    id => _profile.Resolve(id, hudSurface.PageId, null));
                hud?.SetFlirSlot(layout.Slots.FirstOrDefault(s => s.FunctionId == MfdNavigationFunctionIds.HudFlir));
            }

            // HUD stays full-bleed. When FLIR is OFF the ModeTag is hidden, so paint
            // only the configured FLIR OSB with the existing MIL label chrome.
            if (hud is not null && hud.ViewModel.Flir == HudFlirMode.Off && haveLayout)
            {
                _surface = layout with
                {
                    Slots = layout.Slots
                        .Where(s => s.FunctionId == MfdNavigationFunctionIds.HudFlir)
                        .Select(s => s with { Title = "FLIR", ActionLabel = "FLIR" })
                        .ToArray()
                };
                ShellFrame.SetFullBleedContent(false);
                ShellFrame.SetMapUnderChrome(true);
                ShellFrame.ApplyOsbSurface(_surface);
                return;
            }

            _surface = BuilderRuntimeOsbSurface.Empty;
            ShellFrame.ClearOsbSurface();
            ShellFrame.SetMapUnderChrome(false);
            ShellFrame.SetFullBleedContent(true);
            return;
        }

        ShellFrame.SetFullBleedContent(false);
        // 016.7.1 — ENGINE full-bleed scene under OSB labels (same under-chrome pattern as MAP).
        ShellFrame.SetMapUnderChrome(
            _navigation.CurrentPage is MfdPageKey.Map or MfdPageKey.Engine ||
            _navigation is ICivilEndpoint { Civil:true });

        if (_navigation is ICivilEndpoint { Civil:true })
        {
            var key = _navigation.CurrentPage;
            var scope = MfdOsbRoutes.Scope(key, _navigation.ContextualActions.OsbContextId, null);
            var active = MfdOsbRoutes.CivilSurface(_builderCatalog,key,scope);
            var live = OverlayContextualLabels(active, _navigation.ContextualActions.ActiveActions);
            _surface = MfdOsbRoutes.Project(live, _builderCatalog,
                id => _profile.Resolve(id, MfdOsbRoutes.CivilId(key), scope));
            ShellFrame.ApplyCivilOsbSurface(_surface,CivilSoftkeyState);
            return;
        }

        if (_builderCatalog.TryGetOsbSurfaceByRuntimeKey(
                _navigation.CurrentPage,
                _builderNavigation.Current.SubPageId,
                out var surface))
        {
            var menu = OverlayContextualLabels(surface, _navigation.ContextualActions.ActiveActions);
            _surface = MfdOsbRoutes.Project(menu, _builderCatalog,
                id => _profile.Resolve(id, menu.PageId, MfdOsbRoutes.Scope(menu.RuntimePageKey,
                    _navigation.ContextualActions.OsbContextId, menu.SubPageId)));
            ShellFrame.ApplyOsbSurface(_surface);
            return;
        }

        // Migrated pages always project; reserved / unknown keys keep empty OSB labels.
        _surface = BuilderRuntimeOsbSurface.Empty;
        ShellFrame.ClearOsbSurface();
    }

    /// <summary>
    /// Applies page-declared contextual labels onto Builder slots.
    /// HOME/BACK global chrome slots are never rewritten.
    /// </summary>
    public static BuilderRuntimeOsbSurface OverlayContextualLabels(
        BuilderRuntimeOsbSurface surface,
        IReadOnlyList<MfdContextualPageAction> actions) =>
        MfdOsbRoutes.OverlayContextualLabels(surface, actions);
}
