using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Updates;
using MFDConnect.UI.ViewModels.Launcher;
using Request = MFDConnect.UI.Views.Launcher.SessionInterlock.Action;

namespace MFDConnect.UI.Views.Launcher;

public sealed partial class LauncherView : UserControl
{
    private readonly SessionInterlock _switch = new();
    private readonly List<Button> _keys = [];
    private bool _attached, _compact, _raised, _on;
    private string? _error;
    private readonly bool? _preview;
    private readonly bool _previewClassic;
    private Pages.HomePage? _home;
    private readonly ISoftwareUpdateService? _updates;
    private readonly BitUpdateLamp _classicLamp = new();
    private readonly BitUpdateLamp _mfdLamp = new();
    private readonly BitUpdateLamp _kneeboardLamp = new();
    private UpdatePanelView? _panel;
    private bool Tablet => _preview ?? Preferences.Kneeboard;
    private bool Classic => _preview.HasValue ? _previewClassic : Preferences.Classic;
    private ControlTemplate KeyTemplate => (ControlTemplate)Resources["Bare"];

    // Settings hosts three read-only instances. Neither attaches navigation nor issues commands.
    internal LauncherView(LauncherView owner, bool tablet, Pages.HomePage home, bool classic = false)
    {
        ViewModel = owner.ViewModel;
        Preferences = owner.Preferences;
        _updates = owner._updates;
        _preview = tablet;
        _previewClassic = classic;
        Width = 1280;
        Height = 820;
        IsHitTestVisible = false;
        InitializeComponent();
        WorkspaceFrame.Content = new Pages.HomePage(home, tablet, classic);
        LiveLabel.Visibility = Visibility.Collapsed;
        PreviewLabel.Visibility = Visibility.Visible;
        Power.IsTabStop = Guard.IsTabStop = ClassicStart.IsTabStop = ClassicStop.IsTabStop = false;
        MountLamps();
        Present();
        Sim.Fill = owner.Sim.Fill;
        Hid.Fill = owner.Hid.Fill;
        SyncUpdateUi();
    }
    public LauncherViewModel ViewModel { get; }
    public LauncherPreferences Preferences { get; }

    public LauncherView(LauncherViewModel viewModel, ILauncherNavigationService navigation, LauncherPreferences preferences, ISoftwareUpdateService? updates = null)
    {
        ViewModel = viewModel;
        Preferences = preferences;
        _updates = updates;
        InitializeComponent();
        MountLamps();

        Loaded += (_, _) =>
        {
            if (!_attached) { navigation.AttachWorkspace(WorkspaceFrame); _attached = true; }
            ViewModel.PropertyChanged += Changed;
            Preferences.PropertyChanged += Changed;
            if (_updates != null) _updates.Changed += UpdateChanged;
            Present();
            SyncUpdateUi();
            Dispatch(_switch.Synchronize(ViewModel.CanStop));
            if (_updates != null) _ = _updates.StartAsync();
        };
        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= Changed;
            Preferences.PropertyChanged -= Changed;
            if (_updates != null) _updates.Changed -= UpdateChanged;
        };
        SizeChanged += (_, _) =>
        {
            if (IsLoaded && _compact != (ActualWidth < (Classic ? 760 : 1200))) Present();
        };
    }

    private static SolidColorBrush Ink(uint rgb) => Equipment.Ink(rgb);

    private void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(LauncherPreferences.Kneeboard): Present(); break;
            case nameof(ViewModel.SelectedPage): Highlight(); break;
            case nameof(ViewModel.CanStop):
                Dispatch(_switch.Synchronize(ViewModel.CanStop));
                return;
            case nameof(ViewModel.SessionMessage):
                if (ViewModel.PowerState == SessionState.Faulted) LauncherFeedback.Record(ViewModel.SessionMessage, "");
                break;
            case nameof(LauncherPreferences.Warning): LauncherFeedback.Record(Preferences.Warning, ""); break;
        }
        Refresh();
    }

    private void Present()
    {
        bool tablet = Tablet;
        bool classic = Classic;
        _compact = _preview == null && ActualWidth < (Classic ? 760 : 1200);
        Case.Visibility = classic ? Visibility.Collapsed : Visibility.Visible;
        if (!classic) Equipment.Mount(Case, tablet);
        ShellBackground.Background = Ink(classic ? 0x171B22u : 0x080B0Cu);
        ClassicHeader.Visibility = ClassicFooter.Visibility = classic ? Visibility.Visible : Visibility.Collapsed;
        Footer.Visibility = SwitchPlate.Visibility = classic ? Visibility.Collapsed : Visibility.Visible;
        Lip.Background = Ink(classic ? 0x171B22u : 0x0A0D0Eu);
        Lip.BorderThickness = classic ? new Thickness(0) : new Thickness(4,6,4,2);
        Lip.Padding = classic ? new Thickness(0) : new Thickness(5);
        Lip.CornerRadius = new(classic ? 0 : 12);
        Glass.CornerRadius = new(classic ? 0 : 5);
        Glass.BorderThickness = classic ? new Thickness(0) : new Thickness(1);
        IndexRail.Background = Ink(classic ? 0x1B2028u : 0x15232Au);
        IndexCaption.Text = classic ? "Workspace" : "INDEX";
        IndexCaption.FontFamily = new FontFamily(classic ? "Segoe UI Variable" : "Consolas");
        IndexCaption.CharacterSpacing = classic ? 0 : 160;
        PageLabel.CharacterSpacing = classic ? 0 : 95;
        SocketArt.Source = Equipment.Part("socket.png");
        ToggleArt.Source = Equipment.Part("toggle.png");
        GuardArt.Source = Equipment.Part("guard.png");
        Deck.Margin = classic ? new Thickness(0) : tablet ? new Thickness(113,64,113,48) : new Thickness(17,24,17,20);
        Glass.Background = Ink(classic ? 0x171B22u : tablet ? 0x101B21u : 0x050F0Bu);
        Ribbon.Background = Ink(classic ? 0x20252Du : tablet ? 0x18272Fu : 0x0C1C16u);
        Edition.Text = tablet ? "FLIGHT   /   EFB" : "DISPLAY   /   CONTROL";
        PageIndex.Foreground = Edition.Foreground = Ink(classic ? 0x85B2FFu : tablet ? 0xF5C571u : 0x84E7ADu);
        PageLabel.FontFamily = new FontFamily(tablet || classic ? "Segoe UI Variable" : "Consolas");
        Keys.Visibility = tablet || classic ? Visibility.Collapsed : Visibility.Visible;
        IndexRail.Visibility = tablet || classic ? Visibility.Visible : Visibility.Collapsed;
        IndexRail.Width = _compact ? 64 : classic ? 202 : 178;
        LeftBank.Width = RightBank.Width = tablet || classic ? 0 : _compact ? 58 : 78;
        Footer.Height = tablet && !_compact ? 46 : 98;
        bool side = tablet && !_compact && !classic;
        SidePod.Visibility = side ? Visibility.Visible : Visibility.Collapsed;
        RightBank.Width = side ? 132 : RightBank.Width;
        Grid.SetRow(SwitchPlate, side ? 1 : 2);
        Grid.SetColumn(SwitchPlate, side ? 2 : 1);
        Brand.Visibility = _compact ? Visibility.Collapsed : Visibility.Visible;
        Brand.Margin = tablet ? new Thickness(36, 0, 0, 0) : new Thickness(8, 0, 8, 0);
        Sensors.Spacing = _compact ? 5 : 16;
        ClassicLampHost.Visibility = classic ? Visibility.Visible : Visibility.Collapsed;
        KneeboardLampHost.Visibility = tablet && !classic ? Visibility.Visible : Visibility.Collapsed;
        MfdLampHost.Visibility = !classic && !tablet ? Visibility.Visible : Visibility.Collapsed;
        SyncUpdateUi();
        Keys.Children.Clear();
        Tabs.Children.Clear();
        Keys.ColumnDefinitions.Clear();
        Tabs.RowDefinitions.Clear();
        _keys.Clear();
        string[] labels = ["HOME","DISP","HARD","BIND","SET","DIAG","ABOUT"];
        for (int i = 0; i < ViewModel.NavItems.Count; i++)
        {
            var item = ViewModel.NavItems[i];
            var key = Equipment.Key(classic ? (i == 0 ? "Overview" : item.Label) : tablet ? (i == 0 ? "Briefing" : item.Label) : labels[i],
                KeyTemplate, item, tablet || classic, _compact, i, classic);
            if (_preview == null) key.Click += (_, _) => ViewModel.SelectedNavItem = item;
            else key.IsTabStop = false;
            _keys.Add(key);
            if (tablet || classic)
            {
                Tabs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(key, i);
                Tabs.Children.Add(key);
            }
            else
            {
                Keys.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(key, i);
                Keys.Children.Add(key);
            }
        }
        Highlight();
        Refresh();
    }

    private void Highlight()
    {
        var selected = _preview == null ? ViewModel.SelectedPage : MFDConnect.Shared.Models.LauncherPageKey.Home;
        foreach (var key in _keys)
        {
            if (key.Tag is not LauncherNavItem item) continue;
            bool active = item.Key == selected;
            Equipment.Select(key, active, Tablet || Classic, Classic);
            if (!active) continue;
            Reflection.Visibility = Classic || item.Key == MFDConnect.Shared.Models.LauncherPageKey.MfdLayout ? Visibility.Collapsed : Visibility.Visible;
            PageIndex.Text = $"{_keys.IndexOf(key) + 1:00}  /  07";
            PageLabel.Text = Classic ? (_keys.IndexOf(key)==0 ? "Overview" : item.Label) : Tablet ? (_keys.IndexOf(key)==0 ? "Flight preparation" : item.Label) : item.Label.ToUpperInvariant();
        }
        if (Tablet || Classic)
        {
            bool workspace = !Classic && (WorkspaceFrame.Content is Pages.MfdLayoutPage or Pages.DisplaysPage);
            IndexRail.Width = _compact || workspace ? 64 : Classic ? 202 : 178;
            foreach (var key in _keys)
            {
                var face = (Grid)key.Content;
                foreach (var label in face.Children.OfType<TextBlock>())
                    label.Visibility = _compact || workspace ? Visibility.Collapsed : Visibility.Visible;
                ((FontIcon)face.Children[0]).Margin = _compact || workspace ? new(0) : new(12,0,0,0);
                ((FontIcon)face.Children[0]).HorizontalAlignment = _compact || workspace ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            }
        }
        if (_preview == null && WorkspaceFrame.Content is Pages.HomePage home) _home = home;
        if (WorkspaceFrame.Content is Pages.LauncherSettingsPage settings && _home != null)
            settings.ShowPreviews(this, _home);
        ContextKeys();
    }

    private void ContextKeys()
    {
        foreach (var bank in new[] { LeftBank, RightBank })
        {
            bank.Children.Clear();
            bank.RowDefinitions.Clear();
        }
        if (Tablet || Classic) return;
        void Add(Grid bank, string label, Action action)
        {
            var button = Equipment.Key(label, KeyTemplate);
            button.Margin = new(3,0,3,0);
            if (_preview == null) button.Click += (_, _) => action();
            else button.IsTabStop = false;
            Grid.SetRow(button, bank.RowDefinitions.Count);
            bank.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            bank.Children.Add(button);
        }
        void Go(int index) => ViewModel.SelectedNavItem = ViewModel.NavItems[index];
        void Jump(FrameworkElement element)
        {
            if (element is Expander section) section.IsExpanded = true;
            element.DispatcherQueue.TryEnqueue(() => element.StartBringIntoView(
                new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = true }));
        }
        void Run(System.Windows.Input.ICommand command)
        {
            if (command.CanExecute(null)) command.Execute(null);
        }
        switch (WorkspaceFrame.Content)
        {
            case Pages.DisplaysPage d:
                Add(LeftBank,"SCAN",()=>Run(d.ViewModel.RefreshDisplaysCommand));
                Add(LeftBank,"AUTO",()=>Run(d.ViewModel.AutoAssociateCommand));
                Add(RightBank,"FIT",d.Fit);
                Add(RightBank,"HOME",()=>Go(0));
                break;
            case Pages.HardwarePage h:
                Add(LeftBank,"SCAN",()=>Run(h.ViewModel.RefreshDevicesCommand));
                Add(LeftBank,"PAIR",()=>Jump(h.Associations));
                Add(RightBank,"HID",()=>Jump(h.Devices));
                Add(RightBank,"AUX",()=>Jump(h.Peripherals));
                break;
            case Pages.LauncherSettingsPage p:
                Add(LeftBank,"SKIN",()=>Jump(p.AppearanceHeading));
                Add(LeftBank,"MAP",()=>Jump(p.MapSection));
                Add(RightBank,"EFB",()=>Jump(p.BridgeSection));
                Add(RightBank,"HOME",()=>Go(0));
                break;
            case Pages.DiagnosticsPage log:
                Add(LeftBank,"MSG",()=>Jump(log.Notices));
                Add(LeftBank,"EVT",()=>Jump(log.History));
                Add(RightBank,"DATA",()=>Jump(log.Detail));
                Add(RightBank,"SVC",()=>Jump(log.Services));
                break;
            case Pages.HomePage brief:
                Add(LeftBank,"HID",()=>Go(2));
                Add(LeftBank,"DISP",()=>Go(1));
                Add(RightBank,"I/O",()=>Jump(brief.Routing));
                Add(RightBank,"DIAG",()=>Go(5));
                break;
            default:
                Add(LeftBank,"HOME",()=>Go(0));
                Add(LeftBank,"DISP",()=>Go(1));
                Add(RightBank,"SET",()=>Go(4));
                Add(RightBank,"DIAG",()=>Go(5));
                break;
        }
    }

    private static void Animate(DependencyObject target, string property, double value, int ms)
    {
        var story = new Storyboard();
        var motion = new DoubleAnimation { To = value, Duration = new Duration(TimeSpan.FromMilliseconds(ms)),
            EnableDependentAnimation = true, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        Storyboard.SetTarget(motion, target);
        Storyboard.SetTargetProperty(motion, property);
        story.Children.Add(motion);
        story.Begin();
    }

    private void ClassicStart_Click(object sender, RoutedEventArgs args)
    {
        if (_preview == null) Dispatch(_switch.StartDirect(ViewModel.CanStart, ViewModel.CanStop));
    }

    private void ClassicStop_Click(object sender, RoutedEventArgs args)
    {
        if (_preview == null) Dispatch(_switch.StopDirect(ViewModel.CanStop));
    }

    private void Guard_Click(object sender, RoutedEventArgs args)
    {
        if (_preview == null) Dispatch(_switch.Cover(ViewModel.CanStop));
    }

    private void Power_Click(object sender, RoutedEventArgs args)
    {
        if (_preview != null || !_switch.Open) return;
        _error = ViewModel.CanStart || ViewModel.CanStop || _switch.Starting ? null : "Check hardware and display associations";
        Dispatch(_switch.Toggle(ViewModel.CanStart, ViewModel.CanStop));
    }

    private async void Dispatch(Request request)
    {
        Refresh();
        while (request != Request.None)
        {
            var command = request == Request.Stop ? ViewModel.StopCommand : ViewModel.StartCommand;
            _error = null;
            try
            {
                if (command.CanExecute(null)) await command.ExecuteAsync(null);
            }
            catch (Exception ex)
            {
                _error = LauncherFeedback.Record(ex.ToString(), "Session command failed · See Diagnostics");
            }
            bool retry = request == Request.Stop && ViewModel.CanStop;
            request = _switch.Finished(request, ViewModel.CanStop);
            if (retry) _error = "Session still active · Retry stop";
            Refresh();
        }
    }

    private bool _painted;
    private SimulatorConnectionState _paintedSim;
    private (int, int, int, int, string?, string?) _hardware;

    private void Refresh()
    {
        var state = ViewModel.PowerState;
        ClassicStart.IsEnabled = _preview == null && ViewModel.CanStart && !_switch.Starting && !_switch.Stopping && !_switch.StopRequested;
        ClassicStop.IsEnabled = _preview == null && (ViewModel.CanStop || _switch.Starting) && !_switch.Stopping && !_switch.StopRequested;
        if (_raised != _switch.Open)
        {
            _raised = _switch.Open;
            Animate(Hinge, "RotationX", _raised ? -124 : 0, 245);
            Guard.Margin = _raised ? new Thickness(0) : new Thickness(0,29,0,0);
            Guard.Height = _raised ? 35 : 60;
            GuardLabel.Visibility = _raised ? Visibility.Collapsed : Visibility.Visible;
        }
        bool on = _switch.IsOn(state is SessionState.Running or SessionState.Starting || ViewModel.CanStop);
        if (_on != on)
        {
            _on = on;
            Demand.Text = on ? "ON" : "OFF";
            Demand.Foreground = Ink(on ? 0x96FABCu : 0xE2E4DEu);
            Animate(Lever, "ScaleY", on ? -1 : 1, 115);
            OnMark.Foreground = Ink(on ? 0x91F4B6u : 0x909590u);
            OffMark.Foreground = Ink(on ? 0x909590u : 0xECEADEu);
        }
        Power.IsHitTestVisible = Power.IsTabStop = _switch.Open;
        Notice.Text = _switch.StopRequested ? "Stopping session…" : _error ??
            (state == SessionState.Faulted ? "Session fault · See Diagnostics" :
             state == SessionState.Starting ? "Starting session…" : "");
        Notice.Visibility = Notice.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Warning.Visibility = Preferences.Warning.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_painted && _paintedSim == ViewModel.SimulatorState &&
            _hardware == (ViewModel.FaultedInstanceCount, ViewModel.DetectedMfds, ViewModel.ReadyInstanceCount,
                ViewModel.RuntimeInstanceCount, ViewModel.HardwareStatusLabel, ViewModel.ConnectionStatusLabel)) return;
        _painted = true;
        _paintedSim = ViewModel.SimulatorState;
        _hardware = (ViewModel.FaultedInstanceCount, ViewModel.DetectedMfds, ViewModel.ReadyInstanceCount,
            ViewModel.RuntimeInstanceCount, ViewModel.HardwareStatusLabel, ViewModel.ConnectionStatusLabel);
        Sim.Fill = Ink(ViewModel.SimulatorState switch {
            SimulatorConnectionState.Connected => 0x66eea2u,
            SimulatorConnectionState.Faulted => 0xff6055u,
            SimulatorConnectionState.WaitingForSimulator or SimulatorConnectionState.Connecting or
            SimulatorConnectionState.Starting or SimulatorConnectionState.Degraded or SimulatorConnectionState.Reconnecting => 0xffbc53u,
            _ => 0x687379u });
        Hid.Fill = Ink(ViewModel.FaultedInstanceCount > 0 ? 0xff6055u : ViewModel.DetectedMfds == 0 ? 0x687379u :
            ViewModel.ReadyInstanceCount < ViewModel.RuntimeInstanceCount ? 0xffbc53u : 0x66eea2u);
        ToolTipService.SetToolTip(Sim, ViewModel.ConnectionStatusLabel);
        ToolTipService.SetToolTip(Hid, ViewModel.HardwareStatusLabel);
    }

    private void MountLamps()
    {
        ClassicLampHost.Content = _classicLamp;
        MfdLampHost.Content = _mfdLamp;
        KneeboardLampHost.Content = _kneeboardLamp;
        _classicLamp.Activated += (_, _) => OpenUpdatePanel();
        _mfdLamp.Activated += (_, _) => OpenUpdatePanel();
        _kneeboardLamp.Activated += (_, _) => OpenUpdatePanel();
    }

    private void UpdateChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(SyncUpdateUi);

    private void OpenUpdatePanel()
    {
        if (_preview != null || _updates == null) return;
        _updates.OpenPanel();
    }

    private void SyncUpdateUi()
    {
        var state = _updates?.Snapshot.Lamp ?? UpdateLampState.Unknown;
        _classicLamp.Apply(state);
        _mfdLamp.Apply(state);
        _kneeboardLamp.Apply(state);
        if (_updates == null || _preview != null) return;
        bool open = _updates.Snapshot.PanelOpen;
        UpdateOverlay.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) return;
        if (_panel == null)
        {
            _panel = new UpdatePanelView(_updates);
            UpdatePanelHost.Content = _panel;
        }
        _panel.Refresh();
    }
}
