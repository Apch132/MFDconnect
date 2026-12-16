using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.UI.ViewModels.Launcher;

/// <summary>
/// 015.7 — product-facing chrome / page labels. Presentation only; does not alter runtime authority.
/// </summary>
public static class ProductChromeLabels
{
    public static string FormatSimulatorStatus(SimulatorConnectionState state, string? rawLabel = null)
    {
        var isFake = rawLabel?.Contains("(fake)", StringComparison.OrdinalIgnoreCase) == true;
        var text = state switch
        {
            SimulatorConnectionState.Connected => "Simulator connected",
            SimulatorConnectionState.Degraded => "Simulator degraded",
            SimulatorConnectionState.WaitingForSimulator => "Waiting for simulator",
            SimulatorConnectionState.Connecting => "Connecting to simulator",
            SimulatorConnectionState.Reconnecting => "Reconnecting to simulator",
            SimulatorConnectionState.Starting => "Starting simulator link",
            SimulatorConnectionState.Stopping => "Stopping simulator link",
            SimulatorConnectionState.Faulted => "Simulator connection faulted",
            _ => "Simulator inactive",
        };

        return isFake ? $"{text} (test)" : text;
    }

    public static string FormatSessionStatus(SessionState state, string? rawLabel = null)
    {
        if (!string.IsNullOrWhiteSpace(rawLabel)
            && !string.Equals(rawLabel, state.ToString(), StringComparison.OrdinalIgnoreCase)
            && !IsBareSessionToken(rawLabel))
        {
            return rawLabel!;
        }

        return state switch
        {
            SessionState.Idle => "Session stopped",
            SessionState.Starting => "Session starting",
            SessionState.Running => "Session running",
            SessionState.Stopping => "Session stopping",
            SessionState.Stopped => "Session stopped",
            SessionState.Faulted => "Session faulted",
            _ => rawLabel ?? state.ToString(),
        };
    }

    public static string FormatGeneralStatus(SessionState state, bool isLaunchable) =>
        state switch
        {
            SessionState.Running => "Session running",
            SessionState.Starting => "Session starting",
            SessionState.Stopping => "Session stopping",
            SessionState.Faulted => "Session faulted",
            _ when !isLaunchable => "Setup required",
            _ => "Ready",
        };

    public static string FormatHardwareStatus(SessionState state, bool isLaunchable, int ready, int total) =>
        state == SessionState.Running
            ? (total <= 0 ? "Hardware · —" : $"Hardware · {ready}/{total} ready")
            : isLaunchable
                ? "Hardware ready"
                : "Hardware setup";

    public static string FormatProfileLabel(string? profileName) =>
        string.IsNullOrWhiteSpace(profileName) || profileName == "—"
            ? "No active profile"
            : $"Profile · {profileName}";

    public static string FormatProjectionStatus(string raw) =>
        raw switch
        {
            "Succeeded" => "Saved",
            "Failed" => "Failed",
            "Pending" => "Pending",
            "NotAttempted" => "Not applied",
            "RolledBack" => "Rolled back",
            _ => string.IsNullOrWhiteSpace(raw) ? "—" : raw,
        };

    public static string FormatLayoutSource(string raw) =>
        string.IsNullOrWhiteSpace(raw) ? "—" : raw switch
        {
            "UserStore" => "Saved layout",
            "Default" => "Default layout",
            "Catalog" => "Catalog layout",
            _ when raw.Contains("User", StringComparison.OrdinalIgnoreCase) => "Saved layout",
            _ => raw,
        };

    private static bool IsBareSessionToken(string label) =>
        label is "Idle" or "Starting" or "Running" or "Stopping" or "Stopped" or "Faulted";
}
