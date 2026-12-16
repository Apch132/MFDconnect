using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Session;

/// <summary>
/// Immutable session projection for UI / diagnostics.
/// Configuration identity is referenced; runtime state is never written back into configuration.
/// </summary>
public sealed record SessionSnapshot(
    SessionId SessionId,
    SessionState State,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? StoppedAtUtc,
    DateTimeOffset LastTransitionAtUtc,
    string LastTransition,
    ConfigurationId ConfigurationId,
    string ConfigurationDisplayName,
    UxProfileId ActiveUxProfileId,
    IReadOnlyList<MfdRuntimeInstanceSnapshot> Instances,
    SessionSharedResourcesSnapshot? SharedResources,
    string? StopReason,
    string? FaultReason,
    IReadOnlyList<string> Diagnostics)
{
    public int ReadyInstanceCount => Instances.Count(i => i.LifecycleState == RuntimeInstanceLifecycleState.Ready);

    public int FaultedInstanceCount => Instances.Count(i => i.LifecycleState == RuntimeInstanceLifecycleState.Faulted);

    public int RuntimeInstanceCount => Instances.Count;
}

/// <summary>Fake / placeholder shared session resources (SimConnect etc. later).</summary>
public sealed record SessionSharedResourcesSnapshot(
    string Label,
    bool IsReady,
    IReadOnlyList<string> ResourceKeys);
