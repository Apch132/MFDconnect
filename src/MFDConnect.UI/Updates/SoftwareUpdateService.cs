using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Updates;

/// <summary>
/// Update coordinator. One operation runs at a time. A request blocked by an MFD session or by a
/// running operation stays pending, one per kind, until it is taken under the operation gate or
/// explicitly cancelled. Automatic requests are revalidated against the current preferences;
/// download and install requests are bound to the release they were made for.
/// </summary>
public sealed class SoftwareUpdateService : ISoftwareUpdateService
{
    private readonly IReleaseClient _releases;
    private readonly IUpdateDownloader _downloader;
    private readonly IIntegrityVerifier _integrity;
    private readonly IInstallSupervisor _installer;
    private readonly IUpdateHost _host;
    private readonly SoftwareUpdatePreferences _preferences;
    private readonly string _directory;
    private readonly Version _local;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _downloadCancel;
    private bool _downloadIsAutomatic;
    private string? _expectedHash;
    private string? _boundTag;
    private string? _boundPath;
    private bool _started;
    private DateTimeOffset _cacheUntil;
    private int _operation;
    private UpdateSnapshot _snapshot;
    private InstallResult? _installResult;
    private CheckRequest? _pendingCheck;
    private DownloadRequest? _pendingDownload;
    private InstallRequest? _pendingInstall;
    private InstallRequest? _activeInstall;

    public SoftwareUpdateService(
        IReleaseClient releases,
        IUpdateDownloader downloader,
        IIntegrityVerifier integrity,
        IInstallSupervisor installer,
        IUpdateHost host,
        SoftwareUpdatePreferences preferences,
        string? directory = null)
    {
        _releases = releases;
        _downloader = downloader;
        _integrity = integrity;
        _installer = installer;
        _host = host;
        _preferences = preferences;
        _directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MFDConnect", "Updates");
        if (!ProductVersionComparer.TryParse(ProductInfo.Version, out _local))
            _local = new Version(0, 0, 0, 0);
        _snapshot = new(UpdateLampState.Unknown, UpdatePhase.Idle, ProductInfo.Version, null, "", 0, 0, null, false, "", false);
        _host.SessionChanged += OnSessionChanged;
    }

    public event EventHandler? Changed;
    public UpdateSnapshot Snapshot { get { lock (_sync) return _snapshot; } }
    public SoftwareUpdatePreferencesState Preferences => _preferences.Current;
    public Uri? ReleaseNotesUri =>
        Snapshot.Release is { } release && Uri.TryCreate(release.HtmlUrl, UriKind.Absolute, out var uri) ? uri : null;

    public void SetPreferences(SoftwareUpdatePreferencesState preferences)
    {
        _preferences.Save(preferences);
        var current = _preferences.Current;
        bool cancelDownload, revokeInstall;
        lock (_sync)
        {
            if (!current.AutoCheck && _pendingCheck is { Manual: false }) _pendingCheck = null;
            if (!current.AutoDownload && _pendingDownload is { Manual: false }) _pendingDownload = null;
            if (!current.AutoInstall && _pendingInstall is { Manual: false }) _pendingInstall = null;
            cancelDownload = !current.AutoDownload && _downloadIsAutomatic;
            revokeInstall = !current.AutoInstall && _activeInstall is { Manual: false };
        }

        if (cancelDownload) CancelRunningDownload();
        if (revokeInstall) _installer.Revoke();

        if (IsBusy())
        {
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!current.AutoCheck && Snapshot.Lamp is not UpdateLampState.UpdateAvailable)
            Publish(Snapshot with { Lamp = UpdateLampState.Disabled, Detail = "Automatic update checks are off." });
        else
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task StartAsync()
    {
        if (_started) return;
        _started = true;

        // A restarted Launcher never inherits an authorization given by an earlier one.
        _installer.Revoke();
        CleanResidualFiles();
        ReadInstallResult();
        if (!_preferences.Current.AutoCheck)
        {
            Publish(Snapshot with { Lamp = UpdateLampState.Disabled, Detail = "Automatic update checks are off." });
            return;
        }
        await CheckAsync(false).ConfigureAwait(false);
    }

    public async Task CheckAsync(bool manual)
    {
        if (!manual && !_preferences.Current.AutoCheck)
        {
            Publish(Snapshot with { Lamp = UpdateLampState.Disabled, Phase = UpdatePhase.Idle, Detail = "Automatic update checks are off." });
            return;
        }
        if (_host.SessionActive)
        {
            DeferCheck(manual);
            Publish(Snapshot with { Detail = "Update check deferred while an MFD session is active." });
            await PumpAsync().ConfigureAwait(false);
            return;
        }
        await RunExclusiveAsync(() => CheckCoreAsync(manual)).ConfigureAwait(false);
    }

    public async Task DownloadAsync()
    {
        var release = Snapshot.Release;
        if (release is null || Snapshot.Lamp != UpdateLampState.UpdateAvailable) return;
        if (_host.SessionActive)
        {
            DeferDownload(manual: true, release.Tag);
            Publish(Snapshot with { Detail = "Download deferred while an MFD session is active." });
            await PumpAsync().ConfigureAwait(false);
            return;
        }
        await RunExclusiveAsync(() => DownloadCoreAsync(manual: true)).ConfigureAwait(false);
    }

    public void CancelDownload()
    {
        lock (_sync)
        {
            _pendingDownload = null;
            _pendingInstall = null;
        }

        CancelRunningDownload();
    }

    private void CancelRunningDownload()
    {
        lock (_sync)
        {
            if (Snapshot.Phase is not (UpdatePhase.Downloading or UpdatePhase.Verifying)) return;
            Interlocked.Increment(ref _operation);
            _downloadCancel?.Cancel();
            ClearIntegrity();
        }

        Publish(Snapshot with
        {
            Phase = UpdatePhase.Ready,
            Detail = "Download cancelled.",
            IntegrityVerified = false,
            IntegrityDetail = "",
            DownloadedPath = null,
        });
    }

    public async Task InstallAsync(bool automatic)
    {
        var release = Snapshot.Release;
        if (release is null || IsInstalling()) return;
        if (_host.SessionActive)
        {
            if (Snapshot.Phase != UpdatePhase.Verified) return;
            DeferInstall(manual: true, automatic, release.Tag);
            Publish(Snapshot with { Detail = "Installation deferred: an MFD session is active." });
            await PumpAsync().ConfigureAwait(false);
            return;
        }
        await RunExclusiveAsync(() => InstallCoreAsync(automatic, unattended: false)).ConfigureAwait(false);
    }

    public async Task DownloadAndInstallAsync(bool automatic)
    {
        var release = Snapshot.Release;
        if (release is null || IsInstalling()) return;
        if (_host.SessionActive)
        {
            DeferDownload(manual: true, release.Tag);
            DeferInstall(manual: true, automatic, release.Tag);
            Publish(Snapshot with { Detail = "Download deferred while an MFD session is active." });
            await PumpAsync().ConfigureAwait(false);
            return;
        }
        await RunExclusiveAsync(async () =>
        {
            if (Snapshot.Phase != UpdatePhase.Verified) await DownloadCoreAsync(manual: true).ConfigureAwait(false);
            if (Snapshot.Phase == UpdatePhase.Verified)
            {
                await InstallCoreAsync(automatic, unattended: false).ConfigureAwait(false);
                return;
            }

            // The download was deferred by a session that just started: keep the install with it.
            lock (_sync)
            {
                if (_pendingDownload is { Manual: true } pending && pending.Tag == release.Tag)
                    _pendingInstall = new InstallRequest(true, automatic, release.Tag);
            }
        }).ConfigureAwait(false);
    }

    public void OpenDownloadFolder()
    {
        Directory.CreateDirectory(_directory);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = _directory,
            UseShellExecute = true,
        });
    }

    public void OpenPanel()
    {
        if (Snapshot.LampClickable || Snapshot.Phase is UpdatePhase.Downloading or UpdatePhase.Verified or UpdatePhase.Failed)
            Publish(Snapshot with { PanelOpen = true });
    }

    public void ClosePanel() => Publish(Snapshot with { PanelOpen = false });

    private async Task RunExclusiveAsync(Func<Task> operation)
    {
        if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return;
        try { await operation().ConfigureAwait(false); }
        catch (Exception ex) { RecoverFrom(ex); }
        finally { _gate.Release(); }
        await PumpAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Runs pending requests once the session is idle and the gate is free. Never waits for the
    /// gate: its holder pumps again after releasing it.
    /// </summary>
    private async Task PumpAsync()
    {
        while (!_host.SessionActive && HasPending())
        {
            if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return;
            try
            {
                var next = TakeNext();
                if (next is null) return;
                await next().ConfigureAwait(false);
            }
            catch (Exception ex) { RecoverFrom(ex); }
            finally { _gate.Release(); }
        }
    }

    private bool HasPending()
    {
        lock (_sync) return _pendingCheck is not null || _pendingDownload is not null || _pendingInstall is not null;
    }

    private Func<Task>? TakeNext()
    {
        lock (_sync)
        {
            if (_host.SessionActive) return null;
            if (_pendingCheck is { } check)
            {
                _pendingCheck = null;
                return () => !check.Manual && !_preferences.Current.AutoCheck ? Task.CompletedTask : CheckCoreAsync(check.Manual);
            }
            if (_pendingDownload is { } download)
            {
                _pendingDownload = null;
                return () => ResumeDownloadAsync(download);
            }
            if (_pendingInstall is { } install)
            {
                _pendingInstall = null;
                return () => ResumeInstallAsync(install);
            }
            return null;
        }
    }

    private async Task ResumeDownloadAsync(DownloadRequest request)
    {
        if (!request.Manual && !_preferences.Current.AutoDownload) return;
        if (Snapshot.Release?.Tag != request.Tag || Snapshot.Lamp != UpdateLampState.UpdateAvailable) return;
        if (Snapshot.Phase != UpdatePhase.Verified)
            await DownloadCoreAsync(request.Manual).ConfigureAwait(false);
        if (!request.Manual && _preferences.Current.AutoInstall && Snapshot.Phase == UpdatePhase.Verified)
            await InstallCoreAsync(automatic: true, unattended: true).ConfigureAwait(false);
    }

    private async Task ResumeInstallAsync(InstallRequest request)
    {
        if (!request.Manual && !_preferences.Current.AutoInstall) return;
        if (Snapshot.Release?.Tag != request.Tag || Snapshot.Phase != UpdatePhase.Verified) return;
        await InstallCoreAsync(request.Automatic, unattended: !request.Manual).ConfigureAwait(false);
    }

    // A manual request is never downgraded to an automatic one for the same release.
    private void DeferCheck(bool manual)
    {
        lock (_sync) _pendingCheck = new CheckRequest(manual || _pendingCheck is { Manual: true });
    }

    private void DeferDownload(bool manual, string tag)
    {
        lock (_sync)
        {
            if (!manual && _pendingDownload is { Manual: true } pending && pending.Tag == tag) return;
            _pendingDownload = new DownloadRequest(manual, tag);
        }
    }

    private void DeferInstall(bool manual, bool automatic, string tag)
    {
        lock (_sync)
        {
            if (!manual && _pendingInstall is { Manual: true } pending && pending.Tag == tag) return;
            _pendingInstall = new InstallRequest(manual, automatic, tag);
        }
    }

    private async Task CheckCoreAsync(bool manual)
    {
        if (_host.SessionActive)
        {
            DeferCheck(manual);
            Publish(Snapshot with { Detail = "Update check deferred while an MFD session is active." });
            return;
        }
        if (IsInstalling()) return;
        if (!manual && DateTimeOffset.UtcNow < _cacheUntil && Snapshot.Lamp is UpdateLampState.UpToDate or UpdateLampState.UpdateAvailable)
            return;

        Publish(Snapshot with { Lamp = UpdateLampState.Checking, Phase = UpdatePhase.Checking, Detail = "Checking for updates." });
        var fetched = await _releases.FetchLatestAsync(CancellationToken.None).ConfigureAwait(false);
        ApplyFetch(fetched);
        if (!manual && _preferences.Current.AutoDownload && Snapshot.Lamp == UpdateLampState.UpdateAvailable
            && Snapshot.Phase != UpdatePhase.Verified)
            await DownloadCoreAsync(manual: false).ConfigureAwait(false);
        if (!manual && _preferences.Current.AutoInstall && Snapshot.Phase == UpdatePhase.Verified)
            await InstallCoreAsync(automatic: true, unattended: true).ConfigureAwait(false);
    }

    private async Task DownloadCoreAsync(bool manual)
    {
        var release = Snapshot.Release;
        if (release is null || Snapshot.Lamp != UpdateLampState.UpdateAvailable || IsInstalling()) return;
        if (_host.SessionActive)
        {
            DeferDownload(manual, release.Tag);
            Publish(Snapshot with { Detail = "Download deferred while an MFD session is active." });
            return;
        }

        var cancellation = new CancellationTokenSource();
        int operation;
        lock (_sync)
        {
            operation = Interlocked.Increment(ref _operation);
            ClearIntegrity();
            _downloadCancel = cancellation;
            _downloadIsAutomatic = !manual;
        }

        try
        {
            Publish(Snapshot with
            {
                Phase = UpdatePhase.Downloading,
                BytesReceived = 0,
                BytesTotal = release.Installer.Size,
                IntegrityVerified = false,
                IntegrityDetail = "",
                DownloadedPath = null,
                Detail = "Downloading the official installer.",
            });

            var progress = new Progress<DownloadProgress>(p =>
            {
                if (operation != _operation || Snapshot.Phase != UpdatePhase.Downloading) return;
                Publish(Snapshot with { BytesReceived = p.Received, BytesTotal = p.Total > 0 ? p.Total : Snapshot.BytesTotal });
            });
            var result = await _downloader.DownloadAsync(release, _directory, progress, cancellation.Token).ConfigureAwait(false);
            if (operation != _operation) return;
            if (!result.Success || result.Path is null)
            {
                Publish(Snapshot with
                {
                    Phase = result.Cancelled ? UpdatePhase.Ready : UpdatePhase.Failed,
                    Detail = result.Detail,
                    IntegrityVerified = false,
                    IntegrityDetail = result.Detail,
                    DownloadedPath = null,
                });
                return;
            }

            if (!SameRelease(release, Snapshot.Release) ||
                !Path.GetFileName(result.Path).Equals(release.Installer.Name, StringComparison.OrdinalIgnoreCase) ||
                !UpdateEndpoints.TryNormalizeSha256(result.Detail, out var hash))
            {
                Publish(Snapshot with { Phase = UpdatePhase.Failed, Detail = "Downloaded file does not match the selected release.", IntegrityVerified = false });
                return;
            }

            Publish(Snapshot with { Phase = UpdatePhase.Verifying, DownloadedPath = result.Path, Detail = "Verifying SHA-256." });
            var verified = await _integrity.VerifyAsync(result.Path, hash, CancellationToken.None).ConfigureAwait(false);
            if (operation != _operation) return;
            if (!verified.Verified)
            {
                Publish(Snapshot with
                {
                    Phase = UpdatePhase.Failed,
                    IntegrityVerified = false,
                    IntegrityDetail = verified.Detail,
                    Detail = verified.Detail,
                    DownloadedPath = null,
                });
                return;
            }

            _expectedHash = hash;
            _boundTag = release.Tag;
            _boundPath = result.Path;
            Publish(Snapshot with
            {
                Phase = UpdatePhase.Verified,
                IntegrityVerified = true,
                IntegrityDetail = verified.Detail,
                Detail = verified.Detail,
                BytesReceived = Snapshot.BytesTotal > 0 ? Snapshot.BytesTotal : Snapshot.BytesReceived,
            });
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_downloadCancel, cancellation))
                {
                    _downloadCancel = null;
                    _downloadIsAutomatic = false;
                }
            }
            cancellation.Dispose();
        }
    }

    private async Task InstallCoreAsync(bool automatic, bool unattended)
    {
        var snap = Snapshot;
        if (IsInstalling()) return;
        if (!IntegrityStillBound(snap))
        {
            ClearIntegrity();
            Publish(snap with { Phase = UpdatePhase.Failed, IntegrityVerified = false, Detail = "The verified installer is no longer bound to the selected release." });
            return;
        }
        var release = snap.Release!;
        if (_host.SessionActive)
        {
            DeferInstall(!unattended, automatic, release.Tag);
            Publish(snap with { Phase = UpdatePhase.Verified, Detail = "Installation deferred: an MFD session is active." });
            return;
        }
        if (unattended && !_preferences.Current.AutoInstall) return;
        if (unattended && AutomaticInstallBlocked(release.VersionText))
        {
            Publish(snap with
            {
                Phase = UpdatePhase.Verified,
                Detail = "Automatic installation is blocked after the previous failure. A manual retry is still available.",
            });
            return;
        }

        Publish(snap with { Phase = UpdatePhase.PreparingInstall, Detail = "Rechecking SHA-256 before setup." });
        var again = await _integrity.VerifyAsync(snap.DownloadedPath!, _expectedHash!, CancellationToken.None).ConfigureAwait(false);
        if (!again.Verified || !IntegrityStillBound(Snapshot))
        {
            ClearIntegrity();
            Publish(Snapshot with { Phase = UpdatePhase.Failed, IntegrityVerified = false, IntegrityDetail = again.Detail, Detail = again.Detail });
            return;
        }
        if (_host.SessionActive)
        {
            DeferInstall(!unattended, automatic, release.Tag);
            Publish(Snapshot with { Phase = UpdatePhase.Verified, Detail = "Installation deferred: an MFD session is active." });
            return;
        }

        if (!automatic)
        {
            OpenDownloadFolder();
            Publish(Snapshot with
            {
                Phase = UpdatePhase.Verified,
                Detail = "Installer folder opened. Close MFDConnect, then run the verified setup yourself.",
            });
            return;
        }

        var request = new InstallRequest(!unattended, automatic, release.Tag);
        lock (_sync) _activeInstall = request;
        InstallPreparation prepared;
        try
        {
            prepared = await _installer.PrepareAsync(
                release, snap.DownloadedPath!, _expectedHash!, silent: true,
                () => StillAuthorized(request), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            lock (_sync) _activeInstall = null;
            Publish(Snapshot with { Phase = UpdatePhase.Verified, Detail = "The update supervisor could not start. " + ex.Message });
            return;
        }

        if (!prepared.Started)
        {
            lock (_sync) _activeInstall = null;
            if (_host.SessionActive)
                DeferInstall(!unattended, automatic, release.Tag);
            Publish(Snapshot with { Phase = UpdatePhase.Verified, Detail = prepared.Detail });
            return;
        }

        Publish(Snapshot with { Phase = UpdatePhase.WaitingForClose, Detail = prepared.Detail });
        if (_host.SessionActive) InterruptInstall();
        else if (prepared.Ended is { } ended) _ = ObserveSupervisorAsync(ended, request);
    }

    private bool StillAuthorized(InstallRequest request)
    {
        lock (_sync)
        {
            return ReferenceEquals(_activeInstall, request)
                && (request.Manual || _preferences.Current.AutoInstall)
                && !_host.SessionActive
                && Snapshot.Release?.Tag == request.Tag;
        }
    }

    // The supervisor stopped while this Launcher is still running: leave the waiting state.
    private async Task ObserveSupervisorAsync(Task<string> ended, InstallRequest request)
    {
        var detail = await ended.ConfigureAwait(false);
        lock (_sync)
        {
            if (!ReferenceEquals(_activeInstall, request)) return;
            _activeInstall = null;
        }
        Publish(Snapshot with { Phase = UpdatePhase.Verified, Detail = detail });
    }

    // A session started while the Launcher was closing: the request stays pending, setup does not run.
    private void InterruptInstall()
    {
        InstallRequest? interrupted;
        lock (_sync)
        {
            interrupted = _activeInstall;
            _activeInstall = null;
        }
        if (interrupted is null) return;

        // Kept pending even while still preparing: the session may end before preparation does.
        DeferInstall(interrupted.Manual, interrupted.Automatic, interrupted.Tag);
        _installer.Revoke();
        if (Snapshot.Phase == UpdatePhase.WaitingForClose)
            Publish(Snapshot with { Phase = UpdatePhase.Verified, Detail = "Installation deferred: an MFD session is active." });
    }

    private void ApplyFetch(ReleaseFetchResult fetched)
    {
        if (fetched.Unreachable)
        {
            Publish(Snapshot with { Lamp = UpdateLampState.Unreachable, Phase = UpdatePhase.Idle, Release = null, Detail = fetched.Detail });
            return;
        }
        if (fetched.RateLimited || fetched.Status is ReleaseParseStatus.Invalid or ReleaseParseStatus.InvalidVersion or ReleaseParseStatus.UnexpectedAsset or ReleaseParseStatus.MissingAsset or ReleaseParseStatus.Draft or ReleaseParseStatus.Prerelease)
        {
            Publish(Snapshot with { Lamp = UpdateLampState.CheckError, Phase = UpdatePhase.Idle, Release = null, Detail = fetched.Detail });
            return;
        }
        if (fetched.Status == ReleaseParseStatus.UpToDate ||
            (fetched.Status == ReleaseParseStatus.Ok && fetched.Release is not null && !ProductVersionComparer.IsNewer(fetched.Release.Version, _local)))
        {
            _cacheUntil = DateTimeOffset.UtcNow.AddHours(6);
            ClearIntegrity();
            lock (_sync)
            {
                _pendingDownload = null;
                _pendingInstall = null;
            }
            Publish(Snapshot with
            {
                Lamp = UpdateLampState.UpToDate,
                Phase = UpdatePhase.Idle,
                Release = null,
                Detail = "No newer public version.",
                DownloadedPath = null,
                IntegrityVerified = false,
            });
            return;
        }
        if (fetched.Status == ReleaseParseStatus.NoRelease || fetched.Release is null)
        {
            Publish(Snapshot with { Lamp = UpdateLampState.NoRelease, Phase = UpdatePhase.Idle, Release = null, Detail = fetched.Detail });
            return;
        }

        _cacheUntil = DateTimeOffset.UtcNow.AddHours(6);

        // An unchanged release keeps its already verified installer.
        var keepVerified = _boundTag == fetched.Release.Tag && _boundPath is not null && File.Exists(_boundPath)
            && Snapshot.DownloadedPath is not null && Snapshot.IntegrityVerified && SameRelease(fetched.Release, Snapshot.Release);
        if (!keepVerified)
            ClearIntegrity();

        Publish(Snapshot with
        {
            Lamp = UpdateLampState.UpdateAvailable,
            Phase = keepVerified ? UpdatePhase.Verified : UpdatePhase.Ready,
            Release = fetched.Release,
            Detail = "A newer public version is available.",
            DownloadedPath = keepVerified ? _boundPath : null,
            IntegrityVerified = keepVerified,
            IntegrityDetail = keepVerified ? Snapshot.IntegrityDetail : "",
        });
    }

    private void ReadInstallResult()
    {
        var result = InstallResultStore.TryRead(Path.Combine(_directory, InstallResultStore.ResultFileName));
        if (result is null) return;
        if (result.Status == "Pending" && ExclusiveFileLock.IsHeld(Path.Combine(_directory, UpdateFiles.SupervisorLock)))
        {
            Publish(Snapshot with { Detail = "An update supervisor is still running." });
            return;
        }

        _installResult = result;
        var blockPath = Path.Combine(_directory, InstallResultStore.AutoBlockFileName);
        try
        {
            if (result.Kind is InstallOutcomeKind.Failed or InstallOutcomeKind.NeedsUser or InstallOutcomeKind.RestartRequired or InstallOutcomeKind.Unreadable)
            {
                var version = string.IsNullOrWhiteSpace(result.ExpectedVersion) ? InstallResultStore.AnyVersion : result.ExpectedVersion;
                InstallResultStore.WriteBlock(blockPath, version, result.Status);
            }
            else if (result.Kind == InstallOutcomeKind.Succeeded)
            {
                InstallResultStore.ClearBlock(blockPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The in-memory result still blocks automatic installation for this run.
        }
        Publish(Snapshot with { Detail = result.Diagnostic });
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (_host.SessionActive)
            InterruptInstall();
        else
            _ = PumpAsync();
    }

    private void RecoverFrom(Exception ex)
    {
        var snap = Snapshot;
        var detail = "The update operation failed. " + ex.Message;
        lock (_sync) _activeInstall = null;
        if (snap.Phase == UpdatePhase.Checking)
            Publish(snap with { Lamp = UpdateLampState.CheckError, Phase = UpdatePhase.Idle, Release = null, Detail = detail });
        else if (snap.Phase is UpdatePhase.Downloading or UpdatePhase.Verifying)
            Publish(snap with { Phase = UpdatePhase.Failed, IntegrityVerified = false, DownloadedPath = null, Detail = detail });
        else if (snap.Phase is UpdatePhase.PreparingInstall)
            Publish(snap with { Phase = UpdatePhase.Verified, Detail = detail });
        else
            Publish(snap with { Detail = detail });
    }

    private bool AutomaticInstallBlocked(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return false;
        var blocked = InstallResultStore.ReadBlockedVersion(Path.Combine(_directory, InstallResultStore.AutoBlockFileName));
        if (blocked == InstallResultStore.AnyVersion ||
            ProductVersionComparer.AreEqual(blocked, version) ||
            string.Equals(blocked, version, StringComparison.OrdinalIgnoreCase))
            return true;
        return InstallResultStore.BlocksAutomaticInstall(_installResult, version);
    }

    private bool IntegrityStillBound(UpdateSnapshot snap) =>
        snap.Release is not null &&
        snap.DownloadedPath is not null &&
        _expectedHash is not null &&
        _boundPath is not null &&
        _boundTag is not null &&
        snap.IntegrityVerified &&
        string.Equals(snap.DownloadedPath, _boundPath, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(snap.Release.Tag, _boundTag, StringComparison.Ordinal) &&
        Path.GetFileName(snap.DownloadedPath).Equals(snap.Release.Installer.Name, StringComparison.OrdinalIgnoreCase) &&
        File.Exists(snap.DownloadedPath);

    private static bool SameRelease(OfficialRelease? left, OfficialRelease? right) =>
        left is not null && right is not null &&
        string.Equals(left.Tag, right.Tag, StringComparison.Ordinal) &&
        string.Equals(left.Installer.Name, right.Installer.Name, StringComparison.OrdinalIgnoreCase) &&
        left.Installer.DownloadUrl == right.Installer.DownloadUrl &&
        left.Installer.Size == right.Installer.Size &&
        string.Equals(left.Installer.Digest, right.Installer.Digest, StringComparison.OrdinalIgnoreCase);

    private void ClearIntegrity()
    {
        _expectedHash = null;
        _boundTag = null;
        _boundPath = null;
    }

    private void CleanResidualFiles()
    {
        try
        {
            if (!Directory.Exists(_directory)) return;

            // Holding the download lock proves no other window is writing a partial file.
            using (var download = ExclusiveFileLock.TryAcquire(Path.Combine(_directory, UpdateFiles.DownloadLock)))
            {
                if (download is not null) DeleteMatching(_directory, "*.partial");
            }

            if (!ExclusiveFileLock.IsHeld(Path.Combine(_directory, UpdateFiles.SupervisorLock)))
                DeleteMatching(_directory, "*.tmp");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static void DeleteMatching(string directory, string pattern)
    {
        foreach (var file in Directory.GetFiles(directory, pattern))
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private bool IsBusy() => Snapshot.Phase is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Verifying or UpdatePhase.PreparingInstall or UpdatePhase.WaitingForClose;

    private bool IsInstalling() => Snapshot.Phase is UpdatePhase.PreparingInstall or UpdatePhase.WaitingForClose;

    private void Publish(UpdateSnapshot next)
    {
        var detail = next.Detail ?? "";
        if (_installResult is not null)
        {
            var summary = _installResult.Diagnostic;
            if (!detail.Contains(summary, StringComparison.Ordinal))
                detail = string.IsNullOrWhiteSpace(detail) ? summary : detail + " " + summary;
        }
        lock (_sync) _snapshot = next with { Detail = detail };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed record CheckRequest(bool Manual);

    private sealed record DownloadRequest(bool Manual, string Tag);

    private sealed record InstallRequest(bool Manual, bool Automatic, string Tag);
}
