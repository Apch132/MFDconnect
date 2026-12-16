using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.UI.LayoutBuilder;

/// <summary>Internal Layout Builder view navigation (014.1 shell).</summary>
public sealed class MfdLayoutBuilderNavigationService : IMfdLayoutBuilderNavigationService
{
    private static readonly MfdLayoutBuilderViewKey[] AllViews =
    [
        MfdLayoutBuilderViewKey.VirtualMfd,
        MfdLayoutBuilderViewKey.PageDistribution,
        MfdLayoutBuilderViewKey.FunctionDistribution,
        MfdLayoutBuilderViewKey.Diagnostics,
        MfdLayoutBuilderViewKey.LearnByPress,
    ];

    public MfdLayoutBuilderViewKey CurrentView { get; private set; } = MfdLayoutBuilderViewKey.VirtualMfd;

    public IReadOnlyList<MfdLayoutBuilderViewKey> Views => AllViews;

    public event EventHandler? ViewChanged;

    public void Navigate(MfdLayoutBuilderViewKey view)
    {
        if (CurrentView == view)
        {
            return;
        }

        if (!AllViews.Contains(view))
        {
            throw new ArgumentOutOfRangeException(nameof(view), view, "Unknown Layout Builder view.");
        }

        CurrentView = view;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }
}
