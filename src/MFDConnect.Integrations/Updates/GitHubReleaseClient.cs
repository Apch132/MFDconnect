using System.Net;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Integrations.Updates;

public sealed class GitHubReleaseClient : IReleaseClient, IDisposable
{
    private const long MaxBodyBytes = 4 * 1024 * 1024;
    private static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    private readonly Version _local;
    private readonly bool _allowFixture;
    private readonly TimeSpan _limit;

    public GitHubReleaseClient()
        : this(null, UpdateEndpoints.LatestRelease, null, allowFixture: false)
    {
    }

    internal GitHubReleaseClient(
        HttpMessageHandler? handler, string endpoint, string? localVersion, bool allowFixture, TimeSpan? limit = null)
    {
        _allowFixture = allowFixture;
        _limit = limit ?? DefaultLimit;
        _http = RedirectGuard.Create(handler, Timeout.InfiniteTimeSpan);
        _endpoint = new Uri(endpoint);
        if (!allowFixture && !UpdateEndpoints.IsOfficialLatestApi(_endpoint))
            throw new InvalidOperationException("Production update checks use only the official public release API.");
        if (!ProductVersionComparer.TryParse(localVersion ?? MFDConnect.Shared.ProductInfo.Version, out _local))
            _local = new Version(0, 0, 0, 0);
    }

    public async Task<ReleaseFetchResult> FetchLatestAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var deadline = new TransferDeadline(_limit, _limit, cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Get, _endpoint);
            using var response = await RedirectGuard.SendAsync(
                _http, request, RedirectScope.Api, null, null, _allowFixture, deadline.Token).ConfigureAwait(false);
            var body = System.Text.Encoding.UTF8.GetString(await deadline.ReadBoundedAsync(
                response.Content, MaxBodyBytes, "GitHub response is larger than the accepted limit.").ConfigureAwait(false));

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(ReleaseParseStatus.NoRelease, null, "No public release.", false, false, body);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests ||
                (int)response.StatusCode == 429)
                return new(ReleaseParseStatus.Invalid, null, "GitHub API rate limit.", false, true, body);
            if (!response.IsSuccessStatusCode)
                return new(ReleaseParseStatus.Invalid, null, "GitHub returned HTTP " + (int)response.StatusCode + ".", false, false, body);

            var parsed = ReleaseCatalog.ParseLatest(body, _local);
            return new(parsed.Status, parsed.Release, parsed.Detail, false, false, body);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(ReleaseParseStatus.Invalid, null, "GitHub request timed out.", true, false, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new(ReleaseParseStatus.Invalid, null, ex.Message, true, false, null);
        }
        catch (InvalidOperationException ex)
        {
            return new(ReleaseParseStatus.Invalid, null, ex.Message, false, false, null);
        }
    }

    public void Dispose() => _http.Dispose();
}
