namespace MFDConnect.Shared;

/// <summary>
/// Neutral product identity shared across layers (no dependencies).
/// </summary>
public static class ProductInfo
{
    public const string Name = "MFDConnect";

    public const string Version = "1.0.0";

    public const string Copyright = "Copyright © MFDConnect contributors";

    public const string FrameworkLabel = ".NET 10 · WinUI 3 · Windows App SDK";

    public const string GitHubUrl = "https://github.com/Apch132/MFDconnect";

    /// <summary>
    /// Historical bootstrap identity retained for compatibility checks.
    /// </summary>
    public const string BootstrapStatus = "MFDConnect — bootstrap OK";
}
