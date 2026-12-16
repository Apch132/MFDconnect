namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Severity of an assignment conflict (Launcher decides the UX action).</summary>
public enum KeymapAssignmentConflictSeverity
{
    Warning = 0,
    Replaceable = 1,
    Blocking = 2,
}

/// <summary>Explicit replace / conflict resolution strategies (never silent).</summary>
public enum KeymapAssignmentReplaceStrategy
{
    Reject = 0,
    ReplaceExistingBinding = 1,
    MoveFunction = 2,
    AllowMultiple = 3,
    Cancel = 4,
}

/// <summary>Lifecycle phase of a learn-by-press assignment session.</summary>
public enum KeymapAssignmentSessionPhase
{
    None = 0,
    WaitingForInput = 1,
    CandidateReady = 2,
    Committing = 3,
    Completed = 4,
    Cancelled = 5,
    TimedOut = 6,
    Failed = 7,
}

/// <summary>Validation status of a binding candidate (pre-commit).</summary>
public enum KeymapAssignmentCandidateStatus
{
    None = 0,
    PendingCapture = 1,
    Ready = 2,
    Invalid = 3,
    Conflicted = 4,
    Confirmed = 5,
    Discarded = 6,
}

/// <summary>Outcome of an assignment / unassign / restore operation.</summary>
public enum KeymapAssignmentStatus
{
    Succeeded = 0,
    Rejected = 1,
    Cancelled = 2,
    TimedOut = 3,
    Failed = 4,
    RolledBack = 5,
    SessionBusy = 6,
    WaitingForInput = 7,
    CandidateReady = 8,
}

/// <summary>Event kinds raised by the assignment engine.</summary>
public enum KeymapAssignmentEventKind
{
    AssignmentStarted = 0,
    InputCaptured = 1,
    CandidateReady = 2,
    ConflictDetected = 3,
    AssignmentCommitted = 4,
    AssignmentCancelled = 5,
    AssignmentTimedOut = 6,
    AssignmentFailed = 7,
}

/// <summary>Save / reload status surfaced on assignment diagnostics.</summary>
public enum KeymapAssignmentPersistenceStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    Failed = 2,
    RolledBack = 3,
}
