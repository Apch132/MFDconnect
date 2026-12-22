using System.Text.Json;

namespace MFDConnect.Shared.Updates;

public enum InstallOutcomeKind
{
    None,
    Succeeded,
    Failed,
    RestartRequired,
    NeedsUser,
    Unreadable,
    Cancelled,
}

public sealed record InstallResult(
    InstallOutcomeKind Kind,
    string Status,
    string Detail,
    int ExitCode,
    string ExpectedVersion,
    string? InstalledVersion,
    string? FinishedUtc)
{
    public string Summary
    {
        get
        {
            var version = string.IsNullOrWhiteSpace(ExpectedVersion) ? "" : " " + ExpectedVersion;
            return Kind switch
            {
                InstallOutcomeKind.Succeeded => "Previous update succeeded" + version + ".",
                InstallOutcomeKind.RestartRequired => "Previous update requires a Windows restart" + version + ".",
                InstallOutcomeKind.NeedsUser => "Previous update needs user intervention" + version + ".",
                InstallOutcomeKind.Failed => "Previous update failed" + version + ".",
                InstallOutcomeKind.Unreadable => "Previous update result could not be read.",
                InstallOutcomeKind.Cancelled => "Previous update was cancelled" + version + ".",
                _ => "",
            };
        }
    }

    public string Diagnostic =>
        string.IsNullOrWhiteSpace(Detail)
            ? Summary + " Exit code " + ExitCode + "."
            : Summary + " " + Detail + " Exit code " + ExitCode + ".";
}

public static class InstallResultStore
{
    public const string ResultFileName = "last-install.json";
    public const string AutoBlockFileName = "auto-install-block.json";

    /// <summary>Blocked version meaning "the previous outcome is unknown": every version is blocked.</summary>
    public const string AnyVersion = "*";

    public static InstallResult? TryRead(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Unreadable("Install result is not an object.");

            var status = Text(doc.RootElement, "Status");
            if (string.IsNullOrWhiteSpace(status))
                return Unreadable("Install result has no status.");

            var kind = Classify(status);
            if (kind == InstallOutcomeKind.None)
                return Unreadable("Install result status is not recognized.");

            var exit = 0;
            if (doc.RootElement.TryGetProperty("ExitCode", out var code) && code.TryGetInt32(out var parsed))
                exit = parsed;

            return new(
                kind,
                status,
                Text(doc.RootElement, "Detail") ?? "",
                exit,
                Text(doc.RootElement, "ExpectedVersion") ?? "",
                Text(doc.RootElement, "InstalledVersion"),
                Text(doc.RootElement, "FinishedUtc"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Unreadable(ex.Message);
        }
    }

    public static InstallOutcomeKind Classify(string status) => status switch
    {
        "Succeeded" => InstallOutcomeKind.Succeeded,
        "RestartRequired" => InstallOutcomeKind.RestartRequired,
        "NeedsUser" or "CloseFailed" => InstallOutcomeKind.NeedsUser,
        "InstallerFailed" or "IntegrityFailed" or "VersionMismatch" or "SupervisorFailed" => InstallOutcomeKind.Failed,
        "Pending" => InstallOutcomeKind.NeedsUser,
        "Cancelled" => InstallOutcomeKind.Cancelled,
        _ => InstallOutcomeKind.None,
    };

    public static bool BlocksAutomaticInstall(InstallResult? result, string? version)
    {
        if (result is null || string.IsNullOrWhiteSpace(version)) return false;
        if (result.Kind == InstallOutcomeKind.Unreadable) return true;
        if (result.Kind is InstallOutcomeKind.Succeeded or InstallOutcomeKind.Cancelled or InstallOutcomeKind.None) return false;
        return ProductVersionComparer.AreEqual(result.ExpectedVersion, version)
            || string.Equals(result.ExpectedVersion, version, StringComparison.OrdinalIgnoreCase);
    }

    public static string? ReadBlockedVersion(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var version = doc.RootElement.ValueKind == JsonValueKind.Object ? Text(doc.RootElement, "Version") : null;
            return string.IsNullOrWhiteSpace(version) ? AnyVersion : version;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return AnyVersion;
        }
    }

    public static void WriteBlock(string path, string version, string status)
    {
        var payload = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["Version"] = version,
            ["Status"] = status,
            ["BlockedUtc"] = DateTimeOffset.UtcNow.ToString("o"),
        });
        AtomicFile.WriteAllText(path, payload);
    }

    public static void ClearBlock(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static InstallResult Unreadable(string detail) =>
        new(InstallOutcomeKind.Unreadable, "Unreadable", detail, 0, "", null, null);

    private static string? Text(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (!property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.ToString();
        }
        return null;
    }
}
