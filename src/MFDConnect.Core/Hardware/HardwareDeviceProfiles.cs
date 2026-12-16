using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Explicit, extensible recognition profiles for physical MFDs and simulation peripherals (008.6C).
/// Only profiles with measured support may emit <see cref="HardwareClassification.PhysicalMfd"/>.
/// </summary>
public static class HardwareDeviceProfiles
{
    /// <summary>Measured WinWing / WINCTRL vendor ID (005.2).</summary>
    public const ushort WinWingVendorId = 0x4098;

    /// <summary>Measured CarrierAce MFD C product ID (005.2).</summary>
    public const ushort CarrierAceMfdCProductId = 0xBEE0;

    /// <summary>Measured CarrierAce input report length.</summary>
    public const int CarrierAceInputReportLength = 14;

    public sealed record PhysicalMfdProfile(
        string Id,
        string DisplayLabel,
        ushort? VendorId,
        ushort? ProductId,
        string[] RequiredNameTokens,
        int? PreferredInputReportLength);

    /// <summary>Currently supported physical MFD profiles — add new entries only with measured evidence.</summary>
    public static readonly IReadOnlyList<PhysicalMfdProfile> SupportedPhysicalMfds =
    [
        new(
            Id: "winwing-carrierace-mfd-c",
            DisplayLabel: "WINCTRL CarrierAce MFD C",
            VendorId: WinWingVendorId,
            ProductId: CarrierAceMfdCProductId,
            RequiredNameTokens: ["CarrierAce", "MFD"],
            PreferredInputReportLength: CarrierAceInputReportLength),
    ];

    public static bool IsSupportedPhysicalMfd(ObservedHardwareDevice device, out PhysicalMfdProfile? matched)
    {
        ArgumentNullException.ThrowIfNull(device);
        matched = null;

        foreach (var profile in SupportedPhysicalMfds)
        {
            if (MatchesPhysicalMfd(device, profile))
            {
                matched = profile;
                return true;
            }
        }

        return false;
    }

    public static bool MatchesPhysicalMfd(ObservedHardwareDevice device, PhysicalMfdProfile profile)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(profile);

        var id = device.Identity;
        var nameBlob = BuildNameBlob(device);

        // VID alone / brand alone / WINCTRL alone are never sufficient.
        var vidPidMatch = profile.VendorId is { } vid
            && profile.ProductId is { } pid
            && id.VendorId == vid
            && id.ProductId == pid;

        var nameMatch = profile.RequiredNameTokens.Length > 0
            && profile.RequiredNameTokens.All(token =>
                nameBlob.Contains(token, StringComparison.OrdinalIgnoreCase));

        if (vidPidMatch)
        {
            return true;
        }

        // Name-token fallback only when VID/PID are unavailable (e.g. restricted access) —
        // still requires the full CarrierAce MFD token set, never brand alone.
        if (id.VendorId is null || id.ProductId is null)
        {
            return nameMatch;
        }

        return false;
    }

    public static bool IsSimulationPeripheral(ObservedHardwareDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (IsSupportedPhysicalMfd(device, out _))
        {
            return false;
        }

        var id = device.Identity;
        var nameBlob = BuildNameBlob(device);

        if (id.VendorId == WinWingVendorId)
        {
            return true;
        }

        if (ContainsAny(nameBlob, "WinWing", "WINCTRL", "Orion"))
        {
            return true;
        }

        if (ContainsAny(nameBlob, "Throttle", "Joystick", "Rudder", "Pedal", "Stick", "Yoke", "Hotas"))
        {
            // Avoid classifying random consumer gamepads with "stick" in the name as sim gear
            // unless paired with a known sim vendor token already handled above.
            return ContainsAny(nameBlob, "Combat", "Base", "Grip", "Metal", "Flight", "Sim");
        }

        return false;
    }

    public static string BuildNameBlob(ObservedHardwareDevice device) =>
        $"{device.Name} {device.Manufacturer} {device.Identity.ProductName} {device.Identity.Manufacturer} {device.Kind}";

    private static bool ContainsAny(string haystack, params string[] needles) =>
        needles.Any(n => haystack.Contains(n, StringComparison.OrdinalIgnoreCase));
}
