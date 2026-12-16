namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Explicit per-instance display host mode (008.6F).
/// Not inferred solely from monitor size at render time.
/// </summary>
public enum MfdDisplayMode
{
    /// <summary>Borderless fullscreen on the associated D1; calibrated viewport with OffsetY=256.</summary>
    PhysicalD1 = 0,

    /// <summary>
    /// Normal resizable desktop window; square 1:1 content centered and scaled; no D1 offset.
    /// </summary>
    DesktopFallback = 1,
}
