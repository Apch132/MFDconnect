using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Central typed SimVar catalogue — independent of MFD pages.
/// Consumed by the SimConnect adapter and diagnostics.
/// </summary>
public interface ISimVarCatalog
{
    IReadOnlyList<SimVarDefinition> All { get; }

    IReadOnlyList<SimVarFunctionalGroup> Groups { get; }

    bool TryGet(string id, out SimVarDefinition definition);

    IReadOnlyList<SimVarDefinition> ByGroup(SimVarFunctionalGroup group);

    IReadOnlyList<SimVarDefinition> ByCadence(SimVarCollectionCadence cadence);

    /// <summary>Periodic definitions due for sampling at <paramref name="utcNow"/>.</summary>
    IReadOnlyList<SimVarDefinition> DuePeriodic(
        DateTimeOffset utcNow,
        IReadOnlyDictionary<string, DateTimeOffset> lastCollectedUtcById);
}
