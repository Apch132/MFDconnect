namespace MFDConnect.Shared.Presentation;

/// <summary>Presentation row for systems pages — never binds raw DTOs in XAML.</summary>
public sealed record SystemsDisplayRow(
    string Label,
    string ValueText,
    bool IsAvailable,
    string QualityHint = "",
    double? BarNormalized = null,
    string? Unit = null);
