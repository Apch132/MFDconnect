namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Aircraft / session capability profile derived from catalogue observations.
/// Adapts engine/tank/circuit/station counts without restarting the application.
/// </summary>
public sealed record AircraftCapabilitySnapshot(
    string? AircraftTitle,
    string? AtcId,
    int? EngineCount,
    int? EngineType,
    int? FuelTankCount,
    int? ElectricalCircuitCount,
    int? PayloadStationCount,
    IReadOnlySet<SimVarFunctionalGroup> AvailableGroups,
    IReadOnlySet<SimVarFunctionalGroup> PartialGroups,
    DateTimeOffset ObservedAtUtc)
{
    public static AircraftCapabilitySnapshot Empty(DateTimeOffset observedAtUtc) =>
        new(
            AircraftTitle: null,
            AtcId: null,
            EngineCount: null,
            EngineType: null,
            FuelTankCount: null,
            ElectricalCircuitCount: null,
            PayloadStationCount: null,
            AvailableGroups: new HashSet<SimVarFunctionalGroup>(),
            PartialGroups: new HashSet<SimVarFunctionalGroup>(),
            ObservedAtUtc: observedAtUtc);

    public bool IdentityChanged(AircraftCapabilitySnapshot? previous)
    {
        if (previous is null)
        {
            return AircraftTitle is not null || AtcId is not null;
        }

        return !string.Equals(AircraftTitle, previous.AircraftTitle, StringComparison.Ordinal)
            || !string.Equals(AtcId, previous.AtcId, StringComparison.Ordinal)
            || EngineCount != previous.EngineCount
            || EngineType != previous.EngineType;
    }
}
