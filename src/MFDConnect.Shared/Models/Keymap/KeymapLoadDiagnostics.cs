namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Diagnostics snapshot for the Keymap load / save / reset pipeline.
/// Does not expose secrets or raw stack traces.
/// </summary>
public sealed record KeymapLoadDiagnostics(
    string? ActiveProfileId,
    int BindingCount,
    int ResolvedBindingCount,
    int UnresolvedBindingCount,
    int ConflictCount,
    int FallbackCount,
    int SchemaVersion,
    KeymapValidationStatus ValidationStatus,
    KeymapDefinitionSourceKind ActiveSource = KeymapDefinitionSourceKind.EmbeddedFallback,
    DateTimeOffset? LoadedAtUtc = null,
    string? LastFallbackReason = null,
    KeymapDefinitionStoreLoadStatus StoreStatus = KeymapDefinitionStoreLoadStatus.NotFound,
    bool StoreExists = false,
    string? StorePath = null,
    int ErrorCount = 0,
    int WarningCount = 0,
    KeymapDefinitionStoreSaveStatus SaveStatus = KeymapDefinitionStoreSaveStatus.NotAttempted,
    KeymapDefinitionStoreResetStatus ResetStatus = KeymapDefinitionStoreResetStatus.NotAttempted,
    bool RecoveryTriggered = false,
    string? RecoveryReason = null,
    string? BackupPath = null)
{
    public string ActiveSourceLabel => ActiveSource switch
    {
        KeymapDefinitionSourceKind.Persisted => "UserStore",
        KeymapDefinitionSourceKind.EmbeddedFallback => "EmbeddedDefault",
        KeymapDefinitionSourceKind.Recovery => "Recovery",
        _ => ActiveSource.ToString(),
    };

    public string Summary =>
        $"Keymap source={ActiveSourceLabel}; schemaVersion={SchemaVersion}; " +
        $"activeProfile={ActiveProfileId ?? "(none)"}; bindings={BindingCount}; " +
        $"resolved={ResolvedBindingCount}; unresolved={UnresolvedBindingCount}; " +
        $"conflicts={ConflictCount}; fallbacks={FallbackCount}; " +
        $"validationStatus={ValidationStatus}; errors={ErrorCount}; warnings={WarningCount}; " +
        $"store={StoreStatus}; save={SaveStatus}; reset={ResetStatus}" +
        (RecoveryTriggered ? $"; recovery=true" : string.Empty) +
        (string.IsNullOrWhiteSpace(RecoveryReason) ? string.Empty : $"; recoveryReason={RecoveryReason}") +
        (string.IsNullOrWhiteSpace(BackupPath) ? string.Empty : $"; backup={BackupPath}") +
        (string.IsNullOrWhiteSpace(LastFallbackReason) ? string.Empty : $"; fallback={LastFallbackReason}");
}

/// <summary>Result of <see cref="Contracts.IKeymapDefinitionStore.LoadAsync"/>.</summary>
public sealed record KeymapDefinitionStoreLoadResult(
    KeymapDefinitionStoreLoadStatus Status,
    KeymapDefinition? Definition,
    int? DocumentVersion = null,
    string? Message = null,
    string? BackupPath = null,
    bool RecoveryTriggered = false)
{
    public static KeymapDefinitionStoreLoadResult Loaded(KeymapDefinition definition, int documentVersion) =>
        new(KeymapDefinitionStoreLoadStatus.Loaded, definition, documentVersion);

    public static KeymapDefinitionStoreLoadResult NotFound(string? message = null) =>
        new(
            KeymapDefinitionStoreLoadStatus.NotFound,
            null,
            Message: message ?? "Keymap definition file not found.");

    public static KeymapDefinitionStoreLoadResult Corrupted(
        string message,
        string? backupPath = null,
        bool recoveryTriggered = false) =>
        new(
            KeymapDefinitionStoreLoadStatus.Corrupted,
            null,
            Message: message,
            BackupPath: backupPath,
            RecoveryTriggered: recoveryTriggered);

    public static KeymapDefinitionStoreLoadResult UnknownVersion(int documentVersion) =>
        new(
            KeymapDefinitionStoreLoadStatus.UnknownVersion,
            null,
            documentVersion,
            $"Unsupported Keymap schemaVersion {documentVersion} (supported: {KeymapDefinition.CurrentSchemaVersion}).");

    public static KeymapDefinitionStoreLoadResult Invalid(
        string message,
        int? documentVersion = null,
        string? backupPath = null,
        bool recoveryTriggered = false) =>
        new(
            KeymapDefinitionStoreLoadStatus.Invalid,
            null,
            documentVersion,
            message,
            backupPath,
            recoveryTriggered);
}

/// <summary>Result of saving a Keymap definition.</summary>
public sealed record KeymapDefinitionStoreSaveResult(
    KeymapDefinitionStoreSaveStatus Status,
    string? Message = null,
    string? BackupPath = null,
    int ErrorCount = 0,
    int WarningCount = 0)
{
    public bool Succeeded => Status == KeymapDefinitionStoreSaveStatus.Succeeded;

    public static KeymapDefinitionStoreSaveResult Ok(string? message = null, string? backupPath = null) =>
        new(KeymapDefinitionStoreSaveStatus.Succeeded, message ?? "Keymap definition saved.", backupPath);

    public static KeymapDefinitionStoreSaveResult RejectedInvalid(string message, int errorCount, int warningCount = 0) =>
        new(KeymapDefinitionStoreSaveStatus.RejectedInvalid, message, ErrorCount: errorCount, WarningCount: warningCount);

    public static KeymapDefinitionStoreSaveResult Failed(string message) =>
        new(KeymapDefinitionStoreSaveStatus.Failed, message);
}

/// <summary>Result of resetting the Keymap store to the embedded default.</summary>
public sealed record KeymapDefinitionStoreResetResult(
    KeymapDefinitionStoreResetStatus Status,
    KeymapDefinition? Definition = null,
    string? Message = null,
    string? BackupPath = null)
{
    public bool Succeeded => Status == KeymapDefinitionStoreResetStatus.Succeeded;

    public static KeymapDefinitionStoreResetResult Ok(
        KeymapDefinition definition,
        string? message = null,
        string? backupPath = null) =>
        new(
            KeymapDefinitionStoreResetStatus.Succeeded,
            definition,
            message ?? "Keymap definition reset to embedded default.",
            backupPath);

    public static KeymapDefinitionStoreResetResult Cleared(string? message = null, string? backupPath = null) =>
        new(
            KeymapDefinitionStoreResetStatus.Succeeded,
            Definition: null,
            Message: message ?? "Keymap definition file archived and removed.",
            BackupPath: backupPath);

    public static KeymapDefinitionStoreResetResult Failed(string message) =>
        new(KeymapDefinitionStoreResetStatus.Failed, Message: message);
}
