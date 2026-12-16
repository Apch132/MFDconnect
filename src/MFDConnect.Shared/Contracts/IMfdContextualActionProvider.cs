using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Page that owns contextual OSB actions for the active MFD workspace (016.5).
/// </summary>
public interface IMfdContextualActionProvider
{
    string? OsbContextId => null;

    MfdPageKey Page { get; }

    IReadOnlyList<MfdContextualPageAction> GetActions();

    /// <summary>
    /// Invokes a declared action when this provider is active.
    /// Returns <c>true</c> when the action id is owned (including unimplemented stubs / no-ops).
    /// </summary>
    bool TryInvoke(string actionId);
}
