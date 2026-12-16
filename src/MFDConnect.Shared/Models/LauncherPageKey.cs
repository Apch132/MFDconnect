namespace MFDConnect.Shared.Models;

/// <summary>
/// Stable keys for Launcher configurator navigation (single Frame).
/// </summary>
public enum LauncherPageKey
{
    Home = 0,
    Displays = 1,
    Hardware = 2,
    // Values 3 and 4 belonged to removed Launcher pages; do not reuse.
    Diagnostics = 5,
    About = 6,
    /// <summary>MFD Layout Builder (014+) — visual MFD constructor.</summary>
    MfdLayout = 7,
    Settings = 8,
}
