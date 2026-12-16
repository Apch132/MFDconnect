using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure projection helpers for INFO / SIM STATUS (009.6). Consumes AircraftState.Systems +
/// health/availability seams — never invents values.
/// </summary>
public static class SimStatusProjector
{
    public static SimStatusAvailabilityCounts CountAvailability(
        IReadOnlyDictionary<string, SimVarAvailabilityState> snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var available = 0;
        var unsupported = 0;
        var timedOut = 0;
        var faulted = 0;
        var stale = 0;
        var neverReceived = 0;

        foreach (var state in snapshot.Values)
        {
            switch (state.Status)
            {
                case SimVarAvailabilityStatus.Available:
                    available++;
                    break;
                case SimVarAvailabilityStatus.Unsupported:
                    unsupported++;
                    break;
                case SimVarAvailabilityStatus.TimedOut:
                    timedOut++;
                    break;
                case SimVarAvailabilityStatus.Faulted:
                    faulted++;
                    break;
                case SimVarAvailabilityStatus.Stale:
                    stale++;
                    break;
                default:
                    neverReceived++;
                    break;
            }
        }

        return new SimStatusAvailabilityCounts(
            Available: available,
            Unsupported: unsupported,
            TimedOut: timedOut,
            Faulted: faulted,
            Stale: stale,
            NeverReceived: neverReceived,
            Total: snapshot.Count);
    }

    public static string GroupSyntheticStatus(
        SimVarFunctionalGroup group,
        AircraftCapabilitySnapshot capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);

        if (capabilities.AvailableGroups.Contains(group))
        {
            return capabilities.PartialGroups.Contains(group) ? "Partial" : "Available";
        }

        if (capabilities.PartialGroups.Contains(group))
        {
            return "Partial";
        }

        return "Unsupported";
    }

    public static string FormatAge(TimeSpan? age)
    {
        if (age is null)
        {
            return TelemetryDisplay.Placeholder;
        }

        if (age.Value.TotalSeconds < 1)
        {
            return $"{age.Value.TotalMilliseconds:0} ms";
        }

        if (age.Value.TotalMinutes < 1)
        {
            return $"{age.Value.TotalSeconds:0.0} s";
        }

        return $"{age.Value.TotalMinutes:0.0} min";
    }

    public static string FormatEngineType(int? engineType) =>
        engineType switch
        {
            null => TelemetryDisplay.Placeholder,
            0 => "Piston",
            1 => "Jet",
            3 => "Helicopter",
            5 => "Turboprop",
            _ => engineType.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

    public static bool DetectAircraftChange(
        string? previousTitle,
        string? previousAtcId,
        string? currentTitle,
        string? currentAtcId)
    {
        if (previousTitle is null && previousAtcId is null)
        {
            return false;
        }

        return !string.Equals(previousTitle, currentTitle, StringComparison.Ordinal)
               || !string.Equals(previousAtcId, currentAtcId, StringComparison.Ordinal);
    }

    public static string SystemsFacetSummary(DomainAircraftState? state, string facetName)
    {
        if (state?.Systems is null)
        {
            return "Unavailable";
        }

        return facetName switch
        {
            "Fuel" => Summarize(
                state.Systems.Fuel.TotalQuantityGallons.HasValue,
                state.Systems.Fuel.TotalCapacityGallons.HasValue,
                state.Systems.Fuel.PercentFull.HasValue),
            "Electrical" => Summarize(
                state.Systems.Electrical.MasterBattery.HasValue,
                state.Systems.Electrical.BatteryVoltage.HasValue,
                state.Systems.Electrical.Alternator.HasValue),
            "Hydraulics" => Summarize(
                state.Systems.Hydraulics.HydraulicPressure.HasValue,
                state.Systems.Hydraulics.CabinAltitudeFeet.HasValue),
            "Gear" => Summarize(
                state.Systems.GearBrakes.GearHandleDown.HasValue,
                state.Systems.GearBrakes.ParkingBrakeSet.HasValue),
            "Autopilot" => Summarize(
                state.Systems.Autopilot.Master.HasValue,
                state.Systems.Autopilot.SelectedAltitudeFeet.HasValue),
            "Radios" => Summarize(
                state.Systems.Radios.Com1ActiveMhz.HasValue,
                state.Systems.Radios.Nav1ActiveMhz.HasValue,
                state.Systems.Radios.TransponderCode.HasValue),
            "Lighting" => Summarize(
                state.Systems.Lighting.Navigation.HasValue,
                state.Systems.Lighting.Landing.HasValue),
            "Ground" => Summarize(
                state.Systems.Ground.PushbackAttached.HasValue,
                state.Systems.Ground.ExitOpenPercent.HasValue),
            "Environment" => Summarize(
                state.Environment.AmbientTemperatureCelsius.HasValue,
                state.Environment.SeaLevelPressureMillibars.HasValue,
                state.Environment.WindVelocityKnots.HasValue),
            _ => "Unavailable",
        };
    }

    private static string Summarize(params bool[] knownFlags)
    {
        var known = knownFlags.Count(x => x);
        if (known == 0)
        {
            return "Unavailable";
        }

        return known == knownFlags.Length ? "Available" : "Partial";
    }
}

/// <summary>Counted catalogue availability statuses for INFO / SIM STATUS.</summary>
public sealed record SimStatusAvailabilityCounts(
    int Available,
    int Unsupported,
    int TimedOut,
    int Faulted,
    int Stale,
    int NeverReceived,
    int Total)
{
    public int Partial => TimedOut + Faulted + Unsupported;
}
