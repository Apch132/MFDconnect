using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>The Launcher can inspect menu structure without a live map or invented state.</summary>
public static class MapOsbMenus
{
    public const string TrafficMenu="map.tfc";
    public const string TrafficSwitch="map.tfc.toggle", TrafficAi="map.tfc.ai",
        TrafficMulti="map.tfc.multi", TrafficUnknown="map.tfc.unknown";
    public const string More = "map.overlays.more";
    public static string Scope(string context, int part) =>
        context == MapActionIds.Contexts.Overlays && part > 0 ? More : context;

    public static string? Destination(string? action) => action switch
    {
        MapActionIds.OpenOverlays => MapActionIds.Contexts.Overlays,
        "map.overlays.next" => More,
        MapActionIds.OverlayTraffic => TrafficMenu,
        MapActionIds.OpenTheme => MapActionIds.Contexts.Theme,
        MapActionIds.OpenView => MapActionIds.Contexts.View,
        MapActionIds.Free => MapActionIds.Contexts.Pan,
        MapActionIds.OpenPan => MapActionIds.Contexts.Pan,
        _ => null
    };

    // Reachable contexts come from the same edges as the operational menus.
    public static IEnumerable<string> Scopes()
    {
        var pending = new Queue<string>();
        var seen = new HashSet<string>();
        pending.Enqueue(MapActionIds.Contexts.Main);
        while (pending.TryDequeue(out var scope))
        {
            if (!seen.Add(scope)) continue;
            yield return scope;
            foreach (var action in Create(scope, 0))
                if (Destination(action.ActionId) is { } child) pending.Enqueue(child);
        }
    }

    public static IReadOnlyList<MfdContextualPageAction> Choices(string scope) =>
        Create(scope, 0).Where(a => a.IsImplemented && a.IsEnabled && a.ActionId != MapActionIds.ContextBack).ToArray();

    public static bool IsMenuLink(string? actionId) => actionId is
        MapActionIds.OpenOverlays or "map.overlays.next" or MapActionIds.OverlayTraffic or MapActionIds.OpenTheme
        or MapActionIds.OpenView or MapActionIds.Free or MapActionIds.OpenPan or MapActionIds.ContextBack;

    public static IReadOnlyList<MfdContextualPageAction> Create(
        string context, int overlayPage, MapRuntimeFrame? frame = null, Map.RouteVisibility? filters = null) => context switch
    {
        TrafficMenu => TrafficActions(frame,filters),
        More => BuildOverlayActions(1, frame),
        MapActionIds.Contexts.Overlays => BuildOverlayActions(overlayPage, frame),
        MapActionIds.Contexts.Theme => BuildThemeActions(frame),
        MapActionIds.Contexts.View => BuildViewActions(frame),
        MapActionIds.Contexts.Pan => BuildPanActions(),
        _ => frame is null ? MainMenu() : BuildMainActions(frame),
    };

    private static IReadOnlyList<MfdContextualPageAction> BuildMainActions(MapRuntimeFrame frame)
    {
        var follow = frame.Tracking.FollowMode == MapFollowMode.Follow ? "●" : null;
        var free = frame.Tracking.FollowMode == MapFollowMode.Free ? "●" : null;
        var trail = frame.Trail.IsVisible ? "ON" : "OFF";
        return MainMenu(follow, free, trail, frame.Projection.Camera.NorthUp ? "ON" : "OFF");
    }

    private static IReadOnlyList<MfdContextualPageAction> MainMenu(
        string? follow = null, string? free = null, string? trail = null, string? northUp = null)
    {
        return
        [
            new MfdContextualPageAction(MapActionIds.Follow, "FOLLOW", BuilderOsbEdge.Left, 1, StateKey: "map.follow", StateLabel: follow),
            new MfdContextualPageAction(MapActionIds.Free, "FREE", BuilderOsbEdge.Left, 2, StateKey: "map.free", StateLabel: free),
            new MfdContextualPageAction(MapActionIds.Recenter, "RECENTER", BuilderOsbEdge.Left, 3),
            new MfdContextualPageAction(MapActionIds.ZoomIn, "ZOOM +", BuilderOsbEdge.Left, 4),
            new MfdContextualPageAction(MapActionIds.ZoomOut, "ZOOM -", BuilderOsbEdge.Left, 5),
            new MfdContextualPageAction(MapActionIds.TrailToggle, "TRAIL", BuilderOsbEdge.Left, 6, StateKey: "map.trail", StateLabel: trail),
            new MfdContextualPageAction(MapActionIds.OpenOverlays, "OVRLYS", BuilderOsbEdge.Left, 7),
            new MfdContextualPageAction(MapActionIds.ToggleNorthUp, "N UP", BuilderOsbEdge.Right, 1,
                StateKey: "map.orientation", StateLabel: northUp),
        ];
    }

    private static IReadOnlyList<MfdContextualPageAction> BuildOverlayActions(int overlayPage, MapRuntimeFrame? frame)
    {
        if (overlayPage <= 0)
        {
            return
            [
                OverlayAction(frame, MapActionIds.OverlayOwnship, "OWNSHIP", MapOverlayIds.Ownship, 1),
                OverlayAction(frame, MapActionIds.OverlayTrail, "TRAIL", MapOverlayIds.Trail, 2),
                OverlayAction(frame, MapActionIds.OverlayFlightPlan, "FPL", MapOverlayIds.FlightPlan, 3),
                OverlayAction(frame, MapActionIds.OverlayWaypoint, "WPT", MapOverlayIds.Waypoint, 4),
                OverlayAction(frame, MapActionIds.OverlayTraffic, "TFC", MapOverlayIds.Traffic, 5),
                OverlayAction(frame, MapActionIds.OverlayWeather, "WX", MapOverlayIds.Weather, 6),
                new MfdContextualPageAction("map.overlays.next", "MORE", BuilderOsbEdge.Left, 7),
            ];
        }

        return
        [
            OverlayAction(frame, MapActionIds.OverlayNavigation, "NAVAID", MapOverlayIds.Navigation, 1),
            OverlayAction(frame, MapActionIds.OverlayAirspace, "AIRSPC", MapOverlayIds.Airspace, 2),
            new MfdContextualPageAction(MapActionIds.TrailClear, "CLR TRL", BuilderOsbEdge.Left, 3),
            new MfdContextualPageAction(MapActionIds.OpenTheme, "THEME", BuilderOsbEdge.Left, 4),
            new MfdContextualPageAction(MapActionIds.Reload, "RELOAD", BuilderOsbEdge.Left, 5),
            new MfdContextualPageAction(MapActionIds.OpenView, "VIEW", BuilderOsbEdge.Left, 6),
            new MfdContextualPageAction(MapActionIds.ContextBack, "BACK", BuilderOsbEdge.Left, 7),
        ];
    }

    private static IReadOnlyList<MfdContextualPageAction> TrafficActions(MapRuntimeFrame? frame,Map.RouteVisibility? filters)
    {
        MfdContextualPageAction Choice(string id,string label,int index,bool supported,bool enabled) =>
            new(id,label,BuilderOsbEdge.Left,index,StateKey:id,
                StateLabel: frame==null ? null : !supported ? "N/A" : enabled ? "ON" : "OFF",
                IsEnabled:frame==null || supported);
        return [
            OverlayAction(frame,TrafficSwitch,"TFC",MapOverlayIds.Traffic,1),
            Choice(TrafficAi,"AI",2,filters?.HasAi==true,filters?.Ai!=false),
            Choice(TrafficMulti,"MULTI",3,filters?.HasMulti==true,filters?.Multi!=false),
            Choice(TrafficUnknown,"UNKNOWN",4,true,filters?.Unknown!=false),
            new(MapActionIds.ContextBack,"BACK",BuilderOsbEdge.Left,7)
        ];
    }

    private static IReadOnlyList<MfdContextualPageAction> BuildViewActions(MapRuntimeFrame? frame)
    {
        var pitch = frame?.Projection.Camera.PitchDegrees;
        return
        [
            new MfdContextualPageAction(
                MapActionIds.TiltUp,
                "TILT +",
                BuilderOsbEdge.Left,
                1,
                StateKey: "map.tilt",
                StateLabel: pitch is null ? null : $"{pitch:0}°"),
            new MfdContextualPageAction(
                MapActionIds.TiltDown,
                "TILT -",
                BuilderOsbEdge.Left,
                2),
            new MfdContextualPageAction(MapActionIds.ToggleNorthUp, "N UP", BuilderOsbEdge.Left, 3,
                StateKey: "map.orientation", StateLabel: frame is null ? null : frame.Projection.Camera.NorthUp ? "ON" : "OFF"),
            new MfdContextualPageAction(MapActionIds.ContextBack, "BACK", BuilderOsbEdge.Left, 7),
        ];
    }

    private static IReadOnlyList<MfdContextualPageAction> BuildPanActions() =>
        [
            new MfdContextualPageAction(MapActionIds.PanUp, "↑", BuilderOsbEdge.Left, 1),
            new MfdContextualPageAction(MapActionIds.PanDown, "↓", BuilderOsbEdge.Left, 2),
            new MfdContextualPageAction(MapActionIds.PanLeft, "←", BuilderOsbEdge.Left, 3),
            new MfdContextualPageAction(MapActionIds.PanRight, "→", BuilderOsbEdge.Left, 4),
            new MfdContextualPageAction(MapActionIds.ZoomIn, "ZOOM +", BuilderOsbEdge.Left, 5),
            new MfdContextualPageAction(MapActionIds.ZoomOut, "ZOOM -", BuilderOsbEdge.Left, 6),
            new MfdContextualPageAction(MapActionIds.ContextBack, "BACK", BuilderOsbEdge.Left, 7),
        ];

    private static IReadOnlyList<MfdContextualPageAction> BuildThemeActions(MapRuntimeFrame? frame)
    {
        var active = frame?.Basemap.ThemeId;
        return
        [
            ThemeAction(MapActionIds.ThemeLight, "LIGHT", MapThemeIds.Light, 1, active),
            ThemeAction(MapActionIds.ThemeDark, "DARK", MapThemeIds.Dark, 2, active),
            ThemeAction(MapActionIds.ThemeAviation, "AVIATN", MapThemeIds.Aviation, 3, active),
            ThemeAction(MapActionIds.ThemeTactical, "TACTCL", MapThemeIds.Tactical, 4, active),
            new MfdContextualPageAction(
                MapActionIds.Status,
                "PROV",
                BuilderOsbEdge.Left,
                5,
                StateKey: "map.provider",
                StateLabel: active == MapThemeIds.Satellite ? "IGN" : frame?.Basemap.ProviderName),
            ThemeAction(MapActionIds.ThemeSatellite, "SAT", MapThemeIds.Satellite, 6, active),
            new MfdContextualPageAction(MapActionIds.ContextBack, "BACK", BuilderOsbEdge.Left, 7),
        ];
    }

    private static MfdContextualPageAction OverlayAction(MapRuntimeFrame? frame, string actionId, string label, string overlayId, int index)
    {
        if (frame is null)
            return new(actionId, label, BuilderOsbEdge.Left, index, StateKey: overlayId);
        var descriptor = frame.Overlays.Overlays
            .FirstOrDefault(o => string.Equals(o.OverlayId, overlayId, StringComparison.Ordinal));

        // AIRSPC remains an assignable OSB placeholder while its data provider is deferred.
        // Do not advertise a live source or change the underlying NotImplemented status.
        if (overlayId==MapOverlayIds.Airspace && descriptor?.Status==MapOverlayStatus.NotImplemented)
            return new(actionId,label,BuilderOsbEdge.Left,index,StateKey:overlayId,StateLabel:"N/A");

        var implemented = descriptor is not null
                          && descriptor.Status != MapOverlayStatus.NotImplemented;
        var visible = descriptor?.IsVisible == true;
        var state = !implemented
            ? "N/IMP"
            : descriptor!.Status switch
            {
                MapOverlayStatus.Unavailable => visible ? "OFF*" : "N/A",
                MapOverlayStatus.Degraded => visible ? "ON*" : "OFF*",
                _ => visible ? "ON" : "OFF",
            };

        if (implemented && overlayId is MapOverlayIds.FlightPlan or MapOverlayIds.Waypoint or MapOverlayIds.Weather or MapOverlayIds.Traffic or MapOverlayIds.Navigation)
            state = !visible ? "OFF" : !descriptor!.IsAvailable ? "N/A" :
                (overlayId is MapOverlayIds.Traffic or MapOverlayIds.Navigation) && descriptor.Status==MapOverlayStatus.Degraded ? "ON*" : "ON";

        return new MfdContextualPageAction(
            actionId,
            label,
            BuilderOsbEdge.Left,
            index,
            StateKey: overlayId,
            StateLabel: state,
            IsEnabled: implemented,
            IsImplemented: implemented);
    }

    private static MfdContextualPageAction ThemeAction(
        string actionId,
        string label,
        string themeId,
        int index,
        string? activeThemeId) =>
        new(
            actionId,
            label,
            BuilderOsbEdge.Left,
            index,
            StateKey: "map.theme",
            StateLabel: string.Equals(activeThemeId, themeId, StringComparison.OrdinalIgnoreCase) ? "●" : null);
}
