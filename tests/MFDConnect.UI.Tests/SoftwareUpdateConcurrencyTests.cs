using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;
using MFDConnect.UI.Updates;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Deferred requests, consent and state transitions. Every interleaving is forced with explicit
/// gates and events raised by the test, so no scenario depends on timing.
/// </summary>
public sealed class SoftwareUpdateConcurrencyTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private readonly string _directory = Directory.CreateTempSubdirectory("mfd-concurrency-").FullName;
    private readonly Host _host = new();
    private readonly Releases _releases = new("2.1.0");
    private readonly Downloader _downloader;
    private readonly Integrity _integrity = new();
    private readonly Supervisor _supervisor = new();
    private readonly SoftwareUpdatePreferences _preferences;
    private readonly SoftwareUpdateService _service;

    public SoftwareUpdateConcurrencyTests()
    {
        _downloader = new Downloader(_directory);
        _preferences = new SoftwareUpdatePreferences(Path.Combine(_directory, "preferences.json"));
        _preferences.Save(new(true, false, false));
        _service = new SoftwareUpdateService(_releases, _downloader, _integrity, _supervisor, _host, _preferences, _directory);
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, true); }
        catch (IOException) { }
    }

    [Fact]
    public async Task DeferredInstall_SurvivesABusyGate_AndRunsExactlyOnce()
    {
        await VerifiedAsync();
        _host.Start();
        await _service.InstallAsync(true);
        var gate = _releases.Hold();
        _host.SessionActive = false;
        var check = _service.CheckAsync(true);

        _host.Raise();
        Assert.Equal(0, _supervisor.Calls);
        gate.SetResult();
        await check.WaitAsync(Patience);

        Assert.Equal(1, _supervisor.Calls);
        _host.Raise();
        _host.Raise();
        Assert.Equal(1, _supervisor.Calls);
    }

    [Fact]
    public async Task DisablingAutomaticInstall_RevokesTheDeferredOne_EvenIfEnabledAgain()
    {
        _preferences.Save(new(true, true, true));
        _integrity.OnVerify = _host.Start;
        await _service.StartAsync();
        Assert.Equal(UpdatePhase.Verified, _service.Snapshot.Phase);
        _integrity.OnVerify = null;

        _service.SetPreferences(new(true, true, false));
        _service.SetPreferences(new(true, true, true));
        _host.Stop();

        Assert.Equal(0, _supervisor.Calls);
    }

    [Fact]
    public async Task ManualDeferredInstall_DoesNotDependOnAutomaticPreferences()
    {
        await VerifiedAsync();
        _host.Start();
        await _service.InstallAsync(true);

        _service.SetPreferences(new(false, false, false));
        _host.Stop();

        Assert.Equal(1, _supervisor.Calls);
    }

    [Fact]
    public async Task UserCancellation_DropsDeferredDownloadAndInstall()
    {
        await _service.CheckAsync(true);
        _host.Start();
        await _service.DownloadAndInstallAsync(true);

        _service.CancelDownload();
        _host.Stop();

        Assert.Equal(0, _downloader.Calls);
        Assert.Equal(0, _supervisor.Calls);
    }

    [Fact]
    public async Task ReleaseChange_InvalidatesTheDeferredInstall()
    {
        await VerifiedAsync();
        _host.Start();
        await _service.InstallAsync(true);
        _releases.Version = "2.2.0";
        _host.SessionActive = false;

        await _service.CheckAsync(true);
        _host.Raise();

        Assert.Equal("2.2.0", _service.Snapshot.Release!.VersionText);
        Assert.Equal(0, _supervisor.Calls);
        Assert.Equal(UpdatePhase.Ready, _service.Snapshot.Phase);
    }

    [Fact]
    public async Task AutomaticFlowInterruptedByASession_ResumesDownloadAndInstallOnce()
    {
        _preferences.Save(new(true, true, true));
        _releases.OnFetch = _host.Start;
        await _service.StartAsync();
        Assert.Equal(0, _downloader.Calls);
        _releases.OnFetch = null;

        _host.Stop();

        Assert.Equal(1, _downloader.Calls);
        Assert.Equal(1, _supervisor.Calls);
        _host.Raise();
        Assert.Equal(1, _supervisor.Calls);
    }

    [Fact]
    public async Task InstallFailure_IsNotRetriedByLaterSessionChanges()
    {
        await VerifiedAsync();
        _host.Start();
        await _service.InstallAsync(true);

        _host.Stop();
        _host.Start();
        _host.Stop();

        Assert.Equal(1, _supervisor.Calls);
    }

    [Fact]
    public async Task RecordedFailure_BlocksTheAutomaticFlowAcrossSessions()
    {
        File.WriteAllText(Path.Combine(_directory, InstallResultStore.ResultFileName),
            "{\"Status\":\"InstallerFailed\",\"ExitCode\":1,\"ExpectedVersion\":\"2.1.0\"}");
        _preferences.Save(new(true, true, true));
        _releases.OnFetch = _host.Start;
        await _service.StartAsync();
        _releases.OnFetch = null;

        _host.Stop();
        _host.Start();
        _host.Stop();

        Assert.Equal(1, _downloader.Calls);
        Assert.Equal(0, _supervisor.Calls);
    }

    [Theory]
    [InlineData("{\"Status\":\"Succ")]
    [InlineData("")]
    public async Task UnreadableResult_BlocksAutomaticInstall_ButNotAManualOne(string content)
    {
        File.WriteAllText(Path.Combine(_directory, InstallResultStore.ResultFileName), content);
        _preferences.Save(new(true, true, true));

        await _service.StartAsync();

        Assert.Equal(0, _supervisor.Calls);
        Assert.Equal(UpdatePhase.Verified, _service.Snapshot.Phase);
        await _service.InstallAsync(true);
        Assert.Equal(1, _supervisor.Calls);
    }

    [Fact]
    public async Task Start_RevokesEarlierAuthorizations_AndKeepsAnotherWindowsPartialFile()
    {
        var partial = Path.Combine(_directory, "MFDConnect-2.1.0-x64-Setup.exe.partial");
        File.WriteAllText(partial, "other window");
        using (ExclusiveFileLock.TryAcquire(Path.Combine(_directory, UpdateFiles.DownloadLock)))
        {
            _preferences.Save(new(false, false, false));
            await _service.StartAsync();
            Assert.True(File.Exists(partial));
        }

        Assert.Equal(1, _supervisor.Revocations);
    }

    [Fact]
    public async Task SessionStartingWhileWaitingForClose_Revokes_ThenResumesAfterTheSession()
    {
        await VerifiedAsync();
        _supervisor.Start();
        await _service.InstallAsync(true);
        Assert.Equal(UpdatePhase.WaitingForClose, _service.Snapshot.Phase);
        await _service.InstallAsync(true);
        await _service.CheckAsync(true);
        Assert.Equal((1, UpdatePhase.WaitingForClose), (_supervisor.Calls, _service.Snapshot.Phase));

        var revoked = _supervisor.Revocations;
        _host.Start();

        Assert.True(_supervisor.Revocations > revoked);
        Assert.False(_supervisor.StillAuthorized!());
        Assert.Equal(UpdatePhase.Verified, _service.Snapshot.Phase);
        _host.Stop();
        Assert.Equal(2, _supervisor.Calls);
    }

    [Fact]
    public async Task SessionStartingAndEndingDuringPreparation_KeepsTheInstallPending()
    {
        await VerifiedAsync();
        var first = true;
        _supervisor.OnPrepare = () =>
        {
            if (!first) return;
            first = false;
            _host.Start();
            _host.Stop();
        };

        await _service.InstallAsync(true).WaitAsync(Patience);

        Assert.Equal(2, _supervisor.Calls);
    }

    [Fact]
    public async Task SupervisorEndingBeforeTheClose_LeavesTheWaitingState()
    {
        await VerifiedAsync();
        var ended = _supervisor.Start();
        await _service.InstallAsync(true);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _service.Changed += (_, _) => { if (_service.Snapshot.Phase == UpdatePhase.Verified) changed.TrySetResult(); };

        ended.SetResult("MFDConnect did not close. Setup was not started.");
        await changed.Task.WaitAsync(Patience);

        Assert.Contains("did not close", _service.Snapshot.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisablingAutomaticInstall_WhileWaitingForClose_WithdrawsTheAuthorization()
    {
        _preferences.Save(new(true, true, true));
        _supervisor.Start();
        await _service.StartAsync();
        Assert.Equal(UpdatePhase.WaitingForClose, _service.Snapshot.Phase);
        var revoked = _supervisor.Revocations;

        _service.SetPreferences(new(true, true, false));

        Assert.Equal(revoked + 1, _supervisor.Revocations);
        Assert.False(_supervisor.StillAuthorized!());
    }

    [Fact]
    public async Task DisablingAutomaticDownload_CancelsTheRunningAutomaticDownload()
    {
        _preferences.Save(new(true, true, false));
        _downloader.Hold = true;
        var start = _service.StartAsync();
        await _downloader.Started.Task.WaitAsync(Patience);

        _service.SetPreferences(new(true, false, false));
        await start.WaitAsync(Patience);

        Assert.True(_downloader.Cancelled);
        Assert.Equal(UpdatePhase.Ready, _service.Snapshot.Phase);
    }

    [Fact]
    public async Task UnexpectedFailure_DoesNotLeaveTheServiceBusy()
    {
        _releases.OnFetch = () => throw new NotSupportedException("boom");

        await _service.CheckAsync(true);

        Assert.Equal((UpdateLampState.CheckError, UpdatePhase.Idle), (_service.Snapshot.Lamp, _service.Snapshot.Phase));
        _releases.OnFetch = null;
        await _service.CheckAsync(true);
        Assert.Equal(UpdateLampState.UpdateAvailable, _service.Snapshot.Lamp);
    }

    private async Task VerifiedAsync()
    {
        await _service.CheckAsync(true);
        await _service.DownloadAsync();
        Assert.Equal(UpdatePhase.Verified, _service.Snapshot.Phase);
    }

    // Every fake completes synchronously unless a test holds it, so resumed work
    // has finished when the raising call returns.
    private sealed class Host : IUpdateHost
    {
        public event EventHandler? SessionChanged;
        public bool SessionActive { get; set; }
        public int LauncherInstanceCount => 1;
        public int LauncherProcessId => Environment.ProcessId;
        public string LauncherPath => "MFDConnect.Launcher.exe";
        public Task<bool> RequestExitAsync(Func<bool> commit) => Task.FromResult(commit());
        public void Raise() => SessionChanged?.Invoke(this, EventArgs.Empty);

        public void Start()
        {
            SessionActive = true;
            Raise();
        }

        public void Stop()
        {
            SessionActive = false;
            Raise();
        }
    }

    private sealed class Releases(string version) : IReleaseClient
    {
        private TaskCompletionSource? _hold;
        public string Version { get; set; } = version;
        public Action? OnFetch { get; set; }

        public TaskCompletionSource Hold() => _hold = new TaskCompletionSource();

        public async Task<ReleaseFetchResult> FetchLatestAsync(CancellationToken cancellationToken)
        {
            OnFetch?.Invoke();
            if (_hold is { } hold)
            {
                _hold = null;
                await hold.Task;
            }

            ProductVersionComparer.TryParse(Version, out var parsed);
            var name = UpdateEndpoints.InstallerFileName(Version);
            var release = new OfficialRelease("v" + Version, parsed, Version, DateTimeOffset.UtcNow, "notes", UpdateEndpoints.ReleasesPage,
                new ReleaseAsset(name, 5, new Uri(UpdateEndpoints.OfficialAssetUrl("v" + Version, name)), null),
                new ReleaseAsset(UpdateEndpoints.IntegrityAsset, 0, new Uri(UpdateEndpoints.OfficialAssetUrl("v" + Version, UpdateEndpoints.IntegrityAsset)), null));
            return new(ReleaseParseStatus.Ok, release, "ok", false, false, null);
        }
    }

    private sealed class Downloader(string directory) : IUpdateDownloader
    {
        public int Calls { get; private set; }
        public bool Hold { get; set; }
        public bool Cancelled { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<DownloadResult> DownloadAsync(OfficialRelease release, string destinationDirectory, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
        {
            Calls++;
            Started.TrySetResult();
            if (Hold)
            {
                try { await Task.Delay(Timeout.Infinite, cancellationToken); }
                catch (OperationCanceledException)
                {
                    Cancelled = true;
                    return new(false, null, "Download cancelled.", true);
                }
            }

            var path = Path.Combine(directory, release.Installer.Name);
            File.WriteAllText(path, "setup");
            return new(true, path, new string('A', 64), false);
        }
    }

    private sealed class Integrity : IIntegrityVerifier
    {
        public Action? OnVerify { get; set; }

        public Task<IntegrityResult> VerifyAsync(string filePath, string expectedSha256, CancellationToken cancellationToken)
        {
            OnVerify?.Invoke();
            return Task.FromResult(new IntegrityResult(true, expectedSha256, "ok"));
        }
    }

    private sealed class Supervisor : IInstallSupervisor
    {
        private TaskCompletionSource<string>? _ended;
        public int Calls { get; private set; }
        public int Revocations { get; private set; }
        public Func<bool>? StillAuthorized { get; private set; }
        public Action? OnPrepare { get; set; }

        /// <summary>Makes the next attempts report a started supervisor.</summary>
        public TaskCompletionSource<string> Start() => _ended = new TaskCompletionSource<string>();

        public Task<InstallPreparation> PrepareAsync(OfficialRelease release, string installerPath, string expectedSha256, bool silent, Func<bool> stillAuthorized, CancellationToken cancellationToken)
        {
            Calls++;
            StillAuthorized = stillAuthorized;
            OnPrepare?.Invoke();
            return Task.FromResult(_ended is { } ended
                ? new InstallPreparation(true, "waiting", false, ended.Task)
                : new InstallPreparation(false, "fixture install refused", true));
        }

        public void Revoke() => Revocations++;
    }
}
