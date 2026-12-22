using System.Text.Json;

namespace MFDConnect.Shared.Updates;

public sealed record ReleaseAsset(string Name, long Size, Uri DownloadUrl, string? Digest);

public sealed record OfficialRelease(
    string Tag,
    Version Version,
    string VersionText,
    DateTimeOffset? PublishedAt,
    string Notes,
    string HtmlUrl,
    ReleaseAsset Installer,
    ReleaseAsset Integrity);

public enum ReleaseParseStatus
{
    Ok,
    UpToDate,
    NoRelease,
    Prerelease,
    Draft,
    Invalid,
    MissingAsset,
    UnexpectedAsset,
    InvalidVersion,
}

public sealed record ReleaseParseResult(ReleaseParseStatus Status, OfficialRelease? Release, string Detail);

public static class ReleaseCatalog
{
    public static ReleaseParseResult ParseLatest(string json, Version localVersion)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new(ReleaseParseStatus.Invalid, null, "Empty release response.");

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(ReleaseParseStatus.Invalid, null, "Release response is not an object.");

            if (root.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.String &&
                !root.TryGetProperty("tag_name", out _))
            {
                var text = message.GetString() ?? "";
                if (text.Contains("Not Found", StringComparison.OrdinalIgnoreCase))
                    return new(ReleaseParseStatus.NoRelease, null, "No public release.");
                return new(ReleaseParseStatus.Invalid, null, text);
            }

            if (Flag(root, "draft"))
                return new(ReleaseParseStatus.Draft, null, "Draft releases are ignored.");
            if (Flag(root, "prerelease"))
                return new(ReleaseParseStatus.Prerelease, null, "Prereleases are ignored.");

            var tag = Text(root, "tag_name");
            if (!ProductVersionComparer.TryParse(tag, out var remote))
                return new(ReleaseParseStatus.InvalidVersion, null, "Release tag is not a product version.");

            var versionText = ProductVersionComparer.Format(remote);
            if (!ProductVersionComparer.IsNewer(remote, localVersion))
                return new(ReleaseParseStatus.UpToDate, null, "No newer public version.");

            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return new(ReleaseParseStatus.MissingAsset, null, "Release assets are missing.");

            ReleaseAsset? installer = null;
            ReleaseAsset? integrity = null;
            var expectedName = UpdateEndpoints.InstallerFileName(versionText);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var asset in assets.EnumerateArray())
            {
                var name = Text(asset, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (!seen.Add(name))
                    return new(ReleaseParseStatus.UnexpectedAsset, null, "Release assets contain a duplicate name.");

                var relevant = name.Equals(UpdateEndpoints.IntegrityAsset, StringComparison.OrdinalIgnoreCase)
                    || name.Equals(expectedName, StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith("-x64-Setup.exe", StringComparison.OrdinalIgnoreCase);
                if (!relevant) continue;

                if (!TryAsset(asset, name, tag ?? versionText, out var parsed, out var reason))
                    return new(ReleaseParseStatus.UnexpectedAsset, null, reason);

                if (name.Equals(UpdateEndpoints.IntegrityAsset, StringComparison.OrdinalIgnoreCase))
                    integrity = parsed;
                else if (name.Equals(expectedName, StringComparison.OrdinalIgnoreCase))
                    installer = parsed;
                else
                    return new(ReleaseParseStatus.UnexpectedAsset, null, "Installer name does not match the release version.");
            }

            if (installer is null || integrity is null)
                return new(ReleaseParseStatus.MissingAsset, null, "Official installer or SHA256SUMS.txt is missing.");
            if (installer.Size <= 0)
                return new(ReleaseParseStatus.UnexpectedAsset, null, "Official installer size is missing.");

            DateTimeOffset? published = null;
            if (root.TryGetProperty("published_at", out var publishedAt) &&
                publishedAt.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(publishedAt.GetString(), out var when))
                published = when;

            var html = Text(root, "html_url");
            if (!Uri.TryCreate(html, UriKind.Absolute, out var htmlUri) || !UpdateEndpoints.IsOfficialHtmlUrl(htmlUri))
                html = UpdateEndpoints.ReleasesPage;

            var release = new OfficialRelease(
                tag ?? versionText,
                remote,
                versionText,
                published,
                Text(root, "body") ?? "",
                html!,
                installer,
                integrity);
            return new(ReleaseParseStatus.Ok, release, "");
        }
        catch (JsonException)
        {
            return new(ReleaseParseStatus.Invalid, null, "Release response is not valid JSON.");
        }
    }

    public static bool TryReadSha256(string sums, string fileName, out string hash)
    {
        hash = "";
        if (string.IsNullOrWhiteSpace(sums) || string.IsNullOrWhiteSpace(fileName)) return false;
        string? found = null;
        foreach (var raw in sums.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length < 66) continue;
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var candidate = parts[0];
            var name = parts[^1].TrimStart('*');
            if (!name.Equals(fileName, StringComparison.OrdinalIgnoreCase)) continue;
            if (!UpdateEndpoints.TryNormalizeSha256(candidate, out var normalized)) return false;
            if (found is not null && !found.Equals(normalized, StringComparison.Ordinal)) return false;
            found = normalized;
        }
        if (found is null) return false;
        hash = found;
        return true;
    }

    public static bool DigestMatches(string? digest, string hash)
    {
        if (string.IsNullOrWhiteSpace(digest)) return true;
        return UpdateEndpoints.TryNormalizeSha256(digest, out var normalized)
            && normalized.Equals(hash, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Flag(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool TryAsset(JsonElement asset, string name, string tag, out ReleaseAsset parsed, out string reason)
    {
        parsed = null!;
        reason = "Release asset URL is not the official GitHub download.";
        var urlText = Text(asset, "browser_download_url");
        if (!Uri.TryCreate(urlText, UriKind.Absolute, out var url) || !UpdateEndpoints.IsOfficialAssetUrl(url, tag, name))
            return false;
        long size = 0;
        if (asset.TryGetProperty("size", out var sizeEl) && sizeEl.TryGetInt64(out var bytes)) size = bytes;
        string? digest = null;
        if (asset.TryGetProperty("digest", out var digestEl) && digestEl.ValueKind == JsonValueKind.String)
            digest = digestEl.GetString();
        if (!string.IsNullOrWhiteSpace(digest) && !UpdateEndpoints.TryNormalizeSha256(digest, out _))
        {
            reason = "Release asset digest is not a SHA-256 value.";
            return false;
        }
        parsed = new ReleaseAsset(name, size, url, digest);
        reason = "";
        return true;
    }
}
