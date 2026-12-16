namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Single conflict detected while building or confirming a candidate binding.</summary>
public sealed record KeymapAssignmentConflict(
    string Code,
    string Message,
    KeymapAssignmentConflictSeverity Severity,
    string? TargetId = null,
    KeymapBinding? RelatedBinding = null);
