using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>Built-in ownship overlay provider — descriptor only, no MapLibre.</summary>
public sealed class OwnshipMapOverlayProvider : IMapOverlayProvider
{
    public string OverlayId => MapOverlayIds.Ownship;

    public string Name => "Ownship";

    public MapOverlayKind Kind => MapOverlayKind.Ownship;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Ownship;

    public int DefaultPriority => 100;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = trail;
        var ownshipAvailable = tracking.Validity == MapPositionValidity.Valid
                               && tracking.LatitudeDegrees is not null
                               && tracking.LongitudeDegrees is not null;

        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : tracking.Freshness switch
            {
                MapPositionFreshness.Unavailable => MapOverlayStatus.Unavailable,
                MapPositionFreshness.Stale or MapPositionFreshness.LastKnown => MapOverlayStatus.Degraded,
                _ when tracking.Quality == MapPositionQuality.Degraded => MapOverlayStatus.Degraded,
                _ when ownshipAvailable => MapOverlayStatus.Available,
                _ => MapOverlayStatus.Unavailable,
            };

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: ownshipAvailable,
            Status: status,
            Revision: tracking.Sequence,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: status == MapOverlayStatus.Available
                ? "AVAILABLE"
                : tracking.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _ = nowUtc;
        _ = isEnabled;
        _ = isVisible;
        // Ownship uses the dedicated bridge `ownship` channel.
        return null;
    }
}

/// <summary>Built-in flight trail overlay provider — descriptor only, no MapLibre.</summary>
public sealed class TrailMapOverlayProvider : IMapOverlayProvider
{
    public string OverlayId => MapOverlayIds.Trail;

    public string Name => "Flight trail";

    public MapOverlayKind Kind => MapOverlayKind.Trail;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Trail;

    public int DefaultPriority => 50;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        var visible = isEnabled && isVisible && trail.IsVisible;
        var status = !isEnabled || !trail.IsVisible
            ? MapOverlayStatus.Unavailable
            : trail.IsAvailable
                ? MapOverlayStatus.Available
                : MapOverlayStatus.Unavailable;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: visible,
            IsAvailable: trail.IsAvailable,
            Status: status,
            Revision: trail.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: trail.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _ = nowUtc;
        _ = isEnabled;
        _ = isVisible;
        // Trail uses the dedicated bridge `trail` channel.
        return null;
    }
}

/// <summary>Flight plan route overlay (011.2) — descriptors / GeoJSON payloads only.</summary>
public sealed class FlightPlanMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapFlightPlanSource _source;
    private volatile MapOverlayRenderPayload? _cached;

    public FlightPlanMapOverlayProvider(IMapFlightPlanSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.FlightPlan;

    public string Name => "Flight plan";

    public MapOverlayKind Kind => MapOverlayKind.FlightPlan;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Routes;

    public int DefaultPriority => 40;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        var plan = _source.FlightPlan;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : plan.IsAvailable
                ? MapOverlayStatus.Available
                : MapOverlayStatus.Unavailable;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: plan.IsAvailable,
            Status: status,
            Revision: plan.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : plan.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _ = nowUtc;
        var plan = _source.FlightPlan;
        var visible = isEnabled && isVisible;
        var cached = _cached;
        if (cached != null && cached.Revision == plan.Revision && cached.IsVisible == visible)
            return cached;
        var features = ImmutableArray.CreateBuilder<MapOverlayGeoFeature>();

        foreach (var segment in plan.Segments)
        {
            if (segment.Points.Length == 0)
            {
                continue;
            }

            var coordinates = segment.Points
                .Select(p => ImmutableArray.Create(p.LongitudeDegrees, p.LatitudeDegrees))
                .ToImmutableArray();

            var geometryType = coordinates.Length >= 2 ? "LineString" : "Point";
            var properties = ImmutableDictionary<string, string>.Empty
                .Add("segmentId", segment.SegmentId.ToString(System.Globalization.CultureInfo.InvariantCulture));

            features.Add(new MapOverlayGeoFeature(
                FeatureId: $"fpl-seg-{segment.SegmentId}",
                GeometryType: geometryType,
                Coordinates: coordinates,
                Properties: properties));
        }

        return _cached = new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: plan.Revision,
            IsVisible: visible,
            PayloadKind: "flightplan",
            Features: features.ToImmutable());
    }
}

/// <summary>Waypoints overlay (011.2) — position + name/type when available.</summary>
public sealed class WaypointMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapFlightPlanSource _source;
    private volatile MapOverlayRenderPayload? _cached;

    public WaypointMapOverlayProvider(IMapFlightPlanSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.Waypoint;

    public string Name => "Waypoints";

    public MapOverlayKind Kind => MapOverlayKind.Waypoint;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Routes + 1;

    public int DefaultPriority => 35;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        var waypoints = _source.Waypoints;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : waypoints.IsAvailable
                ? MapOverlayStatus.Available
                : MapOverlayStatus.Unavailable;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: waypoints.IsAvailable,
            Status: status,
            Revision: waypoints.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : waypoints.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _ = nowUtc;
        var state = _source.Waypoints;
        var visible = isEnabled && isVisible;
        var cached = _cached;
        if (cached != null && cached.Revision == state.Revision && cached.IsVisible == visible)
            return cached;
        var features = state.Waypoints.Select(w =>
        {
            var properties = ImmutableDictionary.CreateBuilder<string, string>();
            if (!string.IsNullOrWhiteSpace(w.Name))
            {
                properties["name"] = w.Name;
            }

            if (!string.IsNullOrWhiteSpace(w.WaypointType))
            {
                properties["type"] = w.WaypointType;
            }

            return new MapOverlayGeoFeature(
                FeatureId: w.WaypointId,
                GeometryType: "Point",
                Coordinates: [ImmutableArray.Create(w.LongitudeDegrees, w.LatitudeDegrees)],
                Properties: properties.Count > 0 ? properties.ToImmutable() : null);
        }).ToImmutableArray();

        return _cached = new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: state.Revision,
            IsVisible: visible,
            PayloadKind: "waypoints",
            Features: features);
    }
}

/// <summary>Traffic overlay (011.3) — position · heading · altitude · speed · callsign when available.</summary>
public sealed class TrafficMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapTrafficSource _source;

    public TrafficMapOverlayProvider(IMapTrafficSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.Traffic;

    public string Name => "Traffic";

    public MapOverlayKind Kind => MapOverlayKind.Traffic;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Traffic;

    public int DefaultPriority => 45;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var traffic = _source.Traffic;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : traffic.Status;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: traffic.IsAvailable,
            Status: status,
            Revision: traffic.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : traffic.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var state = _source.Traffic;
        var visible = isEnabled && isVisible;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var features = state.Contacts.Select(c =>
        {
            var properties = ImmutableDictionary.CreateBuilder<string, string>();
            if (!string.IsNullOrWhiteSpace(c.Callsign))
            {
                properties["callsign"] = c.Callsign;
            }

            if (!string.IsNullOrWhiteSpace(c.Gamertag))
            {
                properties["gamertag"] = c.Gamertag;
            }

            if (!string.IsNullOrWhiteSpace(c.AircraftType))
            {
                properties["aircraftType"] = c.AircraftType;
            }

            if (!string.IsNullOrWhiteSpace(c.AircraftModel))
            {
                properties["aircraftModel"] = c.AircraftModel;
            }

            if (!string.IsNullOrWhiteSpace(c.Tag))
            {
                properties["tag"] = c.Tag;
            }

            if (c.HeadingTrueDegrees is { } heading)
            {
                properties["heading"] = heading.ToString("0.###", culture);
            }

            if (c.AltitudeFeet is { } altitude)
            {
                properties["altitude"] = altitude.ToString("0.###", culture);
            }

            if (c.GroundSpeedKnots is { } speed)
            {
                properties["speed"] = speed.ToString("0.###", culture);
            }

            properties["freshness"] = c.Freshness.ToString();
            properties["origin"] = c.Origin.ToString();

            return new MapOverlayGeoFeature(
                FeatureId: c.ContactId,
                GeometryType: "Point",
                Coordinates: [ImmutableArray.Create(c.LongitudeDegrees, c.LatitudeDegrees)],
                Properties: properties.ToImmutable());
        }).ToImmutableArray();

        return new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: state.Revision,
            IsVisible: visible,
            PayloadKind: "traffic",
            Features: features);
    }
}

/// <summary>Weather overlay (011.4) — GeoJSON descriptors · provider-agnostic ingest.</summary>
public sealed class WeatherMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapWeatherSource _source;

    public WeatherMapOverlayProvider(IMapWeatherSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.Weather;

    public string Name => "Weather";

    public MapOverlayKind Kind => MapOverlayKind.Weather;

    public int DefaultRenderOrder => MapOverlayRenderOrder.SurfaceZones;

    public int DefaultPriority => 20;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var weather = _source.Weather;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : weather.Status;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: weather.IsAvailable,
            Status: status,
            Revision: weather.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : weather.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var state = _source.Weather;
        var visible = isEnabled && isVisible;
        var features = state.Features.Select(f =>
        {
            var properties = ImmutableDictionary.CreateBuilder<string, string>();
            foreach (var pair in f.Properties)
            {
                properties[pair.Key] = pair.Value;
            }

            properties["layerKind"] = f.LayerKind.ToString();
            properties["freshness"] = f.Freshness.ToString();

            return new MapOverlayGeoFeature(
                FeatureId: f.FeatureId,
                GeometryType: f.GeometryType,
                Coordinates: f.Coordinates,
                Properties: properties.ToImmutable());
        }).ToImmutableArray();

        return new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: state.Revision,
            IsVisible: visible,
            PayloadKind: "weather",
            Features: features);
    }
}

/// <summary>Navigation aids overlay (011.5) — GeoJSON descriptors · ingest-only.</summary>
public sealed class NavigationMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapNavigationSource _source;

    public NavigationMapOverlayProvider(IMapNavigationSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.Navigation;

    public string Name => "Navigation";

    public MapOverlayKind Kind => MapOverlayKind.Navigation;

    public int DefaultRenderOrder => MapOverlayRenderOrder.Labels;

    public int DefaultPriority => 20;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var navigation = _source.Navigation;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : navigation.Status;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: navigation.IsAvailable,
            Status: status,
            Revision: navigation.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : navigation.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var state = _source.Navigation;
        var visible = isEnabled && isVisible;
        var features = state.Features.Select(f =>
        {
            var properties = ImmutableDictionary.CreateBuilder<string, string>();
            foreach (var pair in f.Properties)
            {
                properties[pair.Key] = pair.Value;
            }

            properties["aidKind"] = f.AidKind.ToString();
            properties["freshness"] = f.Freshness.ToString();

            return new MapOverlayGeoFeature(
                FeatureId: f.FeatureId,
                GeometryType: f.GeometryType,
                Coordinates: f.Coordinates,
                Properties: properties.ToImmutable());
        }).ToImmutableArray();

        return new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: state.Revision,
            IsVisible: visible,
            PayloadKind: "navigation",
            Features: features);
    }
}

/// <summary>Airspaces overlay (011.5) — GeoJSON descriptors · prepared without real provider.</summary>
public sealed class AirspaceMapOverlayProvider : IMapOverlayProvider
{
    private readonly IMapAirspaceSource _source;

    public AirspaceMapOverlayProvider(IMapAirspaceSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public string OverlayId => MapOverlayIds.Airspace;

    public string Name => "Airspaces";

    public MapOverlayKind Kind => MapOverlayKind.Airspace;

    public int DefaultRenderOrder => MapOverlayRenderOrder.SurfaceZones + 1;

    public int DefaultPriority => 10;

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var airspaces = _source.Airspaces;
        var status = !isEnabled
            ? MapOverlayStatus.Unavailable
            : airspaces.Status;

        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: isEnabled && isVisible,
            IsAvailable: airspaces.IsAvailable,
            Status: status,
            Revision: airspaces.Revision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: !isEnabled
                ? "DISABLED"
                : airspaces.StatusLabel,
            Priority: priority,
            IsEnabled: isEnabled);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible)
    {
        _ = tracking;
        _ = trail;
        _source.RefreshFreshness(nowUtc);
        var state = _source.Airspaces;
        var visible = isEnabled && isVisible;
        var features = state.Features.Select(f =>
        {
            var properties = ImmutableDictionary.CreateBuilder<string, string>();
            foreach (var pair in f.Properties)
            {
                properties[pair.Key] = pair.Value;
            }

            properties["airspaceKind"] = f.AirspaceKind.ToString();
            properties["freshness"] = f.Freshness.ToString();

            return new MapOverlayGeoFeature(
                FeatureId: f.FeatureId,
                GeometryType: f.GeometryType,
                Coordinates: f.Coordinates,
                Properties: properties.ToImmutable());
        }).ToImmutableArray();

        return new MapOverlayRenderPayload(
            OverlayId: OverlayId,
            Revision: state.Revision,
            IsVisible: visible,
            PayloadKind: "airspaces",
            Features: features);
    }
}

/// <summary>Future overlay stub — NOT IMPLEMENTED until later 011.x steps.</summary>
public sealed class StubMapOverlayProvider : IMapOverlayProvider
{
    public StubMapOverlayProvider(
        string overlayId,
        string name,
        MapOverlayKind kind,
        int defaultRenderOrder,
        int defaultPriority = 0)
    {
        OverlayId = overlayId;
        Name = name;
        Kind = kind;
        DefaultRenderOrder = defaultRenderOrder;
        DefaultPriority = defaultPriority;
    }

    public string OverlayId { get; }

    public string Name { get; }

    public MapOverlayKind Kind { get; }

    public int DefaultRenderOrder { get; }

    public int DefaultPriority { get; }

    public MapOverlayDescriptor Describe(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible,
        int renderOrder,
        int priority)
    {
        _ = tracking;
        _ = trail;
        return new MapOverlayDescriptor(
            OverlayId: OverlayId,
            Name: Name,
            Kind: Kind,
            RenderOrder: renderOrder,
            IsVisible: false,
            IsAvailable: false,
            Status: MapOverlayStatus.NotImplemented,
            Revision: 0,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: "NOT IMPLEMENTED",
            Priority: priority,
            IsEnabled: false);
    }

    public MapOverlayRenderPayload? BuildRenderPayload(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc,
        bool isEnabled,
        bool isVisible) => null;
}
