using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory airspace source (011.5).
/// Starts NOT_IMPLEMENTED (no real provider) — never invents airspaces.
/// Supports ingest when data is pushed, STALE aging, expiration, and honesty states.
/// </summary>
public sealed class MapAirspaceSource : IMapAirspaceSource
{
    private readonly object _gate = new();
    private readonly Dictionary<string, StoredFeature> _features = new(StringComparer.Ordinal);
    private readonly MapAirspaceOptions _options;
    private MapAirspaceState _airspaces;
    private long _revision = 1;
    private string? _statusOverride;
    private bool _available;
    private bool _notImplemented = true;

    public MapAirspaceSource(MapAirspaceOptions? options = null)
    {
        _options = options ?? new MapAirspaceOptions();
        _airspaces = NotImplemented(revision: 1);
    }

    public MapAirspaceOptions Options => _options;

    public MapAirspaceState Airspaces
    {
        get
        {
            lock (_gate)
            {
                return _airspaces;
            }
        }
    }

    public long Revision
    {
        get
        {
            lock (_gate)
            {
                return _revision;
            }
        }
    }

    public event EventHandler? Changed;

    public void SetAirspaces(
        IReadOnlyList<MapAirspaceFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(features);
        var now = nowUtc ?? DateTimeOffset.UtcNow;

        lock (_gate)
        {
            _features.Clear();
            _notImplemented = false;
            _statusOverride = statusLabel;
            if (features.Count == 0)
            {
                if (!_available && _airspaces.Features.Length == 0 && !_notImplemented
                    && _airspaces.Status == MapOverlayStatus.Unavailable)
                {
                    return;
                }

                _available = false;
                _revision++;
                _airspaces = Empty(_revision);
            }
            else
            {
                foreach (var feature in features)
                {
                    Store(feature, now);
                }

                _available = true;
                _revision++;
                _airspaces = BuildState(_revision, now);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpsertFeatures(
        IReadOnlyList<MapAirspaceFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(features);
        if (features.Count == 0)
        {
            return;
        }

        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            _notImplemented = false;
            foreach (var feature in features)
            {
                Store(feature, now);
            }

            _available = true;
            if (!string.IsNullOrWhiteSpace(statusLabel))
            {
                _statusOverride = statusLabel;
            }

            _revision++;
            _airspaces = BuildState(_revision, now);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RemoveFeature(string featureId, DateTimeOffset? nowUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(featureId);

        lock (_gate)
        {
            if (!_features.Remove(featureId))
            {
                return;
            }

            _revision++;
            if (_features.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _airspaces = Empty(_revision);
            }
            else
            {
                _airspaces = BuildState(_revision, nowUtc ?? DateTimeOffset.UtcNow);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshFreshness(DateTimeOffset nowUtc)
    {
        lock (_gate)
        {
            if (_notImplemented || (!_available && _features.Count == 0))
            {
                return;
            }

            var beforeIds = string.Join('\0', _features.Keys.OrderBy(k => k, StringComparer.Ordinal));
            var beforeFresh = string.Join(
                '\0',
                _features.Values
                    .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
                    .Select(c => $"{c.FeatureId}:{Classify(c.ObservedAtUtc, nowUtc)}"));

            ExpireLocked(nowUtc);

            var afterIds = string.Join('\0', _features.Keys.OrderBy(k => k, StringComparer.Ordinal));
            var afterFresh = string.Join(
                '\0',
                _features.Values
                    .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
                    .Select(c => $"{c.FeatureId}:{Classify(c.ObservedAtUtc, nowUtc)}"));

            if (beforeIds == afterIds && beforeFresh == afterFresh)
            {
                if (_available && _features.Count > 0)
                {
                    _airspaces = BuildState(_revision, nowUtc);
                }

                return;
            }

            _revision++;
            if (_features.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _airspaces = Empty(_revision);
            }
            else
            {
                _airspaces = BuildState(_revision, nowUtc);
            }
        }
    }

    public void MarkUnavailable(string? statusLabel = null)
    {
        lock (_gate)
        {
            if (!_available
                && _features.Count == 0
                && !_notImplemented
                && _airspaces.Status == MapOverlayStatus.Unavailable)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = false;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _airspaces = Empty(_revision, _statusOverride);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MarkNotImplemented(string? statusLabel = null)
    {
        lock (_gate)
        {
            if (_notImplemented
                && _features.Count == 0
                && _airspaces.Status == MapOverlayStatus.NotImplemented)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = true;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _airspaces = NotImplemented(_revision, _statusOverride);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (!_available && _features.Count == 0 && _notImplemented
                && _airspaces.Status == MapOverlayStatus.NotImplemented)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = true;
            _statusOverride = null;
            _revision++;
            _airspaces = NotImplemented(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Store(MapAirspaceFeature feature, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.FeatureId);
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.GeometryType);
        if (feature.Coordinates.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Airspace feature requires coordinates.", nameof(feature));
        }

        var observed = feature.ObservedAtUtc ?? now;
        var properties = feature.Properties ?? ImmutableDictionary<string, string>.Empty;
        _features[feature.FeatureId] = new StoredFeature(
            feature.FeatureId,
            feature.AirspaceKind,
            feature.GeometryType.Trim(),
            feature.Coordinates,
            properties,
            observed);
    }

    private void ExpireLocked(DateTimeOffset nowUtc)
    {
        var expired = _features.Values
            .Where(c => nowUtc - c.ObservedAtUtc >= _options.ExpireAfter)
            .Select(c => c.FeatureId)
            .ToArray();

        foreach (var id in expired)
        {
            _features.Remove(id);
        }
    }

    private MapAirspaceState BuildState(long revision, DateTimeOffset nowUtc)
    {
        ExpireLocked(nowUtc);
        if (!_available || _features.Count == 0)
        {
            return Empty(revision, _statusOverride);
        }

        var features = _features.Values
            .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
            .Select(c => new MapAirspaceFeatureState(
                c.FeatureId,
                c.AirspaceKind,
                c.GeometryType,
                c.Coordinates,
                c.Properties,
                Classify(c.ObservedAtUtc, nowUtc),
                c.ObservedAtUtc))
            .ToImmutableArray();

        var allStale = features.All(c => c.Freshness == MapAirspaceFeatureFreshness.Stale);
        var anyStale = features.Any(c => c.Freshness == MapAirspaceFeatureFreshness.Stale);
        var status = allStale || anyStale
            ? MapOverlayStatus.Degraded
            : MapOverlayStatus.Available;

        string label;
        if (!string.IsNullOrWhiteSpace(_statusOverride))
        {
            label = _statusOverride;
        }
        else if (allStale)
        {
            label = "AIRSPACE STALE";
        }
        else if (anyStale)
        {
            label = "AIRSPACE DEGRADED";
        }
        else
        {
            label = $"AIRSPACE {features.Length}";
        }

        return new MapAirspaceState(
            Features: features,
            IsAvailable: true,
            StatusLabel: label,
            Revision: revision,
            Status: status);
    }

    private MapAirspaceFeatureFreshness Classify(DateTimeOffset observedAtUtc, DateTimeOffset nowUtc)
    {
        var age = nowUtc - observedAtUtc;
        return age >= _options.SoftStaleAfter
            ? MapAirspaceFeatureFreshness.Stale
            : MapAirspaceFeatureFreshness.Current;
    }

    private static MapAirspaceState Empty(long revision, string? statusLabel = null) =>
        new(
            Features: ImmutableArray<MapAirspaceFeatureState>.Empty,
            IsAvailable: false,
            StatusLabel: string.IsNullOrWhiteSpace(statusLabel) ? "AIRSPACE UNAVAILABLE" : statusLabel,
            Revision: revision,
            Status: MapOverlayStatus.Unavailable);

    private static MapAirspaceState NotImplemented(long revision, string? statusLabel = null) =>
        new(
            Features: ImmutableArray<MapAirspaceFeatureState>.Empty,
            IsAvailable: false,
            StatusLabel: string.IsNullOrWhiteSpace(statusLabel) ? "AIRSPACE NOT_IMPLEMENTED" : statusLabel,
            Revision: revision,
            Status: MapOverlayStatus.NotImplemented);

    private sealed record StoredFeature(
        string FeatureId,
        MapAirspaceKind AirspaceKind,
        string GeometryType,
        ImmutableArray<ImmutableArray<double>> Coordinates,
        ImmutableDictionary<string, string> Properties,
        DateTimeOffset ObservedAtUtc);
}
