using System.Collections.Concurrent;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;

namespace MFDConnect.Core.Diagnostics;

/// <summary>
/// Thread-safe bounded ring buffer for runtime diagnostic events (010.2D).
/// </summary>
public sealed class RuntimeDiagnosticLogBuffer : IRuntimeDiagnosticLog
{
    public const int DefaultCapacity = 256;

    private readonly object _gate = new();
    private readonly ConcurrentQueue<DiagnosticLogEntry> _entries = new();
    private readonly int _capacity;
    private int _count;

    public RuntimeDiagnosticLogBuffer(int capacity = DefaultCapacity)
    {
        if (capacity < 8)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be at least 8.");
        }

        _capacity = capacity;
    }

    public event EventHandler? Changed;

    public int Capacity => _capacity;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void Append(string source, string level, string message, DateTimeOffset? timestampUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var entry = new DiagnosticLogEntry(
            timestampUtc ?? DateTimeOffset.UtcNow,
            source.Trim(),
            NormalizeLevel(level),
            message.Trim());

        lock (_gate)
        {
            _entries.Enqueue(entry);
            _count++;
            while (_count > _capacity && _entries.TryDequeue(out _))
            {
                _count--;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<DiagnosticLogEntry> GetRecent(int? maxCount = null)
    {
        DiagnosticLogEntry[] snapshot;
        lock (_gate)
        {
            snapshot = _entries.ToArray();
        }

        if (maxCount is null || maxCount.Value >= snapshot.Length)
        {
            return snapshot;
        }

        var take = Math.Max(0, maxCount.Value);
        if (take == 0)
        {
            return [];
        }

        return snapshot.AsSpan(snapshot.Length - take).ToArray();
    }

    public void Clear()
    {
        lock (_gate)
        {
            while (_entries.TryDequeue(out _))
            {
            }

            _count = 0;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string NormalizeLevel(string? level)
    {
        if (string.IsNullOrWhiteSpace(level))
        {
            return "Info";
        }

        return level.Trim() switch
        {
            "Warn" or "Warning" or "warning" or "warn" => "Warning",
            "Error" or "error" or "Err" or "err" => "Error",
            "Info" or "info" => "Info",
            _ => level.Trim(),
        };
    }
}
