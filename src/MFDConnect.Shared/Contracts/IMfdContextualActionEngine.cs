using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Single engine binding the active page's contextual actions to Shell / OSB dispatch (016.5).
/// HOME/BACK stay global and are never owned here.
/// </summary>
public interface IMfdContextualActionEngine
{
    string? OsbContextId => null;

    MfdPageKey? ActivePage { get; }

    IReadOnlyList<MfdContextualPageAction> ActiveActions { get; }

    event EventHandler? ActiveActionsChanged;

    void Bind(IMfdNavigationService navigation);

    void Register(IMfdContextualActionProvider provider);

    void Unregister(IMfdContextualActionProvider provider);

    /// <summary>
    /// Re-reads the active provider's <c>GetActions()</c> without navigation
    /// (e.g. MAP internal OSB sub-contexts). No-op when no active provider.
    /// </summary>
    void RefreshActiveActions();

    /// <summary>
    /// Invokes the active page callback for <paramref name="actionId"/>.
    /// Unbound / other-page actions are no-ops (<c>false</c>).
    /// </summary>
    bool TryInvoke(string actionId);
}
