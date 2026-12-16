namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Connection presentation state for <see cref="ConnectionIndicatorView"/>. Injected by ViewModels.
/// </summary>
public enum ConnectionState
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Degraded = 3,
    Failed = 4,
}
