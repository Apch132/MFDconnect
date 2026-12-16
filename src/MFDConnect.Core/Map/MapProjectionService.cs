using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Map;

/// <summary>
/// AircraftState → map projection (010.2). Manual camera follow · no interpolation · no MapLibre types.
/// </summary>
public sealed class MapProjectionService : IMapProjectionService
{
    public const double DefaultZoom = 11.0;
    public const double UnavailableZoom = 2.0;

    public MapCameraState DefaultCamera { get; } = new(
        CenterLatitudeDegrees: 0,
        CenterLongitudeDegrees: 0,
        Zoom: UnavailableZoom,
        BearingDegrees: 0,
        FollowOwnship: true,
        PitchDegrees: 0);

    public MapProjectionSnapshot Project(AircraftState? state)
    {
        if (state is null)
        {
            return new MapProjectionSnapshot(
                Ownship: new MapOwnshipPosition(0, 0, IsAvailable: false, HeadingTrueDegrees: null),
                Camera: DefaultCamera,
                StatusLabel: "No AircraftState",
                Sequence: 0);
        }

        var lat = state.Position.LatitudeDegrees;
        var lon = state.Position.LongitudeDegrees;
        var heading = state.Attitude.HeadingTrueDegrees;
        var positionAvailable = lat.HasValue && lon.HasValue;

        double? headingValue = heading.HasValue ? heading.Value : null;
        var silhouette = EnginePresentationProjector.ResolveFamily(state.Engines) == PropulsionFamily.Helicopter
            ? MapOwnshipSilhouetteKinds.Helicopter
            : MapOwnshipSilhouetteKinds.Airplane;
        double? altitude = state.Position.AltitudeFeet.HasValue
            ? state.Position.AltitudeFeet.Value
            : null;

        var aircraftTitle = state.Identity.AircraftTitle.HasValue ? state.Identity.AircraftTitle.Value
            : state.Identity.Title.HasValue ? state.Identity.Title.Value : null;

        var ownship = positionAvailable
            ? new MapOwnshipPosition(lat.Value, lon.Value, IsAvailable: true, headingValue, silhouette, altitude, aircraftTitle)
            : new MapOwnshipPosition(0, 0, IsAvailable: false, headingValue, silhouette, altitude, aircraftTitle);

        var camera = positionAvailable
            ? new MapCameraState(
                CenterLatitudeDegrees: lat.Value,
                CenterLongitudeDegrees: lon.Value,
                Zoom: DefaultZoom,
                BearingDegrees: headingValue ?? 0,
                FollowOwnship: true,
                PitchDegrees: 0)
            : DefaultCamera with { BearingDegrees = headingValue ?? 0 };

        var status = positionAvailable
            ? "Ownship available"
            : "Position unavailable";

        return new MapProjectionSnapshot(
            Ownship: ownship,
            Camera: camera,
            StatusLabel: status,
            Sequence: state.Metadata.Sequence);
    }
}
