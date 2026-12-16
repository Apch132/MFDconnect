namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Result of a Runtime profile activate / replace / reload operation.</summary>
public sealed record KeymapProfileActivationResult(
    KeymapProfileActivationStatus Status,
    string? ActiveProfileId = null,
    string? Message = null,
    bool RolledBack = false,
    bool FallbackActivated = false,
    KeymapValidationResult? Validation = null)
{
    public bool Succeeded => Status == KeymapProfileActivationStatus.Succeeded;

    public static KeymapProfileActivationResult Ok(
        string activeProfileId,
        string? message = null,
        bool fallbackActivated = false) =>
        new(
            KeymapProfileActivationStatus.Succeeded,
            activeProfileId,
            message ?? "Keymap profile applied.",
            FallbackActivated: fallbackActivated);

    public static KeymapProfileActivationResult Rejected(
        KeymapProfileActivationStatus status,
        string message,
        string? activeProfileId = null,
        KeymapValidationResult? validation = null,
        bool rolledBack = false) =>
        new(status, activeProfileId, message, rolledBack, Validation: validation);

    public static KeymapProfileActivationResult FailReload(
        string message,
        string? activeProfileId = null,
        bool rolledBack = false,
        bool fallbackActivated = false) =>
        new(
            KeymapProfileActivationStatus.ReloadFailed,
            activeProfileId,
            message,
            rolledBack,
            fallbackActivated);
}
