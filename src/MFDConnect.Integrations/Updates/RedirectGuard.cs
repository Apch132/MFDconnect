using MFDConnect.Shared.Updates;

namespace MFDConnect.Integrations.Updates;

internal enum RedirectScope
{
    Api,
    Asset,
}

internal static class RedirectGuard
{
    public static HttpClient Create(HttpMessageHandler? handler, TimeSpan timeout)
    {
        var inner = handler ?? new HttpClientHandler { AllowAutoRedirect = false };
        if (handler is HttpClientHandler clientHandler) clientHandler.AllowAutoRedirect = false;
        var client = new HttpClient(inner, disposeHandler: handler is null) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MFDConnect/" + MFDConnect.Shared.ProductInfo.Version);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpRequestMessage request,
        RedirectScope scope,
        string? tag,
        string? fileName,
        bool allowFixture,
        CancellationToken cancellationToken) =>
        SendCoreAsync(client, request, scope, tag, fileName, allowFixture, cancellationToken);

    private static async Task<HttpResponseMessage> SendCoreAsync(
        HttpClient client,
        HttpRequestMessage request,
        RedirectScope scope,
        string? tag,
        string? fileName,
        bool allowFixture,
        CancellationToken cancellationToken)
    {
        var current = request;
        var fixture = allowFixture && current.RequestUri is not null && IsLoopbackFixture(current.RequestUri);
        if (!fixture && !allowFixture && current.RequestUri is not null && IsLoopbackFixture(current.RequestUri))
            throw new InvalidOperationException("Test download endpoints are disabled in production.");

        for (var hop = 0; hop < 6; hop++)
        {
            if (current.RequestUri is null || !IsPermitted(current.RequestUri, scope, tag, fileName, fixture, hop == 0))
                throw new InvalidOperationException("Update request left the official GitHub release path.");

            var response = await client.SendAsync(current, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode is < 300 or >= 400) return response;

            var location = response.Headers.Location;
            response.Dispose();
            if (location is null) throw new InvalidOperationException("Redirect without a destination.");
            var next = location.IsAbsoluteUri ? location : new Uri(current.RequestUri, location);
            if (!IsPermitted(next, scope, tag, fileName, fixture, initial: false))
                throw new InvalidOperationException("Unexpected update redirect.");
            current = new HttpRequestMessage(HttpMethod.Get, next);
        }
        throw new InvalidOperationException("Too many update redirects.");
    }

    internal static bool IsPermitted(Uri uri, RedirectScope scope, string? tag, string? fileName, bool fixture, bool initial)
    {
        if (fixture) return IsLoopbackFixture(uri);
        if (scope == RedirectScope.Api)
            return initial ? UpdateEndpoints.IsOfficialLatestApi(uri) || UpdateEndpoints.IsOfficialApiRedirect(uri)
                : UpdateEndpoints.IsOfficialApiRedirect(uri);
        if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(fileName)) return false;
        return initial
            ? UpdateEndpoints.IsOfficialAssetUrl(uri, tag, fileName)
            : UpdateEndpoints.IsOfficialAssetRedirect(uri, tag, fileName);
    }

    internal static bool IsLoopbackFixture(Uri uri) =>
        uri.IsLoopback && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
