using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory traffic source (011.3).
/// Starts UNAVAILABLE until contacts are ingested — never invents targets.
/// Supports incremental upsert, removal, STALE aging, and expiration.
/// </summary>
public sealed partial class MapTrafficSource : IMapTrafficSource, IMapTrafficFeed
{
    private readonly object _gate = new();
    private readonly Dictionary<string, StoredContact> _contacts = new(StringComparer.Ordinal);
    private readonly MapTrafficOptions _options;
    private MapTrafficState _traffic;
    private long _revision = 1;
    private string? _statusOverride;
    private bool _available;

    public MapTrafficSource(MapTrafficOptions? options = null)
    {
        _options = options ?? new MapTrafficOptions();
        _traffic = Empty(revision: 1);
    }

    public MapTrafficOptions Options => _options;

    public MapTrafficState Traffic
    {
        get
        {
            lock (_gate)
            {
                return _traffic;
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

    public void SetTraffic(
        IReadOnlyList<MapTrafficContact> contacts,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        var now = nowUtc ?? DateTimeOffset.UtcNow;

        lock (_gate)
        {
            _contacts.Clear();
            _statusOverride = statusLabel;
            if (contacts.Count == 0)
            {
                if (!_available && _traffic.Contacts.Length == 0)
                {
                    return;
                }

                _available = false;
                _revision++;
                _traffic = Empty(_revision);
            }
            else
            {
                foreach (var contact in contacts)
                {
                    Store(contact, now);
                }

                _available = true;
                _revision++;
                _traffic = BuildState(_revision, now);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UpsertContacts(
        IReadOnlyList<MapTrafficContact> contacts,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        if (contacts.Count == 0)
        {
            return;
        }

        var now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_gate)
        {
            foreach (var contact in contacts)
            {
                Store(contact, now);
            }

            _available = true;
            if (!string.IsNullOrWhiteSpace(statusLabel))
            {
                _statusOverride = statusLabel;
            }

            _revision++;
            _traffic = BuildState(_revision, now);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RemoveContact(string contactId, DateTimeOffset? nowUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contactId);

        lock (_gate)
        {
            if (!_contacts.Remove(contactId))
            {
                return;
            }

            _revision++;
            if (_contacts.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _traffic = Empty(_revision);
            }
            else
            {
                _traffic = BuildState(_revision, nowUtc ?? DateTimeOffset.UtcNow);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RefreshFreshness(DateTimeOffset nowUtc)
    {
        lock (_gate)
        {
            if (!_available && _contacts.Count == 0)
            {
                return;
            }

            // Compare against the last published projection, not two samples at the same instant.
            ExpireLocked(nowUtc);
            if (_contacts.Count == _traffic.Contacts.Length &&
                (_contacts.Count != 0 || nowUtc < _emptyUntil) &&
                !_traffic.Contacts.Any(c => c.Freshness != Classify(c.ObservedAtUtc,nowUtc)))
                return;

            _revision++;
            if (_contacts.Count == 0)
            {
                _available = false;
                _statusOverride = null;
                _traffic = Empty(_revision);
            }
            else
            {
                _traffic = BuildState(_revision, nowUtc);
            }
        }
    }

    public void MarkUnavailable(string? statusLabel = null)
    {
        lock (_gate)
        {
            if (!_available && _contacts.Count == 0 && _traffic.Status == MapOverlayStatus.Unavailable)
            {
                return;
            }

            _contacts.Clear();
            _available = false;
            _statusOverride = string.IsNullOrWhiteSpace(statusLabel) ? null : statusLabel;
            _revision++;
            _traffic = Empty(_revision, _statusOverride);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (!_available && _contacts.Count == 0)
            {
                return;
            }

            _contacts.Clear();
            _available = false;
            _statusOverride = null;
            _revision++;
            _traffic = Empty(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Store(MapTrafficContact contact, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contact.ContactId);
        var observed = contact.ObservedAtUtc ?? now;
        _contacts[contact.ContactId] = new StoredContact(
            contact.ContactId,
            contact.LatitudeDegrees,
            contact.LongitudeDegrees,
            contact.HeadingTrueDegrees,
            contact.AltitudeFeet,
            contact.GroundSpeedKnots,
            string.IsNullOrWhiteSpace(contact.Callsign) ? null : contact.Callsign.Trim(),
            string.IsNullOrWhiteSpace(contact.Gamertag) ? null : contact.Gamertag.Trim(),
            string.IsNullOrWhiteSpace(contact.AircraftType) ? null : contact.AircraftType.Trim(),
            string.IsNullOrWhiteSpace(contact.AircraftModel) ? null : contact.AircraftModel.Trim(),
            string.IsNullOrWhiteSpace(contact.Tag) ? null : contact.Tag.Trim(),
            observed, contact.Origin);
    }

    private void ExpireLocked(DateTimeOffset nowUtc)
    {
        var expired = _contacts.Values
            .Where(c => nowUtc - c.ObservedAtUtc >= _options.ExpireAfter)
            .Select(c => c.ContactId)
            .ToArray();

        foreach (var id in expired)
        {
            _contacts.Remove(id);
        }
    }

    private MapTrafficState BuildState(long revision, DateTimeOffset nowUtc)
    {
        ExpireLocked(nowUtc);
        if (!_available || _contacts.Count == 0)
        {
            return Empty(revision, _statusOverride);
        }

        var contacts = _contacts.Values
            .OrderBy(c => c.ContactId, StringComparer.Ordinal)
            .Select(c => new MapTrafficContactState(
                c.ContactId,
                c.LatitudeDegrees,
                c.LongitudeDegrees,
                c.HeadingTrueDegrees,
                c.AltitudeFeet,
                c.GroundSpeedKnots,
                c.Callsign,
                Classify(c.ObservedAtUtc, nowUtc),
                c.ObservedAtUtc,
                c.Gamertag,
                c.AircraftType,
                c.AircraftModel,
                c.Tag, c.Origin))
            .ToImmutableArray();

        var allStale = contacts.All(c => c.Freshness == MapTrafficContactFreshness.Stale);
        var anyStale = contacts.Any(c => c.Freshness == MapTrafficContactFreshness.Stale);
        var status = _statusOverride=="TFC DEGRADED" || allStale || anyStale
            ? MapOverlayStatus.Degraded
            : MapOverlayStatus.Available;

        string label;
        if (!string.IsNullOrWhiteSpace(_statusOverride))
        {
            label = _statusOverride;
        }
        else if (allStale)
        {
            label = "TRAFFIC STALE";
        }
        else if (anyStale)
        {
            label = "TRAFFIC DEGRADED";
        }
        else
        {
            label = $"TRAFFIC {contacts.Length}";
        }

        return new MapTrafficState(
            Contacts: contacts,
            IsAvailable: true,
            StatusLabel: label,
            Revision: revision,
            Status: status);
    }

    private MapTrafficContactFreshness Classify(DateTimeOffset observedAtUtc, DateTimeOffset nowUtc)
    {
        var age = nowUtc - observedAtUtc;
        return age >= _options.SoftStaleAfter
            ? MapTrafficContactFreshness.Stale
            : MapTrafficContactFreshness.Current;
    }

    private static MapTrafficState Empty(long revision, string? statusLabel = null) =>
        new(
            Contacts: ImmutableArray<MapTrafficContactState>.Empty,
            IsAvailable: false,
            StatusLabel: string.IsNullOrWhiteSpace(statusLabel) ? "TRAFFIC UNAVAILABLE" : statusLabel,
            Revision: revision,
            Status: MapOverlayStatus.Unavailable);

    private sealed record StoredContact(
        string ContactId,
        double LatitudeDegrees,
        double LongitudeDegrees,
        double? HeadingTrueDegrees,
        double? AltitudeFeet,
        double? GroundSpeedKnots,
        string? Callsign,
        string? Gamertag,
        string? AircraftType,
        string? AircraftModel,
        string? Tag,
        DateTimeOffset ObservedAtUtc, TrafficOrigin Origin);
}
