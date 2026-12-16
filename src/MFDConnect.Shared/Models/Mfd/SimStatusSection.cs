namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// In-page sections for INFO / SIM STATUS (009.6). Not separate catalogue routes.
/// </summary>
public enum SimStatusSection
{
    Overview = 0,
    Session = 1,
    Aircraft = 2,
    Collector = 3,
    Systems = 4,
    Availability = 5,
    Capabilities = 6,
    GroupDetail = 7,
    /// <summary>TEMPORARY (016.7.1A) — ValueBag / residual catalogue probe.</summary>
    BagProbe = 8,
}
