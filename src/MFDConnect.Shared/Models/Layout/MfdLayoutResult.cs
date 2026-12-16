using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>Result of a layout service operation (assign · capture · apply · migrate).</summary>
public sealed record MfdLayoutResult(
    MfdLayoutOperationStatus Status,
    string? Message = null,
    string? PageId = null,
    string? FunctionId = null,
    PhysicalInputId? PhysicalInputId = null,
    MfdLayoutDefinition? Layout = null,
    KeymapDefinition? ProjectedKeymap = null,
    MfdLayoutValidationResult? Validation = null,
    bool RolledBack = false,
    bool MigrationApplied = false,
    MfdLayoutStoreSaveStatus SaveStatus = MfdLayoutStoreSaveStatus.NotAttempted,
    MfdLayoutProjectionStatus ProjectionStatus = MfdLayoutProjectionStatus.NotAttempted,
    Guid? SessionId = null)
{
    public bool Succeeded => Status == MfdLayoutOperationStatus.Succeeded;

    public static MfdLayoutResult Ok(
        string? message = null,
        string? pageId = null,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        MfdLayoutDefinition? layout = null,
        KeymapDefinition? projectedKeymap = null,
        MfdLayoutValidationResult? validation = null,
        bool migrationApplied = false,
        MfdLayoutStoreSaveStatus saveStatus = MfdLayoutStoreSaveStatus.Succeeded,
        MfdLayoutProjectionStatus projectionStatus = MfdLayoutProjectionStatus.Succeeded,
        Guid? sessionId = null) =>
        new(
            MfdLayoutOperationStatus.Succeeded,
            message ?? "MFD layout operation applied.",
            pageId,
            functionId,
            physicalInputId,
            layout,
            projectedKeymap,
            validation,
            MigrationApplied: migrationApplied,
            SaveStatus: saveStatus,
            ProjectionStatus: projectionStatus,
            SessionId: sessionId);

    public static MfdLayoutResult Reject(
        string message,
        string? pageId = null,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        MfdLayoutValidationResult? validation = null,
        Guid? sessionId = null) =>
        new(
            MfdLayoutOperationStatus.Rejected,
            message,
            pageId,
            functionId,
            physicalInputId,
            Validation: validation,
            SessionId: sessionId);

    public static MfdLayoutResult Fail(
        string message,
        string? pageId = null,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        bool rolledBack = false,
        MfdLayoutStoreSaveStatus saveStatus = MfdLayoutStoreSaveStatus.NotAttempted,
        MfdLayoutProjectionStatus projectionStatus = MfdLayoutProjectionStatus.NotAttempted,
        Guid? sessionId = null) =>
        new(
            rolledBack ? MfdLayoutOperationStatus.RolledBack : MfdLayoutOperationStatus.Failed,
            message,
            pageId,
            functionId,
            physicalInputId,
            RolledBack: rolledBack,
            SaveStatus: saveStatus,
            ProjectionStatus: projectionStatus,
            SessionId: sessionId);

    public static MfdLayoutResult Waiting(
        string message,
        string? pageId = null,
        string? functionId = null,
        Guid? sessionId = null) =>
        new(
            MfdLayoutOperationStatus.WaitingForInput,
            message,
            pageId,
            functionId,
            SessionId: sessionId);

    public static MfdLayoutResult Candidate(
        string message,
        PhysicalInputId physicalInputId,
        string? pageId = null,
        string? functionId = null,
        Guid? sessionId = null) =>
        new(
            MfdLayoutOperationStatus.CandidateReady,
            message,
            pageId,
            functionId,
            physicalInputId,
            SessionId: sessionId);
}

/// <summary>Public snapshot of an active layout location-capture session.</summary>
public sealed record MfdLayoutCaptureSessionState(
    Guid SessionId,
    MfdLayoutCapturePhase Phase,
    MfdLayoutCaptureTargetKind TargetKind,
    string? PageId,
    string? FunctionId,
    string? SubPageId,
    PhysicalInputId? CapturedPhysicalInputId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? ExpiresAtUtc);
