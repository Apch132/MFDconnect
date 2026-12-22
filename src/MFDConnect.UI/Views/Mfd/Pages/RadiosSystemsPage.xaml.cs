using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class RadiosSystemsPage : Page
{
    public RadiosSystemsPage(RadiosSystemsPageViewModel viewModel, IAircraftStateService? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("RADIO", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.StatusLabel,
                ViewModel.Rows, ViewModel.Items), () => civil != null, civil);
    }

    public RadiosSystemsPageViewModel ViewModel { get; }
}
