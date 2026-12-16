using System.Text;
using System.Text.Json;
using MFDConnect.Persistence.Serialization;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Persistence.Stores;

/// <summary>
/// Atomic JSON file store for Keymap definitions.
/// Adapter only — domain validation and Runtime projection belong to Core.
/// </summary>
public sealed class FileKeymapDefinitionStore : IKeymapDefinitionStore
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public FileKeymapDefinitionStore(string filePath)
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

    public Task<KeymapDefinitionStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.NotFound($"Keymap definition file not found: {_filePath}"));
            }

            string json;
            try
            {
                json = File.ReadAllText(_filePath, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var backup = TryArchiveCorrupt($"Unable to read Keymap definition file: {ex.Message}");
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Corrupted(
                        $"Unable to read Keymap definition file: {ex.Message}",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                var backup = TryArchiveCorrupt("Keymap definition file is empty.");
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Corrupted(
                        "Keymap definition file is empty.",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            KeymapDefinitionDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<KeymapDefinitionDocument>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                var backup = TryArchiveCorrupt($"Invalid JSON: {ex.Message}");
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Corrupted(
                        $"Invalid JSON: {ex.Message}",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (document is null)
            {
                var backup = TryArchiveCorrupt("Keymap definition document deserialized to null.");
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Corrupted(
                        "Keymap definition document deserialized to null.",
                        backup,
                        recoveryTriggered: backup is not null));
            }

            if (!KeymapDefinitionSchema.IsSupported(document.SchemaVersion))
            {
                // Preserve unsupported documents for a future migrator — do not overwrite or archive.
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.UnknownVersion(document.SchemaVersion));
            }

            try
            {
                var prepared = KeymapDefinitionSchema.PrepareForRead(document);
                var model = KeymapDefinitionDocumentMapper.ToModel(prepared);
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Loaded(model, prepared.SchemaVersion));
            }
            catch (Exception ex)
            {
                var backup = TryArchiveCorrupt($"Unable to map Keymap definition document: {ex.Message}");
                return Task.FromResult(
                    KeymapDefinitionStoreLoadResult.Invalid(
                        $"Unable to map Keymap definition document: {ex.Message}",
                        document.SchemaVersion,
                        backup,
                        recoveryTriggered: backup is not null));
            }
        }
    }

    public Task<KeymapDefinitionStoreSaveResult> SaveAsync(
        KeymapDefinition definition,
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

                var document = KeymapDefinitionDocumentMapper.ToDocument(definition);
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

                return Task.FromResult(KeymapDefinitionStoreSaveResult.Ok());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return Task.FromResult(
                    KeymapDefinitionStoreSaveResult.Failed($"Unable to save Keymap definition: {ex.Message}"));
            }
        }
    }

    public Task<KeymapDefinitionStoreResetResult> ResetAsync(CancellationToken cancellationToken = default)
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
                    KeymapDefinitionStoreResetResult.Cleared(
                        message: backupPath is null
                            ? "Keymap definition file removed (or was absent)."
                            : "Keymap definition file archived and removed.",
                        backupPath: backupPath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Task.FromResult(
                    KeymapDefinitionStoreResetResult.Failed($"Unable to reset Keymap store: {ex.Message}"));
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

            // Never archive an already-archived recovery artifact as the primary path —
            // primary FilePath is fixed, so a single move/copy clears the loop.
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
