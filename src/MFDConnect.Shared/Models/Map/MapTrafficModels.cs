using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>Per-contact freshness for traffic overlay (011.3).</summary>
public enum MapTrafficContactFreshness
{
    Current = 0,
    Stale = 1,
}

public enum TrafficOrigin { Unknown, Ai, Injected, Multiplayer }

/// <summary>Ingest contact — never invent coordinates; optional fields only when known.</summary>
public sealed record MapTrafficContact(
    string ContactId,
    double LatitudeDegrees,
    double LongitudeDegrees,
    double? HeadingTrueDegrees = null,
    double? AltitudeFeet = null,
    double? GroundSpeedKnots = null,
    string? Callsign = null,
    string? Gamertag = null,
    string? AircraftType = null,
    string? AircraftModel = null,
    string? Tag = null,
    DateTimeOffset? ObservedAtUtc = null,
    TrafficOrigin Origin = TrafficOrigin.Unknown);

/// <summary>Resolved traffic contact with freshness (011.3 / 016.6.1A cartouche fields).</summary>
public sealed record MapTrafficContactState(
    string ContactId,
    double LatitudeDegrees,
    double LongitudeDegrees,
    double? HeadingTrueDegrees,
    double? AltitudeFeet,
    double? GroundSpeedKnots,
    string? Callsign,
    MapTrafficContactFreshness Freshness,
    DateTimeOffset ObservedAtUtc,
    string? Gamertag = null,
    string? AircraftType = null,
    string? AircraftModel = null,
    string? Tag = null,
    TrafficOrigin Origin = TrafficOrigin.Unknown);

/// <summary>Session traffic overlay state (011.3).</summary>
public sealed record MapTrafficState(
    ImmutableArray<MapTrafficContactState> Contacts,
    bool IsAvailable,
    string StatusLabel,
    long Revision,
    MapOverlayStatus Status);

/// <summary>Stale / expire thresholds for traffic contacts.</summary>
public sealed class MapTrafficOptions
{
    /// <summary>After this age, a contact is reported STALE (overlay Degraded).</summary>
    public TimeSpan SoftStaleAfter { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>After this age, a contact is removed (expired).</summary>
    public TimeSpan ExpireAfter { get; init; } = TimeSpan.FromSeconds(15);
}
