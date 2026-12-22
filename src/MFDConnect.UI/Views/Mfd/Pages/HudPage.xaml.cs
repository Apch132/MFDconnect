using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MFDConnect.UI.Controls.Hud;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class HudPage : Page
{
    private bool _rendering;
    private long _lastTicks = Environment.TickCount64;

    public HudPage(HudPageViewModel viewModel, ICivilAirportSource? airports = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Instruments.AirportSource = airports;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public HudPageViewModel ViewModel { get; }

    internal void SetFlirSlot(BuilderRuntimeOsbView? slot) => Instruments.SetFlirSlot(slot);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_rendering)
        {
            return;
        }

        ViewModel.BeginLiveDisplay();
        CompositionTarget.Rendering += OnRendering;
        _rendering = true;
        _lastTicks = Environment.TickCount64;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_rendering)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRendering;
        Instruments.StopFlir();
        ViewModel.EndLiveDisplay();
        _rendering = false;
    }

    private void OnRendering(object? sender, object e)
    {
        var now = Environment.TickCount64;
        var dt = Math.Clamp((now - _lastTicks) / 1000.0, 0, 0.05);
        _lastTicks = now;
        ViewModel.AdvanceDisplay(dt);
        Instruments.UpdateFlir(ViewModel);
    }
}
