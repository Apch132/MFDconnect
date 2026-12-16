using System.Globalization;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure RADIO projection from <see cref="AircraftSystems.Radios"/> (009.8).
/// Missing radios / ADF / DME / IDENT stay Unavailable — never invent values.
/// Presentation rows are shaped for future active select / swap / tuning commands.
/// </summary>
public static class RadiosSystemsProjector
{
    public static RadiosSystemsPresentation Project(AircraftSystems? systems)
    {
        if (systems is null)
        {
            return EmptyUnavailable();
        }

        var radios = systems.Radios;
        var com1Act = Freq("COM1 ACT", radios.Com1ActiveMhz);
        var com1Stby = Freq("COM1 STBY", radios.Com1StandbyMhz);
        var com2Act = Freq("COM2 ACT", radios.Com2ActiveMhz);
        var com2Stby = Freq("COM2 STBY", radios.Com2StandbyMhz);
        var nav1Act = Freq("NAV1 ACT", radios.Nav1ActiveMhz);
        var nav1Stby = Freq("NAV1 STBY", radios.Nav1StandbyMhz);
        var nav2Act = Freq("NAV2 ACT", radios.Nav2ActiveMhz);
        var nav2Stby = radios.Nav2StandbyMhz.Value is >= 108 and < 118
            ? Freq("NAV2 STBY", radios.Nav2StandbyMhz) : SystemsAvailability.Unavailable("NAV2 STBY");
        var adf = SystemsAvailability.Cell("ADF", radios.AdfActiveKhz, "0.0", "kHz");
        var xpdr = XpdrCode(radios.TransponderCode);
        var ident = SystemsAvailability.Cell("IDENT", radios.TransponderIdent, "ON", "OFF");
        var xpdrState = SystemsAvailability.Cell("XPDR STATE", radios.TransponderState);
        var dme = radios.NavHasDme is not { Quality: TelemetryValueQuality.Current, Value: true } || radios.NavDmeNm.Value < 0
            ? SystemsAvailability.Unavailable("DME") : SystemsAvailability.Cell("DME", radios.NavDmeNm, "0.0", "NM");
        var status = SynthesizeStatus(radios);

        var comRadios = BuildComRadios(radios);
        var navRadios = BuildNavRadios(radios, nav2Stby);

        var overview = new List<SystemsDisplayRow>
        {
            com1Act,
            com1Stby,
            com2Act,
            com2Stby,
            nav1Act,
            nav1Stby,
            nav2Act,
            adf,
            xpdr,
            dme,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var xpdrRows = new List<SystemsDisplayRow>
        {
            xpdr,
            xpdrState,
            ident,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            com1Act,
            com1Stby,
            com2Act,
            com2Stby,
            nav1Act,
            nav1Stby,
            nav2Act,
            nav2Stby,
            adf,
            xpdr,
            xpdrState,
            ident,
            dme,
            GpsRow("GPS WP", radios.GpsNextWaypoint),
            SystemsAvailability.Cell("GPS DIST", radios.GpsDistanceNm, "0.0", "NM"),
            SystemsAvailability.Cell("GPS XTK", radios.GpsCrossTrackNm, "0.00", "NM"),
            SystemsAvailability.Text(
                "COM DETECTED",
                comRadios.Count.ToString(CultureInfo.InvariantCulture)),
            SystemsAvailability.Text(
                "NAV DETECTED",
                navRadios.Count.ToString(CultureInfo.InvariantCulture)),
        };

        return new RadiosSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            Com1Active: com1Act,
            Com1Standby: com1Stby,
            Com2Active: com2Act,
            Com2Standby: com2Stby,
            Nav1Active: nav1Act,
            Nav1Standby: nav1Stby,
            Nav2Active: nav2Act,
            Nav2Standby: nav2Stby,
            Adf: adf,
            TransponderCode: xpdr,
            TransponderIdent: ident,
            TransponderState: xpdrState,
            Dme: dme,
            ComRadios: comRadios,
            NavRadios: navRadios,
            OverviewRows: overview,
            XpdrRows: xpdrRows,
            StatusRows: statusRows);
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildComRadios(AircraftRadios radios)
    {
        var items = new List<SystemsIndexedItem>(2);
        AddRadio(items, "com1", "COM1", radios.Com1ActiveMhz, radios.Com1StandbyMhz);
        AddRadio(items, "com2", "COM2", radios.Com2ActiveMhz, radios.Com2StandbyMhz);
        return items;
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildNavRadios(
        AircraftRadios radios,
        SystemsDisplayRow nav2Standby)
    {
        var items = new List<SystemsIndexedItem>(2);
        AddRadio(items, "nav1", "NAV1", radios.Nav1ActiveMhz, radios.Nav1StandbyMhz);
        if (radios.Nav2ActiveMhz.HasValue || nav2Standby.IsAvailable)
        {
            items.Add(new SystemsIndexedItem(
                "nav2",
                "NAV2",
                [
                    Freq("ACTIVE", radios.Nav2ActiveMhz),
                    nav2Standby with { Label = "STANDBY" },
                    SystemsAvailability.Unavailable("DME"),
                ],
                IsAvailable: true));
        }
        else if (radios.Nav2StandbyMhz.HasValue)
        {
            items.Add(new SystemsIndexedItem(
                "nav2",
                "NAV2",
                [
                    SystemsAvailability.Unavailable("ACTIVE"),
                    nav2Standby with { Label = "STANDBY" },
                    SystemsAvailability.Unavailable("DME"),
                ],
                IsAvailable: false));
        }

        return items;
    }

    private static void AddRadio(
        List<SystemsIndexedItem> items,
        string id,
        string label,
        TelemetryValue<double> active,
        TelemetryValue<double> standby)
    {
        if (!active.HasValue && !standby.HasValue)
        {
            return;
        }

        items.Add(new SystemsIndexedItem(
            id,
            label,
            [
                Freq("ACTIVE", active),
                Freq("STANDBY", standby),
            ],
            IsAvailable: active.HasValue || standby.HasValue));
    }

    private static SystemsDisplayRow Freq(string label, TelemetryValue<double> value) =>
        SystemsAvailability.Cell(label, value, "0.000", "MHz");

    private static SystemsDisplayRow XpdrCode(TelemetryValue<int> value)
    {
        if (!value.HasValue)
        {
            return SystemsAvailability.Unavailable("XPDR");
        }

        var text = value.Value.ToString("D4", CultureInfo.InvariantCulture);
        return new SystemsDisplayRow(
            "XPDR",
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(value));
    }

    private static SystemsDisplayRow GpsRow(string label, TelemetryValue<string> value)
    {
        if (!value.HasValue || string.IsNullOrWhiteSpace(value.Value))
        {
            return SystemsAvailability.Unavailable(label);
        }

        return SystemsAvailability.Text(label, value.Value);
    }

    private static SystemsFacetStatus SynthesizeStatus(AircraftRadios radios)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;
        const int coreExpected = 4; // COM1 act · COM1 stby · NAV1 act · XPDR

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

        Observe(radios.Com1ActiveMhz.Quality);
        Observe(radios.Com1StandbyMhz.Quality);
        Observe(radios.Nav1ActiveMhz.Quality);
        Observe(radios.TransponderCode.Quality);

        return SystemsAvailability.Synthesize(coreKnown, coreExpected, anyStale, anyCurrent);
    }

    private static RadiosSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new RadiosSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            Com1Active: u("COM1 ACT"),
            Com1Standby: u("COM1 STBY"),
            Com2Active: u("COM2 ACT"),
            Com2Standby: u("COM2 STBY"),
            Nav1Active: u("NAV1 ACT"),
            Nav1Standby: u("NAV1 STBY"),
            Nav2Active: u("NAV2 ACT"),
            Nav2Standby: u("NAV2 STBY"),
            Adf: u("ADF"),
            TransponderCode: u("XPDR"),
            TransponderIdent: u("IDENT"),
            TransponderState: u("XPDR STATE"),
            Dme: u("DME"),
            ComRadios: [],
            NavRadios: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            XpdrRows:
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
