namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Global UX profile shared by all MFD instances. Does not store per-instance runtime state.
/// </summary>
public sealed record UxProfileConfiguration(
    UxProfileId Id,
    string Name,
    string Theme,
    UxBrightnessMode BrightnessMode);
