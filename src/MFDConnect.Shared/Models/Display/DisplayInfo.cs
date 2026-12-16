namespace MFDConnect.Shared.Models.Display;

/// <summary>
/// Observed Windows display descriptor (immutable DTO). Independent of Win32/WinUI types.
/// </summary>
public sealed record DisplayInfo(
    string Id,
    string Name,
    string DeviceName,
    string? FriendlyName,
    int WindowsDisplayNumber,
    int BoundsX,
    int BoundsY,
    int BoundsWidth,
    int BoundsHeight,
    int WorkAreaX,
    int WorkAreaY,
    int WorkAreaWidth,
    int WorkAreaHeight,
    double DpiScaleX,
    double DpiScaleY,
    bool IsPrimary,
    bool IsAvailable,
    string Orientation,
    D1Classification Classification,
    string ClassificationReason,
    bool IsMfdCandidate,
    string Status)
{
    public DisplayRectangle Bounds => new(BoundsX, BoundsY, BoundsWidth, BoundsHeight);

    public DisplayRectangle WorkArea => new(WorkAreaX, WorkAreaY, WorkAreaWidth, WorkAreaHeight);

    public string WindowsDisplayLabel => $"Display {WindowsDisplayNumber}";

    /// <summary>015.8 — visual hierarchy: Probable/Confirmed D1 rows are primary.</summary>
    public bool IsPrimaryD1Candidate =>
        Classification is D1Classification.Probable or D1Classification.Confirmed;

    /// <summary>015.8 — inverse of <see cref="IsPrimaryD1Candidate"/> for XAML visibility (no !x:Bind).</summary>
    public bool IsSecondaryDisplay => !IsPrimaryD1Candidate;
}
