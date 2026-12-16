namespace MFDConnect.Persistence;

/// <summary>
/// Default on-disk locations for MFD layout definition persistence.
/// Layout is the official user configuration source (013.5+).
/// </summary>
public static class MfdLayoutDefinitionPaths
{
    public const string FileName = "mfd-layout-definition.json";

    /// <summary>
    /// <c>%LocalAppData%\MFDConnect\mfd-layout-definition.json</c>
    /// </summary>
    public static string DefaultFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            FileName);
}
