namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Optional recovery when a primary SimVar is missing / unsupported.
/// Never invents a numeric zero — only selects an alternate honest sample path.
/// </summary>
public enum SimVarFallbackStrategy
{
    None = 0,

    /// <summary>Try <see cref="SimVarDefinition.AlternateSimVarName"/> with the same unit/kind.</summary>
    AlternateSimVar = 1,

    /// <summary>009.3 engine honesty: prefer power when live, else throttle when live.</summary>
    PreferPowerOrThrottle = 2,
}
