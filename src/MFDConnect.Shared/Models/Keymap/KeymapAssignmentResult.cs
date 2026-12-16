namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Result of an assignment engine operation (assign · confirm · unassign · restore).</summary>
public sealed record KeymapAssignmentResult(
    KeymapAssignmentStatus Status,
    string? Message = null,
    string? FunctionId = null,
    PhysicalInputId? PhysicalInputId = null,
    KeymapAssignmentCandidate? Candidate = null,
    IReadOnlyList<KeymapAssignmentConflict>? Conflicts = null,
    bool RolledBack = false,
    bool UserProfileMaterialized = false,
    KeymapDefinitionStoreSaveStatus SaveStatus = KeymapDefinitionStoreSaveStatus.NotAttempted,
    KeymapAssignmentPersistenceStatus ReloadStatus = KeymapAssignmentPersistenceStatus.NotAttempted,
    Guid? SessionId = null)
{
    public bool Succeeded => Status == KeymapAssignmentStatus.Succeeded;

    public IReadOnlyList<KeymapAssignmentConflict> EffectiveConflicts =>
        Conflicts ?? Array.Empty<KeymapAssignmentConflict>();

    public static KeymapAssignmentResult Ok(
        string functionId,
        PhysicalInputId? physicalInputId = null,
        string? message = null,
        KeymapAssignmentCandidate? candidate = null,
        bool userProfileMaterialized = false,
        KeymapDefinitionStoreSaveStatus saveStatus = KeymapDefinitionStoreSaveStatus.Succeeded,
        KeymapAssignmentPersistenceStatus reloadStatus = KeymapAssignmentPersistenceStatus.Succeeded,
        Guid? sessionId = null) =>
        new(
            KeymapAssignmentStatus.Succeeded,
            message ?? "Keymap assignment applied.",
            functionId,
            physicalInputId,
            candidate,
            candidate?.Conflicts,
            UserProfileMaterialized: userProfileMaterialized,
            SaveStatus: saveStatus,
            ReloadStatus: reloadStatus,
            SessionId: sessionId);

    public static KeymapAssignmentResult Reject(
        string message,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        KeymapAssignmentCandidate? candidate = null,
        IReadOnlyList<KeymapAssignmentConflict>? conflicts = null,
        Guid? sessionId = null) =>
        new(
            KeymapAssignmentStatus.Rejected,
            message,
            functionId,
            physicalInputId,
            candidate,
            conflicts ?? candidate?.Conflicts,
            SessionId: sessionId);

    public static KeymapAssignmentResult Fail(
        string message,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        bool rolledBack = false,
        KeymapDefinitionStoreSaveStatus saveStatus = KeymapDefinitionStoreSaveStatus.NotAttempted,
        KeymapAssignmentPersistenceStatus reloadStatus = KeymapAssignmentPersistenceStatus.NotAttempted,
        Guid? sessionId = null) =>
        new(
            rolledBack ? KeymapAssignmentStatus.RolledBack : KeymapAssignmentStatus.Failed,
            message,
            functionId,
            physicalInputId,
            RolledBack: rolledBack,
            SaveStatus: saveStatus,
            ReloadStatus: reloadStatus,
            SessionId: sessionId);
}
