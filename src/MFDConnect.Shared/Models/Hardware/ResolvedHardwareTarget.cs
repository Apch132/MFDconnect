using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Result of resolving a configured hardware target against observed devices.</summary>
public sealed record ResolvedHardwareTarget(
    HardwareTargetId TargetId,
    ObservedHardwareDevice? ObservedDevice,
    HardwareResolutionMethod Method,
    string Confidence,
    HardwareCapabilities? Capabilities,
    IReadOnlyList<string> Warnings,
    string? Error)
{
    public bool IsResolved => ObservedDevice is not null && Error is null;
}
