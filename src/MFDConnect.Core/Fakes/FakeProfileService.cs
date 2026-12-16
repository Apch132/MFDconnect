using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Simulated profile catalogue — no persistence.
/// </summary>
public sealed class FakeProfileService : IProfileService
{
    private readonly IReadOnlyList<ProfileInfo> _profiles =
    [
        new("profile-default", "Default", IsActive: true),
        new("profile-tactical", "Tactical Dark", IsActive: false),
        new("profile-training", "Training", IsActive: false),
    ];

    public ProfileInfo? ActiveProfile => _profiles.FirstOrDefault(p => p.IsActive);

    public IReadOnlyList<ProfileInfo> GetProfiles() => _profiles;
}
