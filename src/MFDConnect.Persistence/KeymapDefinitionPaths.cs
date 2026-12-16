namespace MFDConnect.Persistence;

/// <summary>
/// Default on-disk locations for Keymap definition persistence.
/// Mirrors Builder / Launcher configuration under LocalAppData\MFDConnect.
/// </summary>
public static class KeymapDefinitionPaths
{
    public const string FileName = "keymap-definition.json";

    /// <summary>
    /// <c>%LocalAppData%\MFDConnect\keymap-definition.json</c>
    /// </summary>
    public static string DefaultFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            FileName);
}
