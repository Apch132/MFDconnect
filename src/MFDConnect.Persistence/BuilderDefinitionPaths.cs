namespace MFDConnect.Persistence;

/// <summary>
/// Default on-disk locations for Builder definition persistence.
/// Mirrors Launcher configuration under LocalAppData\MFDConnect.
/// </summary>
public static class BuilderDefinitionPaths
{
    public const string FileName = "builder-definition.json";

    /// <summary>
    /// <c>%LocalAppData%\MFDConnect\builder-definition.json</c>
    /// </summary>
    public static string DefaultFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            FileName);
}
