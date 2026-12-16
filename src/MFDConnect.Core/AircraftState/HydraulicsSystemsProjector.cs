using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure HYDRAULICS projection from <see cref="AircraftSystems.Hydraulics"/> (009.7).
/// Aircraft without hydraulics → Unavailable, never fake zeros.
/// </summary>
public static class HydraulicsSystemsProjector
{
    public static HydraulicsSystemsPresentation Project(AircraftSystems? systems)
    {
        if (systems is null)
        {
            return EmptyUnavailable();
        }

        var hyd = systems.Hydraulics;
        var circuits = BuildCircuits(hyd);
        var hasAny = circuits.Count > 0
                     || hyd.CabinAltitudeFeet.HasValue
                     || hyd.PressureDifferential.HasValue
                     || hyd.OxygenPercent.HasValue
                     || hyd.HydraulicReservoirPct.HasValue;

        var status = SynthesizeStatus(hyd, circuits.Count);
        var level = FormatPercentRow("LEVEL", hyd.HydraulicReservoirPct);
        var reservoir = FormatPercentRow("RESERVOIR", hyd.HydraulicReservoirPct);

        var overview = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            SystemsAvailability.Text(
                "CIRCUITS",
                circuits.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                isAvailable: circuits.Count > 0),
            SystemsAvailability.Cell("PRESSURE", hyd.HydraulicPressure, "0.0", "psf"),
            SystemsAvailability.Cell("PUMP", hyd.HydraulicPumpSwitch, "SW1 ON", "SW1 OFF"),
            level,
            SystemsAvailability.Cell("CABIN ALT", hyd.CabinAltitudeFeet, "0", "ft"),
            SystemsAvailability.Cell("ΔP", hyd.PressureDifferential, "0.00"),
            SystemsAvailability.Cell("OXYGEN", hyd.OxygenPercent, "0.0", "%"),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            SystemsAvailability.Text(
                "SYSTEMS BAG",
                "Present",
                isAvailable: true),
            SystemsAvailability.Text(
                "HYD PRESENT",
                hasAny ? "Yes" : "No / unsupported",
                isAvailable: hasAny),
            SystemsAvailability.Cell("PRESSURE", hyd.HydraulicPressure, "0.0", "psf"),
            SystemsAvailability.Unavailable("MAIN / AUX"),
            SystemsAvailability.Cell("PUMP STATE", hyd.HydraulicPumpSwitch, "SW1 ON", "SW1 OFF"),
            reservoir,
        };

        return new HydraulicsSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            HasAnyCircuit: circuits.Count > 0,
            Circuits: circuits,
            OverviewRows: overview,
            StatusRows: statusRows);
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildCircuits(AircraftSystemsHydraulics hyd)
    {
        if (!hyd.HydraulicPressure.HasValue && !hyd.HydraulicReservoirPct.HasValue)
        {
            return [];
        }

        // Catalogue currently exposes a single primary circuit (pressure + reservoir).
        return
        [
            new SystemsIndexedItem(
                "circuit-1",
                "CIRCUIT 1 (PRIMARY)",
                [
                    SystemsAvailability.Cell(
                        "PRESSURE",
                        hyd.HydraulicPressure,
                        "0.0",
                        "psf"),
                    SystemsAvailability.Cell("PUMP", hyd.HydraulicPumpSwitch, "SW1 ON", "SW1 OFF"),
                    FormatPercentRow("LEVEL", hyd.HydraulicReservoirPct),
                    SystemsAvailability.Text("ROLE", "Primary"),
                ],
                IsAvailable: true),
        ];
    }

    private static SystemsDisplayRow FormatPercentRow(string label, TelemetryValue<double> raw)
    {
        if (!raw.HasValue)
        {
            return SystemsAvailability.Unavailable(label, TelemetryDisplay.QualityHint(raw));
        }

        // MSFS "percent over 100" is typically 0..1; some airframes may already be 0..100.
        var format = raw.Value <= 1.0 ? "0%" : "0.0";
        var unit = raw.Value <= 1.0 ? null : "%";
        var normalized = raw.Value > 1.0 ? raw.Value / 100.0 : raw.Value;
        return SystemsAvailability.Cell(
            label,
            raw,
            format,
            unit,
            barNormalized: SystemsAvailability.BarFromUnitInterval(
                raw.Quality == TelemetryValueQuality.Stale
                    ? TelemetryValue<double>.Stale(normalized, raw.ReceivedAtUtc ?? DateTimeOffset.UtcNow)
                    : TelemetryValue<double>.Current(normalized, raw.ReceivedAtUtc ?? DateTimeOffset.UtcNow)));
    }

    private static SystemsFacetStatus SynthesizeStatus(AircraftSystemsHydraulics hyd, int circuitCount)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;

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

        Observe(hyd.HydraulicPressure.Quality);
        Observe(hyd.HydraulicReservoirPct.Quality);
        Observe(hyd.CabinAltitudeFeet.Quality);
        Observe(hyd.PressureDifferential.Quality);
        Observe(hyd.OxygenPercent.Quality);

        if (coreKnown == 0)
        {
            return SystemsFacetStatus.Unavailable;
        }

        // Single-pressure / reservoir aircraft: Available when circuit known; Partial if only pressurization crumbs.
        var expected = circuitCount > 0 ? 1 : Math.Max(coreKnown, 1);
        return SystemsAvailability.Synthesize(coreKnown >= expected ? expected : coreKnown, expected, anyStale, anyCurrent);
    }

    private static HydraulicsSystemsPresentation EmptyUnavailable() =>
        new(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            HasAnyCircuit: false,
            Circuits: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
                SystemsAvailability.Text("HYD PRESENT", "No", isAvailable: false),
            ],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ]);
}
