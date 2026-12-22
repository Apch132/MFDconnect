using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class AboutPage : Page
{
    public AboutPage(AboutPageViewModel viewModel, LauncherPreferences preferences, MFDConnect.Shared.Contracts.ISoftwareUpdateService? updates = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _updates = updates;
        InitializeComponent();
        if (_updates != null) UpdateStatus.Text = _updates.Snapshot.Detail;
        Product.Source = Equipment.Part("unit.png");
        void LayoutPlate()
        {
            Equipment.Pair(Plate, Product, ActualWidth >= 600);
            Product.Visibility = preferences.Classic ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
            if (preferences.Classic) Microsoft.UI.Xaml.Controls.Grid.SetColumnSpan(Plate, 2);
            Product.Height = preferences.Kneeboard ? 256 : 204;
            Links.Orientation = preferences.Kneeboard || ActualWidth < 640 ? Orientation.Vertical : Orientation.Horizontal;
            Plate.Padding = new Microsoft.UI.Xaml.Thickness(18);
            Plate.Background = Equipment.Ink(preferences.Classic ? 0x222832u : preferences.Kneeboard ? 0x1D3039u : 0x0C2017u);
        }
        Loaded += (_, _) => { Equipment.FinishPage(this, preferences.Kneeboard, preferences.Classic); LayoutPlate(); };
        SizeChanged += (_, _) => LayoutPlate();
    }

    public AboutPageViewModel ViewModel { get; }
    private readonly MFDConnect.Shared.Contracts.ISoftwareUpdateService? _updates;

    private async void CheckUpdates_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (_updates == null) return;
        CheckUpdates.IsEnabled = false;
        try
        {
            await _updates.CheckAsync(true);
            UpdateStatus.Text = _updates.Snapshot.Detail;
            if (_updates.Snapshot.Lamp == MFDConnect.Shared.Updates.UpdateLampState.UpdateAvailable)
                _updates.OpenPanel();
        }
        finally { CheckUpdates.IsEnabled = true; }
    }
}
