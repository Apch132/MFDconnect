using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Display;

/// <summary>Nominal D1 / desktop window placement derived from an observed display (no side effects).</summary>
public sealed record WindowPlacementProposal(
    int WindowX,
    int WindowY,
    int WindowWidth,
    int WindowHeight,
    int ViewportX,
    int ViewportY,
    int ViewportWidth,
    int ViewportHeight,
    bool AllowManualMove,
    bool GeometryMismatch,
    MfdDisplayMode DisplayMode = MfdDisplayMode.PhysicalD1)
{
    /// <summary>Default initial client size for <see cref="MfdDisplayMode.DesktopFallback"/> (square).</summary>
    public const int DesktopDefaultClientSize = 900;

    /// <summary>
    /// Places the MFD window on the monitor origin at the monitor's physical bounds size
    /// (full coverage). Viewport comes from calibration or doctrine nominal.
    /// No desktop centering.
    /// </summary>
    public static WindowPlacementProposal ForPhysicalD1(
        DisplayRectangle bounds,
        bool allowManualMove,
        D1CalibrationConfiguration? calibration = null)
    {
        var cal = calibration ?? D1CalibrationConfiguration.Nominal;
        var mismatch = bounds.Width != D1Geometry.PhysicalWidth
            || bounds.Height != D1Geometry.PhysicalHeight;

        return new WindowPlacementProposal(
            WindowX: bounds.X,
            WindowY: bounds.Y,
            WindowWidth: bounds.Width,
            WindowHeight: bounds.Height,
            ViewportX: cal.OffsetX,
            ViewportY: cal.OffsetY,
            ViewportWidth: cal.Width,
            ViewportHeight: cal.Height,
            AllowManualMove: allowManualMove,
            GeometryMismatch: mismatch,
            DisplayMode: MfdDisplayMode.PhysicalD1);
    }

    /// <summary>Backward-compatible alias for <see cref="ForPhysicalD1"/>.</summary>
    public static WindowPlacementProposal ForDisplay(
        DisplayRectangle bounds,
        bool allowManualMove,
        D1CalibrationConfiguration? calibration = null) =>
        ForPhysicalD1(bounds, allowManualMove, calibration);

    /// <summary>
    /// Desktop fallback: centered square window (~900×900, clamped to work area),
    /// viewport fills the client with no D1 OffsetY=256.
    /// </summary>
    public static WindowPlacementProposal ForDesktopFallback(
        DisplayRectangle bounds,
        int preferredClientSize = DesktopDefaultClientSize)
    {
        var availableW = Math.Max(320, bounds.Width - 80);
        var availableH = Math.Max(320, bounds.Height - 80);
        var size = Math.Clamp(preferredClientSize, 320, Math.Min(availableW, availableH));

        var x = bounds.X + Math.Max(0, (bounds.Width - size) / 2);
        var y = bounds.Y + Math.Max(0, (bounds.Height - size) / 2);

        return new WindowPlacementProposal(
            WindowX: x,
            WindowY: y,
            WindowWidth: size,
            WindowHeight: size,
            ViewportX: 0,
            ViewportY: 0,
            ViewportWidth: size,
            ViewportHeight: size,
            AllowManualMove: true,
            GeometryMismatch: false,
            DisplayMode: MfdDisplayMode.DesktopFallback);
    }

    public static WindowPlacementProposal ForMode(
        MfdDisplayMode mode,
        DisplayRectangle bounds,
        bool allowManualMove,
        D1CalibrationConfiguration? calibration = null) =>
        mode == MfdDisplayMode.DesktopFallback
            ? ForDesktopFallback(bounds)
            : ForPhysicalD1(bounds, allowManualMove, calibration);

    public WindowPlacementProposal WithCalibration(D1CalibrationConfiguration calibration)
    {
        ArgumentNullException.ThrowIfNull(calibration);
        if (DisplayMode == MfdDisplayMode.DesktopFallback)
        {
            // Desktop fallback keeps a square client viewport at origin (no D1 offset).
            return this with
            {
                ViewportX = 0,
                ViewportY = 0,
                ViewportWidth = WindowWidth,
                ViewportHeight = WindowHeight,
            };
        }

        return this with
        {
            ViewportX = calibration.OffsetX,
            ViewportY = calibration.OffsetY,
            ViewportWidth = calibration.Width,
            ViewportHeight = calibration.Height,
        };
    }
}
