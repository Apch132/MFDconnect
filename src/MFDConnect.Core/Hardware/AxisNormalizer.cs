using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Normalizes raw axis values to the frozen range 0.0 → 1.0.
/// </summary>
public static class AxisNormalizer
{
    public static double Normalize(double rawValue, AxisCalibration calibration)
    {
        ArgumentNullException.ThrowIfNull(calibration);

        var min = calibration.RawMinimum ?? 0.0;
        var max = calibration.RawMaximum ?? 1.0;
        if (Math.Abs(max - min) < double.Epsilon)
        {
            return 0.0;
        }

        var t = (rawValue - min) / (max - min);
        t = Math.Clamp(t, 0.0, 1.0);

        if (calibration.Invert)
        {
            t = 1.0 - t;
        }

        if (calibration.DeadZone > 0.0)
        {
            var center = 0.5;
            if (Math.Abs(t - center) <= calibration.DeadZone)
            {
                t = center;
            }
        }

        return calibration.Range == AxisNormalizedRange.ZeroToOne
            ? t
            : t;
    }

    /// <summary>True when consecutive samples differ by less than <paramref name="epsilon"/>.</summary>
    public static bool IsWithinJitter(double previousNormalized, double currentNormalized, double epsilon) =>
        Math.Abs(currentNormalized - previousNormalized) <= epsilon;
}
