using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Collapses multiple HID interface rows into unique physical MFD units for auto-association.
/// One CarrierAce often enumerates several collections; association must target the device, not each interface.
/// </summary>
public static class HardwareAutoAssociationSelector
{
    /// <summary>Measured WinWing / WINCTRL CarrierAce MFD C VID (005.2).</summary>
    public const ushort CarrierAceVendorId = HardwareDeviceProfiles.WinWingVendorId;

    /// <summary>Measured CarrierAce MFD C PID (005.2).</summary>
    public const ushort CarrierAceMfdCProductId = HardwareDeviceProfiles.CarrierAceMfdCProductId;

    /// <summary>Measured CarrierAce input report length.</summary>
    public const int CarrierAceInputReportLength = HardwareDeviceProfiles.CarrierAceInputReportLength;

    public sealed record SelectionResult(
        ObservedHardwareDevice? Device,
        int PhysicalUnitCount,
        int InterfaceCount,
        string Message);

    public static SelectionResult SelectUniqueMfdCandidate(IReadOnlyList<ObservedHardwareDevice> observed)
    {
        ArgumentNullException.ThrowIfNull(observed);

        var candidates = observed
            .Where(d => d.IsPresent && d.IsMfdCandidate)
            .ToList();

        if (candidates.Count == 0)
        {
            return new SelectionResult(
                null,
                PhysicalUnitCount: 0,
                InterfaceCount: 0,
                Message: "No MFD hardware candidate — hardware auto-association skipped.");
        }

        var groups = candidates
            .GroupBy(PhysicalUnitKey, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (groups.Count > 1)
        {
            return new SelectionResult(
                null,
                PhysicalUnitCount: groups.Count,
                InterfaceCount: candidates.Count,
                Message: $"Multiple MFD hardware units ({groups.Count}) — no arbitrary hardware auto-association.");
        }

        var preferred = PreferAssociationInterface(groups[0].ToList());
        return new SelectionResult(
            preferred,
            PhysicalUnitCount: 1,
            InterfaceCount: candidates.Count,
            Message: candidates.Count > 1
                ? $"Collapsed {candidates.Count} HID interface(s) into one physical MFD unit."
                : "Unique MFD hardware candidate.");
    }

    public static string PhysicalUnitKey(ObservedHardwareDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var id = device.Identity;

        if (id.VendorId is { } vid && id.ProductId is { } pid)
        {
            if (!string.IsNullOrWhiteSpace(id.SerialNumber))
            {
                return $"vidpid-sn:{vid:X4}:{pid:X4}:{id.SerialNumber}";
            }

            return $"vidpid:{vid:X4}:{pid:X4}";
        }

        return $"logical:{device.Id}";
    }

    public static ObservedHardwareDevice PreferAssociationInterface(
        IReadOnlyList<ObservedHardwareDevice> interfaces)
    {
        ArgumentNullException.ThrowIfNull(interfaces);
        if (interfaces.Count == 0)
        {
            throw new ArgumentException("At least one interface is required.", nameof(interfaces));
        }

        return interfaces
            .OrderByDescending(ScoreInterface)
            .ThenBy(d => d.Identity.InterfaceId ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id, StringComparer.Ordinal)
            .First();
    }

    private static int ScoreInterface(ObservedHardwareDevice device)
    {
        var score = 0;
        var id = device.Identity;

        if (id.VendorId == CarrierAceVendorId && id.ProductId == CarrierAceMfdCProductId)
        {
            score += 1000;
        }

        if (id.InputReportLength == CarrierAceInputReportLength)
        {
            score += 100;
        }

        if (device.Capabilities.SupportsInputReports)
        {
            score += 20;
        }

        if (string.Equals(id.InterfaceId, "MI_00", StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
        }

        if (!string.IsNullOrWhiteSpace(id.SerialNumber))
        {
            score += 5;
        }

        return score;
    }
}
