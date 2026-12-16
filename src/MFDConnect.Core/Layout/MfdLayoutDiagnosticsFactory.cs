using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>Factory helpers for layout diagnostics snapshots.</summary>
public static class MfdLayoutDiagnosticsFactory
{
    public static MfdLayoutDiagnostics Create(
        MfdLayoutSourceKind source,
        MfdLayoutDefinition? definition,
        MfdLayoutStoreLoadStatus storeStatus,
        bool storeExists,
        string? storePath,
        MfdLayoutValidationResult validation,
        string? fallbackReason = null,
        MfdLayoutStoreSaveStatus saveStatus = MfdLayoutStoreSaveStatus.NotAttempted,
        MfdLayoutStoreResetStatus resetStatus = MfdLayoutStoreResetStatus.NotAttempted,
        MfdLayoutProjectionStatus projectionStatus = MfdLayoutProjectionStatus.NotAttempted,
        bool recoveryTriggered = false,
        string? recoveryReason = null,
        string? backupPath = null,
        bool migrationApplied = false,
        string? migrationSummary = null,
        bool sessionActive = false,
        MfdLayoutCapturePhase capturePhase = MfdLayoutCapturePhase.Idle,
        MfdLayoutCaptureTargetKind? captureTargetKind = null,
        string? selectedPageId = null,
        string? selectedFunctionId = null,
        string? capturedPhysicalInputId = null) =>
        new(
            LayoutId: definition?.Id.Value,
            SchemaVersion: definition?.SchemaVersion ?? MfdLayoutDefinition.CurrentSchemaVersion,
            PhysicalInputCount: definition?.PhysicalInputs.Count ?? 0,
            NavigationSlotCount: definition?.NavigationSlots.Count ?? 0,
            PageAssignmentCount: definition?.PageAssignments.Count ?? 0,
            FunctionAssignmentCount: definition?.FunctionAssignments.Count ?? 0,
            ZoneCount: definition?.EffectiveZones.Count ?? 0,
            ValidationStatus: validation.Status,
            ActiveSource: source,
            LoadedAtUtc: DateTimeOffset.UtcNow,
            LastFallbackReason: fallbackReason,
            StoreStatus: storeStatus,
            StoreExists: storeExists,
            StorePath: storePath,
            ErrorCount: validation.ErrorCount,
            WarningCount: validation.WarningCount,
            SaveStatus: saveStatus,
            ResetStatus: resetStatus,
            ProjectionStatus: projectionStatus,
            RecoveryTriggered: recoveryTriggered,
            RecoveryReason: recoveryReason,
            BackupPath: backupPath,
            MigrationApplied: migrationApplied,
            MigrationSummary: migrationSummary,
            SessionActive: sessionActive,
            CapturePhase: capturePhase,
            CaptureTargetKind: captureTargetKind,
            SelectedPageId: selectedPageId,
            SelectedFunctionId: selectedFunctionId,
            CapturedPhysicalInputId: capturedPhysicalInputId);
}
