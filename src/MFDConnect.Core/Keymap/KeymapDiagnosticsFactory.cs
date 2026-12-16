using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>Builds <see cref="KeymapLoadDiagnostics"/> snapshots for the load / save / reset pipeline.</summary>
internal static class KeymapDiagnosticsFactory
{
    public static KeymapLoadDiagnostics Create(
        KeymapDefinitionSourceKind source,
        KeymapDefinition? definition,
        KeymapDefinitionStoreLoadStatus storeStatus,
        bool storeExists,
        string? storePath,
        KeymapValidationResult validation,
        string? fallbackReason = null,
        int? documentVersionOverride = null,
        bool recoveryTriggered = false,
        string? recoveryReason = null,
        string? backupPath = null,
        KeymapDefinitionStoreSaveStatus saveStatus = KeymapDefinitionStoreSaveStatus.NotAttempted,
        KeymapDefinitionStoreResetStatus resetStatus = KeymapDefinitionStoreResetStatus.NotAttempted)
    {
        KeymapProfile? profile = null;
        if (definition is not null)
        {
            definition.TryGetActiveProfile(out profile);
        }

        var bindingCount = profile?.Bindings.Count ?? 0;
        var enabled = profile?.Bindings.Count(b => b.IsEnabled) ?? 0;
        var unresolved = bindingCount - enabled;
        var conflicts = validation.Issues.Count(i => i.Code is "KMP_BINDING_DUP" or "KMP_PRIORITY_CONFLICT");
        var fallbacks = profile?.Bindings.Count(b =>
            b.Origin is KeymapBindingOrigin.Fallback or KeymapBindingOrigin.Migration) ?? 0;
        if (!string.IsNullOrWhiteSpace(fallbackReason) || recoveryTriggered)
        {
            fallbacks++;
        }

        return new KeymapLoadDiagnostics(
            ActiveProfileId: profile?.Id.Value,
            BindingCount: bindingCount,
            ResolvedBindingCount: enabled,
            UnresolvedBindingCount: Math.Max(0, unresolved),
            ConflictCount: conflicts,
            FallbackCount: fallbacks,
            SchemaVersion: documentVersionOverride
                ?? definition?.SchemaVersion
                ?? KeymapDefinition.CurrentSchemaVersion,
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
            RecoveryTriggered: recoveryTriggered,
            RecoveryReason: recoveryReason,
            BackupPath: backupPath);
    }
}
