using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;
using MFDConnect.UI.Updates;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

public sealed class SoftwareUpdateUiTests
{
    [Fact]
    public void Preferences_PersistAndKeepManualActionsIndependent()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var prefs = new SoftwareUpdatePreferences(path);
            Assert.True(prefs.Current.AutoCheck);
            Assert.False(prefs.Current.AutoDownload);
            Assert.False(prefs.Current.AutoInstall);
            prefs.Save(new(true, true, true));
            Assert.True(new SoftwareUpdatePreferences(path).Current.AutoInstall);
            prefs.Save(new(false, true, true));
            var normalized = new SoftwareUpdatePreferences(path).Current;
            Assert.False(normalized.AutoCheck);
            Assert.False(normalized.AutoDownload);
            Assert.False(normalized.AutoInstall);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Service_DoesNotClaimUpToDateUntilConfirmed()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        var dir = Directory.CreateTempSubdirectory("mfd-svc-").FullName;
        try
        {
            var prefs = new SoftwareUpdatePreferences(path);
            prefs.Save(new(false, false, false));
            var service = Create(prefs, dir, new Fetch(ReleaseParseStatus.Ok, Release("1.0.0")));
            await service.StartAsync();
            Assert.Equal(UpdateLampState.Disabled, service.Snapshot.Lamp);
            await service.CheckAsync(true);
            Assert.Equal(UpdateLampState.UpToDate, service.Snapshot.Lamp);

            var newer = Create(new SoftwareUpdatePreferences(path + "2"), dir, new Fetch(ReleaseParseStatus.Ok, Release("2.1.0")));
            await newer.CheckAsync(true);
            Assert.Equal(UpdateLampState.UpdateAvailable, newer.Snapshot.Lamp);
            newer.OpenPanel();
            Assert.True(newer.Snapshot.PanelOpen);
            newer.ClosePanel();
            Assert.False(newer.Snapshot.PanelOpen);

            var older = Create(new SoftwareUpdatePreferences(path + "3"), dir, new Fetch(ReleaseParseStatus.Ok, Release("1.4.0")));
            await older.CheckAsync(true);
            Assert.Equal(UpdateLampState.UpToDate, older.Snapshot.Lamp);
            Assert.Null(older.Snapshot.Release);

            var missing = Create(new SoftwareUpdatePreferences(path + "4"), dir, new Fetch(ReleaseParseStatus.NoRelease, null));
            await missing.CheckAsync(true);
            Assert.NotEqual(UpdateLampState.UpToDate, missing.Snapshot.Lamp);

            var offline = Create(new SoftwareUpdatePreferences(path + "5"), dir, new Fetch(ReleaseParseStatus.Invalid, null, unreachable: true));
            await offline.CheckAsync(true);
            Assert.Equal(UpdateLampState.Unreachable, offline.Snapshot.Lamp);
        }
        finally
        {
            Directory.Delete(dir, true);
            foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(file);
        }
    }

    [Fact]
    public void LauncherShell_PlacesLampInAllThreePresentations()
    {
        var root = FindRepoRoot();
        var shell = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml"));
        Assert.Contains("ClassicLampHost", shell);
        Assert.Contains("KneeboardLampHost", shell);
        Assert.Contains("MfdLampHost", shell);
        Assert.DoesNotContain("WebView", shell);
        var settings = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "LauncherSettingsPage.xaml"));
        Assert.Contains("Automatically check for updates", settings);
        Assert.Contains("Automatically download updates", settings);
        Assert.Contains("Automatically install downloaded updates", settings);
        Assert.Contains("Check for updates now", settings);
        var lamp = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Launcher", "BitUpdateLamp.cs"));
        Assert.Contains("UPDATE", lamp);
        Assert.Contains("AVAIL", lamp);
        Assert.Contains("UP TO DATE", lamp);
        Assert.DoesNotContain("MFDConnect.Core", lamp);
    }

    [Fact]
    public async Task Service_ResumesDeferredCheckAfterSessionEnds()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        var dir = Directory.CreateTempSubdirectory("mfd-resume-").FullName;
        try
        {
            var host = new MutableHost { SessionActive = true };
            var prefs = new SoftwareUpdatePreferences(path);
            var service = new SoftwareUpdateService(new Fetch(ReleaseParseStatus.Ok, Release("2.1.0")), new IdleDownloader(), new OkIntegrity(), new IdleInstaller(), host, prefs, dir);
            await service.CheckAsync(true);
            Assert.Contains("deferred", service.Snapshot.Detail, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(UpdateLampState.Unknown, service.Snapshot.Lamp);

            host.SessionActive = false;
            host.Raise();
            await WaitUntil(() => service.Snapshot.Lamp == UpdateLampState.UpdateAvailable);
            Assert.Equal(UpdateLampState.UpdateAvailable, service.Snapshot.Lamp);
        }
        finally
        {
            Directory.Delete(dir, true);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task Service_SerializesCheckDuringDownloadAndIgnoresLateProgress()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        var dir = Directory.CreateTempSubdirectory("mfd-race-").FullName;
        try
        {
            var prefs = new SoftwareUpdatePreferences(path);
            prefs.Save(new(true, false, false));
            var downloader = new SlowDownloader();
            var service = new SoftwareUpdateService(new CountingFetch(Release("2.1.0")), downloader, new OkIntegrity(), new IdleInstaller(), new IdleHost(), prefs, dir);
            await service.CheckAsync(true);
            var download = service.DownloadAsync();
            await downloader.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(UpdatePhase.Downloading, service.Snapshot.Phase);

            await service.CheckAsync(true);
            Assert.Equal(UpdatePhase.Downloading, service.Snapshot.Phase);
            Assert.Equal(1, downloader.Calls);

            service.CancelDownload();
            downloader.Finish();
            await download.WaitAsync(TimeSpan.FromSeconds(5));
            downloader.ReportLate();
            await Task.Delay(50);
            Assert.NotEqual(UpdatePhase.Downloading, service.Snapshot.Phase);
            Assert.False(service.Snapshot.IntegrityVerified);
        }
        finally
        {
            Directory.Delete(dir, true);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task Service_KeepsInstallResultAcrossStartupCheckAndBlocksAutomaticRetry()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        var dir = Directory.CreateTempSubdirectory("mfd-loop-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "last-install.json"),
                "{\"Status\":\"InstallerFailed\",\"Detail\":\"Setup exited with code 1.\",\"ExitCode\":1,\"ExpectedVersion\":\"2.1.0\"}");
            var prefs = new SoftwareUpdatePreferences(path);
            prefs.Save(new(true, true, true));
            var installer = new CountingInstaller();
            var service = new SoftwareUpdateService(
                new Fetch(ReleaseParseStatus.Ok, Release("2.1.0")),
                new ReadyDownloader(dir),
                new OkIntegrity(),
                installer,
                new IdleHost(),
                prefs,
                dir);
            await service.StartAsync();
            Assert.Contains("Previous update failed", service.Snapshot.Detail, StringComparison.Ordinal);
            Assert.Contains("Setup exited with code 1", service.Snapshot.Detail, StringComparison.Ordinal);
            Assert.Equal(0, installer.Calls);
            Assert.Equal(UpdatePhase.Verified, service.Snapshot.Phase);

            await service.InstallAsync(true);
            Assert.Equal(1, installer.Calls);
        }
        finally
        {
            Directory.Delete(dir, true);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task Service_DoesNotInstallWhenSessionStartsDuringPreparation()
    {
        var path = Path.Combine(Path.GetTempPath(), "mfd-updates-" + Guid.NewGuid().ToString("N") + ".json");
        var dir = Directory.CreateTempSubdirectory("mfd-session-").FullName;
        try
        {
            var host = new MutableHost();
            var installer = new CountingInstaller();
            var prefs = new SoftwareUpdatePreferences(path);
            var service = new SoftwareUpdateService(new Fetch(ReleaseParseStatus.Ok, Release("2.1.0")), new ReadyDownloader(dir), new SessionIntegrity(host), installer, host, prefs, dir);
            await service.CheckAsync(true);
            await service.DownloadAsync();
            Assert.Equal(UpdatePhase.Verified, service.Snapshot.Phase);
            await service.InstallAsync(true);
            Assert.Equal(0, installer.Calls);
            Assert.Contains("session", service.Snapshot.Detail, StringComparison.OrdinalIgnoreCase);
            Assert.False(host.ExitRequested);
        }
        finally
        {
            Directory.Delete(dir, true);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var start = DateTime.UtcNow;
        while (!condition() && DateTime.UtcNow - start < TimeSpan.FromSeconds(5))
            await Task.Delay(20);
    }

    private static SoftwareUpdateService Create(SoftwareUpdatePreferences prefs, string dir, IReleaseClient releases) =>
        new(releases, new IdleDownloader(), new OkIntegrity(), new IdleInstaller(), new IdleHost(), prefs, dir);

    private static OfficialRelease Release(string version)
    {
        ProductVersionComparer.TryParse(version, out var parsed);
        var text = ProductVersionComparer.Format(parsed);
        return new("v" + text, parsed, text, DateTimeOffset.UtcNow, "notes",
            "https://github.com/Apch132/MFDconnect/releases",
            new ReleaseAsset(UpdateEndpoints.InstallerFileName(text), 10, new Uri(UpdateEndpoints.OfficialAssetUrl("v" + text, UpdateEndpoints.InstallerFileName(text))), null),
            new ReleaseAsset("SHA256SUMS.txt", 10, new Uri(UpdateEndpoints.OfficialAssetUrl("v" + text, "SHA256SUMS.txt")), null));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException();
    }

    private sealed class Fetch(ReleaseParseStatus status, OfficialRelease? release, bool unreachable = false) : IReleaseClient
    {
        public Task<ReleaseFetchResult> FetchLatestAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ReleaseFetchResult(status, release, status.ToString(), unreachable, false, null));
    }

    private sealed class IdleDownloader : IUpdateDownloader
    {
        public Task<DownloadResult> DownloadAsync(OfficialRelease release, string destinationDirectory, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken) =>
            Task.FromResult(new DownloadResult(false, null, "unused", false));
    }

    private sealed class OkIntegrity : IIntegrityVerifier
    {
        public Task<IntegrityResult> VerifyAsync(string filePath, string expectedSha256, CancellationToken cancellationToken) =>
            Task.FromResult(new IntegrityResult(true, expectedSha256, "ok"));
    }

    private sealed class IdleInstaller : IInstallSupervisor
    {
        public Task<InstallPreparation> PrepareAsync(OfficialRelease release, string installerPath, string expectedSha256, bool silent, Func<bool> stillAuthorized, CancellationToken cancellationToken) =>
            Task.FromResult(new InstallPreparation(false, "unused", true));
        public void Revoke() { }
    }

    private sealed class IdleHost : IUpdateHost
    {
        public event EventHandler? SessionChanged { add { } remove { } }
        public bool SessionActive => false;
        public int LauncherInstanceCount => 1;
        public int LauncherProcessId => Environment.ProcessId;
        public string LauncherPath => "MFDConnect.Launcher.exe";
        public Task<bool> RequestExitAsync(Func<bool> commit) => Task.FromResult(false);
    }

    private sealed class MutableHost : IUpdateHost
    {
        public event EventHandler? SessionChanged;
        public bool SessionActive { get; set; }
        public bool ExitRequested { get; private set; }
        public int LauncherInstanceCount => 1;
        public int LauncherProcessId => Environment.ProcessId;
        public string LauncherPath => "MFDConnect.Launcher.exe";
        public Task<bool> RequestExitAsync(Func<bool> commit)
        {
            ExitRequested = true;
            return Task.FromResult(commit());
        }
        public void Raise() => SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class CountingFetch(OfficialRelease release) : IReleaseClient
    {
        public Task<ReleaseFetchResult> FetchLatestAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ReleaseFetchResult(ReleaseParseStatus.Ok, release, "ok", false, false, null));
    }

    private sealed class SlowDownloader : IUpdateDownloader
    {
        private readonly TaskCompletionSource _finish = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private IProgress<DownloadProgress>? _progress;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls { get; private set; }

        public async Task<DownloadResult> DownloadAsync(OfficialRelease release, string destinationDirectory, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
        {
            Calls++;
            _progress = progress;
            Started.TrySetResult();
            try { await _finish.Task.WaitAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return new(false, null, "Download cancelled.", true); }
            return new(false, null, "Download cancelled.", true);
        }

        public void Finish() => _finish.TrySetResult();
        public void ReportLate() => _progress?.Report(new DownloadProgress(9, 10));
    }

    private sealed class ReadyDownloader(string directory) : IUpdateDownloader
    {
        public Task<DownloadResult> DownloadAsync(OfficialRelease release, string destinationDirectory, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, release.Installer.Name);
            File.WriteAllText(path, "setup");
            return Task.FromResult(new DownloadResult(true, path, new string('A', 64), false));
        }
    }

    private sealed class CountingInstaller : IInstallSupervisor
    {
        public int Calls { get; private set; }
        public Task<InstallPreparation> PrepareAsync(OfficialRelease release, string installerPath, string expectedSha256, bool silent, Func<bool> stillAuthorized, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new InstallPreparation(false, "fixture install refused", true));
        }
        public void Revoke() { }
    }

    private sealed class SessionIntegrity(MutableHost host) : IIntegrityVerifier
    {
        public Task<IntegrityResult> VerifyAsync(string filePath, string expectedSha256, CancellationToken cancellationToken)
        {
            host.SessionActive = true;
            return Task.FromResult(new IntegrityResult(true, expectedSha256, "ok"));
        }
    }
}
