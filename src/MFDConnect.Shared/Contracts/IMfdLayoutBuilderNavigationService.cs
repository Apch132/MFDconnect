using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Internal navigation between Layout Builder surfaces (014.1 shell).
/// Does not own Launcher Frame navigation.
/// </summary>
public interface IMfdLayoutBuilderNavigationService
{
    MfdLayoutBuilderViewKey CurrentView { get; }

    event EventHandler? ViewChanged;

    void Navigate(MfdLayoutBuilderViewKey view);

    IReadOnlyList<MfdLayoutBuilderViewKey> Views { get; }
}
