using System.Text.Json;
using MFDConnect.Persistence.Serialization;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Persistence.Stores;

/// <summary>
/// Atomic JSON file store for <see cref="LauncherConfiguration"/>.
/// Adapter only — no validation or defaults (owned by Core).
/// </summary>
public sealed class FileLauncherConfigurationStore : ILauncherConfigurationStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public FileLauncherConfigurationStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
    }

    public string FilePath => _filePath;

    public bool Exists()
    {
        lock (_gate)
        {
            return File.Exists(_filePath);
        }
    }

    public LauncherConfigurationLoadResult Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                return LauncherConfigurationLoadResult.NotFound($"Configuration file not found: {_filePath}");
            }

            string json;
            try
            {
                json = File.ReadAllText(_filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return LauncherConfigurationLoadResult.Corrupted($"Unable to read configuration file: {ex.Message}");
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                return LauncherConfigurationLoadResult.Corrupted("Configuration file is empty.");
            }

            LauncherConfigurationDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<LauncherConfigurationDocument>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                return LauncherConfigurationLoadResult.Corrupted($"Invalid JSON: {ex.Message}");
            }

            if (document is null)
            {
                return LauncherConfigurationLoadResult.Corrupted("Configuration document deserialized to null.");
            }

            if (!LauncherConfigurationSchema.IsSupported(document.SchemaVersion))
            {
                return LauncherConfigurationLoadResult.UnknownVersion(document.SchemaVersion);
            }

            try
            {
                var prepared = LauncherConfigurationSchema.PrepareForRead(document);
                var model = LauncherConfigurationDocumentMapper.ToModel(prepared);
                return LauncherConfigurationLoadResult.Loaded(model);
            }
            catch (Exception ex)
            {
                return LauncherConfigurationLoadResult.Corrupted($"Unable to map configuration document: {ex.Message}");
            }
        }
    }

    public void Save(LauncherConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var document = LauncherConfigurationDocumentMapper.ToDocument(configuration);
            var json = JsonSerializer.Serialize(document, JsonOptions);

            var tempPath = _filePath + ".tmp";
            var backupPath = _filePath + ".bak";

            File.WriteAllText(tempPath, json);

            try
            {
                if (File.Exists(_filePath))
                {
                    // Atomic replace with optional backup; never leave a half-written target.
                    File.Replace(tempPath, _filePath, backupPath, ignoreMetadataErrors: true);
                    TryDelete(backupPath);
                }
                else
                {
                    File.Move(tempPath, _filePath);
                }
            }
            catch
            {
                TryDelete(tempPath);
                throw;
            }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            TryDelete(_filePath);
            TryDelete(_filePath + ".tmp");
            TryDelete(_filePath + ".bak");
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temp/backup artifacts.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
