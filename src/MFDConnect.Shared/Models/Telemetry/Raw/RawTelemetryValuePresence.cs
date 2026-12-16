namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Presence of a raw telemetry cell before mapping to public <see cref="TelemetryValueQuality"/>.
/// Internal ingress model — not for UI.
/// </summary>
internal enum RawTelemetryValuePresence
{
    /// <summary>A value was received from the transport.</summary>
    Received = 0,

    /// <summary>No value in this frame (never arrived for this field).</summary>
    Absent = 1,

    /// <summary>Transport delivered a value that failed validation (NaN, Infinity, out of range).</summary>
    Invalid = 2,

    /// <summary>Capability matrix: field is not supported for this session/aircraft.</summary>
    Unsupported = 3,

    /// <summary>Temporarily unavailable (gap) while the link may still be live.</summary>
    TemporarilyUnavailable = 4,
}
