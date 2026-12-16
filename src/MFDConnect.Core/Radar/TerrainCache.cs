
namespace MFDConnect.Core.Radar;

internal readonly record struct Tile(int Z, int X, int Y);

/// <summary>Shared by all windows. A canceled waiter does not abort another display's transfer.</summary>
internal sealed class TerrainCache(Func<Tile, CancellationToken, Task<float[]>> download)
{
    internal static readonly TerrainCache Shared = new(Download);
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private readonly SemaphoreSlim _network = new(4);
    private readonly Dictionary<Tile, Entry> _entries = [];
    private const int Capacity = 48;
    private long _nextRequest;

    private sealed class Entry
    {
        public readonly CancellationTokenSource Stop = new();
        public Task<float[]?> Work = null!;
        public int Users;
        public long Last, Expiry;
    }

    private static async Task<float[]> Download(Tile tile, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{tile.Z}/{tile.X}/{tile.Y}.png");
        using var result = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        result.EnsureSuccessStatusCode();
        if (result.Content.Headers.ContentLength > Terrarium.Limit) throw new InvalidDataException("Tile size");
        await result.Content.LoadIntoBufferAsync(Terrarium.Limit, token).ConfigureAwait(false);
        var bytes = await result.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return Terrarium.Decode(bytes);
    }

    private async Task<float[]?> Fetch(Tile key, Entry entry)
    {
        var token = entry.Stop.Token;
        await _network.WaitAsync(token).ConfigureAwait(false);
        try
        {
            long delay;
            lock (_entries)
            {
                var now = Environment.TickCount64;
                delay = Math.Max(0, _nextRequest - now);
                _nextRequest = now + delay + 125;
            }
            await Task.Delay((int)delay, token).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(6));
            var heights = await download(key, timeout.Token).ConfigureAwait(false);
            if (heights.Length != 65536) throw new InvalidDataException("DEM dimensions");
            entry.Expiry = Environment.TickCount64 + 900_000;
            return heights;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            entry.Expiry = Environment.TickCount64 + 15_000;
            System.Diagnostics.Trace.WriteLine($"TERR {key}: {ex.Message}");
            return null;
        }
        finally { _network.Release(); }
    }

    internal async Task<float[]?> Get(Tile key, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Entry entry;
        lock (_entries)
        {
            var now = Environment.TickCount64;
            if (_entries.TryGetValue(key, out var item) && item.Users == 0 && item.Work.IsCompleted && item.Expiry <= now)
                _entries.Remove(key);
            if (!_entries.TryGetValue(key, out entry!))
            {
                if (_entries.Count >= Capacity)
                {
                    var oldest = _entries.Where(p => p.Value.Users == 0).MinBy(p => p.Value.Last);
                    if (oldest.Value == null) return null;
                    _entries.Remove(oldest.Key);
                    oldest.Value.Stop.Dispose();
                }
                _entries[key] = entry = new();
                entry.Work = Fetch(key, entry);
            }
            entry.Last = now;
            entry.Users++;
        }
        try { return await entry.Work.WaitAsync(token).ConfigureAwait(false); }
        finally
        {
            bool abort;
            lock (_entries)
            {
                abort = --entry.Users == 0 && !entry.Work.IsCompleted;
                if (abort) _entries.Remove(key);
            }
            if (abort) entry.Stop.Cancel();
        }
    }
}
