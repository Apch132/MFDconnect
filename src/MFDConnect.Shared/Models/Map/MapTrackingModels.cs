using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>Runtime camera follow mode (011.0).</summary>
public enum MapFollowMode
{
    Follow = 0,
    Free = 1,
}

/// <summary>Freshness of the last usable ownship sample.</summary>
public enum MapPositionFreshness
{
    Unavailable = 0,
    Current = 1,
    Stale = 2,
    LastKnown = 3,
}

/// <summary>Quality signal derived from AircraftState cells / connection.</summary>
public enum MapPositionQuality
{
    None = 0,
    Current = 1,
    Stale = 2,
    Degraded = 3,
}

/// <summary>Whether coordinates are geometrically usable.</summary>
public enum MapPositionValidity
{
    Invalid = 0,
    Valid = 1,
}

/// <summary>Overlay kind — ownship + trail + FPL + waypoints + traffic + weather + navigation + airspace live; others remain NOT IMPLEMENTED.</summary>
public enum MapOverlayKind
{
    Ownship = 0,
    Trail = 1,
    FlightPlan = 2,
    Waypoint = 3,
    Traffic = 4,
    Weather = 5,
    Airspace = 6,
    Airport = 7,
    Hsi = 8,
    FuelRange = 9,
    UserLayer = 10,
    Navigation = 11,
}

/// <summary>
/// Overlay availability honesty (control / composition plane).
/// STALE is expressed via <c>StatusLabel</c> / feature freshness and maps to <see cref="Degraded"/> —
/// there is no separate <c>Stale</c> enum value by design (011.6 freeze).
/// </summary>
public enum MapOverlayStatus
{
    Available = 0,
    Unavailable = 1,
    Degraded = 2,
    NotImplemented = 3,
}

/// <summary>
/// Stable render-order bands (basemap is MapLibre, not an overlay).
/// 1 basemap · 2 surfaces · 3 routes · 4 trail · 5 traffic · 6 ownship · 7 labels.
/// </summary>
public static class MapOverlayRenderOrder
{
    public const int SurfaceZones = 20;
    public const int Routes = 30;
    public const int Trail = 40;
    public const int Traffic = 50;
    public const int Ownship = 60;
    public const int Labels = 70;
}

/// <summary>Configurable tracking / render coalescence options (Core).</summary>
public sealed class MapTrackingOptions
{
    /// <summary>Latest-wins render coalesce interval (~10 Hz default).</summary>
    public TimeSpan RenderCoalesceInterval { get; init; } = TimeSpan.FromMilliseconds(100);

    /// <summary>After this age, a previously current sample is reported Stale / LastKnown.</summary>
    public TimeSpan SoftStaleAfter { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>After this gap without a valid sample, freshness becomes Unavailable.</summary>
    public TimeSpan HardUnavailableAfter { get; init; } = TimeSpan.FromSeconds(10);
}

/// <summary>Deterministic MAP tracking state produced from AircraftState (no invented coords).</summary>
public sealed record MapTrackingState(
    double? LatitudeDegrees,
    double? LongitudeDegrees,
    double? HeadingTrueDegrees,
    double? GroundTrackDegrees,
    double? GroundSpeedKnots,
    DateTimeOffset? TimestampUtc,
    MapPositionFreshness Freshness,
    MapPositionQuality Quality,
    MapPositionValidity Validity,
    MapFollowMode FollowMode,
    bool RecenterRequested,
    double? CenterLatitudeDegrees,
    double? CenterLongitudeDegrees,
    long Sequence,
    string StatusLabel,
    string SilhouetteKind = MapOwnshipSilhouetteKinds.Airplane,
    double? AltitudeFeet = null,
    string? AircraftTitle = null);

/// <summary>Flight trail sampling / break / memory options.</summary>
public sealed class FlightTrailOptions
{
    public TimeSpan MinSampleInterval { get; init; } = TimeSpan.FromSeconds(1);

    public double MinDistanceMeters { get; init; } = 15.0;

    /// <summary>Force a sample after this interval even if distance is small (still requires valid move or first point).</summary>
    public TimeSpan MaxSampleInterval { get; init; } = TimeSpan.FromSeconds(5);

    public int MaxPoints { get; init; } = 5000;

    /// <summary>When MaxPoints is exceeded, drop this many oldest points (and prune empty segment heads).</summary>
    public int TrimBatchSize { get; init; } = 500;

    /// <summary>Implied ground speed above this → trajectory break (teleport / menu relocate).</summary>
    public double MaxImpliedSpeedKnots { get; init; } = 800.0;

    /// <summary>Telemetry gap longer than this starts a new segment.</summary>
    public TimeSpan TelemetryGapBreak { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>Single chronologically ordered trail sample.</summary>
public sealed record FlightTrailPoint(
    double LatitudeDegrees,
    double LongitudeDegrees,
    DateTimeOffset TimestampUtc,
    long Sequence);

/// <summary>Continuous trail segment (breaks create a new segment).</summary>
public sealed record FlightTrailSegment(
    int SegmentId,
    ImmutableArray<FlightTrailPoint> Points);

/// <summary>In-memory trail state for the active runtime session.</summary>
public sealed record FlightTrailState(
    ImmutableArray<FlightTrailSegment> Segments,
    int PointCount,
    bool IsVisible,
    bool IsAvailable,
    string StatusLabel,
    long Revision);

/// <summary>Independent overlay descriptor for deterministic composition.</summary>
public sealed record MapOverlayDescriptor(
    string OverlayId,
    string Name,
    MapOverlayKind Kind,
    int RenderOrder,
    bool IsVisible,
    bool IsAvailable,
    MapOverlayStatus Status,
    long Revision,
    DateTimeOffset UpdatedAtUtc,
    string? CapabilityLabel = null,
    int Priority = 0,
    bool IsEnabled = true);

/// <summary>
/// Deterministic overlay stack (sorted by RenderOrder, then Priority desc, then OverlayId).
/// </summary>
public sealed record MapOverlayComposition(
    ImmutableArray<MapOverlayDescriptor> Overlays,
    long Revision);

/// <summary>Session frame pushed toward the MAP host (incremental bridge apply).</summary>
public sealed record MapRuntimeFrame(
    MapTrackingState Tracking,
    MapProjectionSnapshot Projection,
    FlightTrailState Trail,
    MapOverlayComposition Overlays,
    MapBasemapState Basemap,
    long FrameSequence,
    DateTimeOffset GeneratedAtUtc,
    MapOverlayRenderBatch? OverlayRender = null);