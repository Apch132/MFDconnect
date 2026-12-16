namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Builds bounded, never-empty fault strings for telemetry / session diagnostics.
/// </summary>
public static class TelemetryFaultFormatter
{
    public const int MaxLength = 512;

    public const int MaxJournalEntries = 32;

    /// <summary>
    /// Formats an exception for diagnostics. Never returns null or whitespace.
    /// Includes type, message, and HRESULT when present.
    /// </summary>
    public static string FormatException(Exception exception, string? step = null)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var root = exception;
        while (root is AggregateException { InnerExceptions.Count: 1 } aggregate
               && aggregate.InnerExceptions[0] is not null)
        {
            root = aggregate.InnerExceptions[0];
        }

        if (root.InnerException is not null
            && string.IsNullOrWhiteSpace(root.Message)
            && !string.IsNullOrWhiteSpace(root.InnerException.Message))
        {
            root = root.InnerException;
        }

        var message = string.IsNullOrWhiteSpace(root.Message)
            ? "(no exception message)"
            : root.Message.Trim();

        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(step))
        {
            parts.Add($"step={step.Trim()}");
        }

        parts.Add($"{root.GetType().Name}: {message}");

        if (root.HResult != 0)
        {
            parts.Add($"hr=0x{root.HResult:X8}");
        }

        return Truncate(string.Join(" · ", parts));
    }

    /// <summary>Ensures a fault reason is never null/whitespace when a fault is recorded.</summary>
    public static string EnsureFaultReason(string? reason, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(reason))
        {
            return Truncate(reason.Trim());
        }

        if (!string.IsNullOrWhiteSpace(fallback))
        {
            return Truncate(fallback.Trim());
        }

        return "Faulted — reason unavailable";
    }

    public static string FormatJournalEntry(DateTimeOffset utc, string transition, string? detail = null)
    {
        var stamp = utc.ToString("HH:mm:ss.fff");
        if (string.IsNullOrWhiteSpace(detail))
        {
            return Truncate($"{stamp} {transition}");
        }

        return Truncate($"{stamp} {transition} · {detail.Trim()}");
    }

    public static string Truncate(string value)
    {
        if (value.Length <= MaxLength)
        {
            return value;
        }

        return value[..(MaxLength - 1)] + "…";
    }
}
