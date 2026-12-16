namespace MFDConnect.Shared.Contracts.Weather;

/// <summary>
/// Placeholder contract for a future weather-radar overlay on MAP / ENVIRONMENT surfaces (010.0+).
/// No MapLibre binding, no SimConnect UI access, and no rendering implementation in 010.0.
/// </summary>
public interface IWeatherRadarOverlayContract
{
    /// <summary>True when a radar overlay provider is registered and ready to supply tiles/frames.</summary>
    bool IsAvailable { get; }

    /// <summary>Human-readable capability label (e.g. provider name) — empty when unavailable.</summary>
    string CapabilityLabel { get; }
}

/// <summary>
/// Minimal placeholder model describing a future radar overlay frame.
/// Intentionally empty of geometry — documents the extension point only.
/// </summary>
public sealed record WeatherRadarOverlayPlaceholder(
    string OverlayId,
    DateTimeOffset? ValidAtUtc,
    string StatusLabel);
