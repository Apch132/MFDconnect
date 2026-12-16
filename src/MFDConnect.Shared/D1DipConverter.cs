namespace MFDConnect.Shared;

/// <summary>
/// Single-pass physical-pixel ↔ DIP conversion for D1 layout (008.6D).
/// Does not apply Windows scaling a second time on top of <see cref="RasterizationScale"/>.
/// </summary>
public static class D1DipConverter
{
    /// <summary>Converts physical pixels to DIPs using the XAML root rasterization scale once.</summary>
    public static double PhysicalToDip(int physicalPixels, double rasterizationScale)
    {
        if (rasterizationScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rasterizationScale), "Rasterization scale must be positive.");
        }

        return physicalPixels / rasterizationScale;
    }

    /// <summary>Converts DIPs to physical pixels using the XAML root rasterization scale once.</summary>
    public static int DipToPhysical(double dips, double rasterizationScale)
    {
        if (rasterizationScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rasterizationScale), "Rasterization scale must be positive.");
        }

        return (int)Math.Round(dips * rasterizationScale);
    }
}
