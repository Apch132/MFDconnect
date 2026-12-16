using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Host bridge between projected map state and the WebView2 / MapLibre surface (010.2 / 011.1).
/// Implementations live in UI; Core never references WebView2 or MapLibre.
/// </summary>
public interface IMapBridge : IAsyncDisposable
{
    MapHostLifecycleState Lifecycle { get; }

    string? LastDiagnostic { get; }

    event EventHandler? LifecycleChanged;

    event EventHandler<string>? DiagnosticRaised;

    /// <summary>
    /// Apply a projection snapshot to the map host.
    /// Must not reload the full map for a position tick.
    /// Returns false when skipped (not ready, disposed, or duplicate within epsilon).
    /// </summary>
    bool TryApplyProjection(MapProjectionSnapshot snapshot);

    /// <summary>
    /// Apply a coalesced runtime frame (ownship + trail + mode + theme + provider + overlays).
    /// Incremental: theme / provider / trail / overlay messages are sent only when their revision changes.
    /// Must not reload HTML for a tick. Returns false when the host is not ready.
    /// </summary>
    bool TryApplyRuntime(MapRuntimeFrame frame);

    /// <summary>Request a full HTML reload (diagnostics / recovery).</summary>
    Task ReloadAsync(CancellationToken cancellationToken = default);
}
