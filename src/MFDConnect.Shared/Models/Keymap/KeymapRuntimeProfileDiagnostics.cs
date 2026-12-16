namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Live Runtime diagnostics for Keymap profile lifecycle (load · switch · reload · rollback).
/// Consumed by Launcher / Diagnostics — not shown as MFD configuration UI.
/// </summary>
public sealed record KeymapRuntimeProfileDiagnostics(
    string? ActiveProfileId,
    KeymapDefinitionSourceKind ProfileSource,
    DateTimeOffset? LastReloadUtc,
    long ReloadCount,
    long ReloadFailures,
    long RollbackCount,
    bool FallbackActive,
    KeymapProfileCacheState CacheState,
    KeymapProfileActivationStatus LastActivationStatus = KeymapProfileActivationStatus.Succeeded,
    string? LastError = null,
    bool IsShutdown = false)
{
    public static KeymapRuntimeProfileDiagnostics Empty { get; } = new(
        ActiveProfileId: null,
        ProfileSource: KeymapDefinitionSourceKind.EmbeddedFallback,
        LastReloadUtc: null,
        ReloadCount: 0,
        ReloadFailures: 0,
        RollbackCount: 0,
        FallbackActive: false,
        CacheState: KeymapProfileCacheState.Empty);

    public string ProfileSourceLabel => ProfileSource switch
    {
        KeymapDefinitionSourceKind.Persisted => "UserStore",
        KeymapDefinitionSourceKind.EmbeddedFallback => "EmbeddedDefault",
        KeymapDefinitionSourceKind.Recovery => "Recovery",
        _ => ProfileSource.ToString(),
    };

    public string Summary =>
        $"KeymapProfile active={ActiveProfileId ?? "(none)"}; source={ProfileSourceLabel}; " +
        $"cache={CacheState}; reloads={ReloadCount}; failures={ReloadFailures}; " +
        $"rollbacks={RollbackCount}; fallback={FallbackActive}; shutdown={IsShutdown}; " +
        $"lastStatus={LastActivationStatus}" +
        (LastReloadUtc is null ? string.Empty : $"; lastReload={LastReloadUtc:O}") +
        (string.IsNullOrWhiteSpace(LastError) ? string.Empty : $"; error={LastError}");
}
