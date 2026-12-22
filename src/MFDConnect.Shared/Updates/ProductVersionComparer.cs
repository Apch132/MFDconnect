using System.Globalization;

namespace MFDConnect.Shared.Updates;

/// <summary>
/// Numeric product-version comparison. Accepts an optional leading "v", build metadata,
/// and 2- to 4-part versions. Components with leading zeroes are rejected so
/// <c>2.1.01</c> is never treated as <c>2.1.0</c>.
/// </summary>
public static class ProductVersionComparer
{
    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (!TryNormalizeText(text, out var value)) return false;
        var parts = value.Split('.');
        if (parts.Length is < 2 or > 4) return false;

        var numbers = new int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!IsCanonicalComponent(parts[i])) return false;
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        }

        version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    public static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));

    public static int Compare(Version left, Version right) => Normalize(left).CompareTo(Normalize(right));

    public static bool IsNewer(Version remote, Version local) => Compare(remote, local) > 0;

    public static bool AreEqual(string? left, string? right) =>
        TryParse(left, out var a) && TryParse(right, out var b) && Compare(a, b) == 0;

    public static string Format(Version version)
    {
        var n = Normalize(version);
        return n.Revision == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{n.Major}.{n.Minor}.{n.Build}")
            : n.ToString();
    }

    private static bool TryNormalizeText(string? text, out string value)
    {
        value = "";
        if (string.IsNullOrWhiteSpace(text)) return false;
        value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
        var plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];
        var dash = value.IndexOf('-');
        if (dash >= 0) value = value[..dash];
        return value.Length > 0;
    }

    private static bool IsCanonicalComponent(string part)
    {
        if (part.Length == 0) return false;
        if (part.Length > 1 && part[0] == '0') return false;
        foreach (var c in part)
        {
            if (c is < '0' or > '9') return false;
        }
        return true;
    }
}
