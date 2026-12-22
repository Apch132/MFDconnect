namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Stable keys for operational MFD pages (module 009+). Distinct from <see cref="LauncherPageKey"/>.
/// </summary>
public enum MfdPageKey
{
    /// <summary>Legacy root alias (016.3) — navigation resolves to <see cref="Hud"/>.</summary>
    Home = 0,
    /// <summary>Primary HUD — default / root MFD page (016.3).</summary>
    Hud = 1,
    Engine = 2,
    /// <summary>INFO / SIM STATUS — diagnostic observation of global telemetry (009.6).</summary>
    Info = 3,
    /// <summary>FUEL systems page (009.7).</summary>
    Fuel = 4,
    /// <summary>ELECTRICAL systems page (009.7).</summary>
    Electrical = 5,
    /// <summary>HYDRAULICS systems page (009.7).</summary>
    Hydraulics = 6,
    /// <summary>GEAR / BRAKES systems page (009.7).</summary>
    Gear = 7,
    /// <summary>RADIO systems page (009.8).</summary>
    Radios = 8,
    /// <summary>AUTOPILOT systems page (009.8).</summary>
    Autopilot = 9,
    /// <summary>HSI / NAVIGATION page (009.9).</summary>
    Hsi = 10,
    /// <summary>ENVIRONMENT / weather systems page (010.0).</summary>
    Environment = 11,
    /// <summary>CHECKLIST engine page (010.1).</summary>
    Checklist = 12,
    /// <summary>MAP foundation — WebView2 + MapLibre + OSM (010.2).</summary>
    Map = 13,
    /// <summary>SETTINGS — runtime MFD menu (010.3).</summary>
    Settings = 14,
    /// <summary>HARDWARE — runtime observation page (010.4). Not the Launcher Hardware panel.</summary>
    Hardware = 15,
    Radar = 16,
    FlightPlan = 17, Waypoints = 18, Systems = 19, Performance = 20,
}
