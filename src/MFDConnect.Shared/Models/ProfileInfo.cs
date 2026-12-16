namespace MFDConnect.Shared.Models;

/// <summary>
/// Profile descriptor exposed to the Launcher (immutable DTO).
/// </summary>
public sealed record ProfileInfo(
    string Id,
    string Name,
    bool IsActive);
