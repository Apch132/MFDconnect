namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Per-window software display settings; no hardware output or telemetry mutation.</summary>
public sealed record MfdDisplayState(
    int DayBrightness = 100,
    int NightBrightness = 40,
    int Contrast = 100,
    int SymbolIntensity = 100,
    bool IsNight = false,
    bool IsPowered = true)
{
    public int Brightness => IsNight ? NightBrightness : DayBrightness;
    public double DimmerOpacity => IsPowered ? 1.0 - Brightness / 100.0 : 1.0;
    public double ContrastVeilOpacity => (100 - Contrast) / 100.0;
    public double SymbolOpacity => SymbolIntensity / 100.0;
}
