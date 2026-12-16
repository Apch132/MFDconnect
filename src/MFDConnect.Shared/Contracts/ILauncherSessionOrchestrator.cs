using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Sole authority for launcher session lifecycle: Start, Stop, state, runtime instances, cleanup.
/// ViewModels project this surface — they must not own the state machine.
/// </summary>
public interface ILauncherSessionOrchestrator
{
    SessionState State { get; }

    string StatusLabel { get; }

    /// <summary>Latest session projection; may retain diagnostics after Stop / Faulted.</summary>
    SessionSnapshot? CurrentSession { get; }

    SessionStartResult? LastStartResult { get; }

    SessionStopResult? LastStopResult { get; }

    bool CanStart { get; }

    bool CanStop { get; }

    event EventHandler? StateChanged;

    Task<SessionStartResult> StartAsync(CancellationToken cancellationToken = default);

    Task<SessionStopResult> StopAsync(CancellationToken cancellationToken = default);
}
