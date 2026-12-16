namespace MFDConnect.Persistence;

/// <summary>
/// Default on-disk locations for launcher configuration persistence.
/// </summary>
public static class LauncherConfigurationPaths
{
    public const string FileName = "launcher-configuration.json";

    /// <summary>
    /// <c>%LocalAppData%\MFDConnect\launcher-configuration.json</c>
    /// </summary>
    public static string DefaultFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            FileName);
}
