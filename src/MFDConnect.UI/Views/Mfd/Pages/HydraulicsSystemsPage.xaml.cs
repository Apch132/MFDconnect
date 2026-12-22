using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class HydraulicsSystemsPage : Page
{
    public HydraulicsSystemsPage(HydraulicsSystemsPageViewModel viewModel, IAircraftStateService? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("HYD", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.StatusLabel,
                ViewModel.Rows, ViewModel.DisplayItems), () => civil != null, civil);
    }

    public HydraulicsSystemsPageViewModel ViewModel { get; }
}
