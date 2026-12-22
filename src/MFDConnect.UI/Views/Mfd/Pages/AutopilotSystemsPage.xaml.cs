using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class AutopilotSystemsPage : Page
{
    public AutopilotSystemsPage(AutopilotSystemsPageViewModel viewModel, IAircraftStateService? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("A/P", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.StatusLabel,
                ViewModel.Rows, ViewModel.Items), () => civil != null, civil);
    }

    public AutopilotSystemsPageViewModel ViewModel { get; }
}
