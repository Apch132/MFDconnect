namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Bounded multi-cadence collection metrics for diagnostics (009.5 / 010.2A / 010.2C).
/// </summary>
public sealed record SimConnectCollectionMetrics(
    int PlannedByRealtime,
    int PlannedByFast,
    int PlannedByNormal,
    int PlannedBySlow,
    int PlannedOnConnect,
    int PlannedOnAircraftChanged,
    int SucceededThisCycle,
    int TimedOutThisCycle,
    int FaultedThisCycle,
    int SkippedLateCycles,
    TimeSpan LastCycleDuration,
    DateTimeOffset? LastCycleUtc,
    string? LastNamedError,
    int CatalogDefinitionCount,
    int ActiveGroupCount,
    string? AircraftTitle,
    string? AtcId,
    int? EngineCount,
    int? FuelTankCount,
    int? PayloadStationCount,
    int ConnectionGeneration = 0,
    int CollectedThisCycle = 0,
    int DeferredThisCycle = 0,
    string? LastTransportDiagnostic = null,
    uint? LastExceptionSendId = null,
    int? LastExceptionIndex = null,
    string? LastCorrelatedOperation = null,
    string? LastExceptionIndexMeaning = null,
    IReadOnlyList<SimConnectGroupRuntimeState>? GroupStates = null)
{
    public static SimConnectCollectionMetrics Empty { get; } = new(
        PlannedByRealtime: 0,
        PlannedByFast: 0,
        PlannedByNormal: 0,
        PlannedBySlow: 0,
        PlannedOnConnect: 0,
        PlannedOnAircraftChanged: 0,
        SucceededThisCycle: 0,
        TimedOutThisCycle: 0,
        FaultedThisCycle: 0,
        SkippedLateCycles: 0,
        LastCycleDuration: TimeSpan.Zero,
        LastCycleUtc: null,
        LastNamedError: null,
        CatalogDefinitionCount: 0,
        ActiveGroupCount: 0,
        AircraftTitle: null,
        AtcId: null,
        EngineCount: null,
        FuelTankCount: null,
        PayloadStationCount: null,
        ConnectionGeneration: 0,
        CollectedThisCycle: 0,
        DeferredThisCycle: 0,
        LastTransportDiagnostic: null,
        LastExceptionSendId: null,
        LastExceptionIndex: null,
        LastCorrelatedOperation: null,
        LastExceptionIndexMeaning: null,
        GroupStates: null);

    public int PlannedThisCycle =>
        PlannedByRealtime
        + PlannedByFast
        + PlannedByNormal
        + PlannedBySlow
        + PlannedOnConnect
        + PlannedOnAircraftChanged;
}
