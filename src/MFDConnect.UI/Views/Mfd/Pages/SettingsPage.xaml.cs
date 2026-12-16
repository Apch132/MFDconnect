using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class SettingsPage : Page
{
    public SettingsPage(SettingsPageViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("SETUP", ViewModel.SectionLabel, ViewModel.ModeLabel, ViewModel.StatusLabel,
                ViewModel.Rows.Select(r => new MFDConnect.Shared.Presentation.SystemsDisplayRow(
                r.IsSelected ? "› " + r.Label : r.Label, r.ValueText, true))));
    }

    public SettingsPageViewModel ViewModel { get; }
}
