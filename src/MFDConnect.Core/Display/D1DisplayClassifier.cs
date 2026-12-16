using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Core.Display;

/// <summary>
/// Conservative D1 classifier using only verifiable geometry/name signals.
/// Never invents VID/PID/EDID. Resolution alone is never treated as Confirmed.
/// </summary>
public sealed class D1DisplayClassifier : ID1DisplayClassifier
{
    public D1ClassificationResult Classify(DisplayInfo display)
    {
        ArgumentNullException.ThrowIfNull(display);

        if (!display.IsAvailable)
        {
            return new D1ClassificationResult(
                D1Classification.Unsupported,
                "Display unavailable.",
                ["unavailable"],
                IsMfdCandidate: false);
        }

        var signals = new List<string>();
        var portraitNominal = display.BoundsWidth == Shared.D1Geometry.PhysicalWidth
            && display.BoundsHeight == Shared.D1Geometry.PhysicalHeight;
        var portraitOrientation = display.Orientation.Contains("Portrait", StringComparison.OrdinalIgnoreCase);

        if (portraitNominal)
        {
            signals.Add("resolution-768x1024");
        }

        if (portraitOrientation)
        {
            signals.Add("orientation-portrait");
        }

        var name = $"{display.Name} {display.DeviceName} {display.FriendlyName}";
        var nameHint = name.Contains("D1", StringComparison.OrdinalIgnoreCase)
            || name.Contains("WinWing", StringComparison.OrdinalIgnoreCase)
            || name.Contains("WINCTRL", StringComparison.OrdinalIgnoreCase);
        if (nameHint)
        {
            signals.Add("name-hint");
        }

        // Confirmed requires stronger-than-geometry evidence we do not invent.
        // Without EDID/VID/PID we never emit Confirmed in this module.
        if (portraitNominal && (portraitOrientation || nameHint))
        {
            return new D1ClassificationResult(
                D1Classification.Probable,
                "Portrait 768×1024 with supporting orientation/name signal — probable, not confirmed.",
                signals,
                IsMfdCandidate: true);
        }

        if (portraitNominal)
        {
            return new D1ClassificationResult(
                D1Classification.Probable,
                "Resolution 768×1024 alone — probable only (not absolute certainty).",
                signals,
                IsMfdCandidate: true);
        }

        return new D1ClassificationResult(
            D1Classification.Generic,
            "Generic display — manual association allowed.",
            signals.Count == 0 ? ["generic"] : signals,
            IsMfdCandidate: false);
    }
}
