using System.Globalization;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Fuel;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure FUEL projection from <see cref="AircraftSystems.Fuel"/> + consumption snapshot (009.7 / 009.7A).
/// Never invents zeros; endurance/range only when estimate is available.
/// </summary>
public static class FuelSystemsProjector
{
    public static FuelSystemsPresentation Project(AircraftSystems? systems) =>
        Project(systems, consumption: null);

    public static FuelSystemsPresentation Project(
        AircraftSystems? systems,
        FuelConsumptionSnapshot? consumption)
    {
        if (systems is null)
        {
            return EmptyUnavailable();
        }

        var fuel = systems.Fuel;
        var percent = SystemsAvailability.ResolvePercent(
            fuel.PercentFull,
            fuel.TotalQuantityGallons,
            fuel.TotalCapacityGallons);
        var percentBar = SystemsAvailability.BarFromPercent(percent);

        var usable = fuel.SelectedQuantityGallons.HasValue
            ? fuel.SelectedQuantityGallons
            : TelemetryValue<double>.Unavailable(fuel.SelectedQuantityGallons.ReceivedAtUtc);

        var density = TryDensityLbPerGal(fuel);
        var instantFlowPph = ResolveInstantFlow(fuel, consumption);
        var flowDisplay = BuildFlowDisplay(instantFlowPph, density);
        var shortAvg = BuildAverageDisplay(
            "AVG SHORT",
            consumption?.ShortAverageFlowPoundsPerHour,
            density);
        var stabilizedAvg = BuildAverageDisplay(
            "AVG STABILIZED",
            consumption?.StabilizedAverageFlowPoundsPerHour,
            density);

        var estimate = consumption?.RangeEstimate
                       ?? FuelRangeEstimate.Unavailable(DateTimeOffset.UtcNow);
        var enduranceRow = BuildEnduranceRow(estimate);
        var rangeRow = BuildRangeNmRow(estimate);
        var basisRow = SystemsAvailability.Text("BASIS", estimate.Basis);
        var confidenceRow = SystemsAvailability.Text("CONFIDENCE", estimate.Confidence);
        var sampleRow = SystemsAvailability.Text(
            "SAMPLE",
            FormatDuration(estimate.SampleDuration));
        var unlimitedRow = BuildUnlimitedRow(estimate);

        var totalQty = SystemsAvailability.Cell(
            "TOTAL QTY", fuel.TotalQuantityGallons, "0.0", "gal", percentBar);
        var totalCap = SystemsAvailability.Cell(
            "TOTAL CAP", fuel.TotalCapacityGallons, "0.0", "gal");
        var percentRow = SystemsAvailability.Cell("PERCENT", percent, "0.0", "%", percentBar);
        var usableRow = SystemsAvailability.Cell("USABLE", usable, "0.0", "gal");
        var pumpRow = BuildPumpTransfer(fuel);

        var tanks = BuildTanks(fuel);
        var status = SynthesizeStatus(fuel, percent, tanks.Count);

        var overview = new List<SystemsDisplayRow>
        {
            totalQty,
            totalCap,
            percentRow,
            usableRow,
            flowDisplay,
            enduranceRow,
            rangeRow,
            SystemsAvailability.Text("TANKS", tanks.Count.ToString(CultureInfo.InvariantCulture)),
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var flowRows = new List<SystemsDisplayRow>
        {
            flowDisplay,
            shortAvg,
            stabilizedAvg,
            SystemsAvailability.Cell("WEIGHT", fuel.TotalWeightPounds, "0.0", "lb"),
            BuildDensityRow(density),
            enduranceRow,
            pumpRow,
        };

        var rangeRows = new List<SystemsDisplayRow>
        {
            usableRow,
            flowDisplay,
            shortAvg,
            stabilizedAvg,
            enduranceRow,
            rangeRow,
            basisRow,
            confidenceRow,
            sampleRow,
            unlimitedRow,
            SystemsAvailability.Text(
                "GS AVG",
                consumption?.GroundSpeedAverageKnots is { } gs
                    ? gs.ToString("0.0", CultureInfo.InvariantCulture) + " kt"
                    : TelemetryDisplay.Placeholder,
                isAvailable: consumption?.GroundSpeedAverageKnots is not null),
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            SystemsAvailability.Text("SYSTEMS BAG", "Present", isAvailable: true),
            percentRow,
            totalQty,
            totalCap,
            usableRow,
            flowDisplay,
            enduranceRow,
            rangeRow,
            unlimitedRow,
            pumpRow,
            SystemsAvailability.Text(
                "DETECTED TANKS",
                tanks.Count.ToString(CultureInfo.InvariantCulture)),
        };

        return new FuelSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            TotalQuantity: totalQty,
            TotalCapacity: totalCap,
            PercentFull: percentRow,
            UsableQuantity: usableRow,
            TotalFlow: flowDisplay,
            Endurance: enduranceRow,
            PumpTransfer: pumpRow,
            Tanks: tanks,
            OverviewRows: overview,
            FlowRows: flowRows,
            StatusRows: statusRows,
            RangeRows: rangeRows,
            InstantConsumption: flowDisplay,
            AverageShort: shortAvg,
            AverageStabilized: stabilizedAvg,
            RangeEstimate: rangeRow);
    }

    private static TelemetryValue<double> ResolveInstantFlow(
        AircraftFuel fuel,
        FuelConsumptionSnapshot? consumption)
    {
        if (consumption?.InstantFlowPoundsPerHour is { } fromTracker
            && double.IsFinite(fromTracker)
            && fromTracker >= 0.0)
        {
            var at = consumption.UpdatedAt;
            return TelemetryValue<double>.Current(fromTracker, at);
        }

        return fuel.TotalFlowPoundsPerHour;
    }

    private static SystemsDisplayRow BuildFlowDisplay(
        TelemetryValue<double> flowPph,
        double? densityLbPerGal)
    {
        if (!flowPph.HasValue)
        {
            return SystemsAvailability.Unavailable("TOTAL FLOW", TelemetryDisplay.QualityHint(flowPph), "lb/h");
        }

        var pphText = flowPph.Value.ToString("0.0", CultureInfo.InvariantCulture) + " lb/h";
        if (densityLbPerGal is { } d && d > 0.0)
        {
            var galH = flowPph.Value / d;
            if (double.IsFinite(galH) && galH >= 0.0)
            {
                pphText += " · " + galH.ToString("0.0", CultureInfo.InvariantCulture) + " gal/h";
            }
        }

        return new SystemsDisplayRow(
            "TOTAL FLOW",
            pphText,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(flowPph),
            Unit: "lb/h");
    }

    private static SystemsDisplayRow BuildAverageDisplay(
        string label,
        double? avgPph,
        double? densityLbPerGal)
    {
        if (avgPph is null || !double.IsFinite(avgPph.Value) || avgPph.Value < 0.0)
        {
            return SystemsAvailability.Unavailable(label, unit: "lb/h");
        }

        var text = avgPph.Value.ToString("0.0", CultureInfo.InvariantCulture) + " lb/h";
        if (densityLbPerGal is { } d && d > 0.0)
        {
            var galH = avgPph.Value / d;
            if (double.IsFinite(galH) && galH >= 0.0)
            {
                text += " · " + galH.ToString("0.0", CultureInfo.InvariantCulture) + " gal/h";
            }
        }

        return new SystemsDisplayRow(label, text, IsAvailable: true, Unit: "lb/h");
    }

    private static SystemsDisplayRow BuildEnduranceRow(FuelRangeEstimate estimate)
    {
        if (estimate.IsUnlimitedFuel)
        {
            return SystemsAvailability.Text("ENDURANCE", "UNLIMITED", isAvailable: true);
        }

        if (!estimate.IsAvailable || estimate.Endurance is null)
        {
            return SystemsAvailability.Unavailable("ENDURANCE", unit: "h");
        }

        var hours = estimate.Endurance.Value.TotalHours;
        var text = hours.ToString("0.00", CultureInfo.InvariantCulture) + " h";
        if (string.Equals(estimate.Confidence, FuelRangeEstimateConfidence.Estimated, StringComparison.Ordinal))
        {
            text += " (EST)";
        }

        return new SystemsDisplayRow("ENDURANCE", text, IsAvailable: true, Unit: "h");
    }

    private static SystemsDisplayRow BuildRangeNmRow(FuelRangeEstimate estimate)
    {
        if (estimate.IsUnlimitedFuel)
        {
            return SystemsAvailability.Text("RANGE", "UNLIMITED", isAvailable: true);
        }

        if (!estimate.IsAvailable || estimate.RangeNauticalMiles is null)
        {
            return SystemsAvailability.Unavailable("RANGE", unit: "NM");
        }

        var text = estimate.RangeNauticalMiles.Value.ToString("0.0", CultureInfo.InvariantCulture) + " NM";
        if (string.Equals(estimate.Confidence, FuelRangeEstimateConfidence.Estimated, StringComparison.Ordinal))
        {
            text += " (EST)";
        }

        return new SystemsDisplayRow("RANGE", text, IsAvailable: true, Unit: "NM");
    }

    private static SystemsDisplayRow BuildUnlimitedRow(FuelRangeEstimate estimate) =>
        estimate.UnlimitedKnowledge switch
        {
            UnlimitedFuelKnowledge.Unlimited =>
                SystemsAvailability.Text("UNLIMITED FUEL", "UNLIMITED", isAvailable: true),
            UnlimitedFuelKnowledge.Limited =>
                SystemsAvailability.Text("UNLIMITED FUEL", "LIMITED", isAvailable: true),
            _ => SystemsAvailability.Text("UNLIMITED FUEL", "UNKNOWN", isAvailable: false),
        };

    private static SystemsDisplayRow BuildPumpTransfer(AircraftFuel fuel)
    {
        if (fuel.AnyFuelPumpOn.HasValue)
        {
            return SystemsAvailability.Cell("PUMP", fuel.AnyFuelPumpOn, "ON", "OFF");
        }

        if (fuel.Crossfeed.HasValue)
        {
            return SystemsAvailability.Cell("CROSSFEED", fuel.Crossfeed);
        }

        return SystemsAvailability.Unavailable("PUMP / XFER");
    }

    private static SystemsDisplayRow BuildDensityRow(double? density) =>
        density is { } d && d > 0.0
            ? new SystemsDisplayRow(
                "DENSITY",
                d.ToString("0.00", CultureInfo.InvariantCulture) + " lb/gal",
                IsAvailable: true,
                Unit: "lb/gal")
            : SystemsAvailability.Unavailable("DENSITY", unit: "lb/gal");

    private static double? TryDensityLbPerGal(AircraftFuel fuel)
    {
        if (!fuel.TotalWeightPounds.HasValue || !fuel.TotalQuantityGallons.HasValue)
        {
            return null;
        }

        var weight = fuel.TotalWeightPounds.Value;
        var qty = fuel.TotalQuantityGallons.Value;
        if (!double.IsFinite(weight) || !double.IsFinite(qty) || qty <= 0.0 || weight < 0.0)
        {
            return null;
        }

        var density = weight / qty;
        return double.IsFinite(density) && density > 0.0 ? density : null;
    }

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            duration = TimeSpan.Zero;
        }

        return duration.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s";
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildTanks(AircraftFuel fuel)
    {
        var tanks = new List<SystemsIndexedItem>(3);
        TryAddTank(tanks, "left-main", "LEFT MAIN", fuel.LeftMainLevel, fuel.LeftMainQuantity);
        TryAddTank(tanks, "right-main", "RIGHT MAIN", fuel.RightMainLevel, fuel.RightMainQuantity);
        TryAddTank(tanks, "center", "CENTER", fuel.CenterLevel, fuel.CenterQuantity);
        return tanks;
    }

    private static void TryAddTank(
        List<SystemsIndexedItem> tanks,
        string id,
        string label,
        TelemetryValue<double> level,
        TelemetryValue<double> quantity)
    {
        if (!level.HasValue && !quantity.HasValue)
        {
            return;
        }

        double? bar = null;
        SystemsDisplayRow levelCell;
        if (level.HasValue)
        {
            var levelPct = level.Value <= 1.0 ? level.Value * 100.0 : level.Value;
            bar = Math.Clamp(levelPct / 100.0, 0d, 1d);
            levelCell = level.Value <= 1.0
                ? SystemsAvailability.Cell(label + " LVL", level, "0%", barNormalized: bar)
                : SystemsAvailability.Cell(label + " LVL", level, "0.0", "%", bar);
        }
        else
        {
            levelCell = SystemsAvailability.Unavailable(label + " LVL");
        }

        var qtyCell = quantity.HasValue
            ? SystemsAvailability.Cell(label + " QTY", quantity, "0.0", "gal")
            : SystemsAvailability.Unavailable("QUANTITY");

        tanks.Add(new SystemsIndexedItem(
            Id: id,
            Label: label,
            Rows:
            [
                levelCell,
                qtyCell,
                SystemsAvailability.Unavailable("CAPACITY"),
            ],
            IsAvailable: true,
            BarNormalized: bar));
    }

    private static SystemsFacetStatus SynthesizeStatus(
        AircraftFuel fuel,
        TelemetryValue<double> percent,
        int tankCount)
    {
        var coreExpected = 3; // qty · capacity · percent
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;

        void Observe(TelemetryValueQuality q, bool isCore)
        {
            if (q is TelemetryValueQuality.Current or TelemetryValueQuality.Stale)
            {
                if (isCore)
                {
                    coreKnown++;
                }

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

        Observe(fuel.TotalQuantityGallons.Quality, isCore: true);
        Observe(fuel.TotalCapacityGallons.Quality, isCore: true);
        Observe(percent.Quality, isCore: true);
        Observe(fuel.TotalWeightPounds.Quality, isCore: false);
        Observe(fuel.LeftMainLevel.Quality, isCore: false);
        Observe(fuel.RightMainLevel.Quality, isCore: false);
        Observe(fuel.CenterLevel.Quality, isCore: false);
        Observe(fuel.SelectedQuantityGallons.Quality, isCore: false);
        Observe(fuel.TotalFlowPoundsPerHour.Quality, isCore: false);

        _ = tankCount;
        return SystemsAvailability.Synthesize(coreKnown, coreExpected, anyStale, anyCurrent);
    }

    private static FuelSystemsPresentation EmptyUnavailable()
    {
        var unavailable = SystemsAvailability.Unavailable;
        return new FuelSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: SystemsAvailability.Label(SystemsFacetStatus.Unavailable),
            TotalQuantity: unavailable("TOTAL QTY"),
            TotalCapacity: unavailable("TOTAL CAP"),
            PercentFull: unavailable("PERCENT"),
            UsableQuantity: unavailable("USABLE"),
            TotalFlow: unavailable("TOTAL FLOW"),
            Endurance: unavailable("ENDURANCE"),
            PumpTransfer: unavailable("PUMP / XFER"),
            Tanks: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            FlowRows:
            [
                unavailable("TOTAL FLOW"),
                unavailable("ENDURANCE"),
            ],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            RangeRows:
            [
                unavailable("RANGE"),
                unavailable("ENDURANCE"),
                SystemsAvailability.Text("UNLIMITED FUEL", "UNKNOWN", isAvailable: false),
            ],
            InstantConsumption: unavailable("TOTAL FLOW"),
            AverageShort: unavailable("AVG SHORT"),
            AverageStabilized: unavailable("AVG STABILIZED"),
            RangeEstimate: unavailable("RANGE"));
    }
}
