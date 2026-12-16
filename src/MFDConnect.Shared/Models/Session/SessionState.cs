namespace MFDConnect.Shared.Models.Session;

/// <summary>
/// Launcher session lifecycle states. Authority: <c>ILauncherSessionOrchestrator</c>.
/// </summary>
public enum SessionState
{
    Idle = 0,
    Starting = 1,
    Running = 2,
    Stopping = 3,
    Stopped = 4,
    Faulted = 5,
}
