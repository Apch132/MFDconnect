namespace MFDConnect.Shared.Models.Configuration;

/// <summary>Outcome of loading a persisted launcher configuration document.</summary>
public enum LauncherConfigurationLoadStatus
{
    /// <summary>Document loaded and mapped successfully.</summary>
    Loaded = 0,

    /// <summary>No file on disk (first launch or after reset).</summary>
    NotFound = 1,

    /// <summary>File present but JSON / structure cannot be interpreted.</summary>
    Corrupted = 2,

    /// <summary>Document schema version is not supported by this build.</summary>
    UnknownVersion = 3,

    /// <summary>Document mapped but failed structural validation (treated as unusable).</summary>
    Invalid = 4,
}

/// <summary>Result of <see cref="Contracts.ILauncherConfigurationStore.Load"/>.</summary>
public sealed record LauncherConfigurationLoadResult(
    LauncherConfigurationLoadStatus Status,
    LauncherConfiguration? Configuration,
    string? Message = null)
{
    public static LauncherConfigurationLoadResult Loaded(LauncherConfiguration configuration) =>
        new(LauncherConfigurationLoadStatus.Loaded, configuration);

    public static LauncherConfigurationLoadResult NotFound(string? message = null) =>
        new(LauncherConfigurationLoadStatus.NotFound, null, message ?? "Configuration file not found.");

    public static LauncherConfigurationLoadResult Corrupted(string message) =>
        new(LauncherConfigurationLoadStatus.Corrupted, null, message);

    public static LauncherConfigurationLoadResult UnknownVersion(int schemaVersion) =>
        new(
            LauncherConfigurationLoadStatus.UnknownVersion,
            null,
            $"Unsupported schema version {schemaVersion} (supported: {LauncherConfiguration.CurrentSchemaVersion}).");

    public static LauncherConfigurationLoadResult Invalid(string message) =>
        new(LauncherConfigurationLoadStatus.Invalid, null, message);
}
