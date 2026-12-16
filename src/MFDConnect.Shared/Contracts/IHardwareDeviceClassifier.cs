using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>Pure hardware classification from observable signals (no HID API).</summary>
public interface IHardwareDeviceClassifier
{
    HardwareClassificationResult Classify(ObservedHardwareDevice device);
}

/// <summary>Typed classification outcome with diagnostic reasons.</summary>
public sealed record HardwareClassificationResult(
    HardwareClassification Classification,
    string Reason,
    IReadOnlyList<string> Signals,
    bool IsMfdCandidate);
