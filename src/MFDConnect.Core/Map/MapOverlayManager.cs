using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// Central overlay manager (011.1): register · enable · visibility · order · priority · revision · compose.
/// Overlays produce descriptors / render data only — never MapLibre.
/// Also implements <see cref="IMapOverlayComposer"/> for 011.0 compatibility.
/// </summary>
public sealed class MapOverlayManager : IMapOverlayManager, IMapOverlayComposer
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private long _controlRevision = 1;

    public MapOverlayManager(IEnumerable<IMapOverlayProvider>? providers = null)
    {
        foreach (var provider in providers ?? CreateDefaultProviders())
        {
            Register(provider);
        }
    }

    public IReadOnlyList<MapOverlayRegistration> Registrations
    {
        get
        {
            lock (_gate)
            {
                return _entries.Values
                    .Select(e => ToRegistration(e, DateTimeOffset.UtcNow))
                    .OrderBy(r => r.RenderOrder)
                    .ThenByDescending(r => r.Priority)
                    .ThenBy(r => r.OverlayId, StringComparer.Ordinal)
                    .ToImmutableArray();
            }
        }
    }

    public long Revision
    {
        get
        {
            lock (_gate)
            {
                return _controlRevision;
            }
        }
    }

    public event EventHandler? Changed;

    public void Register(IMapOverlayProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider.OverlayId);

        lock (_gate)
        {
            if (_entries.ContainsKey(provider.OverlayId))
            {
                throw new InvalidOperationException($"Overlay '{provider.OverlayId}' is already registered.");
            }

            var isStub = provider is StubMapOverlayProvider;
            _entries[provider.OverlayId] = new Entry(
                Provider: provider,
                RenderOrder: provider.DefaultRenderOrder,
                Priority: provider.DefaultPriority,
                IsEnabled: !isStub,
                IsVisible: provider.OverlayId is MapOverlayIds.Ownship
                    or MapOverlayIds.Trail
                    or MapOverlayIds.FlightPlan
                    or MapOverlayIds.Waypoint
                    or MapOverlayIds.Traffic
                    or MapOverlayIds.Weather
                    or MapOverlayIds.Navigation
                    or MapOverlayIds.Airspace,
                LocalRevision: 1);
            _controlRevision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TrySetEnabled(string overlayId, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayId);

        lock (_gate)
        {
            if (!_entries.TryGetValue(overlayId, out var entry))
            {
                return false;
            }

            if (entry.Provider is StubMapOverlayProvider && enabled)
            {
                return false;
            }

            if (entry.IsEnabled == enabled)
            {
                return true;
            }

            _entries[overlayId] = entry with
            {
                IsEnabled = enabled,
                LocalRevision = entry.LocalRevision + 1,
            };
            _controlRevision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TrySetVisible(string overlayId, bool visible)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayId);

        lock (_gate)
        {
            if (!_entries.TryGetValue(overlayId, out var entry))
            {
                return false;
            }

            if (entry.Provider is StubMapOverlayProvider)
            {
                return false;
            }

            if (entry.IsVisible == visible)
            {
                return true;
            }

            _entries[overlayId] = entry with
            {
                IsVisible = visible,
                LocalRevision = entry.LocalRevision + 1,
            };
            _controlRevision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TrySetRenderOrder(string overlayId, int renderOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayId);

        lock (_gate)
        {
            if (!_entries.TryGetValue(overlayId, out var entry))
            {
                return false;
            }

            if (entry.RenderOrder == renderOrder)
            {
                return true;
            }

            _entries[overlayId] = entry with
            {
                RenderOrder = renderOrder,
                LocalRevision = entry.LocalRevision + 1,
            };
            _controlRevision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TrySetPriority(string overlayId, int priority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayId);

        lock (_gate)
        {
            if (!_entries.TryGetValue(overlayId, out var entry))
            {
                return false;
            }

            if (entry.Priority == priority)
            {
                return true;
            }

            _entries[overlayId] = entry with
            {
                Priority = priority,
                LocalRevision = entry.LocalRevision + 1,
            };
            _controlRevision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TryGetRegistration(string overlayId, out MapOverlayRegistration registration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayId);
        lock (_gate)
        {
            if (!_entries.TryGetValue(overlayId, out var entry))
            {
                registration = null!;
                return false;
            }

            registration = ToRegistration(entry, DateTimeOffset.UtcNow);
            return true;
        }
    }

    public MapOverlayComposition Compose(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(trail);

        Entry[] snapshot;
        long controlRevision;
        lock (_gate)
        {
            snapshot = _entries.Values.ToArray();
            controlRevision = _controlRevision;
        }

        var builder = ImmutableArray.CreateBuilder<MapOverlayDescriptor>(snapshot.Length);
        long hash = controlRevision;
        foreach (var entry in snapshot)
        {
            var descriptor = entry.Provider.Describe(
                tracking,
                trail,
                nowUtc,
                entry.IsEnabled,
                entry.IsVisible,
                entry.RenderOrder,
                entry.Priority);
            builder.Add(descriptor);
            hash = unchecked(hash * 397) ^ descriptor.Revision ^ entry.LocalRevision ^ descriptor.RenderOrder ^ descriptor.Priority;
        }

        var sorted = builder
            .OrderBy(o => o.RenderOrder)
            .ThenByDescending(o => o.Priority)
            .ThenBy(o => o.OverlayId, StringComparer.Ordinal)
            .ToImmutableArray();

        return new MapOverlayComposition(sorted, hash);
    }

    public MapOverlayRenderBatch ComposeRenderBatch(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(trail);

        Entry[] snapshot;
        long controlRevision;
        lock (_gate)
        {
            snapshot = _entries.Values.ToArray();
            controlRevision = _controlRevision;
        }

        var payloads = ImmutableArray.CreateBuilder<MapOverlayRenderPayload>();
        long hash = controlRevision;
        foreach (var entry in snapshot.OrderBy(e => e.RenderOrder)
                     .ThenByDescending(e => e.Priority)
                     .ThenBy(e => e.Provider.OverlayId, StringComparer.Ordinal))
        {
            var payload = entry.Provider.BuildRenderPayload(
                tracking,
                trail,
                nowUtc,
                entry.IsEnabled,
                entry.IsVisible);
            if (payload is null)
            {
                continue;
            }

            payloads.Add(payload);
            hash = unchecked(hash * 397) ^ payload.Revision;
        }

        return new MapOverlayRenderBatch(payloads.ToImmutable(), hash);
    }

    MapOverlayComposition IMapOverlayComposer.Compose(
        MapTrackingState tracking,
        FlightTrailState trail,
        DateTimeOffset nowUtc) =>
        Compose(tracking, trail, nowUtc);

    public static IReadOnlyList<IMapOverlayProvider> CreateDefaultProviders(
        IMapFlightPlanSource? flightPlanSource = null,
        IMapTrafficSource? trafficSource = null,
        IMapWeatherSource? weatherSource = null,
        IMapNavigationSource? navigationSource = null,
        IMapAirspaceSource? airspaceSource = null)
    {
        var source = flightPlanSource ?? new MapFlightPlanSource();
        var traffic = trafficSource ?? new MapTrafficSource();
        var weather = weatherSource ?? new MapWeatherSource();
        var navigation = navigationSource ?? new MapNavigationSource();
        var airspace = airspaceSource ?? new MapAirspaceSource();
        return
        [
            new OwnshipMapOverlayProvider(),
            new TrailMapOverlayProvider(),
            new FlightPlanMapOverlayProvider(source),
            new WaypointMapOverlayProvider(source),
            new TrafficMapOverlayProvider(traffic),
            new WeatherMapOverlayProvider(weather),
            new AirspaceMapOverlayProvider(airspace),
            new NavigationMapOverlayProvider(navigation),
            new StubMapOverlayProvider(MapOverlayIds.Airport, "Airports", MapOverlayKind.Airport, MapOverlayRenderOrder.Labels + 1),
            new StubMapOverlayProvider(MapOverlayIds.Hsi, "HSI", MapOverlayKind.Hsi, MapOverlayRenderOrder.Labels + 2),
            new StubMapOverlayProvider(MapOverlayIds.FuelRange, "Fuel range", MapOverlayKind.FuelRange, MapOverlayRenderOrder.Labels + 3),
            new StubMapOverlayProvider(MapOverlayIds.User, "User layer", MapOverlayKind.UserLayer, MapOverlayRenderOrder.Labels + 4),
        ];
    }

    /// <summary>
    /// Control-plane registration only (implemented vs stub). Live honesty comes from Compose descriptors.
    /// </summary>
    private static MapOverlayRegistration ToRegistration(Entry entry, DateTimeOffset nowUtc) =>
        new(
            OverlayId: entry.Provider.OverlayId,
            Name: entry.Provider.Name,
            Kind: entry.Provider.Kind,
            RenderOrder: entry.RenderOrder,
            Priority: entry.Priority,
            IsEnabled: entry.IsEnabled,
            IsVisible: entry.IsVisible,
            IsAvailable: entry.Provider is not StubMapOverlayProvider,
            Status: entry.Provider is StubMapOverlayProvider
                ? MapOverlayStatus.NotImplemented
                : MapOverlayStatus.Available,
            Revision: entry.LocalRevision,
            UpdatedAtUtc: nowUtc,
            CapabilityLabel: entry.Provider is StubMapOverlayProvider ? "NOT IMPLEMENTED" : "AVAILABLE");

    private sealed record Entry(
        IMapOverlayProvider Provider,
        int RenderOrder,
        int Priority,
        bool IsEnabled,
        bool IsVisible,
        long LocalRevision);
}
