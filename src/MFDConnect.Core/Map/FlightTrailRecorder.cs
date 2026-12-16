using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// In-memory flight trail with sampling filters and break detection (011.0).
/// Not persisted to disk. Belongs to the runtime session, not the MAP page lifecycle.
/// </summary>
public sealed class FlightTrailRecorder : IFlightTrailRecorder
{
    private readonly object _gate = new();
    private readonly List<SegmentBuilder> _segments = [];
    private bool _visible = true;
    private long _revision;
    private int _nextSegmentId = 1;
    private int _pointCount;
    private FlightTrailPoint? _lastAccepted;
    private bool _breakPending;
    private SimulatorConnectionGate _lastConnection = SimulatorConnectionGate.Unknown;

    public FlightTrailRecorder(FlightTrailOptions? options = null)
    {
        Options = options ?? new FlightTrailOptions();
    }

    public FlightTrailOptions Options { get; }

    public FlightTrailState State
    {
        get
        {
            lock (_gate)
            {
                return BuildState_NoLock();
            }
        }
    }

    public bool TryObserve(MapTrackingState tracking)
    {
        ArgumentNullException.ThrowIfNull(tracking);

        lock (_gate)
        {
            if (tracking.Validity != MapPositionValidity.Valid
                || tracking.LatitudeDegrees is not { } lat
                || tracking.LongitudeDegrees is not { } lon
                || tracking.TimestampUtc is not { } ts
                || !IsFiniteCoordinate(lat, lon))
            {
                // Prolonged invalid / unavailable → next valid sample starts a new segment.
                if (tracking.Freshness == MapPositionFreshness.Unavailable)
                {
                    _breakPending = true;
                }

                return false;
            }

            var candidate = new FlightTrailPoint(lat, lon, ts, tracking.Sequence);

            if (_lastAccepted is { } last)
            {
                if (IsDuplicate(last, candidate))
                {
                    return false;
                }

                if (candidate.TimestampUtc < last.TimestampUtc)
                {
                    // Non-monotonic clock → break + accept as new segment start.
                    _breakPending = true;
                }
                else
                {
                    var dt = candidate.TimestampUtc - last.TimestampUtc;
                    var distanceM = HaversineMeters(
                        last.LatitudeDegrees,
                        last.LongitudeDegrees,
                        lat,
                        lon);

                    if (dt > Options.TelemetryGapBreak)
                    {
                        _breakPending = true;
                    }
                    else if (dt > TimeSpan.Zero)
                    {
                        var impliedKnots = MetersPerSecondToKnots(distanceM / dt.TotalSeconds);
                        if (impliedKnots > Options.MaxImpliedSpeedKnots)
                        {
                            _breakPending = true;
                        }
                    }

                    if (!_breakPending && !ShouldAcceptSample(dt, distanceM))
                    {
                        return false;
                    }
                }
            }

            Append_NoLock(candidate);
            return true;
        }
    }

    public void SetVisible(bool visible)
    {
        lock (_gate)
        {
            if (_visible == visible)
            {
                return;
            }

            _visible = visible;
            _revision++;
        }
    }

    public void ToggleVisible()
    {
        lock (_gate)
        {
            _visible = !_visible;
            _revision++;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _segments.Clear();
            _pointCount = 0;
            _lastAccepted = null;
            _breakPending = false;
            _revision++;
        }
    }

    public void ResetSession()
    {
        lock (_gate)
        {
            _segments.Clear();
            _pointCount = 0;
            _lastAccepted = null;
            _breakPending = false;
            _nextSegmentId = 1;
            _lastConnection = SimulatorConnectionGate.Unknown;
            _revision++;
        }
    }

    /// <summary>Signal connection transitions for break detection (optional).</summary>
    public void NotifyConnection(bool connected)
    {
        lock (_gate)
        {
            var next = connected ? SimulatorConnectionGate.Connected : SimulatorConnectionGate.Disconnected;
            if (_lastConnection == SimulatorConnectionGate.Connected
                && next == SimulatorConnectionGate.Disconnected)
            {
                _breakPending = true;
            }

            if (_lastConnection == SimulatorConnectionGate.Disconnected
                && next == SimulatorConnectionGate.Connected)
            {
                _breakPending = true;
            }

            _lastConnection = next;
        }
    }

    private void Append_NoLock(FlightTrailPoint point)
    {
        if (_breakPending || _segments.Count == 0)
        {
            _segments.Add(new SegmentBuilder(_nextSegmentId++));
            _breakPending = false;
        }

        _segments[^1].Points.Add(point);
        _lastAccepted = point;
        _pointCount++;
        TrimIfNeeded_NoLock();
        _revision++;
    }

    private void TrimIfNeeded_NoLock()
    {
        var max = Math.Max(1, Options.MaxPoints);
        var batch = Math.Max(1, Options.TrimBatchSize);
        while (_pointCount > max)
        {
            var remove = Math.Min(batch, _pointCount - max + batch);
            RemoveOldest_NoLock(remove);
        }
    }

    private void RemoveOldest_NoLock(int count)
    {
        var remaining = count;
        while (remaining > 0 && _segments.Count > 0)
        {
            var head = _segments[0];
            if (head.Points.Count <= remaining)
            {
                remaining -= head.Points.Count;
                _pointCount -= head.Points.Count;
                _segments.RemoveAt(0);
            }
            else
            {
                head.Points.RemoveRange(0, remaining);
                _pointCount -= remaining;
                remaining = 0;
            }
        }

        if (_segments.Count == 0)
        {
            _lastAccepted = null;
        }
        else
        {
            var lastSeg = _segments[^1];
            _lastAccepted = lastSeg.Points.Count > 0 ? lastSeg.Points[^1] : null;
        }
    }

    private FlightTrailState BuildState_NoLock()
    {
        var segments = _segments
            .Where(s => s.Points.Count > 0)
            .Select(s => new FlightTrailSegment(s.SegmentId, s.Points.ToImmutableArray()))
            .ToImmutableArray();

        var available = _pointCount > 0;
        var status = !_visible
            ? "TRAIL OFF"
            : available
                ? $"Trail {_pointCount} pts / {segments.Length} seg"
                : "TRAIL EMPTY";

        return new FlightTrailState(
            Segments: segments,
            PointCount: _pointCount,
            IsVisible: _visible,
            IsAvailable: available,
            StatusLabel: status,
            Revision: _revision);
    }

    private bool ShouldAcceptSample(TimeSpan dt, double distanceMeters)
    {
        // Force a sample after MaxSampleInterval if there is non-jitter movement.
        if (dt >= Options.MaxSampleInterval)
        {
            return distanceMeters >= 0.5;
        }

        // Normal path: both min interval and min distance.
        return dt >= Options.MinSampleInterval && distanceMeters >= Options.MinDistanceMeters;
    }

    private static bool IsDuplicate(FlightTrailPoint a, FlightTrailPoint b) =>
        NearlyEqual(a.LatitudeDegrees, b.LatitudeDegrees)
        && NearlyEqual(a.LongitudeDegrees, b.LongitudeDegrees)
        && a.TimestampUtc == b.TimestampUtc;

    private static bool NearlyEqual(double a, double b, double epsilon = 1e-9) =>
        Math.Abs(a - b) <= epsilon;

    private static bool IsFiniteCoordinate(double lat, double lon) =>
        double.IsFinite(lat)
        && double.IsFinite(lon)
        && lat is >= -90 and <= 90
        && lon is >= -180 and <= 180;

    internal static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6_371_000.0;
        static double Rad(double deg) => deg * (Math.PI / 180.0);

        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2))
                  * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return R * c;
    }

    private static double MetersPerSecondToKnots(double mps) => mps * 1.94384449244;

    private sealed class SegmentBuilder(int segmentId)
    {
        public int SegmentId { get; } = segmentId;

        public List<FlightTrailPoint> Points { get; } = [];
    }

    private enum SimulatorConnectionGate
    {
        Unknown = 0,
        Connected = 1,
        Disconnected = 2,
    }
}
