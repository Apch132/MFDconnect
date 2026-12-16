using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>
/// Prepared airspace kinds (011.5). Infrastructure only — no real provider in this step.
/// CTR / TMA / CTA / FIR / Restricted / Danger remain prepared enums.
/// </summary>
public enum MapAirspaceKind
{
    /// <summary>Generic ingest feature (tests / future providers).</summary>
    Generic = 0,

    /// <summary>Prepared — Control Zone.</summary>
    Ctr = 1,

    /// <summary>Prepared — Terminal Maneuvering Area.</summary>
    Tma = 2,

    /// <summary>Prepared — Control Area.</summary>
    Cta = 3,

    /// <summary>Prepared — Flight Information Region.</summary>
    Fir = 4,

    /// <summary>Prepared — Restricted area.</summary>
    Restricted = 5,

    /// <summary>Prepared — Danger area.</summary>
    Danger = 6,
}

/// <summary>Per-feature freshness for airspace overlay (011.5).</summary>
public enum MapAirspaceFeatureFreshness
{
    Current = 0,
    Stale = 1,
}

/// <summary>
/// Ingest airspace feature — never invent geometry; optional properties only when known.
/// </summary>
public sealed record MapAirspaceFeature(
    string FeatureId,
    MapAirspaceKind AirspaceKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string>? Properties = null,
    DateTimeOffset? ObservedAtUtc = null);

/// <summary>Resolved airspace feature with freshness (011.5).</summary>
public sealed record MapAirspaceFeatureState(
    string FeatureId,
    MapAirspaceKind AirspaceKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string> Properties,
    MapAirspaceFeatureFreshness Freshness,
    DateTimeOffset ObservedAtUtc);

/// <summary>Session airspace overlay state (011.5).</summary>
public sealed record MapAirspaceState(
    ImmutableArray<MapAirspaceFeatureState> Features,
    bool IsAvailable,
    string StatusLabel,
    long Revision,
    MapOverlayStatus Status);

/// <summary>Stale / expire thresholds for airspace features.</summary>
public sealed class MapAirspaceOptions
{
    /// <summary>After this age, a feature is reported STALE (overlay Degraded).</summary>
    public TimeSpan SoftStaleAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>After this age, a feature is removed (expired).</summary>
    public TimeSpan ExpireAfter { get; init; } = TimeSpan.FromMinutes(5);
}
