namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Raw telemetry cell prior to normalization and DTO mapping.
/// <see cref="Value"/> is meaningful only when <see cref="Presence"/> is <see cref="RawTelemetryValuePresence.Received"/>.
/// </summary>
internal readonly record struct RawTelemetryValue<T>(
    RawTelemetryValuePresence Presence,
    T Value,
    DateTimeOffset? ReceivedAtUtc,
    TimeProvider? Clock = null, long Tick = 0, TimeSpan? Window = null)
{
    public bool HasReceivedValue => Presence == RawTelemetryValuePresence.Received;

    public static RawTelemetryValue<T> Received(T value, DateTimeOffset receivedAtUtc) =>
        new(RawTelemetryValuePresence.Received, value, receivedAtUtc);

    public static RawTelemetryValue<T> Absent() =>
        new(RawTelemetryValuePresence.Absent, default!, null);

    public static RawTelemetryValue<T> Invalid(DateTimeOffset? observedAtUtc = null) =>
        new(RawTelemetryValuePresence.Invalid, default!, observedAtUtc);

    public static RawTelemetryValue<T> Unsupported() =>
        new(RawTelemetryValuePresence.Unsupported, default!, null);

    public static RawTelemetryValue<T> TemporarilyUnavailable(DateTimeOffset? observedAtUtc = null) =>
        new(RawTelemetryValuePresence.TemporarilyUnavailable, default!, observedAtUtc);
}
