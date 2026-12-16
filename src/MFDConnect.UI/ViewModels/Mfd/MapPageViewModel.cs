using MFDConnect.Core.Navigation;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Map;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// MAP — AircraftState → MapRuntimeCoordinator → bridge (011.0). No SimConnect access.
/// Contextual OSB actions + internal sub-contexts via <see cref="IMfdContextualActionEngine"/> (016.5 / 016.6).
/// </summary>
public partial class MapPageViewModel : ObservableObject, IMfdContextualActionProvider, IDisposable
{
    private const double ZoomStep = 1.0;
    private const double PitchStep = 5.0;

    private readonly IMapRuntimeCoordinator _runtime;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private IMapBridge? _bridge;
    private bool _disposed;
    private string _osbContext = MapActionIds.Contexts.Main;
    private int _overlayPage;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IMfdNavigationService,
        MFDConnect.Core.Map.RouteVisibility> Windows = new();
    private readonly MFDConnect.Core.Map.RouteVisibility _route;
    private (bool Plan,bool Points,bool Weather,bool Traffic,bool Ai,bool Multi,bool Degraded,MapOverlayStatus Navigation)? _availability;
    private readonly IAircraftIconStore? _icons;
    private readonly ILauncherConfigurationService? _config;
    private readonly IMfdNavigationEndpointRegistry? _registry;
    private string? _sentTitle;
    private bool _iconsSent;

    public MapPageViewModel(
        IMapRuntimeCoordinator runtime,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui,
        IAircraftIconStore? icons = null,
        ILauncherConfigurationService? config = null,
        IMfdNavigationEndpointRegistry? registry = null)
    {
        _route = Windows.GetOrCreateValue(navigation);
        _icons = icons;
        _config = config;
        _registry = registry;
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        if (_icons != null) _icons.Changed += OnIconsChanged;
        if (_config != null) _config.ConfigurationChanged += OnConfigurationChanged;
        ApplyAll();
        _runtime.Changed += OnRuntimeChanged;
        _navigation.Navigated += OnNavigated;
        if (_navigation is IMfdDisplayControlEndpoint display)
            display.DisplayStateChanged += OnDisplayStateChanged;
        _navigation.ContextualActions.Register(this);
    }

    public MfdPageKey Page => MfdPageKey.Map;

    public string PageTitle { get; } = "MAP";

    public string PageSubtitle { get; } = "Fullscreen MapLibre";

    public string OsbContextId => MapOsbMenus.Scope(_osbContext, _overlayPage);

    public string OsbContext => _osbContext;

    public MapRuntimeFrame CurrentFrame { get; private set; } = null!;

    public MapProjectionSnapshot CurrentSnapshot => CurrentFrame.Projection;

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = "Uninitialized";

    [ObservableProperty]
    public partial string LifecycleLabel { get; set; } = MapHostLifecycleState.Uninitialized.ToString();

    [ObservableProperty]
    public partial string PositionLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string DiagnosticLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string HostStatusText { get; set; } = "MAP";

    [ObservableProperty]
    public partial Visibility ShowHostStatus { get; set; } = Visibility.Visible;

    /// <summary>Called by the page once the WebView2 bridge is constructed.</summary>
    public void AttachBridge(IMapBridge bridge)
    {
        ArgumentNullException.ThrowIfNull(bridge);

        if (_bridge is not null)
        {
            _bridge.LifecycleChanged -= OnBridgeLifecycleChanged;
            _bridge.DiagnosticRaised -= OnBridgeDiagnostic;
        }

        _iconsSent = false;
        _bridge = bridge;
        if (bridge is MapBridge host) host.TrafficWindow = _route.TraceId;
        SyncTraffic();
        _bridge.LifecycleChanged += OnBridgeLifecycleChanged;
        _bridge.DiagnosticRaised += OnBridgeDiagnostic;
        LifecycleLabel = _bridge.Lifecycle.ToString();
        DiagnosticLabel = _bridge.LastDiagnostic ?? "—";
        _runtime.Refresh();
        PushToBridge();
        PushDisplayState();
        RefreshHostStatus();
    }

    public IReadOnlyList<MfdContextualPageAction> GetActions() =>
        MapOsbMenus.Create(_osbContext, _overlayPage, CurrentFrame, _route);

    public bool TryInvoke(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        var resolved = ResolveActionId(actionId);
        if (resolved is null)
        {
            return false;
        }

        _ui.Post(() => ApplyLogicalAction(resolved));
        return true;
    }

    public void ApplyAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        ApplyLogicalAction(actionId);
    }

    private void ApplyLogicalAction(string id)
    {
        switch (id)
        {
            case MapActionIds.Open:
            case MapActionIds.MfdOpen:
            case MapActionIds.Status:
            case MapActionIds.MfdStatus:
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.Follow:
            case MapActionIds.MfdFollow:
                _runtime.SetFollowMode(MapFollowMode.Follow);
                if (_osbContext == MapActionIds.Contexts.Pan)
                    EnterContext(MapActionIds.Contexts.Main);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.Free:
            case MapActionIds.MfdFree:
                _runtime.SetFollowMode(MapFollowMode.Free);
                EnterContext(MapActionIds.Contexts.Pan);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.Recenter:
            case MapActionIds.MfdRecenter:
                _runtime.Recenter();
                if (_osbContext == MapActionIds.Contexts.Pan)
                    EnterContext(MapActionIds.Contexts.Main);
                ApplyAll();
                break;
            case MapActionIds.ZoomIn:
            case MapActionIds.MfdZoomIn:
                _runtime.TryAdjustZoom(ZoomStep);
                ApplyAll();
                break;
            case MapActionIds.ZoomOut:
            case MapActionIds.MfdZoomOut:
                _runtime.TryAdjustZoom(-ZoomStep);
                ApplyAll();
                break;
            case MapActionIds.TiltUp:
            case MapActionIds.MfdTiltUp:
                _runtime.TryAdjustPitch(PitchStep);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.TiltDown:
            case MapActionIds.MfdTiltDown:
                _runtime.TryAdjustPitch(-PitchStep);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.ToggleNorthUp:
                _runtime.ToggleNorthUp();
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.OpenPan:
                _runtime.SetFollowMode(MapFollowMode.Free);
                EnterContext(MapActionIds.Contexts.Pan);
                ApplyAll();
                break;
            case MapActionIds.PanUp:
            case MapActionIds.PanDown:
            case MapActionIds.PanLeft:
            case MapActionIds.PanRight:
                _runtime.TryPan(id == MapActionIds.PanRight ? 1 : id == MapActionIds.PanLeft ? -1 : 0,
                    id == MapActionIds.PanUp ? 1 : id == MapActionIds.PanDown ? -1 : 0);
                ApplyAll();
                break;
            case MapActionIds.OpenView:
            case MapActionIds.MfdOpenView:
                EnterContext(MapActionIds.Contexts.View);
                break;
            case MapActionIds.TrailToggle:
            case MapActionIds.MfdTrailToggle:
                _runtime.ToggleTrailVisible();
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.TrailClear:
            case MapActionIds.MfdTrailClear:
                _runtime.ClearTrail();
                ApplyAll();
                break;
            case MapActionIds.Reload:
            case MapActionIds.MfdReload:
                _ = ReloadBridgeAsync();
                break;
            case MapActionIds.OpenOverlays:
            case MapActionIds.MfdOpenOverlays:
                EnterContext(MapActionIds.Contexts.Overlays, overlayPage: 0);
                break;
            case MapActionIds.OpenTheme:
            case MapActionIds.MfdOpenTheme:
                EnterContext(MapActionIds.Contexts.Theme);
                break;
            case MapActionIds.ContextBack:
            case MapActionIds.MfdContextBack:
                if (_osbContext == MapOsbMenus.TrafficMenu)
                {
                    EnterContext(MapActionIds.Contexts.Overlays);
                }
                else if (_osbContext == MapActionIds.Contexts.Pan)
                {
                    EnterContext(MapActionIds.Contexts.Main);
                }
                else if (_osbContext == MapActionIds.Contexts.Overlays && _overlayPage > 0)
                {
                    EnterContext(MapActionIds.Contexts.Overlays, overlayPage: 0);
                }
                else
                {
                    EnterContext(MapActionIds.Contexts.Main);
                }

                break;
            case MapActionIds.ThemeLight:
                _runtime.TrySetTheme(MapThemeIds.Light);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.ThemeDark:
                _runtime.TrySetTheme(MapThemeIds.Dark);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.ThemeAviation:
                _runtime.TrySetTheme(MapThemeIds.Aviation);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.ThemeTactical:
                _runtime.TrySetTheme(MapThemeIds.Tactical);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.ThemeSatellite:
                _runtime.TrySetTheme(MapThemeIds.Satellite);
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapActionIds.OverlayOwnship:
                ToggleOverlay(MapOverlayIds.Ownship);
                break;
            case MapActionIds.OverlayTrail:
                ToggleOverlay(MapOverlayIds.Trail);
                break;
            case MapActionIds.OverlayFlightPlan:
                ToggleOverlay(MapOverlayIds.FlightPlan);
                break;
            case MapActionIds.OverlayWaypoint:
                ToggleOverlay(MapOverlayIds.Waypoint);
                break;
            case MapActionIds.OverlayTraffic:
                EnterContext(MapOsbMenus.TrafficMenu);
                break;
            case MapOsbMenus.TrafficAi:
            case MapOsbMenus.TrafficMulti:
            case MapOsbMenus.TrafficUnknown:
                _route.Toggle(id switch
                {
                    MapOsbMenus.TrafficAi => TrafficOrigin.Ai,
                    MapOsbMenus.TrafficMulti => TrafficOrigin.Multiplayer,
                    _ => TrafficOrigin.Unknown
                });
                ApplyAll();
                NotifyActionsChanged();
                break;
            case MapOsbMenus.TrafficSwitch:
                ToggleOverlay(MapOverlayIds.Traffic);
                break;
            case MapActionIds.OverlayWeather:
                ToggleOverlay(MapOverlayIds.Weather);
                break;
            case MapActionIds.OverlayNavigation:
                ToggleOverlay(MapOverlayIds.Navigation);
                break;
            case MapActionIds.OverlayAirspace:
                ToggleOverlay(MapOverlayIds.Airspace);
                break;
            case "map.overlays.next":
                EnterContext(MapActionIds.Contexts.Overlays, overlayPage: 1);
                break;
            default:
                return;
        }
    }

    private void ToggleOverlay(string overlayId)
    {
        var descriptor = CurrentFrame.Overlays.Overlays
            .FirstOrDefault(o => string.Equals(o.OverlayId, overlayId, StringComparison.Ordinal));
        if (descriptor is null || descriptor.Status == MapOverlayStatus.NotImplemented)
        {
            NotifyActionsChanged();
            return;
        }

        if (overlayId is MapOverlayIds.FlightPlan or MapOverlayIds.Waypoint or MapOverlayIds.Weather or MapOverlayIds.Traffic or MapOverlayIds.Navigation)
            _route.Set(overlayId,!descriptor.IsVisible);
        else
            _runtime.TrySetOverlayVisible(overlayId, !descriptor.IsVisible);
        ApplyAll();
        NotifyActionsChanged();
    }

    private void EnterContext(string context, int overlayPage = 0)
    {
        _osbContext = context;
        _overlayPage = overlayPage;
        NotifyActionsChanged();
    }

    private void NotifyActionsChanged() =>
        _navigation.ContextualActions.RefreshActiveActions();

    /// <summary>
    /// Resolves either a logical contextual action id, or a Builder Left1–7 page-action token
    /// remapped onto the active sub-context slot (016.6 — Builder/Keymap unchanged).
    /// Builder tokens always win by slot so physical OSB presses track the visible labels.
    /// </summary>
    private string? ResolveActionId(string actionId)
    {
        var actions = GetActions();

        if (actionId.StartsWith("mfd.map.", StringComparison.OrdinalIgnoreCase))
            return NormalizeAlias(actionId[4..]);

        // Frozen page.map Builder tokens (Left1–7) → active contextual slot.
        if (TryMapBuilderTokenToLeftIndex(actionId, out var index))
        {
            return actions.FirstOrDefault(a => a.Edge == BuilderOsbEdge.Left && a.Index == index)?.ActionId;
        }

        foreach (var action in actions)
        {
            if (string.Equals(action.ActionId, actionId, StringComparison.OrdinalIgnoreCase))
            {
                return action.ActionId;
            }
        }

        return NormalizeAlias(actionId);
    }

    private static string? NormalizeAlias(string actionId) =>
        actionId switch
        {
            MapActionIds.MfdFollow => MapActionIds.Follow,
            MapActionIds.MfdFree => MapActionIds.Free,
            MapActionIds.MfdRecenter => MapActionIds.Recenter,
            MapActionIds.MfdTrailToggle => MapActionIds.TrailToggle,
            MapActionIds.MfdTrailClear => MapActionIds.TrailClear,
            MapActionIds.MfdReload => MapActionIds.Reload,
            MapActionIds.MfdStatus => MapActionIds.Status,
            MapActionIds.MfdZoomIn => MapActionIds.ZoomIn,
            MapActionIds.MfdZoomOut => MapActionIds.ZoomOut,
            MapActionIds.MfdOpenOverlays => MapActionIds.OpenOverlays,
            MapActionIds.MfdOpenTheme => MapActionIds.OpenTheme,
            MapActionIds.MfdContextBack => MapActionIds.ContextBack,
            MapActionIds.MfdOpenView => MapActionIds.OpenView,
            MapActionIds.MfdTiltUp => MapActionIds.TiltUp,
            MapActionIds.MfdTiltDown => MapActionIds.TiltDown,
            MapActionIds.MfdOpen => MapActionIds.Open,
            MapActionIds.Follow or MapActionIds.Free or MapActionIds.Recenter
                or MapActionIds.TrailToggle or MapActionIds.TrailClear or MapActionIds.Reload
                or MapActionIds.Status or MapActionIds.ZoomIn or MapActionIds.ZoomOut
                or MapActionIds.OpenOverlays or MapActionIds.OpenTheme or MapActionIds.ContextBack
                or MapActionIds.OpenView or MapActionIds.TiltUp or MapActionIds.TiltDown
                or MapActionIds.ToggleNorthUp or MapActionIds.OpenPan or MapActionIds.PanUp
                or MapActionIds.PanDown or MapActionIds.PanLeft or MapActionIds.PanRight
                or MapActionIds.ThemeLight or MapActionIds.ThemeDark or MapActionIds.ThemeAviation
                or MapActionIds.ThemeTactical or MapActionIds.ThemeSatellite or MapActionIds.OverlayOwnship or MapActionIds.OverlayTrail
                or MapActionIds.OverlayFlightPlan or MapActionIds.OverlayWaypoint or MapActionIds.OverlayTraffic
                or MapActionIds.OverlayWeather or MapActionIds.OverlayNavigation or MapActionIds.OverlayAirspace
                or MapOsbMenus.TrafficAi or MapOsbMenus.TrafficMulti or MapOsbMenus.TrafficUnknown
                or MapOsbMenus.TrafficSwitch or "map.overlays.next" or MapActionIds.Open => actionId,
            _ => null,
        };

    private static bool TryMapBuilderTokenToLeftIndex(string actionId, out int index)
    {
        switch (actionId)
        {
            case MapActionIds.Status:
            case MapActionIds.MfdStatus:
                index = 1;
                return true;
            case MapActionIds.Follow:
            case MapActionIds.MfdFollow:
                index = 2;
                return true;
            case MapActionIds.Free:
            case MapActionIds.MfdFree:
                index = 3;
                return true;
            case MapActionIds.Recenter:
            case MapActionIds.MfdRecenter:
                index = 4;
                return true;
            case MapActionIds.TrailToggle:
            case MapActionIds.MfdTrailToggle:
                index = 5;
                return true;
            case MapActionIds.TrailClear:
            case MapActionIds.MfdTrailClear:
                index = 6;
                return true;
            case MapActionIds.Reload:
            case MapActionIds.MfdReload:
                index = 7;
                return true;
            default:
                index = 0;
                return false;
        }
    }

    private async Task ReloadBridgeAsync()
    {
        if (_bridge is null)
        {
            return;
        }

        await _bridge.ReloadAsync().ConfigureAwait(true);
        _ui.Post(ApplyAll);
    }

    private IDisposable? _trafficLease, _navigationLease;

    private void SyncNavigation()
    {
        if (!_disposed && _bridge != null && _navigation.CurrentPage == MfdPageKey.Map &&
            CurrentFrame.Overlays.Overlays.Any(d=>d.OverlayId==MapOverlayIds.Navigation && d.IsVisible)
            && _runtime is MFDConnect.Core.Map.MapRuntimeCoordinator coordinator)
        {
            if (_navigationLease==null)
            {
                _navigationLease=coordinator.RequestNavigation();
                NavaidTrace.Write($"ui demand window={_route.TraceId} acquired={_navigationLease!=null}");
            }
            return;
        }
        if (_navigationLease!=null)
        {
            _navigationLease.Dispose(); _navigationLease=null;
            NavaidTrace.Write($"ui release window={_route.TraceId}");
        }
    }

    private void SyncTraffic()
    {
        SyncNavigation();
        if (!_disposed && _bridge != null && _navigation.CurrentPage == MfdPageKey.Map &&
            CurrentFrame.Overlays.Overlays.Any(d => d.OverlayId == MapOverlayIds.Traffic && d.IsVisible)
            && _runtime is MFDConnect.Core.Map.MapRuntimeCoordinator coordinator)
        {
            _trafficLease ??= coordinator.RequestTraffic();
            return;
        }
        _trafficLease?.Dispose();
        _trafficLease = null;
    }

    private void OnNavigated(object? sender, EventArgs e)
    {
        SyncTraffic();
        if (_navigation.CurrentPage != MfdPageKey.Map && _osbContext != MapActionIds.Contexts.Main)
        {
            _osbContext = MapActionIds.Contexts.Main;
            _overlayPage = 0;
        }
    }

    private void OnDisplayStateChanged(object? sender, EventArgs e) => _ui.Post(PushDisplayState);

    private void PushDisplayState()
    {
        if (_bridge is MapBridge bridge && _navigation is IMfdDisplayControlEndpoint display)
            bridge.TryApplySymbolIntensity(display.DisplayState.SymbolOpacity);
    }

    private void OnRuntimeChanged(object? sender, EventArgs e) =>
        _ui.Post(ApplyAll);

    private void OnBridgeLifecycleChanged(object? sender, EventArgs e) =>
        _ui.Post(() =>
        {
            LifecycleLabel = _bridge?.Lifecycle.ToString() ?? MapHostLifecycleState.Uninitialized.ToString();
            if (_bridge?.Lifecycle == MapHostLifecycleState.Ready)
            {
                _iconsSent = false;
                _runtime.Refresh();
            }

            PushToBridge();
            PushDisplayState();
            RefreshHostStatus();
        });

    private void OnBridgeDiagnostic(object? sender, string message) =>
        _ui.Post(() =>
        {
            DiagnosticLabel = message;
            RefreshHostStatus();
        });

    private void ApplyAll()
    {
        CurrentFrame = _route.Apply(_runtime.CurrentFrame);
        SyncTraffic();
        var stack = CurrentFrame.Overlays.Overlays;
        var availability = (stack.Any(d=>d.OverlayId==MapOverlayIds.FlightPlan && d.IsAvailable),
            stack.Any(d=>d.OverlayId==MapOverlayIds.Waypoint && d.IsAvailable),
            stack.Any(d=>d.OverlayId==MapOverlayIds.Weather && d.IsAvailable),
            stack.Any(d=>d.OverlayId==MapOverlayIds.Traffic && d.IsAvailable),
            _route.HasAi, _route.HasMulti,
            stack.Any(d=>d.OverlayId==MapOverlayIds.Traffic && d.Status==MapOverlayStatus.Degraded),
            stack.FirstOrDefault(d=>d.OverlayId==MapOverlayIds.Navigation)?.Status??MapOverlayStatus.Unavailable);
        var refresh = _availability.HasValue && _availability.Value != availability;
        _availability = availability;
        if (refresh && _osbContext is MapActionIds.Contexts.Overlays or MapOsbMenus.TrafficMenu) NotifyActionsChanged();
        var projected = CurrentFrame.Projection;
        StatusLabel = CurrentFrame.Tracking.StatusLabel;
        PositionLabel = projected.Ownship.IsAvailable
            ? MapBridge.FormatLatLon(projected.Ownship.LatitudeDegrees, projected.Ownship.LongitudeDegrees)
            : "—";
        LifecycleLabel = _bridge?.Lifecycle.ToString() ?? MapHostLifecycleState.Uninitialized.ToString();
        DiagnosticLabel = _bridge?.LastDiagnostic ?? DiagnosticLabel;
        PushToBridge();
        RefreshHostStatus();
    }

    private void OnConfigurationChanged(object? sender, EventArgs e) => OnIconsChanged();

    private void OnIconsChanged() => _ui.Post(() =>
    {
        if (_disposed) return;
        _iconsSent = false;
        PushIcons();
    });

    private void PushIcons()
    {
        if (_bridge is not MapBridge bridge || bridge.Lifecycle != MapHostLifecycleState.Ready ||
            _icons is null || _registry is null || _config is null) return;
        var title = CurrentFrame.Projection.Ownship.AircraftTitle;
        if (_iconsSent && title == _sentTitle) return;
        var config = _config.Current;
        var mfd = config.Instances.FirstOrDefault(x =>
            _registry.TryGet(x.Id.Value, out var owner) && ReferenceEquals(owner, _navigation));
        if (mfd is null) return;
        _sentTitle = title;
        _iconsSent = bridge.TryApplyAircraftIcons(title, _icons.Read(IconScope.For(config,mfd),title));
    }

    private void PushToBridge()
    {
        PushIcons();
        _bridge?.TryApplyRuntime(CurrentFrame);
    }

    private void RefreshHostStatus()
    {
        var lifecycle = _bridge?.Lifecycle ?? MapHostLifecycleState.Uninitialized;
        ShowHostStatus = lifecycle is MapHostLifecycleState.Ready
            ? Visibility.Collapsed
            : Visibility.Visible;

        HostStatusText = lifecycle switch
        {
            MapHostLifecycleState.Loading => "MAP LOADING",
            MapHostLifecycleState.Error => string.IsNullOrWhiteSpace(DiagnosticLabel) ? "MAP UNAVAILABLE" : DiagnosticLabel,
            MapHostLifecycleState.Disposed => "MAP OFF",
            MapHostLifecycleState.Uninitialized => "MAP",
            _ => string.Empty,
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SyncTraffic();
        if (_icons != null) _icons.Changed -= OnIconsChanged;
        if (_config != null) _config.ConfigurationChanged -= OnConfigurationChanged;
        _runtime.Changed -= OnRuntimeChanged;
        _navigation.Navigated -= OnNavigated;
        if (_navigation is IMfdDisplayControlEndpoint display)
            display.DisplayStateChanged -= OnDisplayStateChanged;
        _navigation.ContextualActions.Unregister(this);
        if (_bridge is not null)
        {
            _bridge.LifecycleChanged -= OnBridgeLifecycleChanged;
            _bridge.DiagnosticRaised -= OnBridgeDiagnostic;
        }
    }
}
