using MFDConnect.Core.Radar;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class RadarPage : Page, IMfdContextualActionProvider
{
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _queue;
    private readonly bool _demo;
    private readonly RadarControls _controls = new();
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly Canvas _canvas = new() { Width = 768, Height = 768, IsHitTestVisible = false };
    private readonly TextBlock _title, _status, _detail, _nav, _local;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public RadarPage(IAircraftStateService aircraft, IMfdNavigationService navigation, bool demo)
    {
        _queue = DispatcherQueue;
        _demo = demo;
        _aircraft = aircraft;
        _navigation = navigation;
        Background = new SolidColorBrush(Colors.Black);
        Content = new Viewbox { Child = _canvas, Stretch = Stretch.Uniform };
        CreateScope();
        _title = Line(27, 24);
        _status = Line(345, 32);
        _detail = Line(409, 20, true);
        _nav = Line(45, 20, true);
        _local = Line(612, 20);
        _timer.Tick += (_, _) => Render();
        EffectiveViewportChanged += (_, e) =>
        {
            _hidden = e.EffectiveViewport.Width <= 0 || e.EffectiveViewport.Height <= 0;
            if (!IsLoaded) return;
            if (_hidden) { _timer.Stop(); StopScope(); }
            else if (!_timer.IsEnabled) { Render(); _timer.Start(); }
        };
        Loaded += (_, _) =>
        {
            _hidden = false;
            // The navigation service caches the Page. HOME must not leave the next visit inside TERR.
            _controls.Apply(MfdNavigationFunctionIds.RadarBack);
            navigation.ContextualActions.Register(this);
            Render();
            _timer.Start();
        };
        Unloaded += (_, _) => { _timer.Stop(); StopScope(); navigation.ContextualActions.Unregister(this); };
    }

    private TextBlock Line(double y, double size, bool secondary = false)
    {
        var line = new TextBlock
        {
            Width = 768, TextAlignment = TextAlignment.Center, FontFamily = new FontFamily("Consolas"),
            FontSize = size, Foreground = new SolidColorBrush(secondary ? Colors.Cyan : Colors.SpringGreen)
        };
        Canvas.SetTop(line, y);
        _canvas.Children.Add(line);
        return line;
    }

    MfdPageKey IMfdContextualActionProvider.Page => MfdPageKey.Radar;
    internal bool IsSoftkeySelected(string? id) =>
        id==MfdNavigationFunctionIds.RadarWeather && _controls.Mode==RadarMode.Weather ||
        id==MfdNavigationFunctionIds.RadarTerrain && _controls.Mode==RadarMode.Terrain;
    public IReadOnlyList<MfdContextualPageAction> GetActions() => _controls.Actions();
    public bool TryInvoke(string actionId)
    {
        // GAIN is a dedicated rocker, not a configurable OSB slot. Already on the UI thread.
        if (actionId is MfdNavigationFunctionIds.GainUp or MfdNavigationFunctionIds.GainDown)
        {
            if (!IsLoaded || _hidden || !_controls.Apply(actionId)) return false;
            UpdateTerrainGain();
            return true;
        }
        if (!GetActions().Any(a => a.ActionId == actionId && a.IsEnabled)) return false;
        return _queue.TryEnqueue(() =>
        {
            if (!IsLoaded || !_controls.Apply(actionId)) return;
            _navigation.ContextualActions.RefreshActiveActions();
            Render();
        });
    }

    private void Render()
    {
        if (!IsLoaded || _hidden) return;
        var input = _demo ? null : RadarInput.Read(_aircraft.Current, DateTimeOffset.UtcNow);
        bool menu = _controls.Mode == RadarMode.Menu;
        Canvas.SetTop(_title, menu ? 27 : 12);
        Canvas.SetTop(_status, menu ? 345 : 79);
        _status.FontSize = menu ? 32 : 22;
        if (_controls.Mode == RadarMode.Menu)
        {
            StopScope();
            _title.Text = _demo ? "RDR   DEMO" : "RDR";
            _nav.Text = _local.Text = "";
            _status.Text = "SELECT MODE";
            _detail.Text = "WXR    /    TERR";
            return;
        }

        bool terrain = _controls.Mode == RadarMode.Terrain;
        int nm = _controls.RangeNm;
        StartScope(_controls.Mode, nm);
        _title.Text = $"RDR   /   {(terrain ? "TERR" : "WXR")}     {nm} NM" + (_demo ? "   DEMO" : "");
        var hdg = input?.Heading is double h ? $"{Math.Round(h) % 360:000}°T" : "---";
        var altitude = input?.MslFeet is double ft ? $"{ft:0} FT" : "N/A";
        _nav.Text = $"HDG UP  {hdg}     ACFT MSL  {altitude}";
        _detail.Text = _status.Text = "";
        if (terrain) ShowTerrain(input);
        else
        {
            _status.Text = "NO SOURCE";
            _local.Text = $"PRECIP AT ACFT    {input?.LocalPrecipitation ?? "N/A"}";
        }
    }
}
