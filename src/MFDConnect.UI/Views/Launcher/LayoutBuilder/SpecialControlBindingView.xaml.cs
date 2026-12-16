using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.ViewModels.Launcher;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Views.Launcher.LayoutBuilder;

/// <summary>
/// Violet chip for a special CarrierAce control binding (label + HID). Presentation only —
/// the click is forwarded to the ViewModel via <see cref="MfdLayoutViewModel"/> commands.
/// </summary>
public sealed partial class SpecialControlBindingView : UserControl
{
    public static readonly DependencyProperty SpecialProperty =
        DependencyProperty.Register(
            nameof(Special),
            typeof(MfdSpecialControlItem),
            typeof(SpecialControlBindingView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty LayoutProperty =
        DependencyProperty.Register(
            nameof(Layout),
            typeof(MfdLayoutViewModel),
            typeof(SpecialControlBindingView),
            new PropertyMetadata(null));

    public SpecialControlBindingView()
    {
        InitializeComponent();
    }

    /// <summary>Projected special-control data (HID, labels, group).</summary>
    public MfdSpecialControlItem? Special
    {
        get => (MfdSpecialControlItem?)GetValue(SpecialProperty);
        set => SetValue(SpecialProperty, value);
    }

    /// <summary>Owning layout ViewModel (commands source).</summary>
    public MfdLayoutViewModel? Layout
    {
        get => (MfdLayoutViewModel?)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }
}
