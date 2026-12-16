using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class SimStatusPage : Page
{
    public SimStatusPage(SimStatusPageViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("STATUS", ViewModel.SectionLabel, ViewModel.ConnectionLabel, ViewModel.OverviewSummary,
                ViewModel.Rows.Concat(ViewModel.GroupRows).Select(r =>
                new MFDConnect.Shared.Presentation.SystemsDisplayRow(r.Label, r.ValueText, r.IsAvailable))));
    }

    public SimStatusPageViewModel ViewModel { get; }
}
