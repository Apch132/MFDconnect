using Microsoft.UI.Xaml;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// Thin UI wrapper over <see cref="SystemsIndexedItem"/> so ProgressBarView can bind
/// a non-nullable <see cref="BarValue"/> and optional visibility.
/// </summary>
public sealed record SystemsIndexedItemView(
    string Id,
    string Label,
    IReadOnlyList<SystemsDisplayRow> Rows,
    bool IsAvailable,
    bool HasBar,
    double BarValue)
{
    public Visibility BarVisibility =>
        HasBar ? Visibility.Visible : Visibility.Collapsed;

    public static SystemsIndexedItemView From(SystemsIndexedItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new SystemsIndexedItemView(
            item.Id,
            item.Label,
            item.Rows,
            item.IsAvailable,
            HasBar: item.BarNormalized.HasValue,
            BarValue: item.BarNormalized ?? 0d);
    }
}
