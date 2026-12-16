using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>Diagnostics snapshot for the layout load / save / project pipeline.</summary>
public sealed record MfdLayoutDiagnostics(
    string? LayoutId,
    int SchemaVersion,
    int PhysicalInputCount,
    int NavigationSlotCount,
    int PageAssignmentCount,
    int FunctionAssignmentCount,
    int ZoneCount,
    MfdLayoutValidationStatus ValidationStatus,
    MfdLayoutSourceKind ActiveSource = MfdLayoutSourceKind.EmbeddedFallback,
    DateTimeOffset? LoadedAtUtc = null,
    string? LastFallbackReason = null,
    MfdLayoutStoreLoadStatus StoreStatus = MfdLayoutStoreLoadStatus.NotFound,
    bool StoreExists = false,
    string? StorePath = null,
    int ErrorCount = 0,
    int WarningCount = 0,
    MfdLayoutStoreSaveStatus SaveStatus = MfdLayoutStoreSaveStatus.NotAttempted,
    MfdLayoutStoreResetStatus ResetStatus = MfdLayoutStoreResetStatus.NotAttempted,
    MfdLayoutProjectionStatus ProjectionStatus = MfdLayoutProjectionStatus.NotAttempted,
    bool RecoveryTriggered = false,
    string? RecoveryReason = null,
    string? BackupPath = null,
    bool MigrationApplied = false,
    string? MigrationSummary = null,
    bool SessionActive = false,
    MfdLayoutCapturePhase CapturePhase = MfdLayoutCapturePhase.Idle,
    MfdLayoutCaptureTargetKind? CaptureTargetKind = null,
    string? SelectedPageId = null,
    string? SelectedFunctionId = null,
    string? CapturedPhysicalInputId = null)
{
    public string ActiveSourceLabel => ActiveSource switch
    {
        MfdLayoutSourceKind.Persisted => "UserStore",
        MfdLayoutSourceKind.EmbeddedFallback => "EmbeddedDefault",
        MfdLayoutSourceKind.Recovery => "Recovery",
        MfdLayoutSourceKind.Migrated => "Migrated",
        _ => ActiveSource.ToString(),
    };

    public string Summary =>
        $"MfdLayout source={ActiveSourceLabel}; schemaVersion={SchemaVersion}; " +
        $"id={LayoutId ?? "(none)"}; physical={PhysicalInputCount}; " +
        $"nav={NavigationSlotCount}; pages={PageAssignmentCount}; functions={FunctionAssignmentCount}; " +
        $"zones={ZoneCount}; validationStatus={ValidationStatus}; errors={ErrorCount}; warnings={WarningCount}; " +
        $"store={StoreStatus}; save={SaveStatus}; reset={ResetStatus}; projection={ProjectionStatus}" +
        (MigrationApplied ? "; migration=true" : string.Empty) +
        (SessionActive ? $"; capture={CapturePhase}" : string.Empty) +
        (string.IsNullOrWhiteSpace(LastFallbackReason) ? string.Empty : $"; fallback={LastFallbackReason}");
}

/// <summary>Result of <see cref="Contracts.IMfdLayoutDefinitionStore.LoadAsync"/>.</summary>
public sealed record MfdLayoutStoreLoadResult(
    MfdLayoutStoreLoadStatus Status,
    MfdLayoutDefinition? Definition,
    int? DocumentVersion = null,
    string? Message = null,
    string? BackupPath = null,
    bool RecoveryTriggered = false)
{
    public static MfdLayoutStoreLoadResult Loaded(MfdLayoutDefinition definition, int documentVersion) =>
        new(MfdLayoutStoreLoadStatus.Loaded, definition, documentVersion);

    public static MfdLayoutStoreLoadResult NotFound(string? message = null) =>
        new(
            MfdLayoutStoreLoadStatus.NotFound,
            null,
            Message: message ?? "MFD layout definition file not found.");

    public static MfdLayoutStoreLoadResult Corrupted(
        string message,
        string? backupPath = null,
        bool recoveryTriggered = false) =>
        new(
            MfdLayoutStoreLoadStatus.Corrupted,
            null,
            Message: message,
            BackupPath: backupPath,
            RecoveryTriggered: recoveryTriggered);

    public static MfdLayoutStoreLoadResult UnknownVersion(int documentVersion) =>
        new(
            MfdLayoutStoreLoadStatus.UnknownVersion,
            null,
            documentVersion,
            $"Unsupported MFD layout schemaVersion {documentVersion} (supported: {MfdLayoutDefinition.CurrentSchemaVersion}).");

    public static MfdLayoutStoreLoadResult Invalid(
        string message,
        int? documentVersion = null,
        string? backupPath = null,
        bool recoveryTriggered = false) =>
        new(
            MfdLayoutStoreLoadStatus.Invalid,
            null,
            documentVersion,
            message,
            backupPath,
            recoveryTriggered);
}

/// <summary>Result of saving an MFD layout definition.</summary>
public sealed record MfdLayoutStoreSaveResult(
    MfdLayoutStoreSaveStatus Status,
    string? Message = null,
    string? BackupPath = null,
    int ErrorCount = 0,
    int WarningCount = 0)
{
    public bool Succeeded => Status == MfdLayoutStoreSaveStatus.Succeeded;

    public static MfdLayoutStoreSaveResult Ok(string? message = null, string? backupPath = null) =>
        new(MfdLayoutStoreSaveStatus.Succeeded, message ?? "MFD layout definition saved.", backupPath);

    public static MfdLayoutStoreSaveResult RejectedInvalid(string message, int errorCount, int warningCount = 0) =>
        new(MfdLayoutStoreSaveStatus.RejectedInvalid, message, ErrorCount: errorCount, WarningCount: warningCount);

    public static MfdLayoutStoreSaveResult Failed(string message) =>
        new(MfdLayoutStoreSaveStatus.Failed, message);
}

/// <summary>Result of resetting the layout store.</summary>
public sealed record MfdLayoutStoreResetResult(
    MfdLayoutStoreResetStatus Status,
    MfdLayoutDefinition? Definition = null,
    string? Message = null,
    string? BackupPath = null)
{
    public bool Succeeded => Status == MfdLayoutStoreResetStatus.Succeeded;

    public static MfdLayoutStoreResetResult Ok(
        MfdLayoutDefinition definition,
        string? message = null,
        string? backupPath = null) =>
        new(
            MfdLayoutStoreResetStatus.Succeeded,
            definition,
            message ?? "MFD layout definition reset to embedded default.",
            backupPath);

    public static MfdLayoutStoreResetResult Cleared(string? message = null, string? backupPath = null) =>
        new(
            MfdLayoutStoreResetStatus.Succeeded,
            Definition: null,
            Message: message ?? "MFD layout definition file archived and removed.",
            BackupPath: backupPath);

    public static MfdLayoutStoreResetResult Failed(string message) =>
        new(MfdLayoutStoreResetStatus.Failed, Message: message);
}
