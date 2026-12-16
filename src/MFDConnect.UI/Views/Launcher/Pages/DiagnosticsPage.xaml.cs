using Microsoft.UI.Xaml.Controls;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class DiagnosticsPage : Page
{
    internal Expander Notices => Messages;
    internal Expander History => EventsSection;
    internal Expander Detail => Group0;
    internal Expander Services => Group1;

    public DiagnosticsPage(DiagnosticsPageViewModel viewModel, LauncherPreferences preferences, HardwarePageViewModel hardware)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        LauncherEvents.ItemsSource = LauncherFeedback.Events;
        void Report()
        {
            DeviceIssues.Text = string.Join(Environment.NewLine, hardware.ObservedDevices
                .Where(d => !string.IsNullOrWhiteSpace(d.ReadError)).Select(d => d.Name + " · " + d.ReadError)
                .Append(preferences.Warning));
        }
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(hardware.ObservedDevices)) DispatcherQueue.TryEnqueue(Report);
        }
        Unloaded += (_, _) => hardware.PropertyChanged -= Changed;
        void LayoutSections() => Equipment.Pair(Overview, Messages, !preferences.Kneeboard && ActualWidth >= 880);
        SizeChanged += (_, _) => LayoutSections();
        (bool Tablet, bool Classic)? previous = null;
        Loaded += (_, _) =>
        {
            hardware.PropertyChanged += Changed;
            Report();
            LayoutSections();
            if (previous == (preferences.Kneeboard, preferences.Classic)) return;
            previous = (preferences.Kneeboard, preferences.Classic);
            Equipment.FinishPage(this, preferences.Kneeboard, preferences.Classic);
            Messages.IsExpanded = true;
            EventsSection.IsExpanded = preferences.Kneeboard;
            Messages.Header = preferences.Kneeboard || preferences.Classic ? "Device notes" : "MSG   /   DEVICE LOG";
            Group0.IsExpanded = !preferences.Kneeboard;
            Group1.IsExpanded = false;
        };
    }

    public DiagnosticsPageViewModel ViewModel { get; }
}
