using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Persistence adapter for <see cref="LauncherConfiguration"/>.
/// Owns disk I/O only — never business rules or UI.
/// </summary>
public interface ILauncherConfigurationStore
{
    bool Exists();

    LauncherConfigurationLoadResult Load();

    void Save(LauncherConfiguration configuration);

    /// <summary>Removes the persisted document (if any). Does not create a default.</summary>
    void Reset();
}
