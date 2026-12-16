namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Thread-safe push port for raw telemetry frames (latest-wins).
/// Fake and SimConnect sources share this pipeline shape — no SDK types.
/// </summary>
internal interface IRawTelemetryIngress
{
    /// <summary>Pushes a frame; newer frames replace older ones (coalesce).</summary>
    void Submit(RawTelemetryFrame frame, CancellationToken cancellationToken = default);

    /// <summary>Peeks the latest submitted frame without clearing it.</summary>
    bool TryGetLatest(out RawTelemetryFrame frame);

    long SubmitCount { get; }

    /// <summary>Frames replaced by a newer submit before publish consumed them.</summary>
    long CoalescedDropCount { get; }

    void Clear();
}
