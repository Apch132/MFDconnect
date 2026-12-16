namespace MFDConnect.Shared.Models.Map;

/// <summary>WebView2 / MapLibre host lifecycle (010.2).</summary>
public enum MapHostLifecycleState
{
    Uninitialized = 0,
    Loading = 1,
    Ready = 2,
    Error = 3,
    Disposed = 4,
}

/// <summary>Stable ownship silhouette kinds for MAP host (016.6.1A).</summary>
public static class MapOwnshipSilhouetteKinds
{
    public const string Airplane = "airplane";
    public const string Helicopter = "helicopter";
}

/// <summary>Ownship geographic sample projected for the map host.</summary>
public sealed record MapOwnshipPosition(
    double LatitudeDegrees,
    double LongitudeDegrees,
    bool IsAvailable,
    double? HeadingTrueDegrees,
    string SilhouetteKind = MapOwnshipSilhouetteKinds.Airplane,
    double? AltitudeFeet = null,
    string? AircraftTitle = null);

/// <summary>Camera / viewport state pushed to MapLibre (no interpolation).</summary>
public sealed record MapCameraState(
    double CenterLatitudeDegrees,
    double CenterLongitudeDegrees,
    double Zoom,
    double BearingDegrees,
    bool FollowOwnship,
    double PitchDegrees = 0,
    bool NorthUp = false);

/// <summary>Full projection snapshot from AircraftState → map host.</summary>
public sealed record MapProjectionSnapshot(
    MapOwnshipPosition Ownship,
    MapCameraState Camera,
    string StatusLabel,
    long Sequence);

/// <summary>
/// Historical 010.2 marker seam — superseded by <c>IMapOverlayProvider</c> (011.1+).
/// Kept for freeze compatibility; not used by the live MAP pipeline.
/// </summary>
public interface IMapOverlayContract
{
    string OverlayId { get; }

    bool IsAvailable { get; }

    string CapabilityLabel { get; }
}

public interface IHsiMapOverlayContract : IMapOverlayContract;

public interface IFuelRangeMapOverlayContract : IMapOverlayContract;

public interface IWeatherRadarMapOverlayContract : IMapOverlayContract;

public interface ITrafficMapOverlayContract : IMapOverlayContract;

public interface IFlightPlanMapOverlayContract : IMapOverlayContract;

public interface IWaypointMapOverlayContract : IMapOverlayContract;

public interface IAirspaceMapOverlayContract : IMapOverlayContract;

public interface IAirportMapOverlayContract : IMapOverlayContract;

public interface IUserLayerMapOverlayContract : IMapOverlayContract;
