using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class ChecklistPage : Page
{
    public ChecklistPage(ChecklistPageViewModel viewModel, Func<bool>? civil = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Loaded += (_, _) => ViewModel.Attach();
        Unloaded += (_, _) => ViewModel.Detach();
        _ = new MFDConnect.UI.Controls.Avionics.Systems.InstrumentSurface(InstrumentLayer, () =>
            new("CHKL", ViewModel.SectionLabel, ViewModel.SourceLabel, ViewModel.StatusLabel,
                ViewModel.Rows), civil);
    }

    public ChecklistPageViewModel ViewModel { get; }
}

