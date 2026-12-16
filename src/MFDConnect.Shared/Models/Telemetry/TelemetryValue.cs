namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Immutable quality-wrapped telemetry cell.
/// <see cref="Value"/> is meaningful only when <see cref="HasValue"/> is true
/// (<see cref="TelemetryValueQuality.Current"/> or <see cref="TelemetryValueQuality.Stale"/>).
/// </summary>
public readonly record struct TelemetryValue<T>(
    TelemetryValueQuality Quality,
    T Value,
    DateTimeOffset? ReceivedAtUtc)
{
    /// <summary>
    /// True when a real sample is carried. False for never-received / unavailable / unsupported /
    /// not-implemented — callers must not treat <see cref="Value"/> as a live reading.
    /// </summary>
    public bool HasValue =>
        Quality is TelemetryValueQuality.Current or TelemetryValueQuality.Stale;

    public static TelemetryValue<T> NeverReceived() =>
        new(TelemetryValueQuality.NeverReceived, default!, null);

    public static TelemetryValue<T> Current(T value, DateTimeOffset receivedAtUtc) =>
        new(TelemetryValueQuality.Current, value, receivedAtUtc);

    public static TelemetryValue<T> Stale(T value, DateTimeOffset receivedAtUtc) =>
        new(TelemetryValueQuality.Stale, value, receivedAtUtc);

    public static TelemetryValue<T> Unavailable(DateTimeOffset? observedAtUtc = null) =>
        new(TelemetryValueQuality.Unavailable, default!, observedAtUtc);

    public static TelemetryValue<T> Unsupported() =>
        new(TelemetryValueQuality.Unsupported, default!, null);

    public static TelemetryValue<T> NotImplemented() =>
        new(TelemetryValueQuality.NotImplemented, default!, null);
}
