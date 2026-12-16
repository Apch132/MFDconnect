using System.Text;
using System.Text.Json;
using MFDConnect.Persistence.Serialization;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Persistence.Stores;

/// <summary>
/// Atomic JSON file store for MFD layout definitions.
/// Adapter only — domain validation and Keymap projection belong to Core.
/// </summary>
public sealed class FileMfdLayoutDefinitionStore : IMfdLayoutDefinitionStore
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public FileMfdLayoutDefinitionStore(string filePath)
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

    public Task<MfdLayoutStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.NotFound($"MFD layout definition file not found: {_filePath}"));
            }

            string json;
            try
            {
                json = File.ReadAllText(_filePath, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var backup = TryArchiveCorrupt($"Unable to read MFD layout file: {ex.Message}");
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Corrupted(
                        $"Unable to read MFD layout file: {ex.Message}",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                var backup = TryArchiveCorrupt("MFD layout definition file is empty.");
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Corrupted(
                        "MFD layout definition file is empty.",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            MfdLayoutDefinitionDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<MfdLayoutDefinitionDocument>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                var backup = TryArchiveCorrupt($"Invalid JSON: {ex.Message}");
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Corrupted(
                        $"Invalid JSON: {ex.Message}",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (document is null)
            {
                var backup = TryArchiveCorrupt("MFD layout definition document deserialized to null.");
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Corrupted(
                        "MFD layout definition document deserialized to null.",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (!MfdLayoutDefinitionSchema.IsSupported(document.SchemaVersion))
            {
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.UnknownVersion(document.SchemaVersion));
            }

            try
            {
                var prepared = MfdLayoutDefinitionSchema.PrepareForRead(document);
                var model = MfdLayoutDefinitionDocumentMapper.ToModel(prepared);
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Loaded(model, prepared.SchemaVersion));
            }
            catch (Exception ex)
            {
                var backup = TryArchiveCorrupt($"Unable to map MFD layout document: {ex.Message}");
                return Task.FromResult(
                    MfdLayoutStoreLoadResult.Invalid(
                        $"Unable to map MFD layout document: {ex.Message}",
                        document.SchemaVersion,
                        backup,
                        recoveryTriggered: backup is not null));
            }
        }
    }

    public Task<MfdLayoutStoreSaveResult> SaveAsync(
        MfdLayoutDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var document = MfdLayoutDefinitionDocumentMapper.ToDocument(definition);
                var json = JsonSerializer.Serialize(document, JsonOptions);

                var tempPath = _filePath + ".tmp";
                var backupPath = _filePath + ".bak";

                File.WriteAllText(tempPath, json, Utf8NoBom);

                try
                {
                    if (File.Exists(_filePath))
                    {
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

                return Task.FromResult(MfdLayoutStoreSaveResult.Ok());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Task.FromResult(
                    MfdLayoutStoreSaveResult.Failed($"Unable to save MFD layout: {ex.Message}"));
            }
        }
    }

    public Task<MfdLayoutStoreResetResult> ResetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            try
            {
                string? backupPath = null;
                if (File.Exists(_filePath))
                {
                    backupPath = ArchiveWithSuffix("reset");
                }

                TryDelete(_filePath);
                TryDelete(_filePath + ".tmp");
                TryDelete(_filePath + ".bak");

                return Task.FromResult(
                    MfdLayoutStoreResetResult.Cleared(
                        message: backupPath is null
                            ? "MFD layout definition file removed (or was absent)."
                            : "MFD layout definition file archived and removed.",
                        backupPath: backupPath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Task.FromResult(
                    MfdLayoutStoreResetResult.Failed($"Unable to reset MFD layout store: {ex.Message}"));
            }
        }
    }

    private string? TryArchiveCorrupt(string reason)
    {
        _ = reason;
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var backupPath = ArchiveWithSuffix("corrupt");
            TryDelete(_filePath);
            return backupPath;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string ArchiveWithSuffix(string kind)
    {
        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var candidate = $"{_filePath}.{kind}-{stamp}";
        var index = 0;
        while (File.Exists(candidate))
        {
            index++;
            candidate = $"{_filePath}.{kind}-{stamp}-{index}";
        }

        File.Copy(_filePath, candidate, overwrite: false);
        return candidate;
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
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
