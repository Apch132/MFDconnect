using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session flight-plan / waypoints source for MAP overlays (011.2).
/// Never talks to MapLibre or SimConnect directly — ingest is pushed by higher layers / tests.
/// </summary>
public interface IMapFlightPlanSource
{
    MapFlightPlanState FlightPlan { get; }

    MapWaypointState Waypoints { get; }

    /// <summary>Combined revision (flight plan ⊕ waypoints) for coordinator publish.</summary>
    long Revision { get; }

    event EventHandler? Changed;

    void SetFlightPlan(IReadOnlyList<MapFlightPlanPoint> points, string? statusLabel = null);

    void SetFlightPlanSegments(IReadOnlyList<MapFlightPlanSegment> segments, string? statusLabel = null);

    void SetWaypoints(IReadOnlyList<MapWaypointItem> waypoints, string? statusLabel = null);

    void ClearFlightPlan();

    void ClearWaypoints();

    void Clear();
}

public interface IEfbMapSink
{
    void ReplaceRoute(IReadOnlyList<MapFlightPlanSegment> segments, IReadOnlyList<MapWaypointItem> points, string status);
    void ReplaceRoute(IReadOnlyList<MapFlightPlanSegment> segments, IReadOnlyList<MapWaypointItem> points,
        string status, IReadOnlyList<MapFlightPlanPoint> ordered, double? cruiseAltitudeFeet) =>
        ReplaceRoute(segments, points, status);
}

public interface IEfbStatus
{
    string Summary { get; }
}
