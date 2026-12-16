using MFDConnect.Shared.Models;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Bounded runtime diagnostic event log (010.2D).
/// Sources: Session · SimConnect · Collector · Groups · Providers · Exceptions · Lifecycle.
/// Levels: Info · Warning · Error. Export is deferred.
/// </summary>
public interface IRuntimeDiagnosticLog
{
    /// <summary>Raised when the buffer content changes.</summary>
    event EventHandler? Changed;

    /// <summary>Maximum retained entries (ring capacity).</summary>
    int Capacity { get; }

    /// <summary>Current entry count.</summary>
    int Count { get; }

    /// <summary>
    /// Appends one entry. <paramref name="level"/> is normalized to Info/Warning/Error.
    /// </summary>
    void Append(string source, string level, string message, DateTimeOffset? timestampUtc = null);

    /// <summary>Returns retained entries in chronological order (oldest first).</summary>
    IReadOnlyList<DiagnosticLogEntry> GetRecent(int? maxCount = null);

    /// <summary>Clears the buffer (tests / session reset).</summary>
    void Clear();
}
