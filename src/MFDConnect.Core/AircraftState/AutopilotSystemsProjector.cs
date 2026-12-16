using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure AUTOPILOT projection from <see cref="AircraftSystems.Autopilot"/> (009.8).
/// Missing modes (BC / YD / Mach target) stay Unavailable — never invent values.
/// Presentation rows are shaped for future mode arm / target edit commands.
/// </summary>
public static class AutopilotSystemsProjector
{
    public static AutopilotSystemsPresentation Project(AircraftSystems? systems)
    {
        if (systems is null)
        {
            return EmptyUnavailable();
        }

        var ap = systems.Autopilot;
        var master = SystemsAvailability.Cell("AP MASTER", ap.Master, "ON", "OFF");
        var fd = SystemsAvailability.Cell("FD", ap.FlightDirector, "ON", "OFF");
        var altHold = SystemsAvailability.Cell("ALT HOLD", ap.AltitudeLock, "ON", "OFF");
        var vs = SystemsAvailability.Cell("VS", ap.VerticalHold, "ON", "OFF");
        var ias = SystemsAvailability.Cell("IAS / FLC", ap.AirspeedHold, "ON", "OFF");
        var hdg = SystemsAvailability.Cell("HDG", ap.HeadingLock, "ON", "OFF");
        var nav = SystemsAvailability.Cell("NAV", ap.Nav1Lock, "ON", "OFF");
        var apr = SystemsAvailability.Cell("APR", ap.ApproachHold, "ON", "OFF");
        var bc = SystemsAvailability.Cell("BC", ap.Backcourse, "ON", "OFF");
        var yd = SystemsAvailability.Cell("YD", ap.YawDamper, "ON", "OFF");
        var at = SystemsAvailability.Cell("A/T", ap.AutothrottleArm, "ARMED", "OFF");
        var selAlt = SystemsAvailability.Cell("ALT TARGET", ap.SelectedAltitudeFeet, "0", "ft");
        var selVs = SystemsAvailability.Cell("VS TARGET", ap.SelectedVerticalSpeedFpm, "0", "fpm");
        var selHdg = SystemsAvailability.Cell("HDG TARGET", ap.SelectedHeadingDegrees, "000", "°");
        var selIas = SystemsAvailability.Cell("SPD TARGET", ap.SelectedAirspeedKnots, "0.0", "kt");
        var selMach = ap.MachTarget.Value > 0 ? SystemsAvailability.Cell("MACH TARGET", ap.MachTarget, "0.000") : SystemsAvailability.Unavailable("MACH TARGET");
        var machHold = SystemsAvailability.Cell("MACH HOLD", ap.MachHold, "ON", "OFF");
        var gs = SystemsAvailability.Cell("GS HOLD", ap.GlideslopeHold, "ON", "OFF");
        var status = SynthesizeStatus(ap);

        var modes = BuildModes(ap, master, fd, altHold, vs, ias, hdg, nav, apr, bc, yd, at, machHold, gs);

        var overview = new List<SystemsDisplayRow>
        {
            master,
            fd,
            altHold,
            vs,
            ias,
            hdg,
            nav,
            apr,
            bc,
            yd,
            at,
            selAlt,
            selHdg,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var targets = new List<SystemsDisplayRow>
        {
            selAlt,
            selVs,
            selHdg,
            selIas,
            selMach,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            master,
            fd,
            altHold,
            vs,
            ias,
            machHold,
            hdg,
            nav,
            apr,
            gs,
            bc,
            yd,
            at,
            selAlt,
            selVs,
            selHdg,
            selIas,
            selMach,
            SystemsAvailability.Text(
                "MODES DETECTED",
                modes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            SystemsAvailability.Text(
                "UNSUPPORTED",
                "BC · YD · MACH TARGET"),
        };

        return new AutopilotSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            Master: master,
            FlightDirector: fd,
            AltitudeHold: altHold,
            VerticalSpeed: vs,
            AirspeedHold: ias,
            HeadingHold: hdg,
            NavLock: nav,
            ApproachHold: apr,
            Backcourse: bc,
            YawDamper: yd,
            Autothrottle: at,
            SelectedAltitude: selAlt,
            SelectedVerticalSpeed: selVs,
            SelectedHeading: selHdg,
            SelectedAirspeed: selIas,
            SelectedMach: selMach,
            Modes: modes,
            OverviewRows: overview,
            TargetRows: targets,
            StatusRows: statusRows);
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildModes(
        AircraftAutopilot ap,
        SystemsDisplayRow master,
        SystemsDisplayRow fd,
        SystemsDisplayRow altHold,
        SystemsDisplayRow vs,
        SystemsDisplayRow ias,
        SystemsDisplayRow hdg,
        SystemsDisplayRow nav,
        SystemsDisplayRow apr,
        SystemsDisplayRow bc,
        SystemsDisplayRow yd,
        SystemsDisplayRow at,
        SystemsDisplayRow machHold,
        SystemsDisplayRow gs)
    {
        var items = new List<SystemsIndexedItem>(8)
        {
            Mode("master", "AP MASTER", master, ap.Master.HasValue),
            Mode("fd", "FLIGHT DIRECTOR", fd, ap.FlightDirector.HasValue),
            Mode(
                "alt",
                "ALTITUDE",
                [
                    altHold with { Label = "HOLD" },
                    SystemsAvailability.Cell("TARGET", ap.SelectedAltitudeFeet, "0", "ft"),
                ],
                ap.AltitudeLock.HasValue || ap.SelectedAltitudeFeet.HasValue),
            Mode(
                "vs",
                "VERTICAL SPEED",
                [
                    vs with { Label = "HOLD" },
                    SystemsAvailability.Cell("TARGET", ap.SelectedVerticalSpeedFpm, "0", "fpm"),
                ],
                ap.VerticalHold.HasValue || ap.SelectedVerticalSpeedFpm.HasValue),
            Mode(
                "ias",
                "IAS / FLC",
                [
                    ias with { Label = "HOLD" },
                    SystemsAvailability.Cell("TARGET", ap.SelectedAirspeedKnots, "0.0", "kt"),
                    machHold,
                ],
                ap.AirspeedHold.HasValue || ap.SelectedAirspeedKnots.HasValue || ap.MachHold.HasValue),
            Mode(
                "hdg",
                "HEADING",
                [
                    hdg with { Label = "HOLD" },
                    SystemsAvailability.Cell("TARGET", ap.SelectedHeadingDegrees, "000", "°"),
                ],
                ap.HeadingLock.HasValue || ap.SelectedHeadingDegrees.HasValue),
            Mode(
                "nav",
                "NAV / APR",
                [
                    nav,
                    apr,
                    gs,
                    bc,
                ],
                ap.Nav1Lock.HasValue || ap.ApproachHold.HasValue || ap.GlideslopeHold.HasValue),
            Mode("at", "AUTOTHROTTLE", [at, yd], ap.AutothrottleArm.HasValue),
        };

        return items.Where(i => i.IsAvailable || i.Rows.Any(r => r.IsAvailable)).ToList();
    }

    private static SystemsIndexedItem Mode(
        string id,
        string label,
        SystemsDisplayRow row,
        bool available) =>
        new(id, label, [row], IsAvailable: available);

    private static SystemsIndexedItem Mode(
        string id,
        string label,
        IReadOnlyList<SystemsDisplayRow> rows,
        bool available) =>
        new(id, label, rows, IsAvailable: available);

    private static SystemsFacetStatus SynthesizeStatus(AircraftAutopilot ap)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;
        const int coreExpected = 4; // master · hdg lock · sel hdg · sel alt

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

        Observe(ap.Master.Quality);
        Observe(ap.HeadingLock.Quality);
        Observe(ap.SelectedHeadingDegrees.Quality);
        Observe(ap.SelectedAltitudeFeet.Quality);

        return SystemsAvailability.Synthesize(coreKnown, coreExpected, anyStale, anyCurrent);
    }

    private static AutopilotSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new AutopilotSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            Master: u("AP MASTER"),
            FlightDirector: u("FD"),
            AltitudeHold: u("ALT HOLD"),
            VerticalSpeed: u("VS"),
            AirspeedHold: u("IAS / FLC"),
            HeadingHold: u("HDG"),
            NavLock: u("NAV"),
            ApproachHold: u("APR"),
            Backcourse: u("BC"),
            YawDamper: u("YD"),
            Autothrottle: u("A/T"),
            SelectedAltitude: u("ALT TARGET"),
            SelectedVerticalSpeed: u("VS TARGET"),
            SelectedHeading: u("HDG TARGET"),
            SelectedAirspeed: u("SPD TARGET"),
            SelectedMach: u("MACH TARGET"),
            Modes: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            TargetRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ]);
    }
}
