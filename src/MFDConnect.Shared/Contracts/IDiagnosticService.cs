using MFDConnect.Shared.Models;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Diagnostics surface for the Launcher (providers, services, runtime logs).
/// </summary>
public interface IDiagnosticService
{
    /// <summary>
    /// Connection-oriented status label (generic; not tied to a concrete adapter).
    /// </summary>
    string ConnectionStatusLabel { get; }

    /// <summary>
    /// Raised when projected diagnostics may have changed (telemetry / session).
    /// UI refreshes labels — does not poll.
    /// </summary>
    event EventHandler? Changed;

    IReadOnlyList<ComponentStatus> GetProviderStatuses();

    IReadOnlyList<ComponentStatus> GetServiceStatuses();

    IReadOnlyList<DiagnosticLogEntry> GetRecentLogs();
}
