namespace MFDConnect.Shared.Updates;

/// <summary>
/// Official public update source. The private development repository is never used.
/// </summary>
public static class UpdateEndpoints
{
    public const string PublicRepository = "Apch132/MFDconnect";
    public const string LatestRelease = "https://api.github.com/repos/Apch132/MFDconnect/releases/latest";
    public const string ReleasesPage = "https://github.com/Apch132/MFDconnect/releases";
    public const string InstallerPattern = "MFDConnect-{0}-x64-Setup.exe";
    public const string IntegrityAsset = "SHA256SUMS.txt";

    private static readonly HashSet<string> AssetRedirectHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
        "github-releases.githubusercontent.com",
    };

    public static bool IsAllowedHttps(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        return IsOfficialApiHost(uri) || IsOfficialGitHubHost(uri) || IsAssetRedirectHost(uri);
    }

    public static bool IsOfficialLatestApi(Uri? uri) =>
        uri is not null &&
        uri.IsAbsoluteUri &&
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
        IsOfficialApiHost(uri) &&
        string.IsNullOrEmpty(uri.Query) &&
        string.Equals(uri.AbsolutePath.TrimEnd('/'), "/repos/Apch132/MFDconnect/releases/latest", StringComparison.OrdinalIgnoreCase);

    public static bool IsOfficialApiRedirect(Uri? uri) =>
        uri is not null &&
        uri.IsAbsoluteUri &&
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
        IsOfficialApiHost(uri) &&
        uri.AbsolutePath.StartsWith("/repos/Apch132/MFDconnect/", StringComparison.OrdinalIgnoreCase);

    public static bool IsOfficialAssetUrl(Uri? uri, string tag, string fileName)
    {
        if (uri is null || !uri.IsAbsoluteUri || string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(fileName))
            return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsOfficialGitHubHost(uri) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;
        if (!HasDefaultAuthority(uri)) return false;
        var expected = "/Apch132/MFDconnect/releases/download/" + tag + "/" + fileName;
        return string.Equals(Uri.UnescapeDataString(uri.AbsolutePath), expected, StringComparison.Ordinal);
    }

    public static bool IsOfficialAssetRedirect(Uri? uri, string tag, string fileName)
    {
        if (uri is null || !uri.IsAbsoluteUri) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!HasDefaultAuthority(uri)) return false;
        if (IsAssetRedirectHost(uri)) return true;
        if (!IsOfficialGitHubHost(uri)) return false;
        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (IsOfficialAssetUrl(uri, tag, fileName)) return true;
        return path.StartsWith("/Apch132/MFDconnect/releases/", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOfficialHtmlUrl(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsOfficialGitHubHost(uri)) return false;
        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        return path.Equals("/Apch132/MFDconnect/releases", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/Apch132/MFDconnect/releases/", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryNormalizeSha256(string? value, out string hash)
    {
        hash = "";
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        if (text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            text = text[7..];
        if (text.Length != 64) return false;
        foreach (var c in text)
        {
            if (!Uri.IsHexDigit(c)) return false;
        }
        hash = text.ToUpperInvariant();
        return true;
    }

    public static string InstallerFileName(string version) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, InstallerPattern, version);

    public static string OfficialAssetUrl(string tag, string fileName) =>
        "https://github.com/Apch132/MFDconnect/releases/download/" + tag + "/" + fileName;

    private static bool HasDefaultAuthority(Uri uri) => uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo);

    private static bool IsOfficialApiHost(Uri uri) =>
        string.Equals(uri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsOfficialGitHubHost(Uri uri) =>
        string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsAssetRedirectHost(Uri uri) => AssetRedirectHosts.Contains(uri.Host);
}
