using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Schema version gate for the launcher configuration document.
/// Future migrations will be registered here; none are implemented yet.
/// </summary>
internal static class LauncherConfigurationSchema
{
    /// <summary>Document versions this build can read without migration.</summary>
    public static int SupportedSchemaVersion => LauncherConfiguration.CurrentSchemaVersion;

    public static bool IsSupported(int schemaVersion) =>
        schemaVersion == SupportedSchemaVersion;

    /// <summary>
    /// Placeholder for future in-place upgrades (e.g. v1 → v2).
    /// Currently a no-op identity transform for the supported version only.
    /// </summary>
    public static LauncherConfigurationDocument PrepareForRead(LauncherConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        // Migrations: when SupportedSchemaVersion advances, apply ordered migrators here.
        return document;
    }
}
