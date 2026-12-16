using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;

// Native callbacks never wait for disk. A saturated or failed trace invalidates the run.
internal sealed class TraceWriter : IAsyncDisposable
{
    private readonly Channel<Entry> _queue = Channel.CreateBounded<Entry>(
        new BoundedChannelOptions(8192) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private readonly Task _pump;
    private readonly long _origin = Stopwatch.GetTimestamp();
    private long _lost;
    public long Lost => Interlocked.Read(ref _lost);
    private readonly record struct Entry(double Ms, int Generation, string Group, string Kind, string? Detail);

    public TraceWriter(string path)
    {
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        Console.Error.WriteLine($"trace={file.Name}");
        _pump = Task.Run(async () =>
        {
            await using var writer = new StreamWriter(path.EndsWith(".gz", StringComparison.Ordinal)
                ? (Stream)new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Fastest)
                : file);
            await foreach (var e in _queue.Reader.ReadAllAsync())
                await writer.WriteLineAsync(JsonSerializer.Serialize(e));
        });
        Write(0, "bench", "start", DateTimeOffset.UtcNow.ToString("O"));
    }

    public void Write(int generation, string group, string kind, string? detail = null)
    {
        if (!_queue.Writer.TryWrite(new(Stopwatch.GetElapsedTime(_origin).TotalMilliseconds,
            generation, group, kind, detail))) Interlocked.Increment(ref _lost);
    }

    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        await _pump;
        if (Lost > 0) throw new IOException($"Incomplete telemetry trace: {Lost} missing entries.");
    }
}
