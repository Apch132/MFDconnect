using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class HardwarePage : Page
{
    internal Expander Associations => Group0;
    internal Expander Devices => Group1;
    internal Expander Peripherals => Group2;

    public HardwarePage(HardwarePageViewModel viewModel, LauncherPreferences preferences)
    {
        ViewModel = viewModel;
        InitializeComponent();
        void LayoutSections() => Equipment.Pair(Group0, Group1, (preferences.Kneeboard || preferences.Classic) && ActualWidth >= 700);
        SizeChanged += (_, _) => LayoutSections();
        (bool Tablet, bool Classic)? previous = null;
        Loaded += (_, _) =>
        {
            LayoutSections();
            if (previous == (preferences.Kneeboard, preferences.Classic)) return;
            previous = (preferences.Kneeboard, preferences.Classic);
            Equipment.FinishPage(this, preferences.Kneeboard, preferences.Classic);
            Group0.IsExpanded = true;
            Group0.Header = preferences.Kneeboard || preferences.Classic ? "Assigned stations" : "01   /   ASSOCIATED";
            Group1.Header = preferences.Kneeboard || preferences.Classic ? "Available inputs" : "02   /   READY HARDWARE";
            Group2.Header = preferences.Kneeboard || preferences.Classic ? "Other peripherals" : "03   /   AUXILIARY";
            Group1.IsExpanded = true;
            Group2.IsExpanded = false;
        };
    }

    public HardwarePageViewModel ViewModel { get; }

    private void AssociateHardware_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ObservedHardwareDevice device })
        {
            ViewModel.AssociateManualCommand.Execute(device);
        }
    }

    private void Disassociate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ConfiguredHardwareAssociationRow row })
        {
            ViewModel.DisassociateCommand.Execute(row);
        }
    }

    private void RemoveTarget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ConfiguredHardwareAssociationRow row })
        {
            ViewModel.RemoveTargetCommand.Execute(row);
        }
    }
}
