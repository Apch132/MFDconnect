namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>One-shot telemetry edge distinct from the periodic aircraft snapshot.</summary>
public sealed record TelemetryEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    TelemetryEventKind Kind,
    string? Detail = null);
