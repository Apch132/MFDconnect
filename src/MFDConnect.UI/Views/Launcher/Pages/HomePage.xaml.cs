using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class HomePage : Page
{
    public HomePageViewModel ViewModel { get; }
    private int _revision;

    private sealed record Station(string Name, string Mode, string Input, string Output, bool Attached, bool Available);
    private readonly List<Station> _stations = [];

    internal FrameworkElement Routing => Manifest;

    internal HomePage(HomePage source, bool tablet, bool classic = false)
    {
        ViewModel = source.ViewModel;
        InitializeComponent();
        Bridge.Text = source.Bridge.Text;
        Available.Text = source.Available.Text;
        Detected.Text = source.Detected.Text;
        HardwareLevel.Value = source.HardwareLevel.Value;
        DisplayLevel.Value = source.DisplayLevel.Value;
        _stations.AddRange(source._stations);
        ShowStations(tablet, classic);
        ArrangeBrief(tablet, false, classic);
    }

    private void ShowStations(bool tablet, bool classic = false)
    {
        Manifest.Children.Clear();
        Manifest.Children.Add(Equipment.Inscription(classic ? "Display routing" : tablet ? "03    /    STATION CHECKLIST" : "MFD    /    I/O ROUTING"));
        int index = 0;
        foreach (var station in _stations)
        {
            var row = new Grid { Padding = new Thickness(6,10,6,10), ColumnSpacing = 10,
                BorderBrush = Equipment.Ink(classic ? 0x37414Eu : tablet ? 0x375261u : 0x244D3Bu), BorderThickness = new Thickness(0,0,0,1) };
            foreach (double width in new[] { 1.0, 1.1, 1.4 })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            void Field(int column, string title, string value, bool ok)
            {
                var cell = new StackPanel { Spacing = 6 };
                if (!tablet) cell.Children.Add(Equipment.Inscription(title));
                cell.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = tablet ? 13 : 15,
                    Foreground = Equipment.Ink(ok ? (classic ? 0xEEF2F8u : tablet ? 0xDBE9EEu : 0x88E5ADu) : 0xE2B46Fu) });
                Grid.SetColumn(cell, column);
                row.Children.Add(cell);
            }
            Field(0, $"STATION   {++index:00}", station.Name, true);
            Field(1, "INPUT   /   HID", station.Input, station.Attached);
            Field(2, "OUTPUT   /   " + station.Mode.ToUpperInvariant(), station.Output, station.Available);
            Manifest.Children.Add(row);
        }
        if (_stations.Count == 0) Manifest.Children.Add(new TextBlock { Text = "Configure an MFD in Displays." });
    }

    private void ArrangeBrief(bool tablet, bool narrow, bool classic = false)
    {
        Title.Text = classic ? "Overview" : tablet ? "01    /    FLIGHT BRIEF" : "MISSION STATUS";
        Device.Visibility = tablet && !classic && !narrow ? Visibility.Visible : Visibility.Collapsed;
        Device.Source = Equipment.Part("unit.png");
        Brief.Background = Equipment.Ink(classic ? 0x222832u : tablet ? 0x20323Bu : 0x0C2017u);
        Brief.BorderBrush = Equipment.Ink(classic ? 0x37414Eu : tablet ? 0x3E535Eu : 0x34593Eu);
        FlowLabel.Text = classic ? "Session preparation" : tablet ? "02    /    PREFLIGHT CHECK" : "STATION BUS    /    SIGNAL PATH";
        Manifest.Background = Equipment.Ink(classic ? 0x222832u : tablet ? 0x18272Eu : 0x081811u);
        Equipment.FinishPage(this, tablet, classic);
        Totals.Visibility = tablet || narrow ? Visibility.Collapsed : Visibility.Visible;
        var boxes = new[] { HardwareBox, ScreenBox, LinkBox, SessionBox };
        bool line = !classic && !tablet && !narrow && (ActualWidth == 0 || ActualWidth >= 900);
        Bus.Visibility = line ? Visibility.Visible : Visibility.Collapsed;
        Sheet.ColumnSpacing = line ? 20 : 10;
        for (int i = 0; i < boxes.Length; i++)
        {
            var box = boxes[i];
            int order = line ? new[] { 1, 3, 0, 2 }[i] : i;
            Grid.SetRow(box, line ? 0 : narrow ? i : order / 2);
            Grid.SetColumn(box, line ? order : narrow ? 0 : order % 2 * 2);
            Grid.SetColumnSpan(box, line ? 1 : narrow ? 4 : 2);
            box.Padding = new Thickness(12,10,12,10);
            box.Background = Equipment.Ink(classic ? 0x222832u : tablet ? 0x192B34u : 0x0B1912u);
            box.BorderThickness = classic ? new Thickness(1) : tablet ? new Thickness(3,0,0,0) : new Thickness(1);
            box.BorderBrush = Equipment.Ink(classic ? 0x37414Eu : tablet ? 0xCCAB73u : 0x497859u);
            box.CornerRadius = new(classic ? 8 : tablet ? 5 : 1);
            var group = (StackPanel)(box.Child is Button button ? button.Content : box.Child);
            Equipment.Treat(group, tablet, classic);
            var heading = (TextBlock)group.Children[0];
            string[] names = ["HARDWARE", "DISPLAYS", "MSFS", "SESSION"];
            heading.Text = classic ? new[] { "Hardware", "Displays", "Simulator", "Session" }[i] : $"{order + 1:00}   {names[i]}" + (tablet ? "   ›" : "");
        }
    }

    public HomePage(HomePageViewModel viewModel, LauncherPreferences preferences, HardwarePageViewModel hardware,
        DisplaysPageViewModel displays, ILauncherConfigurationService config, ILauncherNavigationService navigation, IEfbInstaller? installer = null)
    {
        ViewModel = viewModel;
        InitializeComponent();
        void Arrange() => ArrangeBrief(preferences.Kneeboard, ActualWidth < 610, preferences.Classic);
        // Preflight links reuse the existing navigation and the same cached workspace.
        void Link(Border box, LauncherPageKey page, string label)
        {
            var body = box.Child;
            box.Child = null;
            var target = new Button { Content = body, Background = Equipment.Ink(0x192B34),
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
                Padding = new(0), BorderThickness = new(0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(target, label);
            ToolTipService.SetToolTip(target, label);
            target.Click += (_, _) => navigation.Navigate(page);
            box.Child = target;
            void UpdateSurface()
            {
                target.Background = box.Background;
                target.Foreground = Foreground;
            }
            Loaded += (_, _) => UpdateSurface();
            SizeChanged += (_, _) => UpdateSurface();
        }
        Link(HardwareBox, LauncherPageKey.Hardware, "Inspect hardware");
        Link(ScreenBox, LauncherPageKey.Displays, "Check screens");
        Link(LinkBox, LauncherPageKey.Settings, "Check integration");
        Link(SessionBox, LauncherPageKey.Diagnostics, "Inspect session");
        void Update()
        {
            var cfg = config.Current;
            var active = cfg.Instances.Where(m => m.IsEnabled).ToArray();
            int live = 0, present = 0;
            _stations.Clear();
            bool tablet = preferences.Kneeboard;
            foreach (var m in active)
            {
                var screen = cfg.DisplayTargets.FirstOrDefault(t => t.Id == m.DisplayTargetId);
                var input = cfg.HardwareTargets.FirstOrDefault(t => t.Id == m.HardwareTargetId);
                var display = displays.ObservedDisplays.FirstOrDefault(d => d.IsAvailable && d.Id == screen?.ExternalId);
                bool attached = hardware.PhysicalMfds.Any(d => d.IsPresent && d.Id == input?.ExternalId);
                if (attached) present++;
                if (display != null) live++;
                _stations.Add(new Station(m.DisplayName, m.DisplayMode.ToString(),
                    attached ? "HID connected" : input == null ? "HID unpaired" : "HID offline",
                    display == null ? screen == null ? "Screen unpaired" : "Screen offline" :
                    $"{display.WindowsDisplayLabel} · {display.BoundsWidth} × {display.BoundsHeight}", attached, display != null));
            }
            ShowStations(tablet, preferences.Classic);
            void Level(ProgressBar bar, int count)
            {
                bar.Value = count / (double)Math.Max(1, active.Length);
                bar.Foreground = Equipment.Ink(active.Length > 0 && count == active.Length ? 0x79D4A8u : 0xD5A452u);
                bar.Background = Equipment.Ink(preferences.Classic ? 0x37414Eu : tablet ? 0x384E5Bu : 0x224131u);
            }
            Level(HardwareLevel, present);
            Level(DisplayLevel, live);
            Available.Text = $"{live} / {active.Length} paired screens available";
            Detected.Text = $"{present} / {active.Length} paired MFDs detected";
        }
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName is "ConfiguredAssociations" or "PhysicalMfds" or "ObservedDisplays")
                DispatcherQueue.TryEnqueue(() => { if (IsLoaded) Update(); });
        }
        SizeChanged += (_, _) => Arrange();
        Loaded += async (_, _) =>
        {
            hardware.PropertyChanged += Changed;
            displays.PropertyChanged += Changed;
            Arrange();
            Update();
            int revision = ++_revision;
            if (installer == null) { Bridge.Text = "Community · Installer unavailable"; return; }
            Bridge.Text = "Community · Checking…";
            try
            {
                var state = await Task.Run(() => installer.Execute(installer.Read(), EfbAction.Inspect));
                if (revision == _revision) Bridge.Text = "Community · " + LauncherFeedback.Community(state.State);
            }
            catch (Exception ex) { if (revision == _revision) Bridge.Text = LauncherFeedback.Record(ex.ToString(), "Community · Check installation in Settings"); }
        };
        Unloaded += (_, _) =>
        {
            _revision++;
            hardware.PropertyChanged -= Changed;
            displays.PropertyChanged -= Changed;
        };
    }
}
