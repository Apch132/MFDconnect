using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Resolves configured hardware targets against observed devices.
/// Side-effect free — does not open HID handles or mutate configuration.
/// </summary>
public interface IHardwareTargetResolver
{
    ResolvedHardwareTarget Resolve(
        HardwareTargetConfiguration target,
        IReadOnlyList<ObservedHardwareDevice> observedDevices,
        IReadOnlyList<HardwareTargetConfiguration> allTargets);

    IReadOnlyList<ResolvedHardwareTarget> ResolveAll(
        LauncherConfiguration configuration,
        IReadOnlyList<ObservedHardwareDevice> observedDevices);
}
