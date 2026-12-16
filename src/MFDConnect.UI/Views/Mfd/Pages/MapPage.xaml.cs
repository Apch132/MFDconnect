using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.Map;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class MapPage : Page
{
    private MapBridge? _bridge;
    private bool _initialized;

    public MapPage(MapPageViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
    }

    public MapPageViewModel ViewModel { get; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _bridge = new MapBridge();
        _bridge.Attach(MapWebView);
        ViewModel.AttachBridge(_bridge);

        try
        {
            var htmlPath = MapBridge.ResolveDefaultHostHtmlPath();
            await _bridge.InitializeAsync(htmlPath).ConfigureAwait(true);
        }
        catch
        {
            // Lifecycle already Error + diagnostic on the bridge / ViewModel.
        }
    }

    private async void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_bridge is null)
        {
            return;
        }

        await _bridge.DisposeAsync().ConfigureAwait(true);
        _bridge = null;
        _initialized = false;
    }
}
