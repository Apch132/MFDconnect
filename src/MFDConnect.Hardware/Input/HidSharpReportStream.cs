using HidSharp;

namespace MFDConnect.Hardware.Input;

/// <summary>HidSharp-backed HID input stream (009.2).</summary>
public sealed class HidSharpReportStream : IHidReportStream
{
    private readonly HidStream _stream;
    private bool _disposed;

    public HidSharpReportStream(HidStream stream)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
    }

    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (buffer.IsEmpty)
        {
            return 0;
        }

        // HidSharp 2.6.4: ReadAsync(byte[], offset, count, ct) — copy into Memory for callers.
        var array = new byte[buffer.Length];
        try
        {
            var read = await _stream
                .ReadAsync(array, 0, array.Length, cancellationToken)
                .ConfigureAwait(false);

            if (read > 0)
            {
                array.AsSpan(0, read).CopyTo(buffer.Span);
            }

            return read;
        }
        catch (TimeoutException)
        {
            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        try
        {
            _stream.Dispose();
        }
        catch
        {
            // Best-effort close.
        }

        return ValueTask.CompletedTask;
    }
}
