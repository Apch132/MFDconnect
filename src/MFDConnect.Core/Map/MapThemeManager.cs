using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>
/// Official 011.1 theme catalogue. Theme changes never rebuild the map engine.
/// Default: Dark Tactical (<see cref="MapThemeIds.Tactical"/>).
/// </summary>
public sealed class MapThemeManager : IMapThemeManager
{
    private readonly object _gate = new();
    private readonly ImmutableArray<MapThemeDefinition> _themes;
    private MapThemeDefinition _active;
    private long _revision = 1;

    public MapThemeManager()
    {
        _themes = BuildCatalogue();
        _active = _themes.First(t => t.ThemeId == MapThemeIds.Tactical);
    }

    public IReadOnlyList<MapThemeDefinition> Themes => _themes;

    public MapThemeDefinition Active
    {
        get
        {
            lock (_gate)
            {
                return _active;
            }
        }
    }

    public long Revision
    {
        get
        {
            lock (_gate)
            {
                return _revision;
            }
        }
    }

    public event EventHandler? Changed;

    public bool TrySetTheme(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);

        lock (_gate)
        {
            var match = _themes.FirstOrDefault(t =>
                string.Equals(t.ThemeId, themeId, StringComparison.OrdinalIgnoreCase));
            if (match is null || !match.IsAvailable)
            {
                return false;
            }

            if (string.Equals(_active.ThemeId, match.ThemeId, StringComparison.Ordinal))
            {
                return true;
            }

            _active = match;
            _revision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TrySetTheme(MapThemeKind kind)
    {
        var id = kind switch
        {
            MapThemeKind.Light => MapThemeIds.Light,
            MapThemeKind.Dark => MapThemeIds.Dark,
            MapThemeKind.Aviation => MapThemeIds.Aviation,
            MapThemeKind.Tactical => MapThemeIds.Tactical,
            MapThemeKind.Satellite => MapThemeIds.Satellite,
            _ => null,
        };

        return id is not null && TrySetTheme(id);
    }

    public bool TryGetTheme(string themeId, out MapThemeDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        var match = _themes.FirstOrDefault(t =>
            string.Equals(t.ThemeId, themeId, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            definition = null!;
            return false;
        }

        definition = match;
        return true;
    }

    private static ImmutableArray<MapThemeDefinition> BuildCatalogue() =>
    [
        new(
            ThemeId: MapThemeIds.Light,
            Name: "Light",
            Kind: MapThemeKind.Light,
            IsAvailable: true,
            StatusLabel: "AVAILABLE",
            Raster: new MapThemeRasterAdjustments(
                BrightnessMin: 0.0,
                BrightnessMax: 1.0,
                Saturation: 0.0,
                Contrast: 0.0,
                Opacity: 1.0,
                TrailLineColor: "#1565c0",
                OwnshipFillColor: "#0a7a3e",
                OwnshipBorderColor: "#ffffff"),
            StyleUrl: MapGeoLibreStyleUrls.Positron),
        new(
            ThemeId: MapThemeIds.Dark,
            Name: "Dark",
            Kind: MapThemeKind.Dark,
            IsAvailable: true,
            StatusLabel: "AVAILABLE",
            Raster: new MapThemeRasterAdjustments(
                BrightnessMin: 0.15,
                BrightnessMax: 0.55,
                Saturation: -0.35,
                Contrast: 0.1,
                Opacity: 1.0,
                TrailLineColor: "#7eb6ff",
                OwnshipFillColor: "#3cff9a",
                OwnshipBorderColor: "#04140c"),
            StyleUrl: MapGeoLibreStyleUrls.Dark),
        new(
            ThemeId: MapThemeIds.Aviation,
            Name: "Aviation",
            Kind: MapThemeKind.Aviation,
            IsAvailable: true,
            StatusLabel: "AVAILABLE",
            Raster: new MapThemeRasterAdjustments(
                BrightnessMin: 0.05,
                BrightnessMax: 0.85,
                Saturation: -0.15,
                Contrast: 0.2,
                Opacity: 1.0,
                TrailLineColor: "#ffb74d",
                OwnshipFillColor: "#ff7043",
                OwnshipBorderColor: "#1a1208"),
            StyleUrl: MapGeoLibreStyleUrls.Liberty),
        new(
            ThemeId: MapThemeIds.Tactical,
            Name: "Dark Tactical",
            Kind: MapThemeKind.Tactical,
            IsAvailable: true,
            StatusLabel: "AVAILABLE",
            Raster: new MapThemeRasterAdjustments(
                BrightnessMin: 0.2,
                BrightnessMax: 0.45,
                Saturation: -0.55,
                Contrast: 0.25,
                Opacity: 1.0,
                TrailLineColor: "#5ec8ff",
                OwnshipFillColor: "#3cff9a",
                OwnshipBorderColor: "#04140c"),
            IsPlaceholder: false,
            StyleUrl: MapGeoLibreStyleUrls.Dark),
        new(
            ThemeId: MapThemeIds.Satellite,
            Name: "Satellite",
            Kind: MapThemeKind.Satellite,
            IsAvailable: true,
            StatusLabel: "AVAILABLE",
            Raster: new MapThemeRasterAdjustments(
                BrightnessMin: 0.0, BrightnessMax: 1.0, Saturation: 0.0,
                Contrast: 0.0, Opacity: 1.0, TrailLineColor: "#5ec8ff",
                OwnshipFillColor: "#3cff9a", OwnshipBorderColor: "#04140c"),
            StyleUrl: MapGeoLibreStyleUrls.Dark),
    ];
}
