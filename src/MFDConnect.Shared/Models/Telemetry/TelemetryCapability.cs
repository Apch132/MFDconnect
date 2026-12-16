namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>Declared feature / variable capability for honest UI and command gating.</summary>
public sealed record TelemetryCapability(
    string FeatureId,
    CompatibilityKind Compatibility,
    TelemetryCategory? Category = null,
    string? DisplayName = null,
    string? Notes = null);
