using System.Security.Cryptography;
using System.Text;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Discovery;

/// <summary>
/// Builds composite <see cref="HardwareDeviceIdentity"/> from measured HID observations.
/// Never uses enumeration index alone.
/// </summary>
public static class HardwareIdentityFactory
{
    public static HardwareDeviceIdentity FromObservation(RawHidDeviceObservation raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        var hasVidPid = raw.VendorId is not null && raw.ProductId is not null;
        var hasSerial = !string.IsNullOrWhiteSpace(raw.SerialNumber);
        var hasPath = !string.IsNullOrWhiteSpace(raw.DevicePath);

        var confidence = hasVidPid && hasSerial
            ? HardwareIdentityConfidence.High
            : hasVidPid && hasPath
                ? HardwareIdentityConfidence.Medium
                : HardwareIdentityConfidence.Low;

        var logicalId = BuildLogicalId(raw, hasVidPid, hasSerial);

        var collection = raw.UsagePage is not null && raw.Usage is not null
            ? $"usage:{raw.UsagePage:X4}/{raw.Usage:X4}"
            : null;

        return new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: hasPath ? raw.DevicePath : null,
            VendorId: raw.VendorId,
            ProductId: raw.ProductId,
            SerialNumber: hasSerial ? raw.SerialNumber : null,
            ProductName: NullIfWhiteSpace(raw.ProductName),
            Manufacturer: NullIfWhiteSpace(raw.Manufacturer),
            InterfaceId: NullIfWhiteSpace(raw.InterfaceId),
            CollectionInfo: collection,
            Confidence: confidence,
            UsagePage: raw.UsagePage,
            Usage: raw.Usage,
            InputReportLength: raw.InputReportLength,
            OutputReportLength: raw.OutputReportLength,
            FeatureReportLength: raw.FeatureReportLength,
            ReleaseNumber: raw.ReleaseNumber);
    }

    private static string BuildLogicalId(RawHidDeviceObservation raw, bool hasVidPid, bool hasSerial)
    {
        if (hasVidPid && hasSerial)
        {
            return $"hid:{raw.VendorId:X4}:{raw.ProductId:X4}:sn:{Sanitize(raw.SerialNumber!)}";
        }

        if (hasVidPid && !string.IsNullOrWhiteSpace(raw.InterfaceId) && !string.IsNullOrWhiteSpace(raw.DevicePath))
        {
            return $"hid:{raw.VendorId:X4}:{raw.ProductId:X4}:{raw.InterfaceId}:path:{StablePathFingerprint(raw.DevicePath)}";
        }

        if (!string.IsNullOrWhiteSpace(raw.DevicePath))
        {
            return $"hid:path:{StablePathFingerprint(raw.DevicePath)}";
        }

        // Last-resort fallback — still not an enumeration index.
        var blob = $"{raw.VendorId:X4}:{raw.ProductId:X4}:{raw.ProductName}:{raw.Manufacturer}:{raw.UsagePage:X4}:{raw.Usage:X4}";
        return $"hid:fallback:{StablePathFingerprint(blob)}";
    }

    /// <summary>
    /// Fingerprint of the device path. Paths can change across reboots / hubs;
    /// prefer serial-backed logical IDs when available.
    /// </summary>
    public static string StablePathFingerprint(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes.AsSpan(0, 8)).ToLowerInvariant();
    }

    private static string Sanitize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            sb.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_');
        }

        return sb.ToString();
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
