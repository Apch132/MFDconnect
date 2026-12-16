using System.Collections.ObjectModel;

namespace MFDConnect.UI.ViewModels.Launcher;

internal static class LauncherFeedback
{
    internal static ObservableCollection<string> Events { get; } = new();

    internal static string Community(string state) => state switch
    {
        "Absent" => "Package not installed",
        "Installed · FPL + CHK" or "Installed · FPL only" or "Update available" => state,
        "Test package verified · Update to adopt" => "Update required",
        _ => Record(state, "Check the selected folder and package · See Diagnostics")
    };

    internal static string Record(string? detail, string summary)
    {
        if (!string.IsNullOrWhiteSpace(detail))
        {
            Events.Insert(0, $"{DateTime.Now:HH:mm:ss}   {detail}");
            if (Events.Count > 40) Events.RemoveAt(Events.Count - 1);
        }
        return summary;
    }
}
