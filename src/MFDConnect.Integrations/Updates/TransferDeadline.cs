namespace MFDConnect.Integrations.Updates;

/// <summary>
/// One cancellation token covering a whole HTTP exchange: the caller's token, a total limit,
/// and an inactivity limit restarted by <see cref="Progress"/>. <c>HttpClient.Timeout</c> stops
/// applying once response headers arrive, so it cannot bound a body.
/// </summary>
internal sealed class TransferDeadline : IDisposable
{
    private readonly CancellationToken _caller;
    private readonly CancellationTokenSource _total;
    private readonly CancellationTokenSource _idle;
    private readonly TimeSpan _idleLimit;

    public TransferDeadline(TimeSpan idleLimit, TimeSpan totalLimit, CancellationToken caller)
    {
        _caller = caller;
        _idleLimit = idleLimit;
        _total = CancellationTokenSource.CreateLinkedTokenSource(caller);
        _total.CancelAfter(totalLimit);
        _idle = CancellationTokenSource.CreateLinkedTokenSource(_total.Token);
        _idle.CancelAfter(idleLimit);
    }

    public CancellationToken Token => _idle.Token;

    public bool TotalExpired => _total.IsCancellationRequested && !_caller.IsCancellationRequested;

    public void Progress() => _idle.CancelAfter(_idleLimit);

    public void Dispose()
    {
        _idle.Dispose();
        _total.Dispose();
    }

    /// <summary>Reads at most <paramref name="limit"/> bytes, refusing anything longer.</summary>
    public async Task<byte[]> ReadBoundedAsync(HttpContent content, long limit, string tooLarge)
    {
        if (content.Headers.ContentLength > limit) throw new InvalidOperationException(tooLarge);
        Progress();
        using var buffer = new MemoryStream();
        await using var input = await content.ReadAsStreamAsync(Token).ConfigureAwait(false);
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await input.ReadAsync(chunk, Token).ConfigureAwait(false)) > 0)
        {
            Progress();
            if (buffer.Length + read > limit) throw new InvalidOperationException(tooLarge);
            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
