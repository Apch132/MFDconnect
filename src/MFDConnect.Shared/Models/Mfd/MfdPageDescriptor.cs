namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Catalogue entry for an operational MFD page (routing + HOME tiles).
/// </summary>
public sealed record MfdPageDescriptor(
    MfdPageKey Key,
    string Title,
    string ShortLabel,
    MfdPageFamily Family,
    bool IsAvailable,
    string? UnavailableReason = null);
