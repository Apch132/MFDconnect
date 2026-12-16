namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Typed initial destination for an MFD instance. Extensible beyond a bare page name.
/// Example avionics labels (HSI, MAP, …) must never become business rules.
/// </summary>
public sealed record InitialDestinationConfiguration(
    DestinationKind Kind,
    string Key,
    string? DisplayName = null);
