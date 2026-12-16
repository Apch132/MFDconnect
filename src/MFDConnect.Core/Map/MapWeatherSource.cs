using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory weather source (011.4).
/// Starts UNAVAILABLE until features are ingested — never invents weather.
/// Supports incremental upsert, removal, STALE aging, expiration, and NOT_IMPLEMENTED honesty.
/// </summary>
public sealed class MapWeatherSource : IMapWeatherSource
{
    private readonly object _gate = new();
    private readonly Dictionary<string, StoredFeature> _features = new(StringComparer.Ordinal);
    private readonly MapWeatherOptions _options;
    private MapWeatherState _weather;
    private long _revision = 1;
    private string? _statusOverride;
    private bool _available;
    private bool _notImplemented;

    public MapWeatherSource(MapWeatherOptions? options = null)
    {
        _options = options ?? new MapWeatherOptions();
        _weather = Empty(revision: 1);
    }

    public MapWeatherOptions Options => _options;

    public MapWeatherState Weather
    {
        get
        {
            lock (_gate)
            {
                return _weather;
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

    public void SetWeather(
        IReadOnlyList<MapWeatherFeature> features,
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
                if (!_available && _weather.Features.Length == 0 && !_notImplemented)
                {
                    return;
                }

                _available = false;
                _revision++;
                _weather = Empty(_revision);
            }
            else
            {
                foreach (var feature in features)
                {
                    Store(feature, now);
                }

                _available = true;
                _revision++;
                _weather = BuildState(_revision, now);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpsertFeatures(
        IReadOnlyList<MapWeatherFeature> features,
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
            _weather = BuildState(_revision, now);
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
                _weather = Empty(_revision);
            }
            else
            {
                _weather = BuildState(_revision, nowUtc ?? DateTimeOffset.UtcNow);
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
                    _weather = BuildState(_revision, nowUtc);
                }

                return;
            }

            _revision++;
            if (_features.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _weather = Empty(_revision);
            }
            else
            {
                _weather = BuildState(_revision, nowUtc);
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
                && _weather.Status == MapOverlayStatus.Unavailable)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = false;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _weather = Empty(_revision, _statusOverride);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MarkNotImplemented(string? statusLabel = null)
    {
        lock (_gate)
        {
            if (_notImplemented
                && _features.Count == 0
                && _weather.Status == MapOverlayStatus.NotImplemented)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = true;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _weather = new MapWeatherState(
                Features: ImmutableArray<MapWeatherFeatureState>.Empty,
                IsAvailable: false,
                StatusLabel: string.IsNullOrWhiteSpace(_statusOverride)
                    ? "WEATHER NOT_IMPLEMENTED"
                    : _statusOverride,
                Revision: _revision,
                Status: MapOverlayStatus.NotImplemented);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (!_available && _features.Count == 0 && !_notImplemented)
            {
                return;
            }

            _features.Clear();
            _available = false;
            _notImplemented = false;
            _statusOverride = null;
            _revision++;
            _weather = Empty(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Store(MapWeatherFeature feature, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.FeatureId);
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.GeometryType);
        if (feature.Coordinates.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Weather feature requires coordinates.", nameof(feature));
        }

        var observed = feature.ObservedAtUtc ?? now;
        var properties = feature.Properties ?? ImmutableDictionary<string, string>.Empty;
        _features[feature.FeatureId] = new StoredFeature(
            feature.FeatureId,
            feature.LayerKind,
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

    private MapWeatherState BuildState(long revision, DateTimeOffset nowUtc)
    {
        ExpireLocked(nowUtc);
        if (!_available || _features.Count == 0)
        {
            return Empty(revision, _statusOverride);
        }

        var features = _features.Values
            .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
            .Select(c => new MapWeatherFeatureState(
                c.FeatureId,
                c.LayerKind,
                c.GeometryType,
                c.Coordinates,
                c.Properties,
                Classify(c.ObservedAtUtc, nowUtc),
                c.ObservedAtUtc))
            .ToImmutableArray();

        var allStale = features.All(c => c.Freshness == MapWeatherFeatureFreshness.Stale);
        var anyStale = features.Any(c => c.Freshness == MapWeatherFeatureFreshness.Stale);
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
            label = "WEATHER STALE";
        }
        else if (anyStale)
        {
            label = "WEATHER DEGRADED";
        }
        else
        {
            label = $"WEATHER {features.Length}";
        }

        return new MapWeatherState(
            Features: features,
            IsAvailable: true,
            StatusLabel: label,
            Revision: revision,
            Status: status);
    }

    private MapWeatherFeatureFreshness Classify(DateTimeOffset observedAtUtc, DateTimeOffset nowUtc)
    {
        var age = nowUtc - observedAtUtc;
        return age >= _options.SoftStaleAfter
            ? MapWeatherFeatureFreshness.Stale
            : MapWeatherFeatureFreshness.Current;
    }

    private static MapWeatherState Empty(long revision, string? statusLabel = null) =>
        new(
            Features: ImmutableArray<MapWeatherFeatureState>.Empty,
            IsAvailable: false,
            StatusLabel: string.IsNullOrWhiteSpace(statusLabel) ? "WEATHER UNAVAILABLE" : statusLabel,
            Revision: revision,
            Status: MapOverlayStatus.Unavailable);

    private sealed record StoredFeature(
        string FeatureId,
        MapWeatherLayerKind LayerKind,
        string GeometryType,
        ImmutableArray<ImmutableArray<double>> Coordinates,
        ImmutableDictionary<string, string> Properties,
        DateTimeOffset ObservedAtUtc);
}
