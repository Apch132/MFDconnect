using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Abstracts display enumeration for the Launcher.
/// Observed state only — never mutates <c>LauncherConfiguration</c>.
/// </summary>
public interface IDisplayProvider
{
    IReadOnlyList<DisplayInfo> GetDisplays();

    /// <summary>Re-enumerate displays from the host platform.</summary>
    void Refresh();

    /// <summary>Raised after a refresh or when the host signals a display topology change.</summary>
    event EventHandler? DisplaysChanged;

    /// <summary>
    /// True when a topology change was observed while a session may be running.
    /// Cleared on the next explicit <see cref="Refresh"/>.
    /// </summary>
    bool HasPendingDisplayChange { get; }

    int DisplayCount { get; }

    int MfdCandidateCount { get; }
}
