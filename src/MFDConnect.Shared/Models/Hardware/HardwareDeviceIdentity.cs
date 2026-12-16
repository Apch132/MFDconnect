namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Composite device identity. Never persist a native handle.
/// Enumeration order and friendly name alone are never sufficient.
/// Optional HID fields are measured when available — never invented.
/// </summary>
public sealed record HardwareDeviceIdentity(
    string LogicalId,
    string? SystemPath,
    ushort? VendorId,
    ushort? ProductId,
    string? SerialNumber,
    string? ProductName,
    string? Manufacturer,
    string? InterfaceId,
    string? CollectionInfo,
    HardwareIdentityConfidence Confidence,
    ushort? UsagePage = null,
    ushort? Usage = null,
    int? InputReportLength = null,
    int? OutputReportLength = null,
    int? FeatureReportLength = null,
    ushort? ReleaseNumber = null)
{
    /// <summary>Stable key preferred for persistence when available.</summary>
    public string PersistenceKey =>
        !string.IsNullOrWhiteSpace(SerialNumber) && VendorId is not null && ProductId is not null
            ? $"vidpid-serial:{VendorId:X4}:{ProductId:X4}:{SerialNumber}"
            : !string.IsNullOrWhiteSpace(SystemPath)
                ? $"path:{SystemPath}"
                : $"logical:{LogicalId}";

    /// <summary>Short path for UI lists (full path stays in <see cref="SystemPath"/> / Diagnostics).</summary>
    public string AbbreviatedPath
    {
        get
        {
            if (string.IsNullOrWhiteSpace(SystemPath))
            {
                return "—";
            }

            const int max = 48;
            return SystemPath.Length <= max
                ? SystemPath
                : "…" + SystemPath[^Math.Min(max - 1, SystemPath.Length)..];
        }
    }

    public string VidPidLabel =>
        VendorId is null || ProductId is null
            ? "VID/PID unavailable"
            : $"VID {VendorId:X4} · PID {ProductId:X4}";

    public string UsageLabel =>
        UsagePage is null || Usage is null
            ? "Usage unavailable"
            : $"Usage {UsagePage:X4}/{Usage:X4}";

    public string ReportLengthLabel
    {
        get
        {
            if (InputReportLength is null && OutputReportLength is null && FeatureReportLength is null)
            {
                return "Report lengths unavailable";
            }

            return $"In {InputReportLength?.ToString() ?? "—"} · Out {OutputReportLength?.ToString() ?? "—"} · Feat {FeatureReportLength?.ToString() ?? "—"}";
        }
    }
}

/// <summary>Strength of the composite identity match.</summary>
public enum HardwareIdentityConfidence
{
    Low = 0,
    Medium = 1,
    High = 2,
}
