using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Validates whether a configuration may start a session (before any runtime creation).
/// </summary>
public interface ISessionStartValidator
{
    SessionStartValidationResult Validate(LauncherConfiguration configuration, ConfigurationValidationResult configurationValidation);
}
