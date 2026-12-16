using MFDConnect.Shared.Models;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Centralized Launcher navigation (single Frame, persistent pages).
/// </summary>
public interface ILauncherNavigationService
{
    LauncherPageKey CurrentPage { get; }

    event EventHandler? Navigated;

    void Navigate(LauncherPageKey page);

    /// <summary>
    /// Attaches the workspace host once (WinUI <c>Frame</c> instance).
    /// </summary>
    void AttachWorkspace(object workspaceHost);
}
