using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Map;

/// <summary>
/// AircraftState → MapTrackingState (011.0 / 016.6.1A silhouette). Deterministic · no invented coordinates · no MapLibre.
/// </summary>
public sealed class AircraftMapTracker : IAircraftMapTracker
{
    private readonly object _gate = new();
    private MapTrackingState _current;
    private MapFollowMode _followMode = MapFollowMode.Follow;
    private bool _recenterRequested;
    private double? _lastValidLat;
    private double? _lastValidLon;
    private double? _lastValidHeading;
    private DateTimeOffset? _lastValidAtUtc;
    private long _lastSequence;

    public AircraftMapTracker(MapTrackingOptions? options = null)
    {
        Options = options ?? new MapTrackingOptions();
        _current = Empty(DateTimeOffset.UnixEpoch);
    }

    public MapTrackingOptions Options { get; }

    public MapTrackingState Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void SetFollowMode(MapFollowMode mode)
    {
        lock (_gate)
        {
            _followMode = mode;
            _current = _current with { FollowMode = mode };
        }
    }

    public void Recenter()
    {
        lock (_gate)
        {
            _followMode = MapFollowMode.Follow;
            _recenterRequested = true;
            _current = _current with
            {
                FollowMode = MapFollowMode.Follow,
                RecenterRequested = true,
                CenterLatitudeDegrees = _lastValidLat ?? _current.LatitudeDegrees,
                CenterLongitudeDegrees = _lastValidLon ?? _current.LongitudeDegrees,
            };
        }
    }

    public void AcknowledgeRecenter()
    {
        lock (_gate)
        {
            _recenterRequested = false;
            _current = _current with { RecenterRequested = false };
        }
    }

    public MapTrackingState Observe(AircraftState? state, DateTimeOffset? nowUtc = null)
    {
        lock (_gate)
        {
            var now = nowUtc ?? DateTimeOffset.UtcNow;
            if (state is null)
            {
                _current = BuildFromLastKnown(now, sequence: 0, status: "No AircraftState");
                return _current;
            }

            _lastSequence = state.Metadata.Sequence;
            var latCell = state.Position.LatitudeDegrees;
            var lonCell = state.Position.LongitudeDegrees;
            var headingCell = state.Attitude.HeadingTrueDegrees;
            var gsCell = state.Speeds.GroundSpeedKnots;

            double? heading = headingCell.HasValue ? headingCell.Value : null;
            double? gs = gsCell.HasValue ? gsCell.Value : null;
            // Ground track is not catalogued on AircraftState yet — stay Unavailable (null).
            double? groundTrack = null;
            var silhouette = ResolveSilhouette(state);
            var aircraftTitle = state.Identity.AircraftTitle.HasValue ? state.Identity.AircraftTitle.Value
                : state.Identity.Title.HasValue ? state.Identity.Title.Value : null;
            double? altitude = state.Position.AltitudeFeet.HasValue
                ? state.Position.AltitudeFeet.Value
                : null;

            var coordsValid = latCell.HasValue
                              && lonCell.HasValue
                              && IsFiniteCoordinate(latCell.Value, lonCell.Value);

            if (coordsValid)
            {
                var quality = MapQualityFromCells(latCell, lonCell, state.Meta.Degradation);
                var freshness = quality == MapPositionQuality.Stale
                    ? MapPositionFreshness.Stale
                    : MapPositionFreshness.Current;

                _lastValidLat = latCell.Value;
                _lastValidLon = lonCell.Value;
                _lastValidHeading = heading;
                _lastValidAtUtc = state.Metadata.PublishedAtUtc;

                var follow = _followMode;
                var centerLat = follow == MapFollowMode.Follow || _recenterRequested
                    ? _lastValidLat
                    : null;
                var centerLon = follow == MapFollowMode.Follow || _recenterRequested
                    ? _lastValidLon
                    : null;

                var status = freshness == MapPositionFreshness.Stale
                    ? "POSITION STALE"
                    : quality == MapPositionQuality.Degraded
                        ? "DEGRADED"
                        : "Ownship available";

                _current = new MapTrackingState(
                    LatitudeDegrees: _lastValidLat,
                    LongitudeDegrees: _lastValidLon,
                    HeadingTrueDegrees: heading,
                    GroundTrackDegrees: groundTrack,
                    GroundSpeedKnots: gs,
                    TimestampUtc: state.Metadata.PublishedAtUtc,
                    Freshness: freshness,
                    Quality: quality,
                    Validity: MapPositionValidity.Valid,
                    FollowMode: follow,
                    RecenterRequested: _recenterRequested,
                    CenterLatitudeDegrees: centerLat,
                    CenterLongitudeDegrees: centerLon,
                    Sequence: state.Metadata.Sequence,
                    StatusLabel: status,
                    SilhouetteKind: silhouette,
                    AltitudeFeet: altitude,
                    AircraftTitle: aircraftTitle);
                return _current;
            }

            _current = BuildFromLastKnown(
                now,
                sequence: state.Metadata.Sequence,
                status: ResolveUnavailableStatus(now, state),
                headingHint: heading,
                gsHint: gs,
                silhouetteHint: silhouette,
                altitudeHint: altitude,
                aircraftTitleHint: aircraftTitle);
            return _current;
        }
    }

    private MapTrackingState BuildFromLastKnown(
        DateTimeOffset now,
        long sequence,
        string status,
        double? headingHint = null,
        double? gsHint = null,
        string silhouetteHint = MapOwnshipSilhouetteKinds.Airplane,
        double? altitudeHint = null,
        string? aircraftTitleHint = null)
    {
        if (_lastValidLat is not { } lat || _lastValidLon is not { } lon || _lastValidAtUtc is not { } lastAt)
        {
            return new MapTrackingState(
                LatitudeDegrees: null,
                LongitudeDegrees: null,
                HeadingTrueDegrees: headingHint,
                GroundTrackDegrees: null,
                GroundSpeedKnots: gsHint,
                TimestampUtc: null,
                Freshness: MapPositionFreshness.Unavailable,
                Quality: MapPositionQuality.None,
                Validity: MapPositionValidity.Invalid,
                FollowMode: _followMode,
                RecenterRequested: _recenterRequested,
                CenterLatitudeDegrees: null,
                CenterLongitudeDegrees: null,
                Sequence: sequence,
                StatusLabel: status,
                SilhouetteKind: silhouetteHint,
                AltitudeFeet: altitudeHint,
                AircraftTitle: aircraftTitleHint);
        }

        var age = now - lastAt;
        MapPositionFreshness freshness;
        MapPositionQuality quality;
        string label;

        if (age >= Options.HardUnavailableAfter)
        {
            freshness = MapPositionFreshness.Unavailable;
            quality = MapPositionQuality.None;
            label = "POSITION UNAVAILABLE";
            return new MapTrackingState(
                LatitudeDegrees: null,
                LongitudeDegrees: null,
                HeadingTrueDegrees: headingHint ?? _lastValidHeading,
                GroundTrackDegrees: null,
                GroundSpeedKnots: gsHint,
                TimestampUtc: lastAt,
                Freshness: freshness,
                Quality: quality,
                Validity: MapPositionValidity.Invalid,
                FollowMode: _followMode,
                RecenterRequested: _recenterRequested,
                CenterLatitudeDegrees: null,
                CenterLongitudeDegrees: null,
                Sequence: sequence == 0 ? _lastSequence : sequence,
                StatusLabel: label,
                SilhouetteKind: silhouetteHint,
                AltitudeFeet: altitudeHint,
                AircraftTitle: aircraftTitleHint);
        }

        if (age >= Options.SoftStaleAfter)
        {
            freshness = MapPositionFreshness.LastKnown;
            quality = MapPositionQuality.Stale;
            label = "POSITION STALE";
        }
        else
        {
            freshness = MapPositionFreshness.LastKnown;
            quality = MapPositionQuality.Stale;
            label = status;
        }

        var follow = _followMode;
        return new MapTrackingState(
            LatitudeDegrees: lat,
            LongitudeDegrees: lon,
            HeadingTrueDegrees: headingHint ?? _lastValidHeading,
            GroundTrackDegrees: null,
            GroundSpeedKnots: gsHint,
            TimestampUtc: lastAt,
            Freshness: freshness,
            Quality: quality,
            Validity: MapPositionValidity.Valid,
            FollowMode: follow,
            RecenterRequested: _recenterRequested,
            CenterLatitudeDegrees: follow == MapFollowMode.Follow || _recenterRequested ? lat : null,
            CenterLongitudeDegrees: follow == MapFollowMode.Follow || _recenterRequested ? lon : null,
            Sequence: sequence == 0 ? _lastSequence : sequence,
            StatusLabel: label,
            SilhouetteKind: silhouetteHint,
            AltitudeFeet: altitudeHint,
                AircraftTitle: aircraftTitleHint);
    }

    internal static string ResolveSilhouette(AircraftState state)
    {
        var family = EnginePresentationProjector.ResolveFamily(state.Engines);
        return family == PropulsionFamily.Helicopter
            ? MapOwnshipSilhouetteKinds.Helicopter
            : MapOwnshipSilhouetteKinds.Airplane;
    }

    private static string ResolveUnavailableStatus(DateTimeOffset now, AircraftState state)
    {
        _ = now;
        if (state.Meta.ConnectionState is SimulatorConnectionState.Stopped
            or SimulatorConnectionState.Faulted
            or SimulatorConnectionState.WaitingForSimulator)
        {
            return "POSITION UNAVAILABLE";
        }

        return "POSITION UNAVAILABLE";
    }

    private static MapPositionQuality MapQualityFromCells(
        TelemetryValue<double> lat,
        TelemetryValue<double> lon,
        AircraftDegradationLevel degradation)
    {
        if (degradation is AircraftDegradationLevel.Soft or AircraftDegradationLevel.Hard)
        {
            return MapPositionQuality.Degraded;
        }

        if (lat.Quality == TelemetryValueQuality.Stale || lon.Quality == TelemetryValueQuality.Stale)
        {
            return MapPositionQuality.Stale;
        }

        return MapPositionQuality.Current;
    }

    private static bool IsFiniteCoordinate(double lat, double lon) =>
        double.IsFinite(lat)
        && double.IsFinite(lon)
        && lat is >= -90 and <= 90
        && lon is >= -180 and <= 180;

    private MapTrackingState Empty(DateTimeOffset now) =>
        new(
            LatitudeDegrees: null,
            LongitudeDegrees: null,
            HeadingTrueDegrees: null,
            GroundTrackDegrees: null,
            GroundSpeedKnots: null,
            TimestampUtc: null,
            Freshness: MapPositionFreshness.Unavailable,
            Quality: MapPositionQuality.None,
            Validity: MapPositionValidity.Invalid,
            FollowMode: _followMode,
            RecenterRequested: false,
            CenterLatitudeDegrees: null,
            CenterLongitudeDegrees: null,
            Sequence: 0,
            StatusLabel: "POSITION UNAVAILABLE");
}
