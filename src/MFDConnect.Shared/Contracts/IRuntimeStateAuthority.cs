using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Single source of truth for runtime session + telemetry status projected to UI (008.6F).
/// </summary>
public interface IRuntimeStateAuthority
{
    /// <summary>Latest coherent snapshot (monotonic <see cref="RuntimeStateSnapshot.Sequence"/>).</summary>
    RuntimeStateSnapshot Current { get; }

    /// <summary>
    /// Raised after a newer snapshot is published. May fire off the UI thread —
    /// UI subscribers must marshal via <see cref="IUiThreadMarshaler"/>.
    /// </summary>
    event EventHandler<RuntimeStateSnapshot>? SnapshotChanged;
}
