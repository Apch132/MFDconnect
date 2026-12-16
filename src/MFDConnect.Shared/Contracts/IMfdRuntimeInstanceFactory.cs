using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Creates one runtime MFD instance from a plan entry.
/// 004.4: fake / in-memory — no windows, SDK, or Windows API.
/// </summary>
public interface IMfdRuntimeInstanceFactory
{
    Task<IMfdRuntimeInstance> CreateAsync(
        PlannedMfdInstance planned,
        ISessionSharedResources sharedResources,
        CancellationToken cancellationToken);
}

/// <summary>Owned runtime instance (cleanup on Stop).</summary>
public interface IMfdRuntimeInstance : IAsyncDisposable
{
    MfdRuntimeInstanceSnapshot Snapshot { get; }

    /// <summary>Raised when live window diagnostics change (e.g. user Closed).</summary>
    event EventHandler? SnapshotChanged;

    Task StopAsync(CancellationToken cancellationToken);
}
