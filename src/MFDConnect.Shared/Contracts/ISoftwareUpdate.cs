using MFDConnect.Shared.Updates;

namespace MFDConnect.Shared.Contracts;

public interface IReleaseClient
{
    Task<ReleaseFetchResult> FetchLatestAsync(CancellationToken cancellationToken);
}

public sealed record ReleaseFetchResult(
    ReleaseParseStatus Status,
    OfficialRelease? Release,
    string Detail,
    bool Unreachable,
    bool RateLimited,
    string? RawJson);

public interface IUpdateDownloader
{
    Task<DownloadResult> DownloadAsync(
        OfficialRelease release,
        string destinationDirectory,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken);
}

public sealed record DownloadProgress(long Received, long Total);

public sealed record DownloadResult(bool Success, string? Path, string Detail, bool Cancelled);

public interface IIntegrityVerifier
{
    Task<IntegrityResult> VerifyAsync(string filePath, string expectedSha256, CancellationToken cancellationToken);
}

public sealed record IntegrityResult(bool Verified, string ActualSha256, string Detail);

public interface IFreeSpaceProbe
{
    long AvailableBytes(string path);
}

public interface IUpdateHost
{
    event EventHandler? SessionChanged;
    bool SessionActive { get; }
    int LauncherInstanceCount { get; }
    int LauncherProcessId { get; }
    string LauncherPath { get; }

    /// <summary>
    /// On the thread that owns the Launcher window: refuses when a session is active, otherwise
    /// runs <paramref name="commit"/> and closes the window only when it returns true. No session
    /// can start between the check and the close.
    /// </summary>
    Task<bool> RequestExitAsync(Func<bool> commit);
}

public interface IInstallSupervisor
{
    /// <summary>
    /// Starts the supervisor, waits until it is ready, then asks the Launcher to close. Setup is
    /// authorized only if <paramref name="stillAuthorized"/> holds at the moment of closing.
    /// </summary>
    Task<InstallPreparation> PrepareAsync(
        OfficialRelease release,
        string installerPath,
        string expectedSha256,
        bool silent,
        Func<bool> stillAuthorized,
        CancellationToken cancellationToken);

    /// <summary>Withdraws every unclaimed installation authorization.</summary>
    void Revoke();
}

/// <param name="Ended">Completes with a diagnostic if the supervisor stops while this Launcher is still running.</param>
public sealed record InstallPreparation(bool Started, string Detail, bool NeedsUser, Task<string>? Ended = null);

public interface ISoftwareUpdateService
{
    event EventHandler? Changed;
    UpdateSnapshot Snapshot { get; }
    SoftwareUpdatePreferencesState Preferences { get; }
    void SetPreferences(SoftwareUpdatePreferencesState preferences);
    Task StartAsync();
    Task CheckAsync(bool manual);
    Task DownloadAsync();
    void CancelDownload();
    Task InstallAsync(bool automatic);
    Task DownloadAndInstallAsync(bool automatic);
    void OpenDownloadFolder();
    void OpenPanel();
    void ClosePanel();
    Uri? ReleaseNotesUri { get; }
}
