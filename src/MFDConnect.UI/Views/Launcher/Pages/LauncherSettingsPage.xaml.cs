using MFDConnect.UI.Views.Launcher;
using MFDConnect.Shared.Contracts;
using MFDConnect.UI.Map;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class LauncherSettingsPage : Page
{
    private readonly LauncherPreferences _preferences;
    private void Mfd_Click(object sender, RoutedEventArgs args) => Select(false);
    private void Tablet_Click(object sender, RoutedEventArgs args) => Select(true);
    private void Classic_Click(object sender, RoutedEventArgs args) { _preferences.SelectClassic(); Describe(); }
    private void Select(bool tablet)
    {
        _preferences.Select(tablet);
        Describe();
    }
    internal FrameworkElement AppearanceHeading => Appearance;
    internal Expander MapSection => Symbols;
    internal Expander BridgeSection => Community;

    internal void ShowPreviews(LauncherView owner, HomePage home)
    {
        if (MfdPreview.Child != null) return;
        MfdPreview.Child = new LauncherView(owner, false, home);
        TabletPreview.Child = new LauncherView(owner, true, home);
        ClassicPreview.Child = new LauncherView(owner, false, home, true);
    }

    private void ArrangeSettings()
    {
        bool narrow = ActualWidth < 850;
        var choices = new[] { MfdChoice, TabletChoice, ClassicChoice };
        for (int i = 0; i < choices.Length; i++)
        {
            Grid.SetRow(choices[i], narrow ? i : 0);
            Grid.SetColumn(choices[i], narrow ? 0 : i);
            Grid.SetColumnSpan(choices[i], narrow ? 3 : 1);
            choices[i].Margin = new Thickness(0);
        }
        Equipment.Pair(Symbols, Community, !_preferences.Kneeboard && ActualWidth >= 1050);
        SkinTitle.Text = _preferences.Classic ? "Launcher appearance" : _preferences.Kneeboard ? "Choose your workspace" : "LAUNCHER APPEARANCE";
        CurrentAppearance.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        
    }

    private void Describe()
    {
        ArrangeSettings();
        CurrentAppearance.Text = _preferences.Classic ? "Selected · Classic" : _preferences.Kneeboard ? "Selected · Tactical Kneeboard" : "Selected · MFD";
        Equipment.FinishPage(this, _preferences.Kneeboard, _preferences.Classic);
        MfdChoice.BorderBrush = Equipment.Ink(_preferences.Kneeboard || _preferences.Classic ? 0x47535Cu : 0x94EDB5u);
        TabletChoice.BorderBrush = Equipment.Ink(_preferences.Kneeboard ? 0xEFC078u : 0x47535Cu);
        ClassicChoice.BorderBrush = Equipment.Ink(_preferences.Classic ? 0x85B2FFu : 0x47535Cu);
    }

    public LauncherSettingsPage(HardwarePageViewModel viewModel, LauncherPreferences preferences,
        IAircraftIconStore? icons = null, IAircraftStateService? aircraft = null,
        IMapProjectionService? projection = null, ILauncherConfigurationService? config = null,
        IEfbInstaller? installer = null, IEfbStatus? efb = null, INativeChecklistSource? chk = null,
        ISoftwareUpdateService? updates = null)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        (_icons, _aircraft, _projection, _config) = (icons, aircraft, projection, config);
        InitializeComponent();
        var selector = MFDConnect.Core.Navigation.CivilSettings.Current;
        ModeSync.SelectedIndex = selector.Synchronized ? 1 : 0;
        ModeSync.SelectionChanged += (_, _) =>
        {
            if (ModeSync.SelectedIndex < 0 || selector.Synchronized == (ModeSync.SelectedIndex == 1)) return;
            if (!selector.Configure(ModeSync.SelectedIndex == 1))
            {
                ModeSync.SelectedIndex = selector.Synchronized ? 1 : 0;
                ModeSync.Header = "MIL / CIV Mode Synchronization · Save failed";
            }
        };
        _preferences = preferences;
        _updates = updates;
        BindUpdateOptions();
        SizeChanged += (_, _) => ArrangeSettings();
        Loaded += (_, _) => Describe();
        Symbols.IsExpanded = true;
        Describe();
        _installer = installer;
        _live.Tick += (_,_) =>
        {
            BridgeLive.Text = "FPL · " + (efb?.Summary ?? "NO SOURCE");
            BridgeChecklist.Text = "CHK · " + (chk?.Status ?? "N/A");
        };
        Loaded += Bridge_Loaded;
        Unloaded += (_,_) => _live.Stop();
        Loaded += (_, _) => ViewModel.PropertyChanged += TargetChanged;
        Unloaded += (_, _) => ViewModel.PropertyChanged -= TargetChanged;
    }

    public HardwarePageViewModel ViewModel { get; }
    private readonly ISoftwareUpdateService? _updates;
    private bool _bindingUpdates;

    private void BindUpdateOptions()
    {
        if (_updates == null) return;
        _bindingUpdates = true;
        var prefs = _updates.Preferences;
        AutoCheck.IsOn = prefs.AutoCheck;
        AutoDownload.IsOn = prefs.AutoDownload;
        AutoInstall.IsOn = prefs.AutoInstall;
        AutoDownload.IsEnabled = prefs.AutoCheck;
        AutoInstall.IsEnabled = prefs.AutoDownload;
        UpdateStatus.Text = _updates.Snapshot.Detail;
        _bindingUpdates = false;
    }

    private void UpdateOption_Toggled(object sender, RoutedEventArgs e)
    {
        if (_bindingUpdates || _updates == null) return;
        _updates.SetPreferences(new(AutoCheck.IsOn, AutoDownload.IsOn, AutoInstall.IsOn));
        BindUpdateOptions();
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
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

    private readonly IAircraftIconStore? _icons;
    private readonly IAircraftStateService? _aircraft;
    private readonly IMapProjectionService? _projection;
    private readonly ILauncherConfigurationService? _config;
    private sealed record Target(IconScope Scope, string? Title, string Kind);
    private Target? _editing;
    private int _revision;
    private SymbolCatalog? _library;
    private string[]? _options;

    private Target? CurrentTarget()
    {
        if (ViewModel.SelectedInstance is not { } mfd || _config == null || _projection == null) return null;
        var own = _projection.Project(_aircraft?.Current).Ownship;
        return new(IconScope.For(_config.Current, mfd), own.AircraftTitle, own.SilhouetteKind);
    }

    private void TargetChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.SelectedInstance) && _editing?.Scope != CurrentTarget()?.Scope)
        {
            _revision++;
            _editing = null;
            IconEditor.Visibility = Visibility.Collapsed;
            IconStatus.Text = "Refresh to edit the selected MFD.";
        }
    }

    private async void LoadIcons_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button load || !load.IsEnabled) return;
        load.IsEnabled = false;
        try
        {
            if (_icons == null || _icons.Error != null || CurrentTarget() is not { } target)
            {
                IconStatus.Text = _icons?.Error is string detail ? LauncherFeedback.Record(detail, "Symbols unavailable · See Diagnostics") : "Select an MFD first.";
                return;
            }
            _editing = target;
            IconEditor.Visibility = Visibility.Visible;
            SaveIcons.IsEnabled = ResetIcon.IsEnabled = IconChoices.IsEnabled = false;
            IconStatus.Text = "Loading local symbols…";
            if (_options == null)
            {
                var dir = Path.GetDirectoryName(MapBridge.ResolveDefaultHostHtmlPath())!;
                _library = await Task.Run(() => SymbolCatalog.Load(dir));
                _options = _library.Images.Keys.Order(StringComparer.Ordinal).ToArray();
            }
            if (_editing == target) BindIcons(target);
        }
        catch (Exception ex) { IconStatus.Text = LauncherFeedback.Record(ex.ToString(), "Cannot load local symbols · See Diagnostics"); }
        finally { load.IsEnabled = true; }
    }

    private void BindIcons(Target target)
    {
        var saved = _icons!.Read(target.Scope, target.Title);
        var choices = new List<string> { "Automatic" };
        choices.AddRange(_options!);
        if (saved.OverrideId != null && !choices.Contains(saved.OverrideId)) choices.Add(saved.OverrideId);
        OwnSize.Value = saved.Ownship;
        TrafficSize.Value = saved.Traffic;
        IconChoices.IsEnabled = ResetIcon.IsEnabled = !string.IsNullOrWhiteSpace(target.Title);
        IconStatus.Text = $"{target.Scope.Instance} · {target.Title ?? "No aircraft"} · Saved: {saved.OverrideId ?? "Automatic"}";
        SaveIcons.IsEnabled = true;
        IconChoices.ItemsSource = choices;
        IconChoices.SelectedItem = saved.OverrideId ?? choices[0];
        PreviewSelection();
    }

    private void IconChoices_SelectionChanged(object sender, SelectionChangedEventArgs e) => PreviewSelection();

    private async void PreviewSelection()
    {
        int revision = ++_revision;
        if (_editing is not { } t || IconChoices.SelectedItem is not string id) return;
        try
        {
            if (_library == null) return;
            var automatic = _library.Resolve(t.Title, t.Kind);
            var selected = _library.Images.ContainsKey(id) ? id : automatic;
            IconPreview.Source = null;
            IconResolution.Text = $"Auto · {automatic}     Preview · {selected}" +
                (IconChoices.SelectedIndex > 0 && id != selected ? " (missing icon, using auto)" : "");
            if (_library.Images[selected] is not { } svg) return;
            using var input = new MemoryStream(svg).AsRandomAccessStream();
            var source = new Microsoft.UI.Xaml.Media.Imaging.SvgImageSource { RasterizePixelHeight = 164 };
            var result = await source.SetSourceAsync(input);
            if (revision != _revision) return;
            if (result == Microsoft.UI.Xaml.Media.Imaging.SvgImageSourceLoadStatus.Success) IconPreview.Source = source;
            else IconResolution.Text += " · Preview unavailable";
        }
        catch (Exception ex) { if (revision == _revision) IconResolution.Text = LauncherFeedback.Record(ex.ToString(), "Preview unavailable"); }
    }

    private void SaveIcons_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_editing is not { } t || t != CurrentTarget() || IconChoices.SelectedItem is not string id)
            {
                IconStatus.Text = "Target changed. Refresh before saving.";
                return;
            }
            static int Percent(double n) => n is >= 50 and <= 200 && n == Math.Truncate(n)
                ? (int)n : throw new ArgumentException("Enter whole percentages from 50 to 200.");
            var next = ReferenceEquals(sender, ResetIcon)
                ? _icons!.Read(t.Scope, t.Title) with { OverrideId = null }
                : new AircraftIcons(IconChoices.SelectedIndex == 0 ? null : id, Percent(OwnSize.Value), Percent(TrafficSize.Value));
            _icons!.Save(t.Scope, t.Title, next);
            BindIcons(t);
        }
        catch (Exception ex) { IconStatus.Text = LauncherFeedback.Record(ex.ToString(), "Save failed · Check scales (50–200%) and aircraft"); }
    }
    private readonly IEfbInstaller? _installer;
    private readonly DispatcherTimer _live = new() { Interval=TimeSpan.FromSeconds(1) };
    private CommunitySelection _selection=new();
    private bool _changing, _busy, _edited;

    private void Bridge_Loaded(object sender,RoutedEventArgs e)
    {
        if (_installer==null) { BridgeDisk.Text="Installer unavailable"; return; }
        _live.Start();
        try { _selection=_installer.Read(); }
        catch (Exception ex) { BridgeDisk.Text=LauncherFeedback.Record(ex.ToString(), "Cannot access Community folder · See Diagnostics"); return; }
        ShowSelection();
    }

    private void ShowSelection()
    {
        _changing=true;
        StoreChoice.IsChecked=_selection.Choice==CommunityChoice.Store;
        SteamChoice.IsChecked=_selection.Choice==CommunityChoice.Steam;
        CustomChoice.IsChecked=_selection.Choice==CommunityChoice.Custom;
        CommunityPath.IsReadOnly=_selection.Choice!=CommunityChoice.Custom;
        BrowseCommunity.IsEnabled=!CommunityPath.IsReadOnly;
        CommunityPath.Text=_selection.Folder;
        _changing=_edited=false;
        RunBridge(EfbAction.Inspect);
    }

    private void Platform_Click(object sender,RoutedEventArgs e)
    {
        var choice=ReferenceEquals(sender,SteamChoice)?CommunityChoice.Steam:
            ReferenceEquals(sender,CustomChoice)?CommunityChoice.Custom:CommunityChoice.Store;
        _selection=_selection with {Choice=choice};
        ShowSelection();
    }

    private void Community_Edited(object sender,TextChangedEventArgs e)
    {
        if (_changing || _selection.Choice!=CommunityChoice.Custom) return;
        _selection=_selection with {Custom=CommunityPath.Text};
        _edited=true;
        InstallBridge.IsEnabled=UpdateBridge.IsEnabled=RemoveBridge.IsEnabled=false;
        BridgeDisk.Text="Refresh to check this folder.";
    }

    private void Community_Commit(object sender,RoutedEventArgs e)
    {
        if (_edited) RunBridge(EfbAction.Inspect);
    }

    private async void BrowseCommunity_Click(object sender,RoutedEventArgs e)
    {
        try
        {
            var picker=new Microsoft.Windows.Storage.Pickers.FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId);
            var folder=await picker.PickSingleFolderAsync();
            if (folder!=null)
            {
                _selection=new(CommunityChoice.Custom,folder.Path);
                ShowSelection();
            }
        }
        catch (Exception ex) { BridgeDisk.Text=LauncherFeedback.Record(ex.ToString(), "Cannot access Community folder · See Diagnostics"); }
    }

    private void Bridge_Click(object sender,RoutedEventArgs e) =>
        RunBridge(ReferenceEquals(sender,InstallBridge)?EfbAction.Install:
            ReferenceEquals(sender,UpdateBridge)?EfbAction.Update:
            ReferenceEquals(sender,RemoveBridge)?EfbAction.Uninstall:EfbAction.Inspect);

    private int _inspection;
    private async void RunBridge(EfbAction action)
    {
        if (_busy || _installer==null) return;
        int ticket=++_inspection;
        var choice=_selection;
        _edited=false;
        _busy=action!=EfbAction.Inspect;
        InstallBridge.IsEnabled=UpdateBridge.IsEnabled=RemoveBridge.IsEnabled=false;
        if (_busy)
        {
            CommunityPath.IsReadOnly=true;
            StoreChoice.IsEnabled=CustomChoice.IsEnabled=SteamChoice.IsEnabled=BrowseCommunity.IsEnabled=false;
        }
        if (action!=EfbAction.Inspect) BridgeNotification.IsOpen=false;
        BridgeDisk.Text="Checking files…";
        try
        {
            var result=await Task.Run(()=>_installer.Execute(choice,action));
            if (ticket!=_inspection || choice!=_selection) return;
            BridgeDisk.Text=$"Package · {LauncherFeedback.Community(result.State)}\nInstalled {result.Installed ?? "—"}   ·   Bundled {result.Bundled ?? "—"}";
            InstallBridge.IsEnabled=result.Install;
            UpdateBridge.IsEnabled=result.Update;
            RemoveBridge.IsEnabled=result.Uninstall;
            if (action!=EfbAction.Inspect)
            {
                BridgeNotification.Severity=Microsoft.UI.Xaml.Controls.InfoBarSeverity.Success;
                BridgeNotification.Title=action switch
                {
                    EfbAction.Install=>"EFB bridge installed",
                    EfbAction.Update=>"EFB bridge updated",
                    EfbAction.Uninstall=>"EFB bridge uninstalled",
                    _=>"EFB bridge"
                };
                BridgeNotification.Message=action==EfbAction.Uninstall
                    ? "The bridge package was removed."
                    : $"Version {result.Installed} installed. Start MSFS to use the bridge.";
                BridgeNotification.IsOpen=true;
            }
        }
        catch (Exception ex)
        {
            if (ticket==_inspection && choice==_selection)
            {
                BridgeDisk.Text=LauncherFeedback.Record(ex.ToString(), "Package check failed · See Diagnostics");
                if (action!=EfbAction.Inspect)
                {
                    BridgeNotification.Severity=Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error;
                    BridgeNotification.Title="EFB bridge operation failed";
                    BridgeNotification.Message="Check the Community folder and close MSFS before retrying. See Diagnostics.";
                    BridgeNotification.IsOpen=true;
                }
            }
        }
        finally
        {
            if (ticket==_inspection)
            {
                _busy=false;
                StoreChoice.IsEnabled=CustomChoice.IsEnabled=SteamChoice.IsEnabled=true;
                CommunityPath.IsReadOnly=_selection.Choice!=CommunityChoice.Custom;
                BrowseCommunity.IsEnabled=!CommunityPath.IsReadOnly;
            }
        }
    }
}
