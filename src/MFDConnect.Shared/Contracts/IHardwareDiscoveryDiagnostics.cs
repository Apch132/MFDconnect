namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Optional discovery diagnostics exposed by real HID providers (005.1+).
/// Kept in Shared so Core diagnostics can report without referencing Hardware.
/// </summary>
public interface IHardwareDiscoveryDiagnostics
{
    string LibraryName { get; }

    string LibraryVersion { get; }

    DateTimeOffset? LastRefreshUtc { get; }

    TimeSpan LastEnumerationDuration { get; }

    int LastErrorCount { get; }

    int LastChangeCount { get; }

    string? LastGlobalError { get; }
}
