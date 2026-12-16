namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Live diagnostics for the Keymap assignment / learn-by-press engine (013.4).</summary>
public sealed record KeymapAssignmentDiagnostics(
    bool AssignmentSessionActive,
    string? SelectedFunctionId,
    PhysicalInputId? CapturedPhysicalInputId,
    KeymapAssignmentCandidateStatus CandidateStatus,
    int ConflictCount,
    KeymapAssignmentStatus LastAssignmentResult,
    KeymapAssignmentPersistenceStatus SaveStatus,
    KeymapAssignmentPersistenceStatus ReloadStatus,
    bool RollbackTriggered,
    string? LastAssignmentError,
    long AssignmentCount,
    long CancelCount,
    long TimeoutCount,
    Guid? ActiveSessionId = null,
    KeymapAssignmentSessionPhase SessionPhase = KeymapAssignmentSessionPhase.None)
{
    public static KeymapAssignmentDiagnostics Empty { get; } = new(
        AssignmentSessionActive: false,
        SelectedFunctionId: null,
        CapturedPhysicalInputId: null,
        CandidateStatus: KeymapAssignmentCandidateStatus.None,
        ConflictCount: 0,
        LastAssignmentResult: KeymapAssignmentStatus.Succeeded,
        SaveStatus: KeymapAssignmentPersistenceStatus.NotAttempted,
        ReloadStatus: KeymapAssignmentPersistenceStatus.NotAttempted,
        RollbackTriggered: false,
        LastAssignmentError: null,
        AssignmentCount: 0,
        CancelCount: 0,
        TimeoutCount: 0);

    public string Summary =>
        $"KeymapAssignment session={(AssignmentSessionActive ? "active" : "idle")}; " +
        $"phase={SessionPhase}; function={SelectedFunctionId ?? "(none)"}; " +
        $"captured={CapturedPhysicalInputId?.Value ?? "(none)"}; candidate={CandidateStatus}; " +
        $"conflicts={ConflictCount}; last={LastAssignmentResult}; " +
        $"save={SaveStatus}; reload={ReloadStatus}; rollback={RollbackTriggered}; " +
        $"commits={AssignmentCount}; cancels={CancelCount}; timeouts={TimeoutCount}" +
        (string.IsNullOrWhiteSpace(LastAssignmentError) ? string.Empty : $"; error={LastAssignmentError}");
}
