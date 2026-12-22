using System.Net;
using System.Security.Cryptography;
using System.Text;
using MFDConnect.Integrations.Updates;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Core.Tests;

public sealed class SoftwareUpdateSystemTests
{
    [Theory]
    [InlineData("2.0.0", "2.0.0", 0)]
    [InlineData("v2.1.0", "2.0.0", 1)]
    [InlineData("1.9.0", "2.0.0", -1)]
    [InlineData("2.10.0", "2.9.0", 1)]
    [InlineData("v2.0.0", "2.0.0.0", 0)]
    public void Versions_CompareNumerically(string remote, string local, int expected)
    {
        Assert.True(ProductVersionComparer.TryParse(remote, out var left));
        Assert.True(ProductVersionComparer.TryParse(local, out var right));
        Assert.Equal(expected, Math.Sign(ProductVersionComparer.Compare(left, right)));
    }

    [Fact]
    public void LatestRelease_SelectsOfficialInstallerAndSums()
    {
        var parsed = ReleaseCatalog.ParseLatest(ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe"), new Version(2, 0, 0));
        Assert.Equal(ReleaseParseStatus.Ok, parsed.Status);
        Assert.Equal("2.1.0", parsed.Release!.VersionText);
        Assert.True(ProductVersionComparer.IsNewer(parsed.Release.Version, new Version(2, 0, 0)));
    }

    [Fact]
    public void OlderOrEqualRelease_IsNotNewer()
    {
        Assert.True(ProductVersionComparer.TryParse("1.0.0", out var older));
        Assert.True(ProductVersionComparer.TryParse("2.0.0", out var same));
        Assert.False(ProductVersionComparer.IsNewer(older, new Version(2, 0, 0)));
        Assert.False(ProductVersionComparer.IsNewer(same, new Version(2, 0, 0)));
    }

    [Theory]
    [InlineData("prerelease", ReleaseParseStatus.Prerelease)]
    [InlineData("draft", ReleaseParseStatus.Draft)]
    public void DraftAndPrerelease_AreRejected(string flag, ReleaseParseStatus status)
    {
        var json = ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe").Replace("\"prerelease\":false", $"\"{flag}\":true");
        if (flag == "draft") json = json.Replace("\"draft\":false", "\"draft\":true");
        Assert.Equal(status, ReleaseCatalog.ParseLatest(json, new Version(2, 0, 0)).Status);
    }

    [Fact]
    public void MissingOrUnexpectedAsset_IsRejected()
    {
        Assert.Equal(ReleaseParseStatus.MissingAsset,
            ReleaseCatalog.ParseLatest(ReleaseJson("v2.1.0", "other.exe", includeSums: false), new Version(2, 0, 0)).Status);
        Assert.Equal(ReleaseParseStatus.UnexpectedAsset,
            ReleaseCatalog.ParseLatest(ReleaseJson("v2.1.0", "MFDConnect-9.9.9-x64-Setup.exe"), new Version(2, 0, 0)).Status);
    }

    [Fact]
    public void InvalidJson_IsRejected()
    {
        Assert.Equal(ReleaseParseStatus.Invalid, ReleaseCatalog.ParseLatest("{", new Version(2, 0, 0)).Status);
    }

    [Fact]
    public void Sha256Sums_ReadsPublishedDigest()
    {
        Assert.True(ReleaseCatalog.TryReadSha256(
            "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF  MFDConnect-2.1.0-x64-Setup.exe",
            "MFDConnect-2.1.0-x64-Setup.exe", out var hash));
        Assert.Equal(64, hash.Length);
        Assert.False(ReleaseCatalog.TryReadSha256("nope", "MFDConnect-2.1.0-x64-Setup.exe", out _));
    }

    [Fact]
    public async Task GitHubClient_MapsHttpOutcomes()
    {
        using var server = new FixtureServer();
        server.Map("/latest", 200, ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe"));
        using var ok = new GitHubReleaseClient(null, server.Origin + "/latest", "2.0.0", allowFixture: true);
        var found = await ok.FetchLatestAsync(CancellationToken.None);
        Assert.Equal(ReleaseParseStatus.Ok, found.Status);

        server.Map("/missing", 404, "{\"message\":\"Not Found\"}");
        using var missing = new GitHubReleaseClient(null, server.Origin + "/missing", null, allowFixture: true);
        Assert.Equal(ReleaseParseStatus.NoRelease, (await missing.FetchLatestAsync(CancellationToken.None)).Status);

        server.Map("/limit", 403, "{\"message\":\"API rate limit exceeded\"}");
        using var limited = new GitHubReleaseClient(null, server.Origin + "/limit", null, allowFixture: true);
        Assert.True((await limited.FetchLatestAsync(CancellationToken.None)).RateLimited);

        server.Map("/bad", 200, "not-json");
        using var bad = new GitHubReleaseClient(null, server.Origin + "/bad", null, allowFixture: true);
        Assert.Equal(ReleaseParseStatus.Invalid, (await bad.FetchLatestAsync(CancellationToken.None)).Status);

        using var down = new GitHubReleaseClient(null, "http://127.0.0.1:1/latest", null, allowFixture: true);
        var unreachable = await down.FetchLatestAsync(CancellationToken.None);
        Assert.True(unreachable.Unreachable);
    }

    [Fact]
    public async Task Download_VerifiesHashProgressCancelAndRedirect()
    {
        using var server = new FixtureServer();
        var payload = Encoding.UTF8.GetBytes("recette-installer");
        var hash = Convert.ToHexString(SHA256.HashData(payload));
        server.MapBytes("/setup.exe", payload);
        server.Map("/SHA256SUMS.txt", 200, hash + "  MFDConnect-2.1.0-x64-Setup.exe\n");
        server.MapRedirect("/away", "https://example.invalid/setup.exe");

        var release = FixtureRelease(server.Origin + "/setup.exe", server.Origin + "/SHA256SUMS.txt", payload.Length);
        var dir = Directory.CreateTempSubdirectory("mfd-update-").FullName;
        try
        {
            var verifier = new Sha256Verifier();
            using var downloader = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), verifier, null, allowFixture: true);
            var seen = 0L;
            var progress = new Progress<MFDConnect.Shared.Contracts.DownloadProgress>(p => seen = p.Received);
            var result = await downloader.DownloadAsync(release, dir, progress, CancellationToken.None);
            Assert.True(result.Success, result.Detail);
            Assert.True(File.Exists(result.Path));
            Assert.Equal(hash, result.Detail);
            await Task.Delay(50);
            Assert.True(seen > 0);

            var good = await verifier.VerifyAsync(result.Path!, hash, CancellationToken.None);
            Assert.True(good.Verified);
            var bad = await verifier.VerifyAsync(result.Path!, new string('0', 64), CancellationToken.None);
            Assert.False(bad.Verified);
            var missing = await verifier.VerifyAsync(result.Path!, "", CancellationToken.None);
            Assert.False(missing.Verified);

            await File.WriteAllTextAsync(result.Path!, "tampered");
            var changed = await verifier.VerifyAsync(result.Path!, hash, CancellationToken.None);
            Assert.False(changed.Verified);

            using var cancelSource = new CancellationTokenSource();
            cancelSource.Cancel();
            var cancelled = await downloader.DownloadAsync(release, dir, null, cancelSource.Token);
            Assert.True(cancelled.Cancelled || !cancelled.Success);

            var redirected = FixtureRelease(server.Origin + "/away", server.Origin + "/SHA256SUMS.txt", payload.Length);
            var refused = await downloader.DownloadAsync(redirected, dir, null, CancellationToken.None);
            Assert.False(refused.Success);
            Assert.Contains("redirect", refused.Detail, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Download_RejectsInsufficientSpaceAndBadHash()
    {
        using var server = new FixtureServer();
        var payload = Encoding.UTF8.GetBytes("payload");
        server.MapBytes("/setup.exe", payload);
        server.Map("/SHA256SUMS.txt", 200, new string('A', 64) + "  MFDConnect-2.1.0-x64-Setup.exe\n");
        var release = FixtureRelease(server.Origin + "/setup.exe", server.Origin + "/SHA256SUMS.txt", payload.Length);
        var dir = Directory.CreateTempSubdirectory("mfd-update-").FullName;
        try
        {
            using var tight = new GitHubAssetDownloader(new FixedSpace(10), new Sha256Verifier(), null, allowFixture: true);
            var space = await tight.DownloadAsync(release, dir, null, CancellationToken.None);
            Assert.False(space.Success);
            Assert.Contains("disk", space.Detail, StringComparison.OrdinalIgnoreCase);

            using var downloader = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), new Sha256Verifier(), null, allowFixture: true);
            var hash = await downloader.DownloadAsync(release, dir, null, CancellationToken.None);
            Assert.False(hash.Success);
            Assert.False(File.Exists(Path.Combine(dir, "MFDConnect-2.1.0-x64-Setup.exe")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task ConcurrentDownload_IsRejected()
    {
        using var server = new FixtureServer();
        var payload = new byte[256 * 1024];
        Random.Shared.NextBytes(payload);
        var hash = Convert.ToHexString(SHA256.HashData(payload));
        server.MapBytes("/setup.exe", payload, delayMs: 400);
        server.Map("/SHA256SUMS.txt", 200, hash + "  MFDConnect-2.1.0-x64-Setup.exe\n");
        var release = FixtureRelease(server.Origin + "/setup.exe", server.Origin + "/SHA256SUMS.txt", payload.Length);
        var dir = Directory.CreateTempSubdirectory("mfd-update-").FullName;
        try
        {
            using var downloader = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), new Sha256Verifier(), null, allowFixture: true);
            var first = downloader.DownloadAsync(release, dir, null, CancellationToken.None);
            await Task.Delay(40);
            var second = await downloader.DownloadAsync(release, dir, null, CancellationToken.None);
            Assert.False(second.Success);
            Assert.Contains("already", second.Detail, StringComparison.OrdinalIgnoreCase);
            Assert.True((await first).Success);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task InstallSupervisor_RefusesActiveSessionAndBadHash()
    {
        var dir = Directory.CreateTempSubdirectory("mfd-install-").FullName;
        var installer = Path.Combine(dir, "MFDConnect-2.1.0-x64-Setup.exe");
        File.WriteAllText(installer, "setup");
        var script = Path.Combine(dir, "Update-Supervisor.ps1");
        File.WriteAllText(script, "# fixture");
        var release = FixtureRelease(
            UpdateEndpoints.OfficialAssetUrl("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe"),
            UpdateEndpoints.OfficialAssetUrl("v2.1.0", "SHA256SUMS.txt"),
            5);
        try
        {
            var busy = new NsisInstallSupervisor(new Sha256Verifier(), new Host(session: true), script, dir);
            var blocked = await busy.PrepareAsync(release, installer, new string('A', 64), true, () => true, CancellationToken.None);
            Assert.False(blocked.Started);
            Assert.Contains("session", blocked.Detail, StringComparison.OrdinalIgnoreCase);

            var idle = new NsisInstallSupervisor(new Sha256Verifier(), new Host(session: false), script, dir);
            var hash = await idle.PrepareAsync(release, installer, new string('A', 64), true, () => true, CancellationToken.None);
            Assert.False(hash.Started);
            Assert.Contains("SHA-256", hash.Detail, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("2.1.0", "2.1.0.0", true)]
    [InlineData("2.1.0", "2.1.01", false)]
    [InlineData("v2.1.0+build", "2.1.0", true)]
    [InlineData("2.1.0", "not-a-version", false)]
    public void Versions_RequireExactNormalizedEquality(string left, string right, bool equal)
    {
        Assert.Equal(equal, ProductVersionComparer.AreEqual(left, right));
        Assert.Equal(!equal && left == "2.1.0" && right == "2.1.01", !ProductVersionComparer.TryParse(right, out _) && right == "2.1.01");
    }

    [Fact]
    public void OlderReleaseWithoutIntegrityFile_IsUpToDate()
    {
        var json = ReleaseJson("v1.0.0", "MFDConnect-1.0.0-x64-Setup.exe", includeSums: false);
        var parsed = ReleaseCatalog.ParseLatest(json, new Version(2, 0, 0));
        Assert.Equal(ReleaseParseStatus.UpToDate, parsed.Status);
        Assert.Null(parsed.Release);
    }

    [Fact]
    public void NewerReleaseWithoutIntegrityFile_IsRejected()
    {
        var json = ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe", includeSums: false);
        Assert.Equal(ReleaseParseStatus.MissingAsset, ReleaseCatalog.ParseLatest(json, new Version(2, 0, 0)).Status);
    }

    [Fact]
    public void NewerRelease_RejectsForeignDuplicateAndMismatchedDigest()
    {
        var foreign = ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe")
            .Replace(UpdateEndpoints.OfficialAssetUrl("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe"), "https://example.invalid/MFDConnect-2.1.0-x64-Setup.exe");
        Assert.Equal(ReleaseParseStatus.UnexpectedAsset, ReleaseCatalog.ParseLatest(foreign, new Version(2, 0, 0)).Status);

        var duplicate = ReleaseJson("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe")
            .Replace("\"assets\":[", "\"assets\":[{\"name\":\"SHA256SUMS.txt\",\"size\":80,\"browser_download_url\":\"" + UpdateEndpoints.OfficialAssetUrl("v2.1.0", "SHA256SUMS.txt") + "\"},");
        Assert.Equal(ReleaseParseStatus.UnexpectedAsset, ReleaseCatalog.ParseLatest(duplicate, new Version(2, 0, 0)).Status);

        Assert.False(ReleaseCatalog.DigestMatches("sha256:" + new string('b', 64), new string('a', 64)));
        Assert.True(ReleaseCatalog.DigestMatches("sha256:" + new string('A', 64), new string('a', 64)));
    }

    [Fact]
    public void InstallResult_IsParsedStructurally()
    {
        var dir = Directory.CreateTempSubdirectory("mfd-result-").FullName;
        var path = Path.Combine(dir, "last-install.json");
        try
        {
            File.WriteAllText(path, "{\"Status\":\"Succeeded\",\"Detail\":\"ok\",\"ExitCode\":0,\"ExpectedVersion\":\"2.1.0\",\"note\":\"Failed NeedsUser RestartRequired\"}");
            var success = InstallResultStore.TryRead(path);
            Assert.Equal(InstallOutcomeKind.Succeeded, success!.Kind);

            File.WriteAllText(path, "{\"Status\":\"RestartRequired\",\"Detail\":\"reboot\",\"ExitCode\":3010,\"ExpectedVersion\":\"2.1.0\"}");
            Assert.Equal(InstallOutcomeKind.RestartRequired, InstallResultStore.TryRead(path)!.Kind);

            File.WriteAllText(path, "{\"Status\":\"NeedsUser\",\"Detail\":\"prerequisite\",\"ExitCode\":1,\"ExpectedVersion\":\"2.1.0\"}");
            Assert.Equal(InstallOutcomeKind.NeedsUser, InstallResultStore.TryRead(path)!.Kind);

            File.WriteAllText(path, "{\"Status\":\"InstallerFailed\",\"Detail\":\"Setup exited with code 1.\",\"ExitCode\":1,\"ExpectedVersion\":\"2.1.0\"}");
            var failed = InstallResultStore.TryRead(path)!;
            Assert.Equal(InstallOutcomeKind.Failed, failed.Kind);
            Assert.True(InstallResultStore.BlocksAutomaticInstall(failed, "2.1.0"));
            Assert.False(InstallResultStore.BlocksAutomaticInstall(failed, "2.2.0"));

            File.WriteAllText(path, "Succeeded Failed");
            Assert.Equal(InstallOutcomeKind.Unreadable, InstallResultStore.TryRead(path)!.Kind);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task ProductionRuntime_RejectsFixtureEndpointsAndLoopbackDownloads()
    {
        Assert.Throws<InvalidOperationException>(() => new GitHubReleaseClient(null, "http://127.0.0.1:9/latest", "2.0.0", allowFixture: false));
        using var production = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), new Sha256Verifier());
        var release = FixtureRelease("http://127.0.0.1:9/setup.exe", "http://127.0.0.1:9/SHA256SUMS.txt", 4);
        var dir = Directory.CreateTempSubdirectory("mfd-prod-").FullName;
        try
        {
            var refused = await production.DownloadAsync(release, dir, null, CancellationToken.None);
            Assert.False(refused.Success);
            Assert.Contains("official", refused.Detail, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Download_RejectsSizeMismatchMissingDigestAndForeignRedirect()
    {
        using var server = new FixtureServer();
        var payload = Encoding.UTF8.GetBytes("sized");
        var hash = Convert.ToHexString(SHA256.HashData(payload));
        server.MapBytes("/setup.exe", payload);
        server.Map("/SHA256SUMS.txt", 200, hash + "  MFDConnect-2.1.0-x64-Setup.exe\n");
        server.Map("/missing-sums", 200, "no digest");
        server.MapRedirect("/cdn", "https://objects.githubusercontent.com/github-production-release-asset/setup.exe");
        var dir = Directory.CreateTempSubdirectory("mfd-size-").FullName;
        try
        {
            using var downloader = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), new Sha256Verifier(), null, allowFixture: true);
            var wrongSize = FixtureRelease(server.Origin + "/setup.exe", server.Origin + "/SHA256SUMS.txt", payload.Length + 3);
            var size = await downloader.DownloadAsync(wrongSize, dir, null, CancellationToken.None);
            Assert.False(size.Success);
            Assert.Contains("size", size.Detail, StringComparison.OrdinalIgnoreCase);

            var missing = FixtureRelease(server.Origin + "/setup.exe", server.Origin + "/missing-sums", payload.Length);
            var digest = await downloader.DownloadAsync(missing, dir, null, CancellationToken.None);
            Assert.False(digest.Success);
            Assert.Contains("SHA-256", digest.Detail, StringComparison.OrdinalIgnoreCase);

            var redirected = FixtureRelease(server.Origin + "/cdn", server.Origin + "/SHA256SUMS.txt", payload.Length);
            var cdn = await downloader.DownloadAsync(redirected, dir, null, CancellationToken.None);
            Assert.False(cdn.Success);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void SupervisorLibrary_ComparesVersionsAndClassifiesNsisCodes()
    {
        var root = FindRepoRoot();
        var lib = Path.Combine(root, "tools", "Installer", "Update-SupervisorLib.ps1");
        var script = Path.Combine(root, "tools", "Installer", "Update-Supervisor.ps1");
        Assert.True(File.Exists(lib));
        var source = File.ReadAllText(script);
        Assert.DoesNotContain("StartsWith($ExpectedVersion)", source);
        Assert.DoesNotContain("Stop-Process", source);
        Assert.Contains("Test-MfdVersionEqual", source);
        Assert.Contains("3010", source);

        Assert.True(InvokeVersionEqual(lib, "2.1.0", "2.1.0.0"));
        Assert.False(InvokeVersionEqual(lib, "2.1.0", "2.1.01"));
        Assert.True(InvokeVersionOrder(lib, "2.10.0", "2.9.0"));
        Assert.False(InvokeVersionEqual(lib, "2.1.0+abc", "2.1.1"));
        Assert.True(InvokeVersionEqual(lib, "v2.1.0+abc", "2.1.0"));
        Assert.Equal("Succeeded", InvokeNsis(lib, 0));
        Assert.Equal("InstallerFailed", InvokeNsis(lib, 1));
        Assert.Equal("RestartRequired", InvokeNsis(lib, 3010));
    }

    [Fact]
    public void SupervisorAndInstaller_PreserveUserDataAndRefuseForcedClose()
    {
        var root = FindRepoRoot();
        var supervisor = File.ReadAllText(Path.Combine(root, "tools", "Installer", "Update-Supervisor.ps1"));
        var layout = File.ReadAllText(Path.Combine(root, "tools", "Installer", "Install-Layout.ps1"));
        Assert.DoesNotContain("Remove-Item -LiteralPath $env:LOCALAPPDATA", supervisor);
        Assert.Contains("civil-display", layout + File.ReadAllText(Path.Combine(root, "tools", "Installer", "README.md")));
        Assert.Contains("does not terminate running sessions", layout);
        Assert.Contains("Setup was not started", supervisor);
    }

    private static bool InvokeVersionEqual(string lib, string left, string right)
    {
        var output = RunPowerShell(". '" + lib.Replace("'", "''") + "'; if (Test-MfdVersionEqual '" + left + "' '" + right + "') { 'yes' } else { 'no' }");
        return output.Trim() == "yes";
    }

    private static bool InvokeVersionOrder(string lib, string newer, string older)
    {
        var command = ". '" + lib.Replace("'", "''") + "'; $a = ConvertTo-MfdVersion '" + newer + "'; $b = ConvertTo-MfdVersion '" + older + "'; if ($a[0] -gt $b[0] -or ($a[0] -eq $b[0] -and $a[1] -gt $b[1])) { 'yes' } else { 'no' }";
        return RunPowerShell(command).Trim() == "yes";
    }

    private static string InvokeNsis(string lib, int code) =>
        RunPowerShell(". '" + lib.Replace("'", "''") + "'; Get-MfdNsisOutcome " + code).Trim();

    private static string RunPowerShell(string command)
    {
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = System.Diagnostics.Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit(15000);
        Assert.True(process.ExitCode == 0, error + output);
        return output;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException();
    }

    private sealed class Host(bool session) : MFDConnect.Shared.Contracts.IUpdateHost
    {
        public event EventHandler? SessionChanged { add { } remove { } }
        public bool SessionActive => session;
        public int LauncherInstanceCount => 1;
        public int LauncherProcessId => Environment.ProcessId;
        public string LauncherPath => "MFDConnect.Launcher.exe";
        public Task<bool> RequestExitAsync(Func<bool> commit) => Task.FromResult(false);
    }

    private static OfficialRelease FixtureRelease(string installer, string sums, long size) => new(
        "v2.1.0", new Version(2, 1, 0, 0), "2.1.0", DateTimeOffset.UtcNow, "notes",
        "https://github.com/Apch132/MFDconnect/releases",
        new ReleaseAsset("MFDConnect-2.1.0-x64-Setup.exe", size, new Uri(installer), null),
        new ReleaseAsset("SHA256SUMS.txt", 0, new Uri(sums), null));

    private static string ReleaseJson(string tag, string installer, string origin = "https://github.com", bool includeSums = true)
    {
        var installerUrl = origin.Contains("github.com", StringComparison.OrdinalIgnoreCase)
            ? UpdateEndpoints.OfficialAssetUrl(tag, installer)
            : origin + "/setup.exe";
        var sumsUrl = origin.Contains("github.com", StringComparison.OrdinalIgnoreCase)
            ? UpdateEndpoints.OfficialAssetUrl(tag, "SHA256SUMS.txt")
            : origin + "/SHA256SUMS.txt";
        var sums = includeSums
            ? ",{\"name\":\"SHA256SUMS.txt\",\"size\":80,\"browser_download_url\":\"" + sumsUrl + "\"}"
            : "";
        return "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"published_at\":\"2026-12-01T00:00:00Z\",\"body\":\"notes\",\"html_url\":\"https://github.com/Apch132/MFDconnect/releases/tag/" + tag + "\",\"assets\":[{\"name\":\"" + installer + "\",\"size\":120,\"browser_download_url\":\"" + installerUrl + "\"}" + sums + "]}";
    }

    private sealed class FixedSpace(long bytes) : MFDConnect.Shared.Contracts.IFreeSpaceProbe
    {
        public long AvailableBytes(string path) => bytes;
    }

    private sealed class FixtureServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly Dictionary<string, Func<HttpListenerContext, Task>> _routes = new(StringComparer.Ordinal);
        public string Origin { get; }

        public FixtureServer()
        {
            var port = 18000 + Random.Shared.Next(1000);
            Origin = "http://127.0.0.1:" + port;
            _listener.Prefixes.Add(Origin + "/");
            _listener.Start();
            _ = Task.Run(Listen);
        }

        public void Map(string path, int status, string body) =>
            _routes[path] = async ctx =>
            {
                var bytes = Encoding.UTF8.GetBytes(body);
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            };

        public void MapBytes(string path, byte[] body, int delayMs = 0) =>
            _routes[path] = async ctx =>
            {
                if (delayMs > 0) await Task.Delay(delayMs);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentLength64 = body.Length;
                await ctx.Response.OutputStream.WriteAsync(body);
                ctx.Response.Close();
            };

        public void MapRedirect(string path, string location) =>
            _routes[path] = ctx =>
            {
                ctx.Response.StatusCode = 302;
                ctx.Response.RedirectLocation = location;
                ctx.Response.Close();
                return Task.CompletedTask;
            };

        private async Task Listen()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); }
                catch (HttpListenerException) { break; }
                catch (ObjectDisposedException) { break; }
                var path = ctx.Request.Url?.AbsolutePath ?? "/";
                if (_routes.TryGetValue(path, out var route)) await route(ctx);
                else { ctx.Response.StatusCode = 404; ctx.Response.Close(); }
            }
        }

        public void Dispose()
        {
            _listener.Stop();
            _listener.Close();
        }
    }
}
