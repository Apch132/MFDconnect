using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Display;

/// <summary>Result of resolving a configured display target against observed screens.</summary>
public sealed record ResolvedDisplayTarget(
    DisplayTargetId TargetId,
    DisplayInfo? ObservedDisplay,
    DisplayResolutionMethod Method,
    string Confidence,
    DisplayRectangle? Bounds,
    double DpiScaleX,
    double DpiScaleY,
    WindowPlacementProposal? Placement,
    IReadOnlyList<string> Warnings,
    string? Error)
{
    public bool IsResolved => ObservedDisplay is not null && Placement is not null && Error is null;
}
