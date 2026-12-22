using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class FuelSystemsPage : Page
{
    public FuelSystemsPage(FuelSystemsPageViewModel viewModel, IAircraftStateService? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("FUEL", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.StatusLabel,
                ViewModel.Rows, ViewModel.DisplayItems), () => civil != null, civil);
    }

    public FuelSystemsPageViewModel ViewModel { get; }
}
