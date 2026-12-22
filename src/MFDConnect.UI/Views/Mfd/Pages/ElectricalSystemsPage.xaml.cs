using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class ElectricalSystemsPage : Page
{
    public ElectricalSystemsPage(ElectricalSystemsPageViewModel viewModel, IAircraftStateService? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("ELEC", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.StatusLabel,
                ViewModel.Rows, ViewModel.DisplayItems), () => civil != null, civil);
    }

    public ElectricalSystemsPageViewModel ViewModel { get; }
}
