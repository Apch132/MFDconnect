using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Persistence adapter for Builder definitions.
/// Owns disk I/O only — never projects Runtime catalogues or evaluates navigation.
/// </summary>
public interface IBuilderDefinitionStore
{
    /// <summary>Documented on-disk path (typically under LocalAppData\MFDConnect).</summary>
    string FilePath { get; }

    bool Exists();

    Task<BuilderDefinitionStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Atomically persists a domain definition. No secrets permitted in the document.</summary>
    Task SaveAsync(BuilderDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>Removes the persisted document (if any). Does not create a default.</summary>
    Task ResetAsync(CancellationToken cancellationToken = default);
}
