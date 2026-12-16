using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure GEAR / BRAKES projection from Systems + flight phase (009.7).
/// Positions / brakes adapt to partial airframes; missing stay Unavailable.
/// </summary>
public static class GearSystemsProjector
{
    public static GearSystemsPresentation Project(DomainAircraftState? state)
    {
        if (state?.Systems is null)
        {
            return EmptyUnavailable();
        }

        var gear = state.Systems.GearBrakes;
        var dynamics = state.Systems.Dynamics;
        var surface = state.FlightPhase.SurfaceState;

        var handle = SystemsAvailability.Cell("GEAR HANDLE", gear.GearHandleDown, "DOWN", "UP");
        var parking = SystemsAvailability.Cell("PARKING BRK", gear.ParkingBrakeSet, "SET", "OFF");
        var antiskid = SystemsAvailability.Cell("ANTISKID", gear.AntiskidActive, "ON", "OFF");
        var warning = gear.GearWarning is { Quality: TelemetryValueQuality.Current, Value: >= 0 and <= 4 } w
            ? SystemsAvailability.Text("GEAR WARN", w.Value switch
                { 0 => "NONE", 1 => "UP", 2 => "AMPH UP", 3 => "AMPH DOWN", _ => "GND HANDLE UP" })
            : SystemsAvailability.Unavailable("GEAR WARN");
        var brakeLeftNormalized = NormalizePercent(gear.BrakeLeftPct);
        var brakeRightNormalized = NormalizePercent(gear.BrakeRightPct);
        var brakeLeft = SystemsAvailability.Cell(
            "BRAKE L",
            gear.BrakeLeftPct,
            gear.BrakeLeftPct is { HasValue: true, Value: <= 1.0 } ? "0%" : "0.0",
            barNormalized: SystemsAvailability.BarFromUnitInterval(brakeLeftNormalized));
        var brakeRight = SystemsAvailability.Cell(
            "BRAKE R",
            gear.BrakeRightPct,
            gear.BrakeRightPct is { HasValue: true, Value: <= 1.0 } ? "0%" : "0.0",
            barNormalized: SystemsAvailability.BarFromUnitInterval(brakeRightNormalized));
        var spoilersNormalized = NormalizePercent(dynamics.SpoilersHandlePercent);
        var spoilers = SystemsAvailability.Cell(
            "SPOILERS",
            dynamics.SpoilersHandlePercent,
            dynamics.SpoilersHandlePercent is { HasValue: true, Value: <= 1.0 } ? "0%" : "0.0",
            barNormalized: SystemsAvailability.BarFromUnitInterval(spoilersNormalized));
        var flapsNormalized = NormalizePercent(dynamics.FlapsHandlePercent);
        var flaps = SystemsAvailability.Cell("FLAPS CMD", flapsNormalized, "0%",
            barNormalized: SystemsAvailability.BarFromUnitInterval(flapsNormalized));
        var onGround = FormatSurface(surface);

        var legs = BuildLegs(gear);
        var global = BuildGlobalState(gear, legs);
        var status = SynthesizeStatus(gear, surface, dynamics.SpoilersHandlePercent);

        var overview = new List<SystemsDisplayRow>
        {
            global,
            handle,
            parking,
            onGround,
            spoilers,
            flaps,
            brakeLeft,
            brakeRight,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            SystemsAvailability.Text(
                "LEGS",
                legs.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };

        // The dedicated BRAKES page renders rows in pairs, left to right.
        // Keep the two wheel brakes together in their physical order.
        var brakeRows = new List<SystemsDisplayRow>
        {
            brakeLeft,
            brakeRight,
            parking,
            antiskid,
            spoilers,
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            global,
            handle,
            warning,
            parking,
            onGround,
            SystemsAvailability.Text(
                "POSITIONS",
                legs.Count > 0 ? $"{legs.Count} reported" : "None",
                isAvailable: legs.Count > 0),
        };

        return new GearSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            GlobalState: global,
            GearHandle: handle,
            GearWarning: warning,
            ParkingBrake: parking,
            BrakeLeft: brakeLeft,
            BrakeRight: brakeRight,
            Spoilers: spoilers,
            OnGround: onGround,
            Legs: legs,
            OverviewRows: overview,
            BrakeRows: brakeRows,
            StatusRows: statusRows);
    }

    private static SystemsDisplayRow FormatSurface(TelemetryValue<AircraftSurfaceState> surface)
    {
        if (!surface.HasValue)
        {
            return SystemsAvailability.Unavailable("WOW / GND", TelemetryDisplay.QualityHint(surface));
        }

        var text = surface.Value switch
        {
            AircraftSurfaceState.OnGround => "GND",
            AircraftSurfaceState.Airborne => "AIR",
            _ => "UNK",
        };
        return new SystemsDisplayRow(
            "WOW / GND",
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(surface));
    }

    private static TelemetryValue<double> NormalizePercent(TelemetryValue<double> raw)
    {
        if (!raw.HasValue)
        {
            return raw;
        }

        // Spoilers may arrive as 0..1 or 0..100 depending on mapping.
        var v = raw.Value > 1.0 ? raw.Value / 100.0 : raw.Value;
        return raw.Quality == TelemetryValueQuality.Stale
            ? TelemetryValue<double>.Stale(v, raw.ReceivedAtUtc ?? DateTimeOffset.UtcNow)
            : TelemetryValue<double>.Current(v, raw.ReceivedAtUtc ?? DateTimeOffset.UtcNow);
    }

    private static IReadOnlyList<SystemsIndexedItem> BuildLegs(AircraftGearBrakes gear)
    {
        var legs = new List<SystemsIndexedItem>(3);
        TryAddLeg(legs, "nose", "NOSE / CENTER", gear.GearCenterPosition);
        TryAddLeg(legs, "left", "LEFT", gear.GearLeftPosition);
        TryAddLeg(legs, "right", "RIGHT", gear.GearRightPosition);
        return legs;
    }

    private static void TryAddLeg(
        List<SystemsIndexedItem> legs,
        string id,
        string label,
        TelemetryValue<double> position)
    {
        if (!position.HasValue)
        {
            return;
        }

        var normalized = position.Value > 1.0 ? position.Value / 100.0 : position.Value;
        var bar = Math.Clamp(normalized, 0d, 1d);
        var state = bar >= 0.9 ? "DOWN" : bar <= 0.1 ? "UP" : "TRANSIT";

        legs.Add(new SystemsIndexedItem(
            id,
            label,
            [
                SystemsAvailability.Text("STATE", state),
                SystemsAvailability.Cell(
                    "POSITION",
                    position,
                    position.Value <= 1.0 ? "0%" : "0.0",
                    barNormalized: bar),
            ],
            IsAvailable: true,
            BarNormalized: bar));
    }

    private static SystemsDisplayRow BuildGlobalState(
        AircraftGearBrakes gear,
        IReadOnlyList<SystemsIndexedItem> legs)
    {
        if (legs.Count == 0)
        {
            if (gear.GearHandleDown.HasValue)
            {
                return SystemsAvailability.Cell("GEAR STATE", gear.GearHandleDown, "DOWN", "UP");
            }

            return SystemsAvailability.Unavailable("GEAR STATE");
        }

        var downs = 0;
        var ups = 0;
        var transit = 0;
        foreach (var leg in legs)
        {
            var state = leg.Rows.FirstOrDefault(r => r.Label == "STATE")?.ValueText;
            switch (state)
            {
                case "DOWN":
                    downs++;
                    break;
                case "UP":
                    ups++;
                    break;
                default:
                    transit++;
                    break;
            }
        }

        var text = transit > 0
            ? "TRANSIT"
            : downs == legs.Count
                ? "ALL DOWN"
                : ups == legs.Count
                    ? "ALL UP"
                    : "MIXED";

        return SystemsAvailability.Text("GEAR STATE", text);
    }

    private static SystemsFacetStatus SynthesizeStatus(
        AircraftGearBrakes gear,
        TelemetryValue<AircraftSurfaceState> surface,
        TelemetryValue<double> spoilers)
    {
        var coreKnown = 0;
        var anyStale = false;
        var anyCurrent = false;
        const int coreExpected = 3; // handle · parking · at least one position OR surface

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

        Observe(gear.GearHandleDown.Quality);
        Observe(gear.ParkingBrakeSet.Quality);
        var anyPosition = gear.GearCenterPosition.HasValue
                          || gear.GearLeftPosition.HasValue
                          || gear.GearRightPosition.HasValue;
        if (anyPosition)
        {
            Observe(
                gear.GearCenterPosition.HasValue
                    ? gear.GearCenterPosition.Quality
                    : gear.GearLeftPosition.HasValue
                        ? gear.GearLeftPosition.Quality
                        : gear.GearRightPosition.Quality);
        }
        else
        {
            Observe(surface.Quality);
        }

        _ = spoilers;
        var expected = coreKnown == 0 ? coreExpected : Math.Max(coreKnown, 2);
        return SystemsAvailability.Synthesize(coreKnown, expected, anyStale, anyCurrent);
    }

    private static GearSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new GearSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            GlobalState: u("GEAR STATE"),
            GearHandle: u("GEAR HANDLE"),
            GearWarning: u("GEAR WARN"),
            ParkingBrake: u("PARKING BRK"),
            BrakeLeft: u("BRAKE L"),
            BrakeRight: u("BRAKE R"),
            Spoilers: u("SPOILERS"),
            OnGround: u("WOW / GND"),
            Legs: [],
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ],
            BrakeRows:
            [
                u("BRAKE L"),
                u("BRAKE R"),
                u("PARKING BRK"),
            ],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("SYSTEMS BAG", "Missing", isAvailable: false),
            ]);
    }
}
