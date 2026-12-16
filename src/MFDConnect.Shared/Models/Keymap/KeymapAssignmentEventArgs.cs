namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Lifecycle notification from the Keymap assignment engine.</summary>
public sealed class KeymapAssignmentEventArgs : EventArgs
{
    public KeymapAssignmentEventArgs(
        KeymapAssignmentEventKind kind,
        Guid? sessionId = null,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        KeymapAssignmentCandidate? candidate = null,
        IReadOnlyList<KeymapAssignmentConflict>? conflicts = null,
        string? message = null,
        KeymapAssignmentResult? result = null)
    {
        Kind = kind;
        SessionId = sessionId;
        FunctionId = functionId;
        PhysicalInputId = physicalInputId;
        Candidate = candidate;
        Conflicts = conflicts ?? Array.Empty<KeymapAssignmentConflict>();
        Message = message;
        Result = result;
    }

    public KeymapAssignmentEventKind Kind { get; }

    public Guid? SessionId { get; }

    public string? FunctionId { get; }

    public PhysicalInputId? PhysicalInputId { get; }

    public KeymapAssignmentCandidate? Candidate { get; }

    public IReadOnlyList<KeymapAssignmentConflict> Conflicts { get; }

    public string? Message { get; }

    public KeymapAssignmentResult? Result { get; }
}
