using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Map;

/// <summary>
/// Session-scoped MAP runtime: tracking + trail + FPL/waypoints + traffic + weather + navigation + airspaces + themes + providers + overlays + coalesce (011.5).
/// Survives MAP page unload; trail / plan / traffic / weather / navigation / airspaces are not tied to WebView lifecycle.
/// Theme / provider changes never rebuild the map engine — bridge applies incremental commands.
/// </summary>
public sealed class MapRuntimeCoordinator : IMapRuntimeCoordinator
{
    private readonly IAircraftStateService _aircraft;
    private readonly IAircraftMapTracker _tracker;
    private readonly IFlightTrailRecorder _trail;
    private readonly IMapOverlayManager _overlayManager;
    private readonly IMapThemeManager _themes;
    private readonly IMapTileProviderCatalog _tiles;
    private readonly IMapProjectionService _projection;
    private readonly IMapFlightPlanSource? _flightPlan;
    private readonly IMapTrafficSource? _traffic;
    public IDisposable? RequestTraffic() => (_traffic as IMapTrafficFeed)?.RequestTraffic();
    public IDisposable? RequestNavigation() => (_navigation as IMapNavigationFeed)?.RequestNavigation();
    private readonly IMapWeatherSource? _weather;
    private readonly IMapNavigationSource? _navigation;
    private readonly IMapAirspaceSource? _airspace;
    private readonly MapTrackingOptions _options;
    private readonly object _gate = new();
    private readonly IDisposable? _subscription;

    private MapRuntimeFrame _frame;
    private DateTimeOffset _lastPublishUtc = DateTimeOffset.MinValue;
    private long _frameSequence;
    private SimulatorConnectionState? _lastConnection;
    private bool _disposed;
    private bool _frameInitialized;
    private double _cameraZoom = MapProjectionService.DefaultZoom;
    private double _cameraPitch;
    private bool _northUp;
    private (double Lat, double Lon)? _freeCenter;
    private double _freeBearing;

    public const double PitchMinDegrees = 0;
    public const double PitchMaxDegrees = 60;
    public const double PitchStepDegrees = 5;

    public MapRuntimeCoordinator(
        IAircraftStateService aircraft,
        IAircraftMapTracker tracker,
        IFlightTrailRecorder trail,
        IMapOverlayComposer overlays,
        IMapProjectionService projection,
        IMapThemeManager themes,
        IMapTileProviderCatalog tiles,
        IMapOverlayManager? overlayManager = null,
        MapTrackingOptions? options = null,
        IMapFlightPlanSource? flightPlan = null,
        IMapTrafficSource? traffic = null,
        IMapWeatherSource? weather = null,
        IMapNavigationSource? navigation = null,
        IMapAirspaceSource? airspace = null)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _trail = trail ?? throw new ArgumentNullException(nameof(trail));
        ArgumentNullException.ThrowIfNull(overlays);
        _projection = projection ?? throw new ArgumentNullException(nameof(projection));
        _themes = themes ?? throw new ArgumentNullException(nameof(themes));
        _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
        _overlayManager = overlayManager
                          ?? (overlays as IMapOverlayManager)
                          ?? (overlays as MapOverlayComposer)?.Manager
                          ?? throw new ArgumentException(
                              "An IMapOverlayManager is required.",
                              nameof(overlayManager));
        _options = options ?? tracker.Options;
        _flightPlan = flightPlan;
        _traffic = traffic;
        _weather = weather;
        _navigation = navigation;
        _airspace = airspace;
        if (_flightPlan is not null)
        {
            _flightPlan.Changed += OnFlightPlanChanged;
        }

        if (_traffic is not null)
        {
            _traffic.Changed += OnTrafficChanged;
        }

        if (_weather is not null)
        {
            _weather.Changed += OnWeatherChanged;
        }

        if (_navigation is not null)
        {
            _navigation.Changed += OnNavigationChanged;
        }

        if (_airspace is not null)
        {
            _airspace.Changed += OnAirspaceChanged;
        }

        _frame = BuildFrame(_tracker.Observe(_aircraft.Current), force: true);
        _frameInitialized = true;
        _subscription = _aircraft.Subscribe(OnAircraftState);
    }

    /// <summary>Test construction without AircraftState subscription.</summary>
    public MapRuntimeCoordinator(
        IAircraftMapTracker tracker,
        IFlightTrailRecorder trail,
        IMapOverlayComposer overlays,
        IMapProjectionService projection,
        IMapThemeManager? themes = null,
        IMapTileProviderCatalog? tiles = null,
        IMapOverlayManager? overlayManager = null,
        MapTrackingOptions? options = null,
        IMapFlightPlanSource? flightPlan = null,
        IMapTrafficSource? traffic = null,
        IMapWeatherSource? weather = null,
        IMapNavigationSource? navigation = null,
        IMapAirspaceSource? airspace = null)
    {
        _aircraft = null!;
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _trail = trail ?? throw new ArgumentNullException(nameof(trail));
        ArgumentNullException.ThrowIfNull(overlays);
        _projection = projection ?? throw new ArgumentNullException(nameof(projection));
        _themes = themes ?? new MapThemeManager();
        _tiles = tiles ?? new MapTileProviderCatalog();
        _overlayManager = overlayManager
                          ?? (overlays as IMapOverlayManager)
                          ?? (overlays as MapOverlayComposer)?.Manager
                          ?? new MapOverlayManager(
                              MapOverlayManager.CreateDefaultProviders(
                                  flightPlan, traffic, weather, navigation, airspace));
        _options = options ?? tracker.Options;
        _flightPlan = flightPlan;
        _traffic = traffic;
        _weather = weather;
        _navigation = navigation;
        _airspace = airspace;
        if (_flightPlan is not null)
        {
            _flightPlan.Changed += OnFlightPlanChanged;
        }

        if (_traffic is not null)
        {
            _traffic.Changed += OnTrafficChanged;
        }

        if (_weather is not null)
        {
            _weather.Changed += OnWeatherChanged;
        }

        if (_navigation is not null)
        {
            _navigation.Changed += OnNavigationChanged;
        }

        if (_airspace is not null)
        {
            _airspace.Changed += OnAirspaceChanged;
        }

        _subscription = null;
        _frame = BuildFrame(_tracker.Current, force: true);
        _frameInitialized = true;
    }

    public MapRuntimeFrame CurrentFrame
    {
        get
        {
            lock (_gate)
            {
                return _frame;
            }
        }
    }

    public MapFollowMode FollowMode => _tracker.Current.FollowMode;

    public bool TrailVisible => _trail.State.IsVisible;

    public MapThemeDefinition ActiveTheme => _themes.Active;

    public MapTileProviderDefinition ActiveTileProvider => _tiles.Active;

    public event EventHandler? Changed;

    public void SetFollowMode(MapFollowMode mode)
    {
        lock (_gate)
        {
            if (mode == MapFollowMode.Free && FollowMode != MapFollowMode.Free)
            {
                var camera = _frame.Projection.Camera;
                _freeCenter = (camera.CenterLatitudeDegrees, camera.CenterLongitudeDegrees);
                _freeBearing = _frame.Projection.Ownship.HeadingTrueDegrees ?? camera.BearingDegrees;
            }
            else if (mode == MapFollowMode.Follow)
            {
                _freeCenter = null;
            }
            _tracker.SetFollowMode(mode);
        }
        Publish(force: true);
    }

    public void ToggleFollowMode()
    {
        var next = FollowMode == MapFollowMode.Follow ? MapFollowMode.Free : MapFollowMode.Follow;
        SetFollowMode(next);
    }

    public void Recenter()
    {
        lock (_gate)
        {
            _freeCenter = null;
            _tracker.Recenter();
        }
        Publish(force: true);
        _tracker.AcknowledgeRecenter();
    }

    public void SetTrailVisible(bool visible)
    {
        _trail.SetVisible(visible);
        _overlayManager.TrySetVisible(MapOverlayIds.Trail, visible);
        Publish(force: true);
    }

    public void ToggleTrailVisible()
    {
        _trail.ToggleVisible();
        _overlayManager.TrySetVisible(MapOverlayIds.Trail, _trail.State.IsVisible);
        Publish(force: true);
    }

    public void ClearTrail()
    {
        _trail.Clear();
        Publish(force: true);
    }

    public bool TrySetTheme(string themeId)
    {
        if (!_themes.TrySetTheme(themeId))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public bool TrySetTheme(MapThemeKind kind)
    {
        if (!_themes.TrySetTheme(kind))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public bool TrySetTileProvider(string providerId)
    {
        if (!_tiles.TrySetProvider(providerId))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public bool TryAdjustZoom(double delta)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || Math.Abs(delta) < double.Epsilon)
        {
            return false;
        }

        lock (_gate)
        {
            var maxZoom = Math.Max(1, _tiles.Active.MaxZoom);
            var next = Math.Clamp(_cameraZoom + delta, 1.0, maxZoom);
            if (Math.Abs(next - _cameraZoom) < 0.001)
            {
                return false;
            }

            _cameraZoom = next;
        }

        Publish(force: true);
        return true;
    }

    public bool TryAdjustPitch(double deltaDegrees)
    {
        if (double.IsNaN(deltaDegrees) || double.IsInfinity(deltaDegrees) || Math.Abs(deltaDegrees) < double.Epsilon)
        {
            return false;
        }

        lock (_gate)
        {
            var next = Math.Clamp(_cameraPitch + deltaDegrees, PitchMinDegrees, PitchMaxDegrees);
            if (Math.Abs(next - _cameraPitch) < 0.01)
            {
                return false;
            }

            _cameraPitch = next;
        }

        Publish(force: true);
        return true;
    }

    public void ToggleNorthUp()
    {
        lock (_gate)
        {
            _northUp = !_northUp;
            if (!_northUp && FollowMode == MapFollowMode.Free)
                _freeBearing = _frame.Projection.Ownship.HeadingTrueDegrees ?? _freeBearing;
        }
        Publish(force: true);
    }

    public bool TryPan(double right, double up)
    {
        if (!double.IsFinite(right) || !double.IsFinite(up) || (right == 0 && up == 0))
            return false;
        lock (_gate)
        {
            if (FollowMode != MapFollowMode.Free) return false;
            var camera = _frame.Projection.Camera;
            _freeCenter = MapFreePan.Move(camera, right, up);
        }
        Publish(force: true);
        return true;
    }

    public bool TrySetOverlayVisible(string overlayId, bool visible)
    {
        if (!_overlayManager.TrySetVisible(overlayId, visible))
        {
            return false;
        }

        if (string.Equals(overlayId, MapOverlayIds.Trail, StringComparison.Ordinal))
        {
            _trail.SetVisible(visible);
        }

        Publish(force: true);
        return true;
    }

    public bool TrySetOverlayEnabled(string overlayId, bool enabled)
    {
        if (!_overlayManager.TrySetEnabled(overlayId, enabled))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public bool TrySetOverlayPriority(string overlayId, int priority)
    {
        if (!_overlayManager.TrySetPriority(overlayId, priority))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public bool TrySetOverlayRenderOrder(string overlayId, int renderOrder)
    {
        if (!_overlayManager.TrySetRenderOrder(overlayId, renderOrder))
        {
            return false;
        }

        Publish(force: true);
        return true;
    }

    public MapRuntimeFrame Refresh() => Publish(force: true);

    /// <summary>Manual observe path for unit tests (no DI subscription).</summary>
    public MapRuntimeFrame Observe(AircraftState? state, DateTimeOffset? nowUtc = null)
    {
        var tracking = _tracker.Observe(state, nowUtc);
        NotifyConnection(state);
        _trail.TryObserve(tracking);
        return Publish(force: true, nowUtc: nowUtc);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_flightPlan is not null)
        {
            _flightPlan.Changed -= OnFlightPlanChanged;
        }

        if (_traffic is not null)
        {
            _traffic.Changed -= OnTrafficChanged;
        }

        if (_weather is not null)
        {
            _weather.Changed -= OnWeatherChanged;
        }

        if (_navigation is not null)
        {
            _navigation.Changed -= OnNavigationChanged;
        }

        if (_airspace is not null)
        {
            _airspace.Changed -= OnAirspaceChanged;
        }

        _subscription?.Dispose();
    }

    private void OnFlightPlanChanged(object? sender, EventArgs e) => Publish(force: true);

    private void OnTrafficChanged(object? sender, EventArgs e) => Publish(force: true);

    private void OnWeatherChanged(object? sender, EventArgs e) => Publish(force: true);

    private void OnNavigationChanged(object? sender, EventArgs e) => Publish(force: true);

    private void OnAirspaceChanged(object? sender, EventArgs e) => Publish(force: true);

    private void OnAircraftState(AircraftState state)
    {
        var tracking = _tracker.Observe(state);
        NotifyConnection(state);
        _trail.TryObserve(tracking);
        Publish(force: false, nowUtc: state.Metadata.PublishedAtUtc);
    }

    private void NotifyConnection(AircraftState? state)
    {
        if (state is null || _trail is not FlightTrailRecorder recorder)
        {
            return;
        }

        var connected = state.Meta.ConnectionState == SimulatorConnectionState.Connected;
        if (_lastConnection != state.Meta.ConnectionState)
        {
            recorder.NotifyConnection(connected);
            _lastConnection = state.Meta.ConnectionState;
        }
    }

    private MapRuntimeFrame Publish(bool force, DateTimeOffset? nowUtc = null)
    {
        MapRuntimeFrame frame;
        lock (_gate)
        {
            var now = nowUtc ?? DateTimeOffset.UtcNow;
            if (!force
                && _lastPublishUtc != DateTimeOffset.MinValue
                && now - _lastPublishUtc < _options.RenderCoalesceInterval)
            {
                return _frame;
            }

            frame = BuildFrame(_tracker.Current, force: true, now);
            _frame = frame;
            _lastPublishUtc = now;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return frame;
    }

    private MapRuntimeFrame BuildFrame(MapTrackingState tracking, bool force, DateTimeOffset? nowUtc = null)
    {
        _ = force;
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var trail = _trail.State;
        MapOverlayComposition overlays;
        MapOverlayRenderBatch renderBatch;
        lock ((_flightPlan as MapFlightPlanSource)?.SnapshotGate ?? _gate)
        {
            overlays = _overlayManager.Compose(tracking, trail, now);
            renderBatch = _overlayManager.ComposeRenderBatch(tracking, trail, now);
        }
        var projection = ToProjection(tracking);
        var basemap = BuildBasemap();
        _frameSequence++;
        return new MapRuntimeFrame(
            Tracking: tracking,
            Projection: projection,
            Trail: trail,
            Overlays: overlays,
            Basemap: basemap,
            FrameSequence: _frameSequence,
            GeneratedAtUtc: now,
            OverlayRender: renderBatch);
    }

    private MapBasemapState BuildBasemap()
    {
        var theme = _themes.Active;
        var provider = _tiles.Active;
        var revision = unchecked(_themes.Revision * 397L) ^ (_tiles.Revision * 7919L);
        return new MapBasemapState(
            ThemeId: theme.ThemeId,
            ThemeName: theme.Name,
            ThemeKind: theme.Kind,
            ThemeRaster: theme.Raster,
            ThemeIsPlaceholder: theme.IsPlaceholder,
            ProviderId: provider.ProviderId,
            ProviderName: provider.Name,
            TileUrlTemplate: provider.TileUrlTemplate,
            TileSize: provider.TileSize,
            MaxZoom: provider.MaxZoom,
            Attribution: provider.Attribution,
            ThemeRevision: _themes.Revision,
            ProviderRevision: _tiles.Revision,
            Revision: revision,
            StyleUrl: theme.StyleUrl);
    }

    private MapProjectionSnapshot ToProjection(MapTrackingState tracking)
    {
        var available = tracking.Validity == MapPositionValidity.Valid
                        && tracking.LatitudeDegrees is not null
                        && tracking.LongitudeDegrees is not null
                        && tracking.Freshness != MapPositionFreshness.Unavailable;

        var lat = available ? tracking.LatitudeDegrees!.Value : 0;
        var lon = available ? tracking.LongitudeDegrees!.Value : 0;
        var heading = tracking.HeadingTrueDegrees;

        var ownship = new MapOwnshipPosition(
            lat,
            lon,
            available,
            heading,
            tracking.SilhouetteKind,
            tracking.AltitudeFeet,
            tracking.AircraftTitle);
        var follow = tracking.FollowMode == MapFollowMode.Follow || tracking.RecenterRequested;

        var zoom = _cameraZoom > 0 ? _cameraZoom : MapProjectionService.DefaultZoom;
        var pitch = _cameraPitch;

        MapCameraState camera;
        if (available && follow)
        {
            camera = new MapCameraState(
                CenterLatitudeDegrees: tracking.CenterLatitudeDegrees ?? lat,
                CenterLongitudeDegrees: tracking.CenterLongitudeDegrees ?? lon,
                Zoom: zoom,
                BearingDegrees: _northUp ? 0 : heading ?? 0,
                FollowOwnship: true,
                PitchDegrees: pitch,
                NorthUp: _northUp);
        }
        else if (!follow)
        {
            var prev = _frameInitialized ? _frame.Projection.Camera : _projection.DefaultCamera;
            var center = _freeCenter ?? (Lat: available ? lat : prev.CenterLatitudeDegrees,
                Lon: available ? lon : prev.CenterLongitudeDegrees);
            camera = new MapCameraState(center.Lat, center.Lon, zoom,
                _northUp ? 0 : _freeBearing, false, pitch, _northUp);
        }
        else
        {
            camera = _projection.DefaultCamera with
            {
                Zoom = zoom,
                BearingDegrees = _northUp ? 0 : heading ?? 0,
                FollowOwnship = follow,
                PitchDegrees = pitch,
                NorthUp = _northUp,
            };
        }

        return new MapProjectionSnapshot(
            Ownship: ownship,
            Camera: camera,
            StatusLabel: tracking.StatusLabel,
            Sequence: tracking.Sequence);
    }
}
