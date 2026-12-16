namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Live Runtime diagnostics for the HID → Keymap → Builder dispatch chain.
/// Consumed by Launcher / Diagnostics — not shown as MFD configuration UI.
/// </summary>
public sealed record KeymapRuntimeBridgeDiagnostics(
    string? ActiveProfileId,
    string? LastPhysicalInputId,
    string? LastInputKind,
    string? LastInputValue,
    string? LastResolvedFunctionId,
    KeymapDispatchStatus LastDispatchStatus,
    long ResolvedCount,
    long UnresolvedCount,
    long ConflictCount,
    long DisabledBindingCount,
    long FallbackCount,
    bool HidConnected,
    string? LastHidError,
    string? LastDispatchError,
    bool IsArmed = false,
    DateTimeOffset? LastInputUtc = null)
{
    public static KeymapRuntimeBridgeDiagnostics Empty { get; } = new(
        ActiveProfileId: null,
        LastPhysicalInputId: null,
        LastInputKind: null,
        LastInputValue: null,
        LastResolvedFunctionId: null,
        LastDispatchStatus: KeymapDispatchStatus.NotAttempted,
        ResolvedCount: 0,
        UnresolvedCount: 0,
        ConflictCount: 0,
        DisabledBindingCount: 0,
        FallbackCount: 0,
        HidConnected: false,
        LastHidError: null,
        LastDispatchError: null);

    public string Summary =>
        $"KeymapBridge armed={IsArmed}; profile={ActiveProfileId ?? "(none)"}; " +
        $"hidConnected={HidConnected}; lastInput={LastPhysicalInputId ?? "(none)"}; " +
        $"kind={LastInputKind ?? "-"}; value={LastInputValue ?? "-"}; " +
        $"function={LastResolvedFunctionId ?? "(none)"}; status={LastDispatchStatus}; " +
        $"resolved={ResolvedCount}; unresolved={UnresolvedCount}; conflicts={ConflictCount}; " +
        $"disabled={DisabledBindingCount}; fallbacks={FallbackCount}" +
        (string.IsNullOrWhiteSpace(LastHidError) ? string.Empty : $"; hidError={LastHidError}") +
        (string.IsNullOrWhiteSpace(LastDispatchError) ? string.Empty : $"; dispatchError={LastDispatchError}");
}
