namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Per-group multi-rate collector lifecycle (010.2C).
/// A group becomes <see cref="Active"/> only after at least one successful response.
/// </summary>
public enum SimConnectGroupLifecycleState
{
    Planned = 0,
    Defining = 1,
    Defined = 2,
    Requesting = 3,
    Active = 4,
    CoolingDown = 5,
    Faulted = 6,
    Unsupported = 7,
    Stopped = 8,
}

/// <summary>Runtime diagnostics for one functional catalogue group.</summary>
public sealed record SimConnectGroupRuntimeState(
    SimVarFunctionalGroup Group,
    SimConnectGroupLifecycleState State,
    uint? DefinitionId,
    uint? RequestId,
    DateTimeOffset? LastRequestUtc,
    DateTimeOffset? LastResponseUtc,
    string? LastError,
    int AvailableValueCount,
    int ConnectionGeneration);
