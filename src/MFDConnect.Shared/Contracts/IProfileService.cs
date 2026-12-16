using MFDConnect.Shared.Models;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Profile listing / active profile surface for the Launcher.
/// </summary>
public interface IProfileService
{
    ProfileInfo? ActiveProfile { get; }

    IReadOnlyList<ProfileInfo> GetProfiles();
}
