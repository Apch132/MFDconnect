namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Live state of a single learn-by-press assignment session (V1: one at a time).</summary>
public sealed record KeymapAssignmentSessionState(
    Guid SessionId,
    string FunctionId,
    KeymapBindingContext Context,
    KeymapAssignmentSessionPhase Phase,
    DateTimeOffset StartedUtc,
    DateTimeOffset? ExpiresUtc,
    KeymapAssignmentReplaceStrategy PreferredStrategy,
    PhysicalInputId? CapturedPhysicalInputId = null,
    KeymapAssignmentCandidate? Candidate = null,
    string? LastError = null);
