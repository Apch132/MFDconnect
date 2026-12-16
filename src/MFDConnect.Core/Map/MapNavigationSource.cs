using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory navigation-aids source (011.5).
/// Starts UNAVAILABLE until features are ingested — never invents navaids.
/// Supports incremental upsert, removal, STALE aging, expiration, and NOT_IMPLEMENTED honesty.
/// </summary>
public sealed partial class MapNavigationSource : IMapNavigationSource, IMapNavigationFeed
{
    private readonly object _gate = new();
    private readonly Dictionary<string, StoredFeature> _features = new(StringComparer.Ordinal);
    private readonly MapNavigationOptions _options;
    private MapNavigationState _navigation;
    private long _revision = 1;
    private string? _statusOverride;
    private bool _available;
    private bool _notImplemented;

    public MapNavigationSource(MapNavigationOptions? options = null)
    {
        _options = options ?? new MapNavigationOptions();
        _navigation = Empty(revision: 1);
    }

    public MapNavigationOptions Options => _options;

    public MapNavigationState Navigation
    {
        get
        {
            lock (_gate)
            {
                return _navigation;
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

    public void SetNavigation(
        IReadOnlyList<MapNavigationFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(features);
        var now = nowUtc ?? DateTimeOffset.UtcNow;

        lock (_gate)
        {
            _features.Clear();
            _emptyUntil=default;
            _notImplemented = false;
            _statusOverride = statusLabel;
            if (features.Count == 0)
            {
                if (!_available && _navigation.Features.Length == 0 && !_notImplemented)
                {
                    return;
                }

                _available = false;
                _revision++;
                _navigation = Empty(_revision);
            }
            else
            {
                foreach (var feature in features)
                {
                    Store(feature, now);
                }

                _available = true;
                _revision++;
                _navigation = BuildState(_revision, now);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpsertFeatures(
        IReadOnlyList<MapNavigationFeature> features,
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
            _emptyUntil=default;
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
            _navigation = BuildState(_revision, now);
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
                _navigation = Empty(_revision);
            }
            else
            {
                _navigation = BuildState(_revision, nowUtc ?? DateTimeOffset.UtcNow);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshFreshness(DateTimeOffset nowUtc)
    {
        lock (_gate)
        {
            if (_emptyUntil!=default)
            {
                if (nowUtc>=_emptyUntil)
                {
                    _emptyUntil=default; _available=false; _statusOverride=null;
                    _navigation=Empty(++_revision);
                }
                return;
            }
            if (_notImplemented || (!_available && _features.Count == 0))
            {
                return;
            }

            var beforeIds = string.Join('\0', _features.Keys.OrderBy(k => k, StringComparer.Ordinal));
            var beforeFresh = string.Join(
                '\0',
                _navigation.Features
                    .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
                    .Select(c => $"{c.FeatureId}:{c.Freshness}"));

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
                    _navigation = BuildState(_revision, nowUtc);
                }

                return;
            }

            _revision++;
            if (_features.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _navigation = Empty(_revision);
            }
            else
            {
                _navigation = BuildState(_revision, nowUtc);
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
                && _navigation.Status == MapOverlayStatus.Unavailable)
            {
                return;
            }

            _features.Clear();
            _emptyUntil=default;
            _available = false;
            _notImplemented = false;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _navigation = Empty(_revision, _statusOverride);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MarkNotImplemented(string? statusLabel = null)
    {
        lock (_gate)
        {
            if (_notImplemented
                && _features.Count == 0
                && _navigation.Status == MapOverlayStatus.NotImplemented)
            {
                return;
            }

            _features.Clear();
            _emptyUntil=default;
            _available = false;
            _notImplemented = true;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _navigation = new MapNavigationState(
                Features: ImmutableArray<MapNavigationFeatureState>.Empty,
                IsAvailable: false,
                StatusLabel: string.IsNullOrWhiteSpace(_statusOverride)
                    ? "NAVIGATION NOT_IMPLEMENTED"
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
            _emptyUntil=default;
            _available = false;
            _notImplemented = false;
            _statusOverride = null;
            _revision++;
            _navigation = Empty(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Store(MapNavigationFeature feature, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.FeatureId);
        ArgumentException.ThrowIfNullOrWhiteSpace(feature.GeometryType);
        if (feature.Coordinates.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Navigation feature requires coordinates.", nameof(feature));
        }

        var observed = feature.ObservedAtUtc ?? now;
        var properties = feature.Properties ?? ImmutableDictionary<string, string>.Empty;
        _features[feature.FeatureId] = new StoredFeature(
            feature.FeatureId,
            feature.AidKind,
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

    private MapNavigationState BuildState(long revision, DateTimeOffset nowUtc)
    {
        ExpireLocked(nowUtc);
        if (!_available || _features.Count == 0)
        {
            return Empty(revision, _statusOverride);
        }

        var features = _features.Values
            .OrderBy(c => c.FeatureId, StringComparer.Ordinal)
            .Select(c => new MapNavigationFeatureState(
                c.FeatureId,
                c.AidKind,
                c.GeometryType,
                c.Coordinates,
                c.Properties,
                Classify(c.ObservedAtUtc, nowUtc),
                c.ObservedAtUtc))
            .ToImmutableArray();

        var allStale = features.All(c => c.Freshness == MapNavigationFeatureFreshness.Stale);
        var anyStale = features.Any(c => c.Freshness == MapNavigationFeatureFreshness.Stale);
        var status = allStale || anyStale || _statusOverride=="NAVAID PARTIAL"
            ? MapOverlayStatus.Degraded
            : MapOverlayStatus.Available;

        string label;
        if (!string.IsNullOrWhiteSpace(_statusOverride))
        {
            label = _statusOverride;
        }
        else if (allStale)
        {
            label = "NAVIGATION STALE";
        }
        else if (anyStale)
        {
            label = "NAVIGATION DEGRADED";
        }
        else
        {
            label = $"NAVIGATION {features.Length}";
        }

        return new MapNavigationState(
            Features: features,
            IsAvailable: true,
            StatusLabel: label,
            Revision: revision,
            Status: status);
    }

    private MapNavigationFeatureFreshness Classify(DateTimeOffset observedAtUtc, DateTimeOffset nowUtc)
    {
        var age = nowUtc - observedAtUtc;
        return age >= _options.SoftStaleAfter
            ? MapNavigationFeatureFreshness.Stale
            : MapNavigationFeatureFreshness.Current;
    }

    private static MapNavigationState Empty(long revision, string? statusLabel = null) =>
        new(
            Features: ImmutableArray<MapNavigationFeatureState>.Empty,
            IsAvailable: false,
            StatusLabel: string.IsNullOrWhiteSpace(statusLabel) ? "NAVIGATION UNAVAILABLE" : statusLabel,
            Revision: revision,
            Status: MapOverlayStatus.Unavailable);

    private sealed record StoredFeature(
        string FeatureId,
        MapNavigationAidKind AidKind,
        string GeometryType,
        ImmutableArray<ImmutableArray<double>> Coordinates,
        ImmutableDictionary<string, string> Properties,
        DateTimeOffset ObservedAtUtc);
}
