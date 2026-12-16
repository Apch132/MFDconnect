namespace MFDConnect.Shared.Models.Display;

/// <summary>
/// Validates MFD window rectangles against the live virtual-desktop topology.
/// Off-screen placements produce an explicit DesktopFallback — never a silent Ready.
/// </summary>
public static class WindowPlacementValidator
{
    /// <summary>Minimum overlap (px²) with an active display to treat placement as visible.</summary>
    public const int MinimumIntersectionArea = 64 * 64;

    public readonly record struct PlacementValidationResult(
        WindowPlacementProposal Applied,
        bool FallbackUsed,
        string Reason,
        bool IsValid);

    public static int IntersectionArea(DisplayRectangle a, DisplayRectangle b)
    {
        var left = Math.Max(a.X, b.X);
        var top = Math.Max(a.Y, b.Y);
        var right = Math.Min(a.X + a.Width, b.X + b.Width);
        var bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        var width = right - left;
        var height = bottom - top;
        return width > 0 && height > 0 ? width * height : 0;
    }

    public static bool HasMinimumIntersection(DisplayRectangle window, DisplayRectangle display) =>
        IntersectionArea(window, display) >= MinimumIntersectionArea;

    public static bool IntersectsAnyActiveDisplay(
        DisplayRectangle window,
        IReadOnlyList<DisplayInfo> activeDisplays)
    {
        ArgumentNullException.ThrowIfNull(activeDisplays);
        foreach (var display in activeDisplays)
        {
            if (display.IsAvailable && HasMinimumIntersection(window, display.Bounds))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the requested placement when it intersects an active display;
    /// otherwise an explicit DesktopFallback on the primary (or first available) display.
    /// </summary>
    public static PlacementValidationResult Validate(
        WindowPlacementProposal requested,
        DisplayInfo? targetDisplay,
        IReadOnlyList<DisplayInfo> activeDisplays)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(activeDisplays);

        var windowRect = new DisplayRectangle(
            requested.WindowX,
            requested.WindowY,
            requested.WindowWidth,
            requested.WindowHeight);

        if (targetDisplay is not null
            && targetDisplay.IsAvailable
            && HasMinimumIntersection(windowRect, targetDisplay.Bounds))
        {
            return new PlacementValidationResult(
                requested,
                FallbackUsed: false,
                Reason: $"Intersects target {targetDisplay.WindowsDisplayLabel}",
                IsValid: true);
        }

        if (IntersectsAnyActiveDisplay(windowRect, activeDisplays))
        {
            return new PlacementValidationResult(
                requested,
                FallbackUsed: false,
                Reason: "Intersects an active display",
                IsValid: true);
        }

        var fallbackHost = activeDisplays.FirstOrDefault(d => d.IsAvailable && d.IsPrimary)
            ?? activeDisplays.FirstOrDefault(d => d.IsAvailable);

        if (fallbackHost is null)
        {
            return new PlacementValidationResult(
                requested,
                FallbackUsed: false,
                Reason: "No active display available for placement fallback",
                IsValid: false);
        }

        var hostBounds = fallbackHost.WorkArea.IsEmpty ? fallbackHost.Bounds : fallbackHost.WorkArea;
        var fallback = WindowPlacementProposal.ForDesktopFallback(hostBounds);
        return new PlacementValidationResult(
            fallback,
            FallbackUsed: true,
            Reason:
                $"Requested placement off-screen ({windowRect.Width}×{windowRect.Height} @ ({windowRect.X},{windowRect.Y})); "
                + $"DesktopFallback on {fallbackHost.WindowsDisplayLabel}",
            IsValid: true);
    }
}
