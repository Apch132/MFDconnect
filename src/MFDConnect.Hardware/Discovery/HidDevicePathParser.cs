using System.Text.RegularExpressions;

namespace MFDConnect.Hardware.Discovery;

/// <summary>Extracts optional interface / MI tokens from Windows HID device paths.</summary>
internal static partial class HidDevicePathParser
{
    public static string? TryExtractInterfaceId(string? devicePath)
    {
        if (string.IsNullOrWhiteSpace(devicePath))
        {
            return null;
        }

        var mi = MiTokenRegex().Match(devicePath);
        if (mi.Success)
        {
            return $"MI_{mi.Groups[1].Value}";
        }

        var col = CollectionRegex().Match(devicePath);
        return col.Success ? $"COL_{col.Groups[1].Value}" : null;
    }

    [GeneratedRegex(@"&MI_([0-9A-Fa-f]{2})", RegexOptions.CultureInvariant)]
    private static partial Regex MiTokenRegex();

    [GeneratedRegex(@"&Col([0-9A-Fa-f]{2})", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CollectionRegex();
}
