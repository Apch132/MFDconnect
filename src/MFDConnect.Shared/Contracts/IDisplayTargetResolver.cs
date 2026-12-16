using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Resolves configured display targets against observed screens.
/// Side-effect free — does not create windows or mutate configuration.
/// </summary>
public interface IDisplayTargetResolver
{
    ResolvedDisplayTarget Resolve(
        DisplayTargetConfiguration target,
        IReadOnlyList<DisplayInfo> observedDisplays,
        IReadOnlyList<DisplayTargetConfiguration> allTargets);

    IReadOnlyList<ResolvedDisplayTarget> ResolveAll(
        LauncherConfiguration configuration,
        IReadOnlyList<DisplayInfo> observedDisplays);
}
