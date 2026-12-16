namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Explicit pre-commit binding candidate. Never persists until the Launcher confirms.
/// Orientation is always function → physical input.
/// </summary>
public sealed record KeymapAssignmentCandidate(
    string FunctionId,
    PhysicalInputId PhysicalInputId,
    PhysicalInputKind InputKind,
    KeymapBindingContext Context,
    int Priority,
    IReadOnlyDictionary<string, string>? Parameters,
    KeymapBindingOrigin Origin,
    KeymapBinding? ReplacedBinding,
    IReadOnlyList<KeymapAssignmentConflict> Conflicts,
    KeymapAssignmentCandidateStatus Status,
    KeymapBinding ProposedBinding)
{
    public bool HasBlockingConflicts =>
        Conflicts.Any(c => c.Severity == KeymapAssignmentConflictSeverity.Blocking);

    public bool HasReplaceableConflicts =>
        Conflicts.Any(c => c.Severity == KeymapAssignmentConflictSeverity.Replaceable);

    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);
}
