namespace MFDConnect.Shared.Models.Display;

/// <summary>Axis-aligned rectangle in virtual-desktop coordinates (physical pixels).</summary>
public readonly record struct DisplayRectangle(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public int Area => Math.Max(0, Width) * Math.Max(0, Height);

    public string ToBoundsString() => $"{Width}×{Height} @ ({X},{Y})";
}
