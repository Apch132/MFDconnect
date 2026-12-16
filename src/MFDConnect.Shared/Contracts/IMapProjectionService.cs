using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Projects <see cref="AircraftState"/> into map camera / ownship DTOs (010.2).
/// Pure Core logic — no WinUI, WebView2, MapLibre, or SimConnect.
/// </summary>
public interface IMapProjectionService
{
    /// <summary>Default camera when no usable ownship position is available.</summary>
    MapCameraState DefaultCamera { get; }

    MapProjectionSnapshot Project(AircraftState? state);
}
