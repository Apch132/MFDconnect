namespace MFDConnect.Shared.Models.Layout;

/// <summary>Role of a layout zone for future UI rendering (not Runtime).</summary>
public enum MfdLayoutZoneKind
{
    Navigation = 0,
    Primary = 1,
    Secondary = 2,
    Intermediate = 3,
    Hardware = 4,
}

/// <summary>Kind of assignment stored on the layout.</summary>
public enum MfdLayoutAssignmentKind
{
    /// <summary>Global navigation (HOME / BACK).</summary>
    Navigation = 0,
    /// <summary>Main page hop assigned to a physical key (level 1).</summary>
    Page = 1,
    /// <summary>Page-scoped function assigned to a physical key (level 2).</summary>
    Function = 2,
}

/// <summary>Where a loaded layout catalogue came from.</summary>
public enum MfdLayoutSourceKind
{
    Persisted = 0,
    EmbeddedFallback = 1,
    Recovery = 2,
    Migrated = 3,
}

/// <summary>Outcome of loading a persisted layout document.</summary>
public enum MfdLayoutStoreLoadStatus
{
    Loaded = 0,
    NotFound = 1,
    Corrupted = 2,
    UnknownVersion = 3,
    Invalid = 4,
}

/// <summary>Outcome of persisting a layout document.</summary>
public enum MfdLayoutStoreSaveStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    RejectedInvalid = 2,
    Failed = 3,
}

/// <summary>Outcome of resetting the layout store.</summary>
public enum MfdLayoutStoreResetStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    Failed = 2,
}

/// <summary>Aggregate validation status for layout diagnostics.</summary>
public enum MfdLayoutValidationStatus
{
    Valid = 0,
    ValidWithWarnings = 1,
    Invalid = 2,
}

/// <summary>Outcome of a layout service operation.</summary>
public enum MfdLayoutOperationStatus
{
    Succeeded = 0,
    Rejected = 1,
    Failed = 2,
    WaitingForInput = 3,
    CandidateReady = 4,
    Cancelled = 5,
    TimedOut = 6,
    RolledBack = 7,
}

/// <summary>Learn-by-press session phase for layout location capture.</summary>
public enum MfdLayoutCapturePhase
{
    Idle = 0,
    WaitingForPhysicalInput = 1,
    CandidateReady = 2,
    Committing = 3,
}

/// <summary>What the capture session is placing on a physical key.</summary>
public enum MfdLayoutCaptureTargetKind
{
    Page = 0,
    Function = 1,
    Navigation = 2,
}

/// <summary>Runtime projection / reload status after layout apply.</summary>
public enum MfdLayoutProjectionStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    Failed = 2,
    RolledBack = 3,
}
