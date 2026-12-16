using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure ELECTRICAL projection from <see cref="AircraftSystems.Electrical"/> (009.7).
/// Bus/circuit counts adapt to exposed cells; missing domains stay Unavailable.
/// </summary>
public static class ElectricalSystemsProjector
{
    public static ElectricalSystemsPresentation Project(AircraftSystems? systems)
    {
        if (systems is null)
        {
            return EmptyUnavailable();
        }

        var elec = systems.Electrical;
        var master = SystemsAvailability.Cell("BATT MASTER", elec.MasterBattery, "ON", "OFF");
        var alt = SystemsAvailability.Cell("ALTERNATOR", elec.Alternator, "ON", "OFF");
        var battV = SystemsAvailability.Cell("BATT VOLT", elec.BatteryVoltage, "0.0", "V");
        var busV = SystemsAvailability.Cell("BUS VOLT", elec.MainBusVoltage, "0.0", "V");
        var current = SystemsAvailability.Cell("CURRENT / LOAD", elec.BatteryLoad, "0.0", "A");
        var extOn = SystemsAvailability.Cell("EXT PWR", elec.ExternalPowerOn, "ON", "OFF");
        var extAvail = SystemsAvailability.Cell("GPU AVAIL", elec.ExternalPowerAvailable, "YES", "NO");
        var avionics = SystemsAvailability.Cell("AVIONICS", elec.AvionicsMaster, "ON", "OFF");

        var sources = BuildSources(elec);
        var buses = BuildBuses(elec);
        var status = SynthesizeStatus(elec);

        var overview = new List<SystemsDisplayRow>
        {
            master,
            alt,
            battV,
            busV,
            current,
            extOn,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            SystemsAvailability.Text(
                "ACTIVE SOURCES",
                CountActiveSources(elec).ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            master,
            alt,
            avionics,
            battV,
            busV,
            current,
            extOn,
            extAvail,
            SystemsAvailability.Text(
                "BUSES DETECTED",
                buses.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            SystemsAvailability.Text(
                "FAULTS",
                status is SystemsFacetStatus.Unavailable or SystemsFacetStatus.Stale
                    ? SystemsAvailability.Label(status)
                    : "None reported"),
        };

        return new ElectricalSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            MasterBattery: master,
            Alternator: alt,
            BatteryVoltage: battV,
            BusVoltage: busV,
            CurrentLoad: current,
            ExternalPower: extOn,
            ExternalAvailable: extAvail,
            Sources: sources,
            Buses: buses,
            OverviewRows: overview,
            StatusRows: statusRows);
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildSources(AircraftElectrical elec)
    {
        var items = new List<SystemsIndexedItem>(4);
        AddSource(items, "battery", "BATTERY", elec.MasterBattery, elec.BatteryVoltage);
        AddSource(items, "alternator", "ALTERNATOR / GEN", elec.Alternator, TelemetryValue<double>.NeverReceived());
        if (elec.ExternalPowerOn.HasValue || elec.ExternalPowerAvailable.HasValue)
        {
            items.Add(new SystemsIndexedItem(
                "external",
                "EXTERNAL / GPU",
                [
                    SystemsAvailability.Cell("ON", elec.ExternalPowerOn, "ON", "OFF"),
                    SystemsAvailability.Cell("AVAILABLE", elec.ExternalPowerAvailable, "YES", "NO"),
                ],
                IsAvailable: elec.ExternalPowerOn.HasValue || elec.ExternalPowerAvailable.HasValue));
        }

        return items;
    }

    private static void AddSource(
        List<SystemsIndexedItem> items,
        string id,
        string label,
        TelemetryValue<bool> active,
        TelemetryValue<double> voltage)
    {
        if (!active.HasValue && !voltage.HasValue)
        {
            return;
        }

        var rows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Cell("STATE", active, "ON", "OFF"),
        };
        if (voltage.HasValue)
        {
            rows.Add(SystemsAvailability.Cell("VOLT", voltage, "0.0", "V"));
        }
        else
        {
            rows.Add(SystemsAvailability.Unavailable("VOLT"));
        }

        items.Add(new SystemsIndexedItem(id, label, rows, IsAvailable: active.HasValue || voltage.HasValue));
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildBuses(AircraftElectrical elec)
    {
        var buses = new List<SystemsIndexedItem>(2);
        if (elec.MainBusVoltage.HasValue || elec.MasterBattery.HasValue)
        {
            buses.Add(new SystemsIndexedItem(
                "main",
                "MAIN BUS",
                [
                    SystemsAvailability.Cell("VOLT", elec.MainBusVoltage, "0.0", "V"),
                    SystemsAvailability.Cell("AVIONICS", elec.AvionicsMaster, "ON", "OFF"),
                ],
                IsAvailable: elec.MainBusVoltage.HasValue || elec.AvionicsMaster.HasValue));
        }

        return buses;
    }

    private static int CountActiveSources(AircraftElectrical elec)
    {
        var n = 0;
        if (elec.MasterBattery is { HasValue: true, Value: true })
        {
            n++;
        }

        if (elec.Alternator is { HasValue: true, Value: true })
        {
            n++;
        }

        if (elec.ExternalPowerOn is { HasValue: true, Value: true })
        {
            n++;
        }

        return n;
    }

    private static SystemsFacetStatus SynthesizeStatus(AircraftElectrical elec)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;
        const int coreExpected = 4; // master · alt · batt V · bus V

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

        Observe(elec.MasterBattery.Quality);
        Observe(elec.Alternator.Quality);
        Observe(elec.BatteryVoltage.Quality);
        Observe(elec.MainBusVoltage.Quality);

        return SystemsAvailability.Synthesize(coreKnown, coreExpected, anyStale, anyCurrent);
    }

    private static ElectricalSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new ElectricalSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            MasterBattery: u("BATT MASTER"),
            Alternator: u("ALTERNATOR"),
            BatteryVoltage: u("BATT VOLT"),
            BusVoltage: u("BUS VOLT"),
            CurrentLoad: u("CURRENT / LOAD"),
            ExternalPower: u("EXT PWR"),
            ExternalAvailable: u("GPU AVAIL"),
            Sources: [],
            Buses: [],
            OverviewRows:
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
