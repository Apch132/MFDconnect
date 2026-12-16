using System.Text.Json;
using MFDConnect.Persistence.Serialization;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Persistence.Stores;

/// <summary>
/// Atomic JSON file store for Builder definitions.
/// Adapter only — validation and Runtime projection belong to Core.
/// </summary>
public sealed class FileBuilderDefinitionStore : IBuilderDefinitionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public FileBuilderDefinitionStore(string filePath)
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

    public Task<BuilderDefinitionStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.NotFound($"Builder definition file not found: {_filePath}"));
            }

            string json;
            try
            {
                json = File.ReadAllText(_filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Corrupted($"Unable to read Builder definition file: {ex.Message}"));
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Corrupted("Builder definition file is empty."));
            }

            BuilderDefinitionDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<BuilderDefinitionDocument>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Corrupted($"Invalid JSON: {ex.Message}"));
            }

            if (document is null)
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Corrupted("Builder definition document deserialized to null."));
            }

            if (!BuilderDefinitionSchema.IsSupported(document.DocumentVersion))
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.UnknownVersion(document.DocumentVersion));
            }

            try
            {
                var prepared = BuilderDefinitionSchema.PrepareForRead(document);
                var model = BuilderDefinitionDocumentMapper.ToModel(prepared);
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Loaded(model, prepared.DocumentVersion));
            }
            catch (Exception ex)
            {
                return Task.FromResult(
                    BuilderDefinitionStoreLoadResult.Corrupted(
                        $"Unable to map Builder definition document: {ex.Message}"));
            }
        }
    }

    public Task SaveAsync(BuilderDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var document = BuilderDefinitionDocumentMapper.ToDocument(definition);
            var json = JsonSerializer.Serialize(document, JsonOptions);

            var tempPath = _filePath + ".tmp";
            var backupPath = _filePath + ".bak";

            File.WriteAllText(tempPath, json);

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
        }

        return Task.CompletedTask;
    }

    public Task ResetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            TryDelete(_filePath);
            TryDelete(_filePath + ".tmp");
            TryDelete(_filePath + ".bak");
        }

        return Task.CompletedTask;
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
