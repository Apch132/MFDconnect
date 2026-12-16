namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Abstract hardware target the user intends to use. Independent of HID APIs.
/// </summary>
public sealed record HardwareTargetConfiguration(
    HardwareTargetId Id,
    string DisplayName,
    string HardwareKind,
    AssociationMode AssociationMode,
    string? ExternalId);
