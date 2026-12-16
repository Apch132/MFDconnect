using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.UI.Map;

/// <summary>
/// WebView2 ↔ MapLibre bridge (010.2 / 011.1 / 011.2 / 011.3 / 011.4 / 011.5). Position ticks are JSON messages — never full reloads.
/// Theme / provider / overlay / FPL / waypoints / traffic / weather / navigation / airspaces updates are revision-gated and incremental.
/// </summary>
public sealed class MapBridge : IMapBridge
{
    public const string MessageSchemaVersion = "1";

    public sealed record RuntimeApplyPlan(
        bool SendTheme,
        bool SendProvider,
        bool SendTrail,
        bool SendOverlays,
        bool SendFlightPlan,
        bool SendWaypoints,
        bool SendTraffic,
        bool SendWeather,
        bool SendNavigation,
        bool SendAirspaces,
        bool SendOverlayVisibility,
        bool ProjectionChanged,
        bool WouldApply);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _gate = new();
    private WebView2? _webView;
    private MapHostLifecycleState _lifecycle = MapHostLifecycleState.Uninitialized;
    private string? _lastDiagnostic;
    private MapProjectionSnapshot? _lastApplied;
    private long _lastTrailRevision = -1;
    private long _lastOverlayRevision = -1;
    private long _lastThemeRevision = -1;
    private long _lastProviderRevision = -1;
    private long _lastFlightPlanRevision = -1;
    private long _lastWaypointsRevision = -1;
    internal string TrafficWindow { get; set; } = "unbound";
    private long _lastTrafficRevision = -1;
    private long _lastWeatherRevision = -1;
    private long _lastNavigationRevision = -1;
    private long _lastAirspacesRevision = -1;
    private string? _hostHtmlPath;
    private bool _webMessageHooked;

    public MapHostLifecycleState Lifecycle
    {
        get
        {
            lock (_gate)
            {
                return _lifecycle;
            }
        }
    }

    public string? LastDiagnostic
    {
        get
        {
            lock (_gate)
            {
                return _lastDiagnostic;
            }
        }
    }

    public event EventHandler? LifecycleChanged;

    public event EventHandler<string>? DiagnosticRaised;

    /// <summary>Attach the WinUI WebView2 control. Idempotent.</summary>
    public void Attach(WebView2 webView)
    {
        ArgumentNullException.ThrowIfNull(webView);

        lock (_gate)
        {
            if (_lifecycle == MapHostLifecycleState.Disposed)
            {
                throw new ObjectDisposedException(nameof(MapBridge));
            }

            _webView = webView;
        }

        RaiseDiagnostic("WebView2 attached");
    }

    /// <summary>Initialize CoreWebView2 and navigate to the local MapLibre host HTML.</summary>
    public async Task InitializeAsync(string hostHtmlPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostHtmlPath);

        WebView2 webView;
        lock (_gate)
        {
            if (_lifecycle == MapHostLifecycleState.Disposed)
            {
                throw new ObjectDisposedException(nameof(MapBridge));
            }

            webView = _webView ?? throw new InvalidOperationException("Call Attach(WebView2) before InitializeAsync.");
            _hostHtmlPath = hostHtmlPath;
            SetLifecycle_NoLock(MapHostLifecycleState.Loading);
        }

        try
        {
            var fullPath = Path.GetFullPath(hostHtmlPath);
            if (!File.Exists(fullPath))
            {
                SetLifecycle(MapHostLifecycleState.Error);
                RaiseDiagnostic($"MAP host asset missing (frontend introuvable): {fullPath}");
                throw new FileNotFoundException(
                    "MAP Runtime frontend map.html was not found next to the executable. Check packaging of Assets/Map.",
                    fullPath);
            }

            await webView.EnsureCoreWebView2Async().AsTask().WaitAsync(cancellationToken).ConfigureAwait(true);

            if (!_webMessageHooked)
            {
                webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
                _webMessageHooked = true;
            }

            var uri = new Uri(fullPath);
            webView.CoreWebView2.Navigate(uri.AbsoluteUri);
            RaiseDiagnostic($"Navigating to {uri.AbsoluteUri}");
        }
        catch (FileNotFoundException)
        {
            throw;
        }
        catch (Exception ex)
        {
            SetLifecycle(MapHostLifecycleState.Error);
            RaiseDiagnostic($"Initialize failed: {ex.Message}");
            throw;
        }
    }

    public bool TryApplyProjection(MapProjectionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        WebView2? webView;
        lock (_gate)
        {
            if (!IsReady_NoLock())
            {
                return false;
            }

            if (_lastApplied is not null && IsEffectivelyEqual(_lastApplied, snapshot))
            {
                return false;
            }

            webView = _webView;
        }

        if (webView?.CoreWebView2 is null)
        {
            return false;
        }

        PostOwnship(webView, snapshot, freshness: null, quality: null, status: snapshot.StatusLabel);

        lock (_gate)
        {
            _lastApplied = snapshot;
        }

        return true;
    }

    internal bool TryApplyAircraftIcons(string? title, AircraftIcons icons)
    {
        WebView2? view;
        lock (_gate)
        {
            if (!IsReady_NoLock()) return false;
            view = _webView;
        }
        if (view?.CoreWebView2 is null) return false;
        try
        {
            PostJson(view, new { type = "aircraftIcons", v = MessageSchemaVersion,
                title, icons.OverrideId, icons.Ownship, icons.Traffic });
            return true;
        }
        catch (Exception ex)
        {
            RaiseDiagnostic("Aircraft icons: " + ex.Message);
            return false;
        }
    }

    /// <summary>Per-WebView symbol intensity. No theme reload or telemetry revision changes.</summary>
    public bool TryApplySymbolIntensity(double opacity)
    {
        WebView2? webView;
        lock (_gate)
        {
            if (!IsReady_NoLock()) return false;
            webView = _webView;
        }
        if (webView?.CoreWebView2 is null) return false;
        try
        {
            PostJson(webView, new { type = "displaySymbols", v = MessageSchemaVersion,
                opacity = Math.Clamp(opacity, 0.25, 1.0) });
            return true;
        }
        catch (Exception ex)
        {
            RaiseDiagnostic("Display symbols: " + ex.Message);
            return false;
        }
    }

    public bool TryApplyRuntime(MapRuntimeFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        WebView2? webView;
        long trailRevision;
        long overlayRevision;
        long themeRevision;
        long providerRevision;
        long flightPlanRevision;
        long waypointsRevision;
        long trafficRevision;
        long weatherRevision;
        long navigationRevision;
        long airspacesRevision;
        bool sendTrail;
        bool sendOverlays;
        bool sendTheme;
        bool sendProvider;
        bool projectionChanged;
        bool sendFlightPlan;
        bool sendWaypoints;
        bool sendTraffic;
        bool sendWeather;
        bool sendNavigation;
        bool sendAirspaces;
        bool sendOverlayVisibility;
        lock (_gate)
        {
            if (!IsReady_NoLock())
            {
                return false;
            }

            webView = _webView;
            trailRevision = frame.Trail.Revision;
            overlayRevision = frame.Overlays.Revision;
            themeRevision = frame.Basemap.ThemeRevision;
            providerRevision = frame.Basemap.ProviderRevision;
            flightPlanRevision = ResolvePayloadRevision(frame, MapOverlayIds.FlightPlan);
            waypointsRevision = ResolvePayloadRevision(frame, MapOverlayIds.Waypoint);
            trafficRevision = ResolvePayloadRevision(frame, MapOverlayIds.Traffic);
            weatherRevision = ResolvePayloadRevision(frame, MapOverlayIds.Weather);
            navigationRevision = ResolvePayloadRevision(frame, MapOverlayIds.Navigation);
            airspacesRevision = ResolvePayloadRevision(frame, MapOverlayIds.Airspace);
            sendTrail = trailRevision != _lastTrailRevision;
            sendOverlays = overlayRevision != _lastOverlayRevision;
            sendTheme = themeRevision != _lastThemeRevision;
            sendProvider = providerRevision != _lastProviderRevision;
            sendFlightPlan = flightPlanRevision != _lastFlightPlanRevision;
            sendWaypoints = waypointsRevision != _lastWaypointsRevision;
            sendTraffic = trafficRevision != _lastTrafficRevision;
            sendWeather = weatherRevision != _lastWeatherRevision;
            sendNavigation = navigationRevision != _lastNavigationRevision;
            sendAirspaces = airspacesRevision != _lastAirspacesRevision;
            sendOverlayVisibility = sendOverlays;

            projectionChanged = _lastApplied is null
                                    || !IsEffectivelyEqual(_lastApplied, frame.Projection)
                                    || frame.Tracking.RecenterRequested;
            if (!projectionChanged
                && !sendTrail
                && !sendOverlays
                && !sendTheme
                && !sendProvider
                && !sendFlightPlan
                && !sendWaypoints
                && !sendTraffic
                && !sendWeather
                && !sendNavigation
                && !sendAirspaces)
            {
                return false;
            }
        }

        if (webView?.CoreWebView2 is null)
        {
            return false;
        }

        // Theme / provider first so symbology colors match the next ownship/trail paints.
        if (sendProvider)
        {
            PostProvider(webView, frame);
        }

        if (sendTheme)
        {
            PostTheme(webView, frame);
        }

        if (projectionChanged) PostOwnship(
            webView,
            frame.Projection,
            freshness: frame.Tracking.Freshness.ToString(),
            quality: frame.Tracking.Quality.ToString(),
            status: frame.Tracking.StatusLabel);

        if (frame.Tracking.RecenterRequested)
        {
            PostJson(webView, new
            {
                type = "recenter",
                v = MessageSchemaVersion,
                sequence = frame.FrameSequence,
                lat = frame.Tracking.CenterLatitudeDegrees ?? frame.Projection.Ownship.LatitudeDegrees,
                lon = frame.Tracking.CenterLongitudeDegrees ?? frame.Projection.Ownship.LongitudeDegrees,
                zoom = frame.Projection.Camera.Zoom,
                bearing = frame.Projection.Camera.BearingDegrees,
            });
        }

        PostJson(webView, new
        {
            type = "mode",
            v = MessageSchemaVersion,
            follow = frame.Tracking.FollowMode == MapFollowMode.Follow,
            mode = frame.Tracking.FollowMode.ToString(),
        });

        if (sendTrail)
        {
            PostTrail(webView, frame);
        }

        if (sendFlightPlan)
        {
            PostFlightPlan(webView, frame);
        }

        if (sendWaypoints)
        {
            PostWaypoints(webView, frame);
        }

        if (sendTraffic)
        {
            PostTraffic(webView, frame);
        }

        if (sendWeather)
        {
            PostWeather(webView, frame);
        }

        if (sendNavigation)
        {
            PostNavigation(webView, frame);
        }

        if (sendAirspaces)
        {
            PostAirspaces(webView, frame);
        }

        if (sendOverlays)
        {
            PostOverlays(webView, frame);
        }

        if (sendOverlayVisibility)
        {
            PostOverlayVisibility(webView, frame);
        }

        if (frame.Tracking.Freshness == MapPositionFreshness.Unavailable
            || frame.Tracking.StatusLabel.Contains("UNAVAILABLE", StringComparison.OrdinalIgnoreCase)
            || frame.Tracking.StatusLabel.Contains("DEGRADED", StringComparison.OrdinalIgnoreCase)
            || frame.Tracking.StatusLabel.Contains("STALE", StringComparison.OrdinalIgnoreCase))
        {
            PostJson(webView, new
            {
                type = "status",
                v = MessageSchemaVersion,
                label = frame.Tracking.StatusLabel,
                freshness = frame.Tracking.Freshness.ToString(),
                quality = frame.Tracking.Quality.ToString(),
            });
        }

        lock (_gate)
        {
            _lastApplied = frame.Projection;
            if (sendTrail)
            {
                _lastTrailRevision = trailRevision;
            }

            if (sendOverlays)
            {
                _lastOverlayRevision = overlayRevision;
            }

            if (sendTheme)
            {
                _lastThemeRevision = themeRevision;
            }

            if (sendProvider)
            {
                _lastProviderRevision = providerRevision;
            }

            if (sendFlightPlan)
            {
                _lastFlightPlanRevision = flightPlanRevision;
            }

            if (sendWaypoints)
            {
                _lastWaypointsRevision = waypointsRevision;
            }

            if (sendTraffic)
            {
                _lastTrafficRevision = trafficRevision;
            }

            if (sendWeather)
            {
                _lastWeatherRevision = weatherRevision;
            }

            if (sendNavigation)
            {
                _lastNavigationRevision = navigationRevision;
            }

            if (sendAirspaces)
            {
                _lastAirspacesRevision = airspacesRevision;
            }
        }

        return true;
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        string? path;
        WebView2? webView;
        lock (_gate)
        {
            if (_lifecycle == MapHostLifecycleState.Disposed)
            {
                return;
            }

            path = _hostHtmlPath;
            webView = _webView;
            _lastApplied = null;
            _lastTrailRevision = -1;
            _lastOverlayRevision = -1;
            _lastThemeRevision = -1;
            _lastProviderRevision = -1;
            _lastFlightPlanRevision = -1;
            _lastWaypointsRevision = -1;
            _lastTrafficRevision = -1;
            _lastWeatherRevision = -1;
            _lastNavigationRevision = -1;
            _lastAirspacesRevision = -1;
            SetLifecycle_NoLock(MapHostLifecycleState.Loading);
        }

        if (webView?.CoreWebView2 is null || string.IsNullOrWhiteSpace(path))
        {
            RaiseDiagnostic("Reload skipped — host not initialized");
            return;
        }

        try
        {
            var uri = new Uri(Path.GetFullPath(path));
            webView.CoreWebView2.Navigate(uri.AbsoluteUri);
            RaiseDiagnostic("Reload requested");
            await Task.CompletedTask.WaitAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetLifecycle(MapHostLifecycleState.Error);
            RaiseDiagnostic($"Reload failed: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        WebView2? webView;
        lock (_gate)
        {
            if (_lifecycle == MapHostLifecycleState.Disposed)
            {
                return;
            }

            webView = _webView;
            _webView = null;
            _lastApplied = null;
            _lastTrailRevision = -1;
            _lastOverlayRevision = -1;
            _lastThemeRevision = -1;
            _lastProviderRevision = -1;
            _lastFlightPlanRevision = -1;
            _lastWaypointsRevision = -1;
            _lastTrafficRevision = -1;
            _lastWeatherRevision = -1;
            _lastNavigationRevision = -1;
            _lastAirspacesRevision = -1;
            SetLifecycle_NoLock(MapHostLifecycleState.Disposed);
        }

        if (webView is not null && _webMessageHooked && webView.CoreWebView2 is not null)
        {
            webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
            _webMessageHooked = false;
        }

        RaiseDiagnostic("Disposed");
        await ValueTask.CompletedTask;
    }

    /// <summary>Test / recovery helper — mark Ready without WebView (unit tests).</summary>
    public void MarkReadyForTests()
    {
        lock (_gate)
        {
            SetLifecycle_NoLock(MapHostLifecycleState.Ready);
        }
    }

    /// <summary>Pure revision gate used by TryApplyRuntime and unit tests.</summary>
    public RuntimeApplyPlan PlanRuntimeApply(MapRuntimeFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        lock (_gate)
        {
            if (!IsReady_NoLock())
            {
                return new RuntimeApplyPlan(false, false, false, false, false, false, false, false, false, false, false, false, false);
            }

            var sendTrail = frame.Trail.Revision != _lastTrailRevision;
            var sendOverlays = frame.Overlays.Revision != _lastOverlayRevision;
            var sendTheme = frame.Basemap.ThemeRevision != _lastThemeRevision;
            var sendProvider = frame.Basemap.ProviderRevision != _lastProviderRevision;
            var sendFlightPlan = ResolvePayloadRevision(frame, MapOverlayIds.FlightPlan) != _lastFlightPlanRevision;
            var sendWaypoints = ResolvePayloadRevision(frame, MapOverlayIds.Waypoint) != _lastWaypointsRevision;
            var sendTraffic = ResolvePayloadRevision(frame, MapOverlayIds.Traffic) != _lastTrafficRevision;
            var sendWeather = ResolvePayloadRevision(frame, MapOverlayIds.Weather) != _lastWeatherRevision;
            var sendNavigation = ResolvePayloadRevision(frame, MapOverlayIds.Navigation) != _lastNavigationRevision;
            var sendAirspaces = ResolvePayloadRevision(frame, MapOverlayIds.Airspace) != _lastAirspacesRevision;
            var sendOverlayVisibility = sendOverlays;
            var projectionChanged = _lastApplied is null
                                    || !IsEffectivelyEqual(_lastApplied, frame.Projection)
                                    || frame.Tracking.RecenterRequested;
            var wouldApply = projectionChanged
                             || sendTrail
                             || sendOverlays
                             || sendTheme
                             || sendProvider
                             || sendFlightPlan
                             || sendWaypoints
                             || sendTraffic
                             || sendWeather
                             || sendNavigation
                             || sendAirspaces;
            return new RuntimeApplyPlan(
                sendTheme,
                sendProvider,
                sendTrail,
                sendOverlays,
                sendFlightPlan,
                sendWaypoints,
                sendTraffic,
                sendWeather,
                sendNavigation,
                sendAirspaces,
                sendOverlayVisibility,
                projectionChanged,
                wouldApply);
        }
    }

    /// <summary>Record revisions as if a successful apply occurred (unit tests without CoreWebView2).</summary>
    public void CommitRuntimePlanForTests(MapRuntimeFrame frame, RuntimeApplyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(plan);

        lock (_gate)
        {
            _lastApplied = frame.Projection;
            if (plan.SendTrail)
            {
                _lastTrailRevision = frame.Trail.Revision;
            }

            if (plan.SendOverlays)
            {
                _lastOverlayRevision = frame.Overlays.Revision;
            }

            if (plan.SendTheme)
            {
                _lastThemeRevision = frame.Basemap.ThemeRevision;
            }

            if (plan.SendProvider)
            {
                _lastProviderRevision = frame.Basemap.ProviderRevision;
            }

            if (plan.SendFlightPlan)
            {
                _lastFlightPlanRevision = ResolvePayloadRevision(frame, MapOverlayIds.FlightPlan);
            }

            if (plan.SendWaypoints)
            {
                _lastWaypointsRevision = ResolvePayloadRevision(frame, MapOverlayIds.Waypoint);
            }

            if (plan.SendTraffic)
            {
                _lastTrafficRevision = ResolvePayloadRevision(frame, MapOverlayIds.Traffic);
            }

            if (plan.SendWeather)
            {
                _lastWeatherRevision = ResolvePayloadRevision(frame, MapOverlayIds.Weather);
            }

            if (plan.SendNavigation)
            {
                _lastNavigationRevision = ResolvePayloadRevision(frame, MapOverlayIds.Navigation);
            }

            if (plan.SendAirspaces)
            {
                _lastAirspacesRevision = ResolvePayloadRevision(frame, MapOverlayIds.Airspace);
            }
        }
    }

    /// <summary>Expose equality gate for unit tests and diagnostics.</summary>
    public static bool IsEffectivelyEqual(MapProjectionSnapshot a, MapProjectionSnapshot b) =>
        a.Ownship.IsAvailable == b.Ownship.IsAvailable
        && NearlyEqual(a.Ownship.LatitudeDegrees, b.Ownship.LatitudeDegrees)
        && NearlyEqual(a.Ownship.LongitudeDegrees, b.Ownship.LongitudeDegrees)
        && NearlyEqualNullable(a.Ownship.HeadingTrueDegrees, b.Ownship.HeadingTrueDegrees)
        && NearlyEqualNullable(a.Ownship.AltitudeFeet, b.Ownship.AltitudeFeet)
        && a.Ownship.SilhouetteKind == b.Ownship.SilhouetteKind
        && a.Ownship.AircraftTitle == b.Ownship.AircraftTitle
        && NearlyEqual(a.Camera.CenterLatitudeDegrees, b.Camera.CenterLatitudeDegrees)
        && NearlyEqual(a.Camera.CenterLongitudeDegrees, b.Camera.CenterLongitudeDegrees)
        && NearlyEqual(a.Camera.Zoom, b.Camera.Zoom)
        && NearlyEqual(a.Camera.BearingDegrees, b.Camera.BearingDegrees)
        && NearlyEqual(a.Camera.PitchDegrees, b.Camera.PitchDegrees)
        && a.Camera.FollowOwnship == b.Camera.FollowOwnship
        && a.Camera.NorthUp == b.Camera.NorthUp;

    private void PostOwnship(
        WebView2 webView,
        MapProjectionSnapshot snapshot,
        string? freshness,
        string? quality,
        string status)
    {
        PostJson(webView, new
        {
            type = "ownship",
            v = MessageSchemaVersion,
            sequence = snapshot.Sequence,
            available = snapshot.Ownship.IsAvailable,
            lat = snapshot.Ownship.LatitudeDegrees,
            lon = snapshot.Ownship.LongitudeDegrees,
            heading = snapshot.Ownship.HeadingTrueDegrees,
            silhouette = snapshot.Ownship.SilhouetteKind,
            aircraftTitle = snapshot.Ownship.AircraftTitle,
            altitude = snapshot.Ownship.AltitudeFeet,
            centerLat = snapshot.Camera.CenterLatitudeDegrees,
            centerLon = snapshot.Camera.CenterLongitudeDegrees,
            zoom = snapshot.Camera.Zoom,
            bearing = snapshot.Camera.BearingDegrees,
            pitch = snapshot.Camera.PitchDegrees,
            follow = snapshot.Camera.FollowOwnship,
            freshness,
            quality,
            status,
        });
    }

    private void PostTheme(WebView2 webView, MapRuntimeFrame frame)
    {
        var raster = frame.Basemap.ThemeRaster;
        PostJson(webView, new
        {
            type = "theme",
            v = MessageSchemaVersion,
            revision = frame.Basemap.ThemeRevision,
            id = frame.Basemap.ThemeId,
            name = frame.Basemap.ThemeName,
            kind = frame.Basemap.ThemeKind.ToString(),
            placeholder = frame.Basemap.ThemeIsPlaceholder,
            styleUrl = frame.Basemap.StyleUrl,
            raster = new
            {
                brightnessMin = raster.BrightnessMin,
                brightnessMax = raster.BrightnessMax,
                saturation = raster.Saturation,
                contrast = raster.Contrast,
                opacity = raster.Opacity,
                trailLineColor = raster.TrailLineColor,
                ownshipFillColor = raster.OwnshipFillColor,
                ownshipBorderColor = raster.OwnshipBorderColor,
            },
        });
    }

    private void PostProvider(WebView2 webView, MapRuntimeFrame frame)
    {
        PostJson(webView, new
        {
            type = "provider",
            v = MessageSchemaVersion,
            revision = frame.Basemap.ProviderRevision,
            id = frame.Basemap.ProviderId,
            name = frame.Basemap.ProviderName,
            tiles = frame.Basemap.TileUrlTemplate,
            tileSize = frame.Basemap.TileSize,
            maxZoom = frame.Basemap.MaxZoom,
            attribution = frame.Basemap.Attribution,
            styleUrl = frame.Basemap.StyleUrl,
        });
    }

    private void PostTrail(WebView2 webView, MapRuntimeFrame frame)
    {
        var segments = frame.Trail.Segments.Select(s => new
        {
            id = s.SegmentId,
            coordinates = s.Points.Select(p => new[] { p.LongitudeDegrees, p.LatitudeDegrees }).ToArray(),
        }).ToArray();

        PostJson(webView, new
        {
            type = "trail",
            v = MessageSchemaVersion,
            revision = frame.Trail.Revision,
            visible = frame.Trail.IsVisible,
            available = frame.Trail.IsAvailable,
            status = frame.Trail.StatusLabel,
            clear = frame.Trail.PointCount == 0,
            segments,
        });
    }

    private void PostOverlays(WebView2 webView, MapRuntimeFrame frame)
    {
        var overlays = frame.Overlays.Overlays.Select(o => new
        {
            id = o.OverlayId,
            name = o.Name,
            kind = o.Kind.ToString(),
            order = o.RenderOrder,
            priority = o.Priority,
            enabled = o.IsEnabled,
            visible = o.IsVisible,
            available = o.IsAvailable,
            status = o.Status.ToString(),
            label = o.CapabilityLabel,
        }).ToArray();

        PostJson(webView, new
        {
            type = "overlays",
            v = MessageSchemaVersion,
            revision = frame.Overlays.Revision,
            overlays,
        });
    }

    private void PostOverlayVisibility(WebView2 webView, MapRuntimeFrame frame)
    {
        var overlays = frame.Overlays.Overlays.Select(o => new
        {
            id = o.OverlayId,
            visible = o.IsVisible,
            enabled = o.IsEnabled,
            available = o.IsAvailable,
            status = o.Status.ToString(),
        }).ToArray();

        PostJson(webView, new
        {
            type = "overlayVisibility",
            v = MessageSchemaVersion,
            revision = frame.Overlays.Revision,
            overlays,
        });
    }

    private void PostFlightPlan(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.FlightPlan);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        PostJson(webView, new
        {
            type = "updateFlightPlan",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = features.Length > 0,
            clear = features.Length == 0,
            features,
        });
    }

    private void PostWaypoints(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.Waypoint);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        PostJson(webView, new
        {
            type = "updateWaypoints",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = features.Length > 0,
            clear = features.Length == 0,
            features,
        });
    }

    private void PostTraffic(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.Traffic);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        var sourceRevision=frame.Overlays.Overlays.FirstOrDefault(d=>d.OverlayId==MapOverlayIds.Traffic)?.Revision ?? 0;
        if (TrafficTrace.Enabled)
            TrafficTrace.Write($"bridge win={TrafficWindow} rev={sourceRevision} render={payload?.Revision} " +
                $"sent={features.Length} visible={payload?.IsVisible}");
        PostJson(webView, new
        {
            trace = TrafficTrace.Enabled,
            type = "updateTraffic",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = frame.Overlays.Overlays.Any(d => d.OverlayId == MapOverlayIds.Traffic && d.IsAvailable),
            clear = features.Length == 0,
            features,
        });
    }

    private void PostWeather(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.Weather);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        PostJson(webView, new
        {
            type = "updateWeather",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = features.Length > 0,
            clear = features.Length == 0,
            features,
        });
    }

    private void PostNavigation(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.Navigation);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        PostJson(webView, new
        {
            type = "updateNavigation",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = features.Length > 0,
            clear = features.Length == 0,
            features,
        });
    }

    private void PostAirspaces(WebView2 webView, MapRuntimeFrame frame)
    {
        var payload = FindPayload(frame, MapOverlayIds.Airspace);
        var features = (payload?.Features ?? []).Select(ToBridgeFeature).ToArray();
        PostJson(webView, new
        {
            type = "updateAirspaces",
            v = MessageSchemaVersion,
            revision = payload?.Revision ?? 0,
            visible = payload?.IsVisible ?? false,
            available = features.Length > 0,
            clear = features.Length == 0,
            features,
        });
    }

    private static object ToBridgeFeature(MapOverlayGeoFeature feature) =>
        new
        {
            id = feature.FeatureId,
            geometryType = feature.GeometryType,
            coordinates = feature.Coordinates.Select(c => c.ToArray()).ToArray(),
            properties = feature.Properties,
        };

    private static MapOverlayRenderPayload? FindPayload(MapRuntimeFrame frame, string overlayId) =>
        frame.OverlayRender?.Payloads.FirstOrDefault(p =>
            string.Equals(p.OverlayId, overlayId, StringComparison.Ordinal));

    private static long ResolvePayloadRevision(MapRuntimeFrame frame, string overlayId)
    {
        var payload = FindPayload(frame, overlayId);
        if (payload is not null)
        {
            return payload.Revision;
        }

        var descriptor = frame.Overlays.Overlays.FirstOrDefault(o =>
            string.Equals(o.OverlayId, overlayId, StringComparison.Ordinal));
        return descriptor?.Revision ?? 0;
    }

    private static void PostJson(WebView2 webView, object payload)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        webView.CoreWebView2!.PostWebMessageAsJson(json);
    }

    private bool IsReady_NoLock() =>
        _lifecycle is not (MapHostLifecycleState.Disposed
            or MapHostLifecycleState.Uninitialized
            or MapHostLifecycleState.Loading
            or MapHostLifecycleState.Error)
        && _lifecycle == MapHostLifecycleState.Ready;

    private void OnWebMessageReceived(object sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
    {
        string raw;
        try
        {
            raw = e.TryGetWebMessageAsString() ?? e.WebMessageAsJson;
        }
        catch (Exception ex)
        {
            RaiseDiagnostic($"WebMessage parse failed: {ex.Message}");
            return;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        if (raw.StartsWith("tfc:",StringComparison.Ordinal))
        {
            // Only a fixed numeric vector can cross into the local trace.
            if (TrafficTrace.Enabled && raw.Length<=160)
            {
                var fields=raw[4..].Split(',');
                if (fields.Length==9 && fields.All(v=>long.TryParse(v,NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,out _)))
                    TrafficTrace.Write($"map win={TrafficWindow} render={fields[0]} geo={fields[1]} viewport={fields[2]} " +
                        $"symbols={fields[3]} labels={fields[4]} pack={fields[5]} generic={fields[6]} " +
                        $"fallback={fields[7]} visible={fields[8]}");
            }
            return;
        }

        if (raw.Contains("map-ready", StringComparison.OrdinalIgnoreCase)
            || raw.Contains("\"type\":\"ready\"", StringComparison.OrdinalIgnoreCase))
        {
            lock (_gate)
            {
                // WebView recreated → resend trail/overlays/theme/provider/FPL/waypoints/traffic/weather/navigation/airspaces on next apply.
                _lastTrailRevision = -1;
                _lastOverlayRevision = -1;
                _lastThemeRevision = -1;
                _lastProviderRevision = -1;
                _lastFlightPlanRevision = -1;
                _lastWaypointsRevision = -1;
                _lastTrafficRevision = -1;
                _lastWeatherRevision = -1;
                _lastNavigationRevision = -1;
                _lastAirspacesRevision = -1;
                _lastApplied = null;
            }

            SetLifecycle(MapHostLifecycleState.Ready);
            RaiseDiagnostic("MapLibre ready");
            return;
        }

        if (raw.Contains("map-error", StringComparison.OrdinalIgnoreCase)
            || raw.Contains("\"type\":\"error\"", StringComparison.OrdinalIgnoreCase))
        {
            SetLifecycle(MapHostLifecycleState.Error);
            RaiseDiagnostic($"MapLibre error: {raw}");
        }
    }

    private void SetLifecycle(MapHostLifecycleState next)
    {
        lock (_gate)
        {
            SetLifecycle_NoLock(next);
        }
    }

    private void SetLifecycle_NoLock(MapHostLifecycleState next)
    {
        if (_lifecycle == next)
        {
            return;
        }

        _lifecycle = next;
        LifecycleChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RaiseDiagnostic(string message)
    {
        lock (_gate)
        {
            _lastDiagnostic = message;
        }

        DiagnosticRaised?.Invoke(this, message);
    }

    private static bool NearlyEqual(double a, double b, double epsilon = 1e-7) =>
        Math.Abs(a - b) <= epsilon;

    private static bool NearlyEqualNullable(double? a, double? b, double epsilon = 1e-3)
    {
        if (a is null && b is null)
        {
            return true;
        }

        if (a is null || b is null)
        {
            return false;
        }

        return NearlyEqual(a.Value, b.Value, epsilon);
    }

    /// <summary>
    /// Resolves the packaged map host HTML from the executable / BaseDirectory.
    /// Prefers <c>Assets/Map/map.html</c>; also probes the WinUI referenced-project layout
    /// <c>MFDConnect.UI/Assets/Map/map.html</c> used by the Launcher output.
    /// </summary>
    public static string ResolveDefaultHostHtmlPath()
    {
        var baseDir = AppContext.BaseDirectory;
        foreach (var relative in EnumerateHostHtmlRelativeCandidates())
        {
            var candidate = Path.GetFullPath(Path.Combine(baseDir, relative));
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        // Canonical expected path (used by diagnostics when nothing was packaged).
        return Path.GetFullPath(Path.Combine(baseDir, "Assets", "Map", "map.html"));
    }

    /// <summary>Relative candidates under <see cref="AppContext.BaseDirectory"/> (order = preference).</summary>
    public static IReadOnlyList<string> EnumerateHostHtmlRelativeCandidates() =>
    (string[])[
        Path.Combine("Assets", "Map", "map.html"),
        Path.Combine("MFDConnect.UI", "Assets", "Map", "map.html"),
    ];

    /// <summary>True when at least one packaged host HTML candidate exists under BaseDirectory.</summary>
    public static bool TryResolveExistingHostHtmlPath(out string path)
    {
        path = ResolveDefaultHostHtmlPath();
        return File.Exists(path);
    }

    public static string FormatLatLon(double lat, double lon) =>
        string.Create(CultureInfo.InvariantCulture, $"{lat:F5}, {lon:F5}");
}
