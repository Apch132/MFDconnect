using System.Globalization;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure HSI / NAVIGATION projection from <see cref="DomainAircraftState"/> (009.9).
/// Uses Attitude / Speeds / Environment / Navigation crumbs plus Systems.Radios instrument cells.
/// Missing SimVars (track, TO/FROM, drift) stay Unavailable — never invent values.
/// Presentation is shaped for future MAP overlay, NAV source select, CRS change, and nav rose.
/// </summary>
public static class NavigationSystemsProjector
{
    /// <summary>MSFS NAV CDI full-scale deflection range (±127).</summary>
    private const double CdiFullScale = 127.0;

    public static NavigationSystemsPresentation Project(DomainAircraftState? state)
    {
        if (state is null)
        {
            return EmptyUnavailable();
        }

        var attitude = state.Attitude;
        var speeds = state.Speeds;
        var env = state.Environment;
        var nav = state.Navigation;
        var radios = state.Systems?.Radios;

        var hdgMag = SystemsAvailability.Cell("HDG MAG", attitude.HeadingMagneticDegrees, "000", "°");
        var hdgTrue = SystemsAvailability.Cell("HDG TRUE", attitude.HeadingTrueDegrees, "000", "°");
        var track = SystemsAvailability.Unavailable("TRACK");
        var groundTrack = SystemsAvailability.Unavailable("GROUND TRACK");
        var bearing = radios is null
            ? SystemsAvailability.Unavailable("BEARING")
            : SystemsAvailability.Cell("BEARING", radios.GpsWpBearingDegrees, "000", "°");
        var dtk = radios is null
            ? SystemsAvailability.Unavailable("DESIRED TRACK")
            : SystemsAvailability.Cell("DESIRED TRACK", radios.GpsWpDesiredTrackDegrees, "000", "°");
        var crs = radios is null
            ? SystemsAvailability.Unavailable("CRS / OBS")
            : SystemsAvailability.Cell("CRS / OBS", radios.NavObsDegrees, "000", "°");
        var cdi = ProjectCdi(radios);
        var gsi = radios is null
            ? SystemsAvailability.Unavailable("GSI")
            : SystemsAvailability.Cell("GSI", radios.NavGsi, "0", barNormalized: NormalizeDeflection(radios.NavGsi));
        var toFrom = radios?.NavToFrom is { Quality: TelemetryValueQuality.Current, Value: >= 0 and <= 2 } direction
            ? SystemsAvailability.Text("TO / FROM", direction.Value switch { 1 => "TO", 2 => "FROM", _ => "OFF" })
            : SystemsAvailability.Unavailable("TO / FROM");
        var nav1 = radios is null
            ? SystemsAvailability.Unavailable("NAV1")
            : Freq("NAV1", radios.Nav1ActiveMhz);
        var nav2 = radios is null
            ? SystemsAvailability.Unavailable("NAV2")
            : Freq("NAV2", radios.Nav2ActiveMhz);
        var dme = radios is null || radios.NavHasDme is not { Quality: TelemetryValueQuality.Current, Value: true } || radios.NavDmeNm.Value < 0
            ? SystemsAvailability.Unavailable("DME")
            : SystemsAvailability.Cell("DME", radios.NavDmeNm, "0.0", "NM");
        var wpIdent = WaypointIdent(nav, radios);
        var wpDistCell = ResolveWaypointDistance(nav, radios);
        var wpDist = wpDistCell.HasValue
            ? SystemsAvailability.Cell("WP DIST", wpDistCell, "0.0", "NM")
            : SystemsAvailability.Unavailable("WP DIST");
        var xtk = radios is null
            ? SystemsAvailability.Unavailable("XTK")
            : SystemsAvailability.Cell("XTK", radios.GpsCrossTrackNm, "0.00", "NM");
        var eta = ProjectEta(wpDistCell, speeds.GroundSpeedKnots);
        var windDir = SystemsAvailability.Cell("WIND DIR", env.WindDirectionDegreesTrue, "000", "°T");
        var windVel = SystemsAvailability.Cell("WIND SPD", env.WindVelocityKnots, "0.0", "kt");
        var windCorr = ProjectWindCorrection(
            attitude.HeadingTrueDegrees,
            env.WindDirectionDegreesTrue,
            env.WindVelocityKnots,
            speeds.TrueAirspeedKnots);
        var drift = SystemsAvailability.Unavailable("DRIFT");
        var status = SynthesizeStatus(attitude, radios);

        var navSources = BuildNavSources(radios, nav1, nav2, crs, dme);

        var overview = new List<SystemsDisplayRow>
        {
            hdgMag,
            bearing,
            crs,
            cdi,
            wpIdent,
            wpDist,
            dme,
            windDir,
            windVel,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var hsiRows = new List<SystemsDisplayRow>
        {
            hdgMag,
            hdgTrue,
            track,
            groundTrack,
            bearing,
            dtk,
            crs,
            cdi,
            toFrom,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var navigationRows = new List<SystemsDisplayRow>
        {
            nav1,
            nav2,
            crs,
            dtk,
            bearing,
            dme,
            SystemsAvailability.Text(
                "ACTIVE SOURCE",
                nav1.IsAvailable ? "NAV1" : (nav2.IsAvailable ? "NAV2" : "Unavailable"),
                isAvailable: nav1.IsAvailable || nav2.IsAvailable),
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var cdiRows = new List<SystemsDisplayRow>
        {
            cdi,
            gsi,
            toFrom,
            crs,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var waypointRows = new List<SystemsDisplayRow>
        {
            wpIdent,
            wpDist,
            bearing,
            dtk,
            xtk,
            eta,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var windRows = new List<SystemsDisplayRow>
        {
            windDir,
            windVel,
            windCorr,
            drift,
            SystemsAvailability.Cell("GS", speeds.GroundSpeedKnots, "0.0", "kt"),
            SystemsAvailability.Cell("TAS", speeds.TrueAirspeedKnots, "0.0", "kt"),
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            hdgMag,
            hdgTrue,
            track,
            groundTrack,
            bearing,
            dtk,
            crs,
            cdi,
            gsi,
            toFrom,
            nav1,
            nav2,
            dme,
            wpIdent,
            wpDist,
            eta,
            xtk,
            windDir,
            windVel,
            windCorr,
            drift,
            SystemsAvailability.Text(
                "NAV SOURCES",
                navSources.Count.ToString(CultureInfo.InvariantCulture)),
            SystemsAvailability.Text(
                "SYSTEMS BAG",
                state.Systems is null ? "Missing" : "Present",
                isAvailable: state.Systems is not null),
        };

        return new NavigationSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            HeadingMagnetic: hdgMag,
            HeadingTrue: hdgTrue,
            Track: track,
            GroundTrack: groundTrack,
            Bearing: bearing,
            DesiredTrack: dtk,
            SelectedCourse: crs,
            CdiHorizontal: cdi,
            GsiVertical: gsi,
            ToFrom: toFrom,
            Nav1Source: nav1,
            Nav2Source: nav2,
            Dme: dme,
            WaypointIdent: wpIdent,
            WaypointDistance: wpDist,
            Eta: eta,
            CrossTrack: xtk,
            WindDirection: windDir,
            WindVelocity: windVel,
            WindCorrection: windCorr,
            Drift: drift,
            NavSources: navSources,
            OverviewRows: overview,
            HsiRows: hsiRows,
            NavigationRows: navigationRows,
            CdiRows: cdiRows,
            WaypointRows: waypointRows,
            WindRows: windRows,
            StatusRows: statusRows);
    }

    private static SystemsDisplayRow ProjectCdi(AircraftRadios? radios)
    {
        if (radios is null)
        {
            return SystemsAvailability.Unavailable("CDI");
        }

        return SystemsAvailability.Cell(
            "CDI",
            radios.NavCdi,
            "0",
            barNormalized: NormalizeDeflection(radios.NavCdi));
    }

    private static double? NormalizeDeflection(TelemetryValue<double> value)
    {
        if (!value.HasValue || !double.IsFinite(value.Value))
        {
            return null;
        }

        var clamped = Math.Clamp(value.Value, -CdiFullScale, CdiFullScale);
        return (clamped + CdiFullScale) / (2.0 * CdiFullScale);
    }

    private static SystemsDisplayRow ProjectEta(
        TelemetryValue<double> distanceNm,
        TelemetryValue<double> groundSpeedKnots)
    {
        if (!distanceNm.HasValue
            || !groundSpeedKnots.HasValue
            || groundSpeedKnots.Value <= 0.05
            || distanceNm.Value < 0)
        {
            return SystemsAvailability.Unavailable("ETA");
        }

        var minutes = distanceNm.Value / groundSpeedKnots.Value * 60.0;
        if (!double.IsFinite(minutes) || minutes < 0)
        {
            return SystemsAvailability.Unavailable("ETA");
        }

        string text;
        if (minutes >= 60.0)
        {
            var hours = Math.Floor(minutes / 60.0);
            var rem = minutes - (hours * 60.0);
            text = string.Create(
                CultureInfo.InvariantCulture,
                $"{hours:0}h {rem:00.0}m");
        }
        else
        {
            text = minutes.ToString("0.0", CultureInfo.InvariantCulture) + " min";
        }

        return new SystemsDisplayRow(
            "ETA",
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(groundSpeedKnots));
    }

    private static SystemsDisplayRow ProjectWindCorrection(
        TelemetryValue<double> headingTrue,
        TelemetryValue<double> windDirTrue,
        TelemetryValue<double> windSpeed,
        TelemetryValue<double> tas)
    {
        if (!headingTrue.HasValue
            || !windDirTrue.HasValue
            || !windSpeed.HasValue
            || !tas.HasValue
            || tas.Value <= 0.05)
        {
            return SystemsAvailability.Unavailable("WIND CORR");
        }

        var relativeRad = DegreesToRadians(NormalizeHeading(windDirTrue.Value - headingTrue.Value));
        var ratio = windSpeed.Value / tas.Value * Math.Sin(relativeRad);
        if (Math.Abs(ratio) > 1.0)
        {
            return SystemsAvailability.Unavailable("WIND CORR");
        }

        var wca = RadiansToDegrees(Math.Asin(ratio));
        if (!double.IsFinite(wca))
        {
            return SystemsAvailability.Unavailable("WIND CORR");
        }

        var sign = wca >= 0 ? "+" : string.Empty;
        return new SystemsDisplayRow(
            "WIND CORR",
            string.Create(CultureInfo.InvariantCulture, $"{sign}{wca:0.0} °"),
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(windSpeed),
            Unit: "°");
    }

    private static SystemsDisplayRow WaypointIdent(AircraftNavigation nav, AircraftRadios? radios)
    {
        if (nav.NextWaypointIdent.HasValue && !string.IsNullOrWhiteSpace(nav.NextWaypointIdent.Value))
        {
            return SystemsAvailability.Text("WAYPOINT", nav.NextWaypointIdent.Value);
        }

        if (radios is not null
            && radios.GpsNextWaypoint.HasValue
            && !string.IsNullOrWhiteSpace(radios.GpsNextWaypoint.Value))
        {
            return SystemsAvailability.Text("WAYPOINT", radios.GpsNextWaypoint.Value);
        }

        return SystemsAvailability.Unavailable("WAYPOINT");
    }

    private static TelemetryValue<double> ResolveWaypointDistance(
        AircraftNavigation nav,
        AircraftRadios? radios)
    {
        if (nav.DistanceToWaypointNauticalMiles.HasValue)
        {
            return nav.DistanceToWaypointNauticalMiles;
        }

        if (radios is not null && radios.GpsDistanceNm.HasValue)
        {
            return radios.GpsDistanceNm;
        }

        return TelemetryValue<double>.NeverReceived();
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildNavSources(
        AircraftRadios? radios,
        SystemsDisplayRow nav1,
        SystemsDisplayRow nav2,
        SystemsDisplayRow crs,
        SystemsDisplayRow dme)
    {
        var items = new List<SystemsIndexedItem>(2);
        if (radios is null)
        {
            return items;
        }

        if (nav1.IsAvailable || crs.IsAvailable || dme.IsAvailable)
        {
            items.Add(new SystemsIndexedItem(
                "nav1",
                "NAV1",
                [
                    nav1 with { Label = "ACTIVE" },
                    crs with { Label = "CRS" },
                    dme with { Label = "DME" },
                    SystemsAvailability.Cell("CDI", radios.NavCdi, "0"),
                ],
                IsAvailable: nav1.IsAvailable || crs.IsAvailable || dme.IsAvailable));
        }

        if (nav2.IsAvailable)
        {
            items.Add(new SystemsIndexedItem(
                "nav2",
                "NAV2",
                [
                    nav2 with { Label = "ACTIVE" },
                    SystemsAvailability.Unavailable("CRS"),
                    SystemsAvailability.Unavailable("DME"),
                    SystemsAvailability.Unavailable("CDI"),
                ],
                IsAvailable: true));
        }

        return items;
    }

    private static SystemsDisplayRow Freq(string label, TelemetryValue<double> value) =>
        SystemsAvailability.Cell(label, value, "0.000", "MHz");

    private static SystemsFacetStatus SynthesizeStatus(AircraftAttitude attitude, AircraftRadios? radios)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;
        const int coreExpected = 4; // HDG MAG · CRS · BEARING · WP or DME

        void Observe(TelemetryValueQuality q)
        {
            if (q is TelemetryValueQuality.Current or TelemetryValueQuality.Stale)
            {
                coreKnown++;
                if (q == TelemetryValueQuality.Stale)
                {
                    anyStale = true;
                }
                else
                {
                    anyCurrent = true;
                }
            }
        }

        Observe(attitude.HeadingMagneticDegrees.Quality);
        if (radios is not null)
        {
            Observe(radios.NavObsDegrees.Quality);
            Observe(radios.GpsWpBearingDegrees.Quality);
            if (radios.GpsDistanceNm.HasValue || radios.NavDmeNm.HasValue)
            {
                Observe(radios.GpsDistanceNm.HasValue
                    ? radios.GpsDistanceNm.Quality
                    : radios.NavDmeNm.Quality);
            }
            else
            {
                // Still count expected slot as unknown — leave coreKnown untouched.
            }
        }

        return SystemsAvailability.Synthesize(coreKnown, coreExpected, anyStale, anyCurrent);
    }

    private static double NormalizeHeading(double degrees)
    {
        var d = degrees % 360.0;
        if (d < 0)
        {
            d += 360.0;
        }

        return d;
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);

    private static double RadiansToDegrees(double radians) => radians * (180.0 / Math.PI);

    private static NavigationSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new NavigationSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            HeadingMagnetic: u("HDG MAG"),
            HeadingTrue: u("HDG TRUE"),
            Track: u("TRACK"),
            GroundTrack: u("GROUND TRACK"),
            Bearing: u("BEARING"),
            DesiredTrack: u("DESIRED TRACK"),
            SelectedCourse: u("CRS / OBS"),
            CdiHorizontal: u("CDI"),
            GsiVertical: u("GSI"),
            ToFrom: u("TO / FROM"),
            Nav1Source: u("NAV1"),
            Nav2Source: u("NAV2"),
            Dme: u("DME"),
            WaypointIdent: u("WAYPOINT"),
            WaypointDistance: u("WP DIST"),
            Eta: u("ETA"),
            CrossTrack: u("XTK"),
            WindDirection: u("WIND DIR"),
            WindVelocity: u("WIND SPD"),
            WindCorrection: u("WIND CORR"),
            Drift: u("DRIFT"),
            NavSources: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            HsiRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            NavigationRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            CdiRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            WaypointRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            WindRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ]);
    }
}
