namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>Monotonic snapshot metadata for ordering and freshness diagnostics.</summary>
public sealed record TelemetrySnapshotMetadata(
    long Sequence,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset? SourceTimestampUtc,
    double? SourcePublishHz)
{
    public int AcquisitionGeneration { get; init; }
    public long MotionSequence { get; init; }
}
