using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>
/// Prepared navigation-aid kinds (011.5). Infrastructure only — providers plug in later.
/// </summary>
public enum MapNavigationAidKind
{
    /// <summary>Generic ingest feature (tests / future providers).</summary>
    Generic = 0,

    /// <summary>VOR station.</summary>
    Vor = 1,

    /// <summary>NDB station.</summary>
    Ndb = 2,

    /// <summary>DME.</summary>
    Dme = 3,

    /// <summary>ILS localizer / glide path.</summary>
    Ils = 4,

    /// <summary>Named fix / intersection.</summary>
    Fix = 5,
    VorDme = 6,
    Tacan = 7,
    Vortac = 8,
}

/// <summary>Per-feature freshness for navigation overlay (011.5).</summary>
public enum MapNavigationFeatureFreshness
{
    Current = 0,
    Stale = 1,
}

/// <summary>
/// Ingest navigation-aid feature — never invent geometry; optional properties only when known.
/// </summary>
public sealed record MapNavigationFeature(
    string FeatureId,
    MapNavigationAidKind AidKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string>? Properties = null,
    DateTimeOffset? ObservedAtUtc = null);

/// <summary>Resolved navigation feature with freshness (011.5).</summary>
public sealed record MapNavigationFeatureState(
    string FeatureId,
    MapNavigationAidKind AidKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string> Properties,
    MapNavigationFeatureFreshness Freshness,
    DateTimeOffset ObservedAtUtc);

/// <summary>Session navigation overlay state (011.5).</summary>
public sealed record MapNavigationState(
    ImmutableArray<MapNavigationFeatureState> Features,
    bool IsAvailable,
    string StatusLabel,
    long Revision,
    MapOverlayStatus Status);

/// <summary>Stale / expire thresholds for navigation features.</summary>
public sealed class MapNavigationOptions
{
    /// <summary>After this age, a feature is reported STALE (overlay Degraded).</summary>
    public TimeSpan SoftStaleAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>After this age, a feature is removed (expired).</summary>
    public TimeSpan ExpireAfter { get; init; } = TimeSpan.FromMinutes(5);
}
