namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// TEMPORARY diagnostic probe (016.7.1A) — ValueBag / residual catalogue triage.
/// Not a permanent product contract; remove after engine-chain field diagnosis.
/// </summary>
public sealed record TelemetryBagProbeSnapshot(
    DateTimeOffset CapturedAtUtc,
    bool HasRealtimeCache,
    bool ResidualCatalogScheduled,
    bool ResidualCatalogRunning,
    DateTimeOffset? LastResidualCatalogUtc,
    int ResidualKickCount,
    int TotalBagKeys,
    int EnginesPrefixCount,
    int ControlsPrefixCount,
    int WeatherPrefixCount,
    int FuelPrefixCount,
    int ElectricalPrefixCount,
    int GearPrefixCount,
    int SystemsPrefixCount,
    IReadOnlyList<TelemetryBagProbeEngineKey> EngineKeysSample,
    string? LastResidualCatalogFault,
    string TriageHint)
{
    public static TelemetryBagProbeSnapshot Unavailable(DateTimeOffset at) =>
        new(
            CapturedAtUtc: at,
            HasRealtimeCache: false,
            ResidualCatalogScheduled: false,
            ResidualCatalogRunning: false,
            LastResidualCatalogUtc: null,
            ResidualKickCount: 0,
            TotalBagKeys: 0,
            EnginesPrefixCount: 0,
            ControlsPrefixCount: 0,
            WeatherPrefixCount: 0,
            FuelPrefixCount: 0,
            ElectricalPrefixCount: 0,
            GearPrefixCount: 0,
            SystemsPrefixCount: 0,
            EngineKeysSample: Array.Empty<TelemetryBagProbeEngineKey>(),
            LastResidualCatalogFault: null,
            TriageHint: "probe-unavailable");
}

/// <summary>One engine-related bag key observation for the temporary probe.</summary>
public sealed record TelemetryBagProbeEngineKey(
    string Key,
    string Quality,
    double? AgeSeconds,
    string? ValuePreview,
    string? Fault);
