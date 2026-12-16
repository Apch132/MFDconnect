using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Abstracts hardware device enumeration for the Launcher.
/// Observed state only — never mutates <c>LauncherConfiguration</c>.
/// Implementations must not expose HID / vendor SDK types.
/// </summary>
public interface IHardwareProvider
{
    IReadOnlyList<ObservedHardwareDevice> GetDevices();

    /// <summary>Re-enumerate devices from the host platform.</summary>
    void Refresh();

    /// <summary>Raised after a refresh or when the host signals a topology change.</summary>
    event EventHandler? DevicesChanged;

    /// <summary>
    /// True when a topology change was observed while a session may be running.
    /// Cleared on the next explicit <see cref="Refresh"/>.
    /// </summary>
    bool HasPendingHardwareChange { get; }

    int DeviceCount { get; }

    int MfdCandidateCount { get; }
}
