using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.UI.ViewModels.Launcher;
using G = MFDConnect.Shared.Models.LayoutBuilder.MfdLauncherPhotoGeometry;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class DisplaysPage : Page
{
    private readonly LauncherPreferences _preferences;
    private readonly HardwarePageViewModel _hardware;
    private readonly ILauncherConfigurationService _config;
    private readonly Dictionary<MfdInstanceId, (Canvas Face, StackPanel Panel)> _faces = new();
    private readonly BitmapImage _photo;
    private const double FaceWidth = 360.5, FaceHeight = FaceWidth * G.Height / G.Width, PitchX = 372, PitchY = 415;
    private int _front;
    private bool _queued;
    public DisplaysPageViewModel ViewModel { get; }

    public DisplaysPage(DisplaysPageViewModel viewModel, LauncherPreferences preferences,
        HardwarePageViewModel hardware, ILauncherConfigurationService config)
    {
        ViewModel = viewModel;
        _preferences = preferences;
        _hardware = hardware;
        _config = config;
        InitializeComponent();
        using var stream = typeof(DisplaysPage).Assembly.GetManifestResourceStream("MFDConnect.Ddi.png")
            ?? throw new InvalidOperationException("Missing DDI reference");
        using var input = stream.AsRandomAccessStream();
        _photo = new BitmapImage();
        _photo.SetSource(input);
        Loaded += (_, _) =>
        {
            Equipment.FinishPage(this, preferences.Kneeboard, preferences.Classic);
            BoardTitle.Text = preferences.Classic ? "Displays" : preferences.Kneeboard ? "Display arrangement" : "DISPLAYS    /    OUTPUT ROUTING";
            BoardTitle.FontSize = preferences.Kneeboard || preferences.Classic ? 22 : 16;
            BoardCommands.Spacing = preferences.Kneeboard ? 12 : 6;
            Surface.Background = Equipment.Ink(preferences.Classic ? 0x20252Du : preferences.Kneeboard ? 0x18272Eu : 0x091710u);
            ViewModel.PropertyChanged += Changed;
            _hardware.PropertyChanged += Changed;
            RenderSlots();
            DispatcherQueue.TryEnqueue(() => { if (IsLoaded) Fit(); });
        };
        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= Changed;
            _hardware.PropertyChanged -= Changed;
        };
    }

    private void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (_queued || args.PropertyName is not ("ConfiguredAssociations" or "PhysicalMfds" or "ObservedDisplays" or "Instances")) return;
        _queued = DispatcherQueue.TryEnqueue(() => { _queued = false; if (IsLoaded) RenderSlots(); });
    }

    private void CreateFace(MfdInstanceId id, LauncherPreferences.Position position)
    {
        var face = new Canvas { Width = FaceWidth, Height = FaceHeight };
        Board.Children.Add(face);

        var photo = new Image { Source = _photo, Width = FaceWidth, Height = FaceHeight,
            Stretch = Stretch.Fill, IsHitTestVisible = false };
        var handle = new Thumb { Width = 176, Height = 50, Opacity = 0.01 };
        Canvas.SetLeft(handle, 90);
        face.Children.Add(handle);
        handle.DragStarted += (_, _) => Canvas.SetZIndex(face, ++_front);
        handle.DragDelta += (_, e) => Move(face, Canvas.GetLeft(face) + e.HorizontalChange, Canvas.GetTop(face) + e.VerticalChange);
        handle.DragCompleted += (_, _) => SavePositions();
        var panel = new StackPanel { Spacing = 4, Padding = new Thickness(10) };
        var screen = new ScrollViewer { Width = G.Screen.Width * face.Width / G.Width,
            Height = G.Screen.Height * face.Height / G.Height, Content = panel, CornerRadius = new(4),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255,8,21,21)) };
        Canvas.SetLeft(screen, G.Screen.Left * face.Width / G.Width);
        Canvas.SetTop(screen, G.Screen.Top * face.Height / G.Height);
        face.Children.Add(screen);
        face.Children.Add(photo);
        _faces[id] = (face, panel);
        Move(face, position.X, position.Y);
    }

    private void Move(FrameworkElement face, double x, double y)
    {
        Canvas.SetLeft(face, Math.Clamp(x, 0, Math.Max(0, Board.Width - face.Width)));
        Canvas.SetTop(face, Math.Clamp(y, 0, Math.Max(0, Board.Height - face.Height)));
    }

    private void Fit_Click(object sender, RoutedEventArgs args) => Fit();

    internal void Fit()
    {
        if (_faces.Count == 0) return;
        double bottom = _faces.Values.Max(f => Canvas.GetTop(f.Face) + f.Face.Height);
        double width = Surface.ActualWidth - 16;
        double height = Surface.ActualHeight - 16;
        if (width <= 0 || height <= 0) return;
        var zoom = (float)Math.Clamp(Math.Min(width / Board.Width, height / bottom), 0.35, 1);
        Surface.ChangeView(0, 0, zoom, true);
    }

    private void Reset_Click(object sender, RoutedEventArgs args)
    {
        int i = 0;
        foreach (var instance in _config.Current.Instances.Where(x => x.IsEnabled).OrderBy(x => x.DisplayOrder))
            if (_faces.TryGetValue(instance.Id, out var entry))
            {
                Move(entry.Face, i % 3 * PitchX, i / 3 * PitchY);
                i++;
            }
        SavePositions();
        Fit();
    }

    private static Button ActionKey(string label, Action action)
    {
        var key = new Button { Content = label, Padding = new Thickness(7,4,7,4), FontSize = 12 };
        key.Click += (_, _) => action();
        return key;
    }

    private void SavePositions()
    {
        if (_faces.Count == 0) return;
        _preferences.ArrangeById(_faces.ToDictionary(kv => kv.Key.Value, kv =>
            new LauncherPreferences.Position(Canvas.GetLeft(kv.Value.Face), Canvas.GetTop(kv.Value.Face))));
    }

    private void Add_Click(object sender, RoutedEventArgs args)
    {
        void Create()
        {
            int number = 1;
            while (_config.Current.Instances.Any(i => string.Equals(i.DisplayName, $"MFD {number}", StringComparison.OrdinalIgnoreCase))) number++;
            _config.AddInstance($"MFD {number}");
            _config.Save();
            RenderSlots();
        }
        var inactive = _config.Current.Instances.Where(x => !x.IsEnabled).OrderBy(x => x.DisplayOrder).ToArray();
        if (inactive.Length == 0) { Create(); return; }
        var menu = new MenuFlyout();
        var add = new MenuFlyoutItem { Text = "Add new MFD" };
        add.Click += (_, _) => Create();
        menu.Items.Add(add);
        foreach (var instance in inactive)
        {
            var restore = new MenuFlyoutItem { Text = "Restore " + instance.DisplayName };
            restore.Click += (_, _) =>
            {
                if (_config.SetInstanceEnabled(instance.Id, true))
                {
                    _config.Save();
                    RenderSlots();
                }
            };
            menu.Items.Add(restore);
        }
        menu.ShowAt((FrameworkElement)sender);
    }

    private LauncherPreferences.Position NextPosition()
    {
        for (int i = 0; ; i++)
        {
            double x = i % 3 * PitchX, y = i / 3 * PitchY;
            if (!_faces.Values.Any(e => x < Canvas.GetLeft(e.Face) + FaceWidth &&
                x + FaceWidth > Canvas.GetLeft(e.Face) && y < Canvas.GetTop(e.Face) + FaceHeight &&
                y + FaceHeight > Canvas.GetTop(e.Face))) return new(x, y);
        }
    }

    private void RenderSlots()
    {
        ViewModel.EnsureDetectedInstances();
        var instances = _config.Current.Instances.Where(x => x.IsEnabled).OrderBy(x => x.DisplayOrder).ToArray();
        bool membershipChanged = false;
        foreach (var id in _faces.Keys.Where(id => instances.All(i => i.Id != id)).ToArray())
        {
            Board.Children.Remove(_faces[id].Face);
            _faces.Remove(id);
            membershipChanged = true;
        }

        for (int i = 0; i < instances.Length; i++)
        {
            var instance = instances[i];
            if (!_faces.ContainsKey(instance.Id))
            {
                var position = _preferences.PositionFor(instance.Id.Value, i) ?? NextPosition();
                Board.Width = Math.Max(Board.Width, position.X + FaceWidth + 12);
                Board.Height = Math.Max(Board.Height, position.Y + FaceHeight + 12);
                CreateFace(instance.Id, position);
                membershipChanged = true;
            }
            Render(i, instance, _faces[instance.Id].Panel);
            Equipment.Treat(_faces[instance.Id].Panel, _preferences.Kneeboard, _preferences.Classic);
        }
        // Keep a useful free arrangement area; expand for additional rows / saved positions.
        Board.Width = Math.Max(1112, _faces.Values.Select(e => Canvas.GetLeft(e.Face) + FaceWidth + 12).DefaultIfEmpty(0).Max());
        Board.Height = Math.Max(860, Math.Max(Math.Ceiling(instances.Length / 3.0) * PitchY,
            _faces.Values.Select(e => Canvas.GetTop(e.Face) + FaceHeight + 12).DefaultIfEmpty(0).Max()));
        SavePositions();
        if (membershipChanged) DispatcherQueue.TryEnqueue(() => { if (IsLoaded) Fit(); });
    }

    private void Render(int i, MfdInstanceConfiguration instance, StackPanel panel)
    {
        panel.Background = new SolidColorBrush(_preferences.Kneeboard ?
            Windows.UI.Color.FromArgb(255,24,39,55) : Windows.UI.Color.FromArgb(255,8,21,21));
        var items = panel.Children;
        items.Clear();
        void Line(string text) => items.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 });
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock { Text = $"{i+1:00}  /  {instance.DisplayName}", VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
        var removeMfd = ActionKey("×", () =>
        {
            if (_config.SetInstanceEnabled(instance.Id, false))
            {
                _config.Save();
                RenderSlots();
            }
        });
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(removeMfd, "Remove MFD " + instance.DisplayName);
        ToolTipService.SetToolTip(removeMfd, "Remove MFD (restore with + MFD; settings kept)");
        Grid.SetColumn(removeMfd, 1);
        header.Children.Add(removeMfd);
        items.Add(header);
        var cfg = _config.Current;
        var device = cfg.HardwareTargets.FirstOrDefault(t => t.Id == instance.HardwareTargetId);
        Line(device == null ? "HID   /   Unpaired" :
            _hardware.PhysicalMfds.Any(d => d.IsPresent && d.Id == device.ExternalId) ? "HID   /   Detected" : "HID   /   Not detected");
        var target = cfg.DisplayTargets.FirstOrDefault(t => t.Id == instance.DisplayTargetId);
        var live = ViewModel.ObservedDisplays.Where(d => d.IsAvailable).OrderByDescending(d => d.IsPrimaryD1Candidate).ToArray();
        var current = live.FirstOrDefault(d => d.Id == target?.ExternalId);
        Line(target == null ? "Screen   /   Unpaired" : current == null ? target.DisplayName + " · Offline" :
            $"{current.WindowsDisplayLabel}   ·   {current.BoundsWidth} × {current.BoundsHeight}");
        var screens = new ComboBox { PlaceholderText = "Choose Windows display", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = live.Select(d => $"{d.WindowsDisplayLabel}{(d.IsPrimaryD1Candidate ? " D1?" : "")} · {d.BoundsWidth} × {d.BoundsHeight}").ToList(),
            SelectedIndex = Array.FindIndex(live, d => d == current) };
        items.Add(screens);
        var modes = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ViewModel.DisplayModeChoices,
            SelectedItem = instance.DisplayMode.ToString() };
        items.Add(modes);
        bool Select()
        {
            var active = ViewModel.Instances.FirstOrDefault(m => m.Id == instance.Id);
            if (active == null || active.DisplayTargetId != instance.DisplayTargetId) return false;
            ViewModel.SelectedInstance = active;
            return true;
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var link = ActionKey("Associate", () =>
        {
            if (!Select() || screens.SelectedIndex < 0) return;
            var display = live[screens.SelectedIndex];
            if (ViewModel.ObservedDisplays.Any(d => d.IsAvailable && d.Id == display.Id))
                ViewModel.AssociateManualCommand.Execute(display);
        });
        link.IsEnabled = screens.SelectedIndex >= 0;
        screens.SelectionChanged += (_, _) => link.IsEnabled = screens.SelectedIndex >= 0;
        actions.Children.Add(link);
        actions.Children.Add(ActionKey("Apply mode", () =>
        {
            if (!Select() || modes.SelectedItem is not string mode) return;
            ViewModel.SelectedDisplayMode = mode;
            ViewModel.ApplyDisplayModeCommand.Execute(null);
        }));
        items.Add(actions);
        var row = ViewModel.ConfiguredAssociations.FirstOrDefault(r => r.InstanceId == instance.Id);
        if (row != null)
        {
            var remove = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            remove.Children.Add(ActionKey("Dissociate", () => { if (Select()) ViewModel.DisassociateCommand.Execute(row); }));
            remove.Children.Add(DeleteKey(row));
            items.Add(remove);
        }
        if (i == 0)
            foreach (var orphan in ViewModel.ConfiguredAssociations.Where(r => r.InstanceId == null))
            {
                Line("Saved · " + orphan.TargetName);
                items.Add(DeleteKey(orphan));
            }
    }

    private Button DeleteKey(ConfiguredDisplayAssociationRow row)
    {
        var button = new Button { Content = "Remove screen", FontSize = 12 };
        var confirm = new MenuFlyoutItem { Text = "Delete saved target · " + row.TargetName };
        confirm.Click += (_, _) =>
        {
            if (ViewModel.ConfiguredAssociations.Contains(row)) ViewModel.RemoveTargetCommand.Execute(row);
        };
        button.Flyout = new MenuFlyout { Items = { confirm } };
        return button;
    }
}
