using System.Threading.Channels;

namespace MFDConnect.Shared.Models.Map;

/// <summary>Local opt-in, numeric diagnostics only. Never enqueue a packet or a feature.</summary>
public static class NavaidTrace
{
    public static readonly bool Enabled = Environment.GetEnvironmentVariable("MFDCONNECT_NAVAID_TRACE") == "1";
    private static readonly Channel<string> Queue = Channel.CreateBounded<string>(
        new BoundedChannelOptions(128) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private static int _started;
    public static void Write(string line)
    {
        if (!Enabled || line.Length > 2048) return;
        if (Interlocked.Exchange(ref _started,1)==0) _ = Task.Run(Consume);
        Queue.Writer.TryWrite($"{DateTime.UtcNow:O} {line}");
    }

    private static async Task Consume()
    {
        try
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MFDConnect");
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory,"navaid.log");
            await foreach (var line in Queue.Reader.ReadAllAsync())
            {
                if (File.Exists(file) && new FileInfo(file).Length >= 2_000_000)
                    File.Move(file,file+".1",true);
                await File.AppendAllTextAsync(file,line+Environment.NewLine);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        { Queue.Writer.TryComplete(); }
    }
}
