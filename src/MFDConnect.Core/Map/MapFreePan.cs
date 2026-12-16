using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>Fixed logical map step in Web Mercator, rotated by current bearing.
/// Independent of ownship position, UI resolution and telemetry cadence.
/// At high pitch this is a planar approximation, not an exact screen unprojection.</summary>
public static class MapFreePan
{
    private const double MaxLatitude = 85.05112878;
    private const double StepPixels = 120;

    public static (double Lat, double Lon) Move(MapCameraState camera, double right, double up)
    {
        var angle = camera.BearingDegrees * Math.PI / 180;
        var step = StepPixels / (512 * Math.Pow(2, camera.Zoom));
        var east = (right * Math.Cos(angle) + up * Math.Sin(angle)) * step;
        var north = (up * Math.Cos(angle) - right * Math.Sin(angle)) * step;
        var lat = Math.Clamp(camera.CenterLatitudeDegrees, -MaxLatitude, MaxLatitude) * Math.PI / 180;
        var y = (1 - Math.Asinh(Math.Tan(lat)) / Math.PI) / 2;
        y = Math.Clamp(y - north, 0, 1);
        var longitude = camera.CenterLongitudeDegrees + east * 360;
        longitude = ((longitude + 180) % 360 + 360) % 360 - 180;
        return (Math.Clamp(Math.Atan(Math.Sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI,
            -MaxLatitude, MaxLatitude), longitude);
    }
}
