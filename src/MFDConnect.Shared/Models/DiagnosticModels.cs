namespace MFDConnect.Shared.Models;

/// <summary>
/// Named component status row for diagnostics.
/// </summary>
public sealed record ComponentStatus(string Name, string Status);

/// <summary>
/// Runtime diagnostic log entry (bounded buffer via <c>IRuntimeDiagnosticLog</c>).
/// </summary>
public sealed record DiagnosticLogEntry(
    DateTimeOffset Timestamp,
    string Source,
    string Level,
    string Message);
