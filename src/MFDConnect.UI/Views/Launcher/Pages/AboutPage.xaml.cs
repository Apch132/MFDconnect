using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class AboutPage : Page
{
    public AboutPage(AboutPageViewModel viewModel, LauncherPreferences preferences)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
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
}
