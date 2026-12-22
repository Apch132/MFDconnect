using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Controls.Avionics.Systems;
using MFDConnect.UI.ViewModels.Mfd;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class EnginePage : Page
{
    private readonly IMfdContextualActionEngine? _actions;
    private readonly SystemsRenderLoop _loop;
    private EngineCanvas? _activeLayout;
    private (int Count, bool Systems)? _menu;
    private int _generation;
    private bool _visible;
    private readonly ICivilEndpoint? _civil;
    private bool _civilLayout;

    public EnginePage(EnginePageViewModel viewModel, IMfdNavigationService? navigation = null)
    {
        ViewModel = viewModel;
        _actions = navigation?.ContextualActions;
        _civil = navigation as ICivilEndpoint;
        InitializeComponent();
        _loop = new SystemsRenderLoop(this, OnFrame);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }
    public EnginePageViewModel ViewModel { get; }
    public bool IsRendererAttached => _loop.IsRunning;

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_visible) return;
        _visible = true;
        ViewModel.PresentationChanged += Refresh;
        ViewModel.BeginLiveDisplay();
        _actions?.Register(ViewModel);
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _visible = false;
        _loop.Stop("ENGINE off page");
        _activeLayout?.Reset();
        _actions?.Unregister(ViewModel);
        ViewModel.PresentationChanged -= Refresh;
        ViewModel.EndLiveDisplay();
    }

    private void Refresh()
    {
        var presentation = ViewModel.Monitor;
        var menu = (presentation?.Summary.Length ?? 0, ViewModel.Systems);
        if (_menu != menu)
        {
            _menu = menu;
            _actions?.RefreshActiveActions();
        }
        bool ready = presentation != null;
        UnavailableHost.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        LayoutHost.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        if (presentation == null)
        {
            _loop.Stop("No verified engine data");
            UnavailableDetail.Text = "TYPE / COUNT   N/A";
            _activeLayout?.Reset();
            return;
        }
        if (_generation != ViewModel.EngineGeneration)
        {
            _generation = ViewModel.EngineGeneration;
            _activeLayout?.Reset();
        }
        SelectLayout(presentation.Family);
        _activeLayout!.Apply(presentation, ViewModel.Systems);
        if (ViewModel.Systems) _loop.Stop("Static SYS");
        else if (_visible && !_loop.IsRunning) _loop.StartIfHostLoaded();
    }

    private void SelectLayout(PropulsionFamily family)
    {
        bool civil = _civil?.Civil == true;
        if (_activeLayout?.Family == family && _civilLayout == civil) return;
        _civilLayout = civil;
        // Aircraft change swaps the layout in place. Keep only the current family per D1.
        LayoutHost.Children.Clear();
        _activeLayout = new EngineCanvas(family, civil);
        LayoutHost.Children.Add(_activeLayout);
    }

    private void OnFrame(double dtSeconds)
    {
        if (_visible && !ViewModel.Systems && ViewModel.Monitor != null)
            _activeLayout?.Advance(dtSeconds);
    }
}

