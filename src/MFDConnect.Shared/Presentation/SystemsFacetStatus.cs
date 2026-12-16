namespace MFDConnect.Shared.Presentation;

/// <summary>
/// Synthetic page/facet availability for systems pages (009.7).
/// Never invents values — derived only from cell presence / freshness.
/// </summary>
public enum SystemsFacetStatus
{
    Available = 0,
    Partial = 1,
    Unavailable = 2,
    Stale = 3,
}
