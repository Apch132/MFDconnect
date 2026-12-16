using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Classifies observed HID devices into physical MFD / simulation peripheral / irrelevant (008.6C).
/// Never invents VID/PID. Never emits Confirmed without stronger measured proof than profile match.
/// </summary>
public sealed class HardwareDeviceClassifier : IHardwareDeviceClassifier
{
    public HardwareClassificationResult Classify(ObservedHardwareDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsPresent || device.ConnectionStatus == HardwareConnectionStatus.Absent)
        {
            return new HardwareClassificationResult(
                HardwareClassification.Unsupported,
                "Device absent or unavailable.",
                ["absent"],
                IsMfdCandidate: false);
        }

        var signals = new List<string>();
        var id = device.Identity;
        var nameBlob = HardwareDeviceProfiles.BuildNameBlob(device);

        if (id.VendorId is not null && id.ProductId is not null)
        {
            signals.Add($"vid-pid:{id.VendorId:X4}:{id.ProductId:X4}");
        }

        if (HardwareDeviceProfiles.IsSupportedPhysicalMfd(device, out var profile))
        {
            signals.Add($"profile:{profile!.Id}");
            if (profile.PreferredInputReportLength is { } len
                && id.InputReportLength == len)
            {
                signals.Add($"input-report-length:{len}");
            }

            return new HardwareClassificationResult(
                HardwareClassification.PhysicalMfd,
                $"{profile.DisplayLabel} — supported physical MFD (profile match, not Confirmed).",
                signals,
                IsMfdCandidate: true);
        }

        // Explicit negatives — brand / VID / WINCTRL alone must never become PhysicalMfd.
        if (nameBlob.Contains("WinWing", StringComparison.OrdinalIgnoreCase)
            || nameBlob.Contains("WINCTRL", StringComparison.OrdinalIgnoreCase))
        {
            signals.Add("sim-vendor-name");
        }

        if (id.VendorId == HardwareDeviceProfiles.WinWingVendorId)
        {
            signals.Add("sim-vendor-vid");
        }

        if (HardwareDeviceProfiles.IsSimulationPeripheral(device))
        {
            signals.Add("simulation-peripheral");
            return new HardwareClassificationResult(
                HardwareClassification.SimulationPeripheral,
                "Simulation peripheral — visible, not an MFD association candidate.",
                signals,
                IsMfdCandidate: false);
        }

        return new HardwareClassificationResult(
            HardwareClassification.IrrelevantHid,
            "HID unrelated to flight-sim hardware — hidden from the primary Hardware list.",
            signals.Count == 0 ? ["irrelevant"] : signals,
            IsMfdCandidate: false);
    }
}
