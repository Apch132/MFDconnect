using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Session;

/// <summary>Immutable projection of one runtime MFD instance.</summary>
public sealed record MfdRuntimeInstanceSnapshot(
    MfdRuntimeInstanceId RuntimeId,
    MfdInstanceId ConfigurationInstanceId,
    string DisplayName,
    RuntimeInstanceLifecycleState LifecycleState,
    string? CurrentDestinationKey,
    string DisplayAvailabilityStatus,
    string HardwareAvailabilityStatus,
    string CreationStatus,
    string? LocalError,
    DateTimeOffset CreatedAtUtc,
    bool WindowCreated = false,
    string? Hwnd = null,
    string? AppWindowId = null,
    int? DispatcherThreadId = null,
    string? TargetDisplay = null,
    string? RequestedBounds = null,
    string? AppliedBounds = null,
    bool IsVisible = false,
    bool IsClosed = false,
    string? LastWindowTransition = null,
    string? LastWindowError = null,
    bool PlacementFallbackUsed = false)
{
    /// <summary>One-line window truth for Diagnostics (logical Ready ≠ visual proof).</summary>
    public string WindowDiagnosticsSummary =>
        $"Win={WindowCreated} Vis={IsVisible} Closed={IsClosed} Fallback={PlacementFallbackUsed}"
        + $" · HWND={Hwnd ?? "—"} · AppWin={AppWindowId ?? "—"}"
        + $" · tid={DispatcherThreadId?.ToString() ?? "—"}"
        + $" · tgt={TargetDisplay ?? "—"}"
        + $" · req={RequestedBounds ?? "—"}"
        + $" · app={AppliedBounds ?? "—"}"
        + $" · last={LastWindowTransition ?? "—"}"
        + (string.IsNullOrWhiteSpace(LastWindowError) ? string.Empty : $" · err={LastWindowError}");
}
