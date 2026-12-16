namespace MFDConnect.Shared.Models.Session;

/// <summary>Per-instance runtime lifecycle (independent of other instances).</summary>
public enum RuntimeInstanceLifecycleState
{
    Pending = 0,
    Creating = 1,
    Ready = 2,
    Faulted = 3,
    Stopping = 4,
    Stopped = 5,
}
