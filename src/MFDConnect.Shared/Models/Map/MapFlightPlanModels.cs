using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>Ordered flight-plan point (neutral geometry — no MapLibre).</summary>
public sealed record MapFlightPlanPoint(
    string PointId,
    double LatitudeDegrees,
    double LongitudeDegrees,
    string? Ident = null,
    string? PointType = null,
    int Sequence = 0)
{
    public string? Role { get; init; }
    public string? Procedure { get; init; }
    public double? PlannedAltitudeFeet { get; init; }
    public double? FieldElevationFeet { get; init; }
}

/// <summary>Continuous ordered segment of a flight plan (breaks create a new segment).</summary>
public sealed record MapFlightPlanSegment(
    int SegmentId,
    ImmutableArray<MapFlightPlanPoint> Points);

/// <summary>Session flight-plan overlay state (011.2).</summary>
public sealed record MapFlightPlanState(
    ImmutableArray<MapFlightPlanSegment> Segments,
    int PointCount,
    bool IsAvailable,
    string StatusLabel,
    long Revision)
{
    // EFB can know a fix before it resolves to map geometry. Ordered points are
    // presentation data only; the original continuous Segments remain MAP authority.
    public ImmutableArray<MapFlightPlanPoint> OrderedPoints { get; init; } = [];
    public double? CruiseAltitudeFeet { get; init; }
}

/// <summary>Named waypoint for the waypoints overlay (011.2).</summary>
public sealed record MapWaypointItem(
    string WaypointId,
    double LatitudeDegrees,
    double LongitudeDegrees,
    string? Name = null,
    string? WaypointType = null);

/// <summary>Session waypoints overlay state (011.2).</summary>
public sealed record MapWaypointState(
    ImmutableArray<MapWaypointItem> Waypoints,
    bool IsAvailable,
    string StatusLabel,
    long Revision);
