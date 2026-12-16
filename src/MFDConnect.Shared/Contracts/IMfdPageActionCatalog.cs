using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Contextual page-action catalogue. Pages declare domain actions;
/// hardware binding maps function ids → intents separately.
/// </summary>
public interface IMfdPageActionCatalog
{
    IReadOnlyList<MfdPageActionSurface> Surfaces { get; }

    MfdPageActionSurface? ForPage(MfdPageKey page);

    /// <summary>Resolves a navigation function id to an intent (no HID knowledge).</summary>
    bool TryResolveFunction(string functionId, out MfdNavigationIntent intent);
}
