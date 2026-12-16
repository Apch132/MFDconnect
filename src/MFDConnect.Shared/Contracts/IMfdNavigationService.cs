using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Operational MFD routing (HOME / BACK / Action·Selection catalogue).
/// Distinct from <see cref="ILauncherNavigationService"/> (configurator only).
/// </summary>
public interface IMfdNavigationService
{
    MfdPageKey CurrentPage { get; }

    MfdPageFamily CurrentFamily { get; }

    bool CanGoBack { get; }

    IReadOnlyList<MfdPageDescriptor> Catalog { get; }

    event EventHandler? Navigated;

    /// <summary>
    /// Raised when a contextual page action is invoked (action id only — never HID).
    /// Priority pages (016.5) bind via <see cref="ContextualActions"/>; residual pages may still subscribe.
    /// </summary>
    event EventHandler<string>? PageActionInvoked;

    /// <summary>Active-page contextual action engine (016.5). HOME/BACK stay global.</summary>
    IMfdContextualActionEngine ContextualActions { get; }

    /// <summary>Navigate to an available page. No-op when key is unknown or unavailable.</summary>
    bool Navigate(MfdPageKey page);

    void GoHome();

    /// <summary>Returns to HOME from any module; no-op when already on HOME (016.4A).</summary>
    bool GoBack();

    /// <summary>
    /// Invokes a domain page action by id (009.4 / 009.6). Does not encode HID buttons.
    /// </summary>
    bool InvokePageAction(string actionId);

    /// <summary>
    /// Attaches the workspace host once (WinUI <c>Frame</c> instance).
    /// </summary>
    void AttachWorkspace(object workspaceHost);
}
