namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Logical MAP page actions — never HID numbers (010.2 / 011.0 / 016.6).</summary>
public static class MapActionIds
{
    public const string Open = "map.open";
    public const string Reload = "map.reload";
    public const string Follow = "map.follow";
    public const string Free = "map.free";
    public const string Recenter = "map.recenter";
    public const string TrailToggle = "map.trail.toggle";
    public const string TrailClear = "map.trail.clear";
    public const string Status = "map.status";
    public const string ZoomIn = "map.zoom.in";
    public const string ZoomOut = "map.zoom.out";
    public const string OpenOverlays = "map.overlays.open";
    public const string OpenTheme = "map.theme.open";
    public const string ContextBack = "map.context.back";
    public const string ThemeLight = "map.theme.light";
    public const string ThemeDark = "map.theme.dark";
    public const string ThemeAviation = "map.theme.aviation";
    public const string ThemeTactical = "map.theme.tactical";
    public const string ThemeSatellite = "map.theme.satellite";
    public const string OverlayOwnship = "map.overlay.ownship";
    public const string OverlayTrail = "map.overlay.trail";
    public const string OverlayFlightPlan = "map.overlay.flightplan";
    public const string OverlayWaypoint = "map.overlay.waypoint";
    public const string OverlayTraffic = "map.overlay.traffic";
    public const string OverlayWeather = "map.overlay.weather";
    public const string OverlayNavigation = "map.overlay.navigation";
    public const string OverlayAirspace = "map.overlay.airspace";
    public const string OpenView = "map.view.open";
    public const string TiltUp = "map.tilt.up";
    public const string TiltDown = "map.tilt.down";
    public const string ToggleNorthUp = "map.orientation.toggle";
    public const string OpenPan = "map.pan.open";
    public const string PanUp = "map.pan.up";
    public const string PanDown = "map.pan.down";
    public const string PanLeft = "map.pan.left";
    public const string PanRight = "map.pan.right";

    public const string MfdOpen = "mfd.map.open";
    public const string MfdReload = "mfd.map.reload";
    public const string MfdFollow = "mfd.map.follow";
    public const string MfdFree = "mfd.map.free";
    public const string MfdRecenter = "mfd.map.recenter";
    public const string MfdTrailToggle = "mfd.map.trail.toggle";
    public const string MfdTrailClear = "mfd.map.trail.clear";
    public const string MfdStatus = "mfd.map.status";
    public const string MfdZoomIn = "mfd.map.zoom.in";
    public const string MfdZoomOut = "mfd.map.zoom.out";
    public const string MfdOpenOverlays = "mfd.map.overlays.open";
    public const string MfdOpenTheme = "mfd.map.theme.open";
    public const string MfdContextBack = "mfd.map.context.back";
    public const string MfdOpenView = "mfd.map.view.open";
    public const string MfdTiltUp = "mfd.map.tilt.up";
    public const string MfdTiltDown = "mfd.map.tilt.down";

    /// <summary>Internal OSB sub-contexts — never modules, never HOME destinations.</summary>
    public static class Contexts
    {
        public const string Main = "map.main";
        public const string Overlays = "map.overlays";
        public const string Theme = "map.theme";
        public const string View = "map.view";
        public const string Pan = "map.pan";
    }
}
