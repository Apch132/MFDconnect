using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory flight plan / waypoints source (011.2).
/// Starts UNAVAILABLE until a plan or waypoint list is ingested — never invents geometry.
/// </summary>
public sealed class MapFlightPlanSource : IMapFlightPlanSource, IEfbMapSink
{
    private readonly object _gate = new();
    private MapFlightPlanState _flightPlan = EmptyFlightPlan(revision: 1);
    private MapWaypointState _waypoints = EmptyWaypoints(revision: 1);
    private long _revision = 1;

    internal object SnapshotGate => _gate;

    public MapFlightPlanState FlightPlan
    {
        get
        {
            lock (_gate)
            {
                return _flightPlan;
            }
        }
    }

    public MapWaypointState Waypoints
    {
        get
        {
            lock (_gate)
            {
                return _waypoints;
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

    public void SetFlightPlan(IReadOnlyList<MapFlightPlanPoint> points, string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(points);
        var ordered = points
            .OrderBy(p => p.Sequence)
            .ThenBy(p => p.PointId, StringComparer.Ordinal)
            .ToImmutableArray();

        if (ordered.Length == 0)
        {
            ClearFlightPlan();
            return;
        }

        var segment = new MapFlightPlanSegment(1, ordered);
        SetFlightPlanSegments([segment], statusLabel);
    }

    public void SetFlightPlanSegments(IReadOnlyList<MapFlightPlanSegment> segments, string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(segments);

        var cleaned = segments
            .Where(s => s.Points.Length > 0)
            .Select((s, index) => new MapFlightPlanSegment(
                s.SegmentId > 0 ? s.SegmentId : index + 1,
                s.Points))
            .ToImmutableArray();

        lock (_gate)
        {
            _revision++;
            if (cleaned.Length == 0)
            {
                _flightPlan = EmptyFlightPlan(_revision);
            }
            else
            {
                var count = cleaned.Sum(s => s.Points.Length);
                _flightPlan = new MapFlightPlanState(
                    Segments: cleaned,
                    PointCount: count,
                    IsAvailable: true,
                    StatusLabel: string.IsNullOrWhiteSpace(statusLabel)
                        ? $"FPL {count} PTS"
                        : statusLabel,
                    Revision: _revision);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetWaypoints(IReadOnlyList<MapWaypointItem> waypoints, string? statusLabel = null)
    {
        ArgumentNullException.ThrowIfNull(waypoints);
        var list = waypoints.ToImmutableArray();

        lock (_gate)
        {
            _revision++;
            if (list.Length == 0)
            {
                _waypoints = EmptyWaypoints(_revision);
            }
            else
            {
                _waypoints = new MapWaypointState(
                    Waypoints: list,
                    IsAvailable: true,
                    StatusLabel: string.IsNullOrWhiteSpace(statusLabel)
                        ? $"WPT {list.Length}"
                        : statusLabel,
                    Revision: _revision);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ReplaceRoute(IReadOnlyList<MapFlightPlanSegment> segments, IReadOnlyList<MapWaypointItem> points, string status) =>
        ReplaceRoute(segments,points,status,segments.SelectMany(s=>s.Points).ToArray(),null);

    public void ReplaceRoute(IReadOnlyList<MapFlightPlanSegment> segments, IReadOnlyList<MapWaypointItem> points,
        string status,IReadOnlyList<MapFlightPlanPoint> ordered,double? cruiseAltitudeFeet)
    {
        lock (_gate)
        {
            var revision = ++_revision;
            _flightPlan = new(segments.ToImmutableArray(), segments.Sum(s => s.Points.Length), segments.Count > 0, status, revision)
            { OrderedPoints=ordered.ToImmutableArray(), CruiseAltitudeFeet=cruiseAltitudeFeet };
            _waypoints = new(points.ToImmutableArray(), points.Count > 0, status, revision);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ClearFlightPlan()
    {
        lock (_gate)
        {
            if (!_flightPlan.IsAvailable && _flightPlan.PointCount == 0 && _flightPlan.OrderedPoints.IsDefaultOrEmpty)
            {
                return;
            }

            _revision++;
            _flightPlan = EmptyFlightPlan(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ClearWaypoints()
    {
        lock (_gate)
        {
            if (!_waypoints.IsAvailable && _waypoints.Waypoints.Length == 0)
            {
                return;
            }

            _revision++;
            _waypoints = EmptyWaypoints(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (!_flightPlan.IsAvailable
                && _flightPlan.PointCount == 0 && _flightPlan.OrderedPoints.IsDefaultOrEmpty
                && !_waypoints.IsAvailable
                && _waypoints.Waypoints.Length == 0)
            {
                return;
            }

            _revision++;
            _flightPlan = EmptyFlightPlan(_revision);
            _waypoints = EmptyWaypoints(_revision);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static MapFlightPlanState EmptyFlightPlan(long revision) =>
        new(
            Segments: ImmutableArray<MapFlightPlanSegment>.Empty,
            PointCount: 0,
            IsAvailable: false,
            StatusLabel: "FPL UNAVAILABLE",
            Revision: revision);

    private static MapWaypointState EmptyWaypoints(long revision) =>
        new(
            Waypoints: ImmutableArray<MapWaypointItem>.Empty,
            IsAvailable: false,
            StatusLabel: "WPT UNAVAILABLE",
            Revision: revision);
}
