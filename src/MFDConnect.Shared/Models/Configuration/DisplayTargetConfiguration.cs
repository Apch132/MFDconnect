namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Abstract display target the user intends to use. Independent of Windows APIs.
/// Supports future auto-detected D1, manual Windows screen, or unresolved association.
/// </summary>
public sealed record DisplayTargetConfiguration(
    DisplayTargetId Id,
    string DisplayName,
    AssociationMode AssociationMode,
    string? ExternalId,
    int? WindowsDisplayNumber,
    int? ExpectedWidth,
    int? ExpectedHeight,
    D1CalibrationConfiguration? AppliedGeometry);
