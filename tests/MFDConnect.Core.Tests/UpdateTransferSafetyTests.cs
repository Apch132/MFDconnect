using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using MFDConnect.Integrations.Updates;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Core.Tests;

/// <summary>
/// Downloader, release client and persistence limits. Downloads use official release URLs and the
/// production checks (no fixture relaxation); only the HTTP transport is replaced.
/// </summary>
public sealed class UpdateTransferSafetyTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private readonly string _directory = Directory.CreateTempSubdirectory("mfd-transfer-").FullName;
    private readonly byte[] _payload = Encoding.UTF8.GetBytes("official-installer-payload");

    public void Dispose()
    {
        try { Directory.Delete(_directory, true); }
        catch (IOException) { }
    }

    [Fact]
    public async Task ProductionPath_DownloadsAndVerifiesAnOfficialRelease()
    {
        var feed = new Feed(_payload);
        using var downloader = Downloader(feed);

        var result = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None);

        Assert.True(result.Success, result.Detail);
        Assert.Equal(_payload, File.ReadAllBytes(result.Path!));
    }

    [Fact]
    public async Task BodyLargerThanPublished_RemovesThePartialAndKeepsTheVerifiedInstaller()
    {
        var feed = new Feed(_payload);
        var verified = Path.Combine(_directory, feed.Release.Installer.Name);
        File.WriteAllText(verified, "previously verified");
        feed.Installer = _ => Chunked(new ScriptedStream([_payload, _payload]));
        using var downloader = Downloader(feed);

        var result = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("size", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Directory.GetFiles(_directory, "*.partial"));
        Assert.Equal("previously verified", File.ReadAllText(verified));
    }

    [Fact]
    public async Task StalledBody_ExpiresAfterHeaders_AndReleasesEverything()
    {
        var feed = new Feed(_payload);
        feed.Installer = _ => Chunked(new ScriptedStream([_payload[..4]], stall: true));
        using var downloader = Downloader(feed, idle: TimeSpan.FromMilliseconds(250));

        var result = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None).WaitAsync(Patience);

        Assert.False(result.Success);
        Assert.False(result.Cancelled);
        Assert.Contains("stalled", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Directory.GetFiles(_directory, "*.partial"));
        feed.Installer = null;
        Assert.True((await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None)).Success);
    }

    [Fact]
    public async Task EndlessTrickle_HitsTheTotalLimit()
    {
        var feed = new Feed(new byte[1024 * 1024]);
        feed.Installer = _ => Chunked(new ScriptedStream([], trickle: TimeSpan.FromMilliseconds(10)));
        using var downloader = Downloader(feed, idle: TimeSpan.FromSeconds(20), total: TimeSpan.FromMilliseconds(600));

        var result = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None).WaitAsync(Patience);

        Assert.False(result.Cancelled);
        Assert.Contains("time limit", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Directory.GetFiles(_directory, "*.partial"));
    }

    [Fact]
    public async Task UserCancellation_IsDistinctFromTimeoutAndNetworkError()
    {
        var feed = new Feed(_payload);
        var stream = new ScriptedStream([_payload[..4]], stall: true);
        feed.Installer = _ => Chunked(stream);
        using var downloader = Downloader(feed);
        using var cancel = new CancellationTokenSource();

        var running = downloader.DownloadAsync(feed.Release, _directory, null, cancel.Token);
        await stream.Stalled.Task.WaitAsync(Patience);
        cancel.Cancel();
        var cancelled = await running.WaitAsync(Patience);

        Assert.True(cancelled.Cancelled);
        Assert.Empty(Directory.GetFiles(_directory, "*.partial"));

        feed.Installer = _ => Chunked(new ScriptedStream([_payload[..4]], failure: new IOException("connection reset")));
        var broken = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None);
        Assert.False(broken.Cancelled);
        Assert.StartsWith("Network error", broken.Detail);
        Assert.Empty(Directory.GetFiles(_directory, "*.partial"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OversizedIntegrityFile_IsRefused(bool announced)
    {
        var feed = new Feed(_payload);
        var huge = new byte[(int)GitHubAssetDownloader.MaxIntegrityBytes + 1];
        feed.Sums = _ => announced
            ? Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(huge) })
            : Chunked(new ScriptedStream([huge]));
        using var downloader = Downloader(feed);
        var release = feed.Release with { Integrity = feed.Release.Integrity with { Size = 0 } };

        var result = await downloader.DownloadAsync(release, _directory, null, CancellationToken.None);
        var fetch = await Assert.ThrowsAsync<InvalidOperationException>(() => downloader.FetchIntegrityAsync(release, CancellationToken.None));

        Assert.False(result.Success);
        Assert.Contains("limit", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("limit", fetch.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, feed.InstallerRequests);
    }

    [Fact]
    public async Task PublishedSizeAndDigest_ApplyToEveryIntegrityRetrieval()
    {
        var feed = new Feed(_payload);
        using var downloader = Downloader(feed);
        var wrongDigest = feed.Release with { Integrity = feed.Release.Integrity with { Digest = "sha256:" + new string('a', 64) } };
        var wrongSize = feed.Release with { Integrity = feed.Release.Integrity with { Size = 7 } };
        var oversizeAsset = feed.Release with { Integrity = feed.Release.Integrity with { Size = GitHubAssetDownloader.MaxIntegrityBytes + 1 } };

        foreach (var release in new[] { wrongDigest, wrongSize, oversizeAsset })
        {
            Assert.False((await downloader.DownloadAsync(release, _directory, null, CancellationToken.None)).Success);
            await Assert.ThrowsAsync<InvalidOperationException>(() => downloader.FetchIntegrityAsync(release, CancellationToken.None));
        }

        var foreign = feed.Release with { Integrity = feed.Release.Integrity with { DownloadUrl = new Uri("https://example.invalid/SHA256SUMS.txt") } };
        await Assert.ThrowsAsync<InvalidOperationException>(() => downloader.FetchIntegrityAsync(foreign, CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentIntegrityRetrievals_KeepEachDigestWithItsRelease()
    {
        var first = new Feed(Encoding.UTF8.GetBytes("first-release"), "2.1.0");
        var second = new Feed(Encoding.UTF8.GetBytes("second-release"), "2.2.0");
        var bothRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = 0;
        var handler = new Handler(async (request, token) =>
        {
            var feed = request.RequestUri!.AbsolutePath.Contains("v2.1.0", StringComparison.Ordinal) ? first : second;
            if (Interlocked.Increment(ref waiting) == 2) bothRequested.TrySetResult();
            await bothRequested.Task.WaitAsync(token);
            return await feed.RespondAsync(request, token);
        });
        using var downloader = new GitHubAssetDownloader(new DriveFreeSpaceProbe(), new Sha256Verifier(), handler);

        var one = downloader.FetchIntegrityAsync(first.Release, CancellationToken.None);
        var two = downloader.FetchIntegrityAsync(second.Release, CancellationToken.None);

        Assert.Equal(first.Hash, await one.WaitAsync(Patience));
        Assert.Equal(second.Hash, await two.WaitAsync(Patience));
    }

    [Fact]
    public async Task DownloadOwnedByAnotherWindow_IsNotDisturbed()
    {
        var feed = new Feed(_payload);
        var partial = Path.Combine(_directory, feed.Release.Installer.Name + ".partial");
        using var otherWindow = ExclusiveFileLock.TryAcquire(Path.Combine(_directory, UpdateFiles.DownloadLock));
        File.WriteAllText(partial, "in progress elsewhere");
        using var downloader = Downloader(feed);

        var result = await downloader.DownloadAsync(feed.Release, _directory, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("already", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("in progress elsewhere", File.ReadAllText(partial));
    }

    [Fact]
    public async Task ReleaseClient_BoundsBodySizeAndTime()
    {
        var huge = new Handler((_, _) => Chunked(new ScriptedStream([new byte[5 * 1024 * 1024]])));
        using var oversized = new GitHubReleaseClient(huge, UpdateEndpoints.LatestRelease, "2.0.0", allowFixture: false);
        var tooLarge = await oversized.FetchLatestAsync(CancellationToken.None).WaitAsync(Patience);
        Assert.Contains("limit", tooLarge.Detail, StringComparison.OrdinalIgnoreCase);

        var silent = new Handler((_, _) => Chunked(new ScriptedStream([], stall: true)));
        using var stalled = new GitHubReleaseClient(silent, UpdateEndpoints.LatestRelease, "2.0.0", allowFixture: false,
            limit: TimeSpan.FromMilliseconds(250));
        var expired = await stalled.FetchLatestAsync(CancellationToken.None).WaitAsync(Patience);
        Assert.True(expired.Unreachable);
        Assert.Contains("timed out", expired.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InterruptedWrite_LeavesThePreviousResultAndNoTemporaryFile()
    {
        var path = Path.Combine(_directory, InstallResultStore.ResultFileName);
        AtomicFile.WriteAllText(path, "{\"Status\":\"InstallerFailed\",\"ExpectedVersion\":\"2.1.0\"}");

        Assert.Throws<IOException>(() => AtomicFile.Write(path, stream =>
        {
            stream.Write("{\"Status\":\"Succ"u8);
            throw new IOException("interrupted");
        }));

        Assert.Equal(InstallOutcomeKind.Failed, InstallResultStore.TryRead(path)!.Kind);
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"Status\":\"Succ")]
    [InlineData("[]")]
    public void IncompleteOrCorruptState_BlocksEveryAutomaticInstall(string content)
    {
        var result = Path.Combine(_directory, InstallResultStore.ResultFileName);
        var block = Path.Combine(_directory, InstallResultStore.AutoBlockFileName);
        File.WriteAllText(result, content);
        File.WriteAllText(block, content);

        Assert.True(InstallResultStore.BlocksAutomaticInstall(InstallResultStore.TryRead(result), "9.9.9"));
        Assert.Equal(InstallResultStore.AnyVersion, InstallResultStore.ReadBlockedVersion(block));
    }

    [Fact]
    public void CancelledResult_DoesNotBlockALaterInstall()
    {
        var path = Path.Combine(_directory, InstallResultStore.ResultFileName);
        File.WriteAllText(path, "{\"Status\":\"Cancelled\",\"ExpectedVersion\":\"2.1.0\"}");

        var result = InstallResultStore.TryRead(path)!;

        Assert.Equal(InstallOutcomeKind.Cancelled, result.Kind);
        Assert.False(InstallResultStore.BlocksAutomaticInstall(result, "2.1.0"));
    }

    private static GitHubAssetDownloader Downloader(Feed feed, TimeSpan? idle = null, TimeSpan? total = null) =>
        new(new DriveFreeSpaceProbe(), new Sha256Verifier(), new Handler(feed.RespondAsync), allowFixture: false, idle, total);

    // A non-seekable stream gives a response without Content-Length.
    private static Task<HttpResponseMessage> Chunked(Stream stream) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) });

    private sealed class Feed
    {
        private readonly byte[] _payload;
        private readonly byte[] _sums;
        private int _installerRequests;

        public Feed(byte[] payload, string version = "2.1.0")
        {
            _payload = payload;
            var name = UpdateEndpoints.InstallerFileName(version);
            Hash = Convert.ToHexString(SHA256.HashData(payload));
            _sums = Encoding.UTF8.GetBytes(Hash + "  " + name + "\n");
            ProductVersionComparer.TryParse(version, out var parsed);
            Release = new("v" + version, parsed, version, DateTimeOffset.UtcNow, "notes", UpdateEndpoints.ReleasesPage,
                new ReleaseAsset(name, payload.Length, new Uri(UpdateEndpoints.OfficialAssetUrl("v" + version, name)), "sha256:" + Hash),
                new ReleaseAsset(UpdateEndpoints.IntegrityAsset, _sums.Length,
                    new Uri(UpdateEndpoints.OfficialAssetUrl("v" + version, UpdateEndpoints.IntegrityAsset)),
                    "sha256:" + Convert.ToHexString(SHA256.HashData(_sums))));
        }

        public string Hash { get; }
        public OfficialRelease Release { get; }
        public Func<HttpRequestMessage, Task<HttpResponseMessage>>? Installer { get; set; }
        public Func<HttpRequestMessage, Task<HttpResponseMessage>>? Sums { get; set; }
        public int InstallerRequests => _installerRequests;

        public Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken token)
        {
            var integrity = request.RequestUri!.AbsolutePath.EndsWith(UpdateEndpoints.IntegrityAsset, StringComparison.Ordinal);
            if (!integrity) Interlocked.Increment(ref _installerRequests);
            var scripted = integrity ? Sums : Installer;
            return scripted?.Invoke(request) ??
                Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(integrity ? _sums : _payload) });
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    private sealed class ScriptedStream(
        IEnumerable<byte[]> chunks, bool stall = false, TimeSpan? trickle = null, Exception? failure = null) : Stream
    {
        private readonly ConcurrentQueue<byte[]> _chunks = new(chunks);
        private byte[] _current = [];
        private int _offset;

        public TaskCompletionSource Stalled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_offset >= _current.Length)
            {
                if (_chunks.TryDequeue(out var next))
                {
                    _current = next;
                    _offset = 0;
                }
                else if (trickle is { } delay)
                {
                    await Task.Delay(delay, cancellationToken);
                    buffer.Span[0] = 1;
                    return 1;
                }
                else if (stall)
                {
                    Stalled.TrySetResult();
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                else if (failure is not null) throw failure;
                else return 0;
            }

            var count = Math.Min(buffer.Length, _current.Length - _offset);
            _current.AsSpan(_offset, count).CopyTo(buffer.Span);
            _offset += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
