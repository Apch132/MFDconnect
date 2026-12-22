using System.Security.Cryptography;
using System.Text;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Integrations.Updates;

public sealed class GitHubAssetDownloader : IUpdateDownloader, IDisposable
{
    internal const long MaxIntegrityBytes = 64 * 1024;

    // A large installer on a slow link stays well inside the total limit; a dead link does not.
    private static readonly TimeSpan DefaultIdleLimit = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DefaultTotalLimit = TimeSpan.FromHours(2);

    private readonly HttpClient _http;
    private readonly IFreeSpaceProbe _space;
    private readonly IIntegrityVerifier _integrity;
    private readonly bool _allowFixture;
    private readonly TimeSpan _idleLimit;
    private readonly TimeSpan _totalLimit;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public GitHubAssetDownloader(IFreeSpaceProbe space, IIntegrityVerifier integrity, HttpMessageHandler? handler = null)
        : this(space, integrity, handler, allowFixture: false)
    {
    }

    internal GitHubAssetDownloader(
        IFreeSpaceProbe space, IIntegrityVerifier integrity, HttpMessageHandler? handler, bool allowFixture,
        TimeSpan? idleLimit = null, TimeSpan? totalLimit = null)
    {
        _space = space;
        _integrity = integrity;
        _allowFixture = allowFixture;
        _idleLimit = idleLimit ?? DefaultIdleLimit;
        _totalLimit = totalLimit ?? DefaultTotalLimit;
        _http = RedirectGuard.Create(handler, Timeout.InfiniteTimeSpan);
    }

    public async Task<DownloadResult> DownloadAsync(
        OfficialRelease release,
        string destinationDirectory,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
                return new(false, null, "A download is already in progress.", false);
        }
        catch (OperationCanceledException)
        {
            return new(false, null, "Download cancelled.", true);
        }

        FileStream? directoryLock = null;
        string? partial = null;
        TransferDeadline? deadline = null;
        try
        {
            if (!_allowFixture && !HasOfficialProvenance(release, out var provenance))
                return new(false, null, provenance, false);
            if (release.Installer.Size <= 0)
                return new(false, null, "Official installer size is missing.", false);

            Directory.CreateDirectory(destinationDirectory);
            directoryLock = ExclusiveFileLock.TryAcquire(Path.Combine(destinationDirectory, UpdateFiles.DownloadLock));
            if (directoryLock is null)
                return new(false, null, "Another MFDConnect window is already downloading an update.", false);

            var finalPath = Path.Combine(destinationDirectory, release.Installer.Name);
            partial = finalPath + ".partial";
            TryDelete(partial);

            deadline = new TransferDeadline(_idleLimit, _totalLimit, cancellationToken);
            var expected = await ResolveHashAsync(release, deadline).ConfigureAwait(false);

            var needed = release.Installer.Size + 8L * 1024 * 1024;
            if (_space.AvailableBytes(destinationDirectory) < needed)
                return new(false, null, "Not enough free disk space.", false);

            if (await ReceiveAsync(release, partial, progress, deadline).ConfigureAwait(false) is { } failure)
                return new(false, null, failure, false);

            var check = await _integrity.VerifyAsync(partial, expected, cancellationToken).ConfigureAwait(false);
            if (!check.Verified)
                return new(false, null, check.Detail, false);

            // A previously verified installer is replaced only by another verified one.
            File.Move(partial, finalPath, overwrite: true);
            partial = null;
            return new(true, finalPath, expected, false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(false, null, "Download cancelled.", true);
        }
        catch (OperationCanceledException)
        {
            var detail = deadline is { TotalExpired: true }
                ? "Download exceeded the time limit."
                : "Download stalled: no data was received within the time limit.";
            return new(false, null, detail, false);
        }
        catch (HttpRequestException ex)
        {
            return new(false, null, "Network error during download. " + ex.Message, false);
        }
        catch (Exception ex)
        {
            return new(false, null, ex.Message, false);
        }
        finally
        {
            // Every stream on the partial file is closed by now.
            TryDelete(partial);
            deadline?.Dispose();
            directoryLock?.Dispose();
            _gate.Release();
        }
    }

    /// <summary>The installer digest published by the release, after every integrity check.</summary>
    public async Task<string?> FetchIntegrityAsync(OfficialRelease release, CancellationToken cancellationToken)
    {
        if (!_allowFixture && !HasOfficialProvenance(release, out var provenance))
            throw new InvalidOperationException(provenance);
        using var deadline = new TransferDeadline(_idleLimit, _totalLimit, cancellationToken);
        return await ResolveHashAsync(release, deadline).ConfigureAwait(false);
    }

    private async Task<string> ResolveHashAsync(OfficialRelease release, TransferDeadline deadline)
    {
        const string tooLarge = "Integrity file is larger than the accepted limit.";
        var asset = release.Integrity;
        if (asset.Size > MaxIntegrityBytes) throw new InvalidOperationException(tooLarge);

        using var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
        using var response = await RedirectGuard.SendAsync(
            _http, request, RedirectScope.Asset, release.Tag, asset.Name, _allowFixture, deadline.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var bytes = await deadline.ReadBoundedAsync(response.Content, MaxIntegrityBytes, tooLarge).ConfigureAwait(false);

        if (asset.Size > 0 && bytes.LongLength != asset.Size)
            throw new InvalidOperationException("Integrity file size does not match the published asset.");
        if (!ReleaseCatalog.DigestMatches(asset.Digest, Convert.ToHexString(SHA256.HashData(bytes))))
            throw new InvalidOperationException("GitHub digest does not match SHA256SUMS.txt.");
        if (!ReleaseCatalog.TryReadSha256(Encoding.UTF8.GetString(bytes), release.Installer.Name, out var expected))
            throw new InvalidOperationException("SHA-256 digest is unavailable.");
        if (!ReleaseCatalog.DigestMatches(release.Installer.Digest, expected))
            throw new InvalidOperationException("GitHub digest does not match SHA256SUMS.txt.");
        return expected;
    }

    private async Task<string?> ReceiveAsync(
        OfficialRelease release, string partial, IProgress<DownloadProgress>? progress, TransferDeadline deadline)
    {
        const string wrongSize = "Downloaded size does not match the published installer size.";
        deadline.Progress();
        using var request = new HttpRequestMessage(HttpMethod.Get, release.Installer.DownloadUrl);
        using var response = await RedirectGuard.SendAsync(
            _http, request, RedirectScope.Asset, release.Tag, release.Installer.Name, _allowFixture, deadline.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return "Download failed with HTTP " + (int)response.StatusCode + ".";

        var declared = response.Content.Headers.ContentLength;
        if (declared is > 0 && declared.Value != release.Installer.Size)
            return wrongSize;

        deadline.Progress();
        long received = 0;
        await using var input = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
        await using var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        var buffer = new byte[81920];
        int read;
        while (true)
        {
            try { read = await input.ReadAsync(buffer, deadline.Token).ConfigureAwait(false); }
            catch (IOException ex) { throw new HttpRequestException(ex.Message, ex); }
            if (read <= 0) break;
            deadline.Progress();
            received += read;
            if (received > release.Installer.Size)
                return wrongSize;
            await output.WriteAsync(buffer.AsMemory(0, read), deadline.Token).ConfigureAwait(false);
            progress?.Report(new DownloadProgress(received, release.Installer.Size));
        }

        return received == release.Installer.Size ? null : "Download ended before the published installer size.";
    }

    private static bool HasOfficialProvenance(OfficialRelease release, out string detail)
    {
        detail = "";
        if (!UpdateEndpoints.IsOfficialAssetUrl(release.Installer.DownloadUrl, release.Tag, release.Installer.Name) ||
            !UpdateEndpoints.IsOfficialAssetUrl(release.Integrity.DownloadUrl, release.Tag, release.Integrity.Name))
        {
            detail = "Download URL is not the official Apch132/MFDconnect release asset.";
            return false;
        }
        if (!release.Installer.Name.Equals(UpdateEndpoints.InstallerFileName(release.VersionText), StringComparison.OrdinalIgnoreCase) ||
            !release.Integrity.Name.Equals(UpdateEndpoints.IntegrityAsset, StringComparison.OrdinalIgnoreCase))
        {
            detail = "Installer name does not match the release version.";
            return false;
        }
        return true;
    }

    private static void TryDelete(string? path)
    {
        try { if (path != null && File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        _http.Dispose();
        _gate.Dispose();
    }
}
