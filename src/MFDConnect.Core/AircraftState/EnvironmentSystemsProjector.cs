using System.Globalization;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure ENVIRONMENT projection from <see cref="AircraftEnvironmentGroup"/> + time/altitude/speeds (010.0).
/// Never invents zeros — missing cells stay Unavailable. Density altitude and WCA are derived only when inputs exist.
/// </summary>
public static class EnvironmentSystemsProjector
{
    public static EnvironmentSystemsPresentation Project(DomainAircraftState? state)
    {
        if (state is null)
        {
            return EmptyUnavailable();
        }

        var env = state.Environment;
        var time = state.Time;
        var alt = state.Altitude;
        var speeds = state.Speeds;
        var attitude = state.Attitude;

        var oat = SystemsAvailability.Cell("OAT", env.AmbientTemperatureCelsius, "0.0", "°C");
        var sat = SystemsAvailability.Unavailable("SAT");
        var pressure = SystemsAvailability.Cell("PRESSURE / QNH", env.SeaLevelPressureMillibars, "0.00", "mb");
        var altimeter = SystemsAvailability.Cell("ALTIMETER", env.AltimeterSettingMillibars, "0.00", "mb");
        var densityAlt = ProjectDensityAltitude(env, alt);

        var windDir = SystemsAvailability.Cell("WIND DIR", env.WindDirectionDegreesTrue, "000", "°");
        var windSpd = SystemsAvailability.Cell("WIND SPD", env.WindVelocityKnots, "0.0", "kt");
        var windX = SystemsAvailability.Cell("WIND X", env.WindXKnots, "0.0", "kt");
        var windY = SystemsAvailability.Cell("WIND Y", env.WindYKnots, "0.0", "kt");
        var windZ = SystemsAvailability.Cell("WIND Z", env.WindZKnots, "0.0", "kt");
        var gusts = SystemsAvailability.Unavailable("GUSTS");
        var wca = ProjectWindCorrection(
            attitude.HeadingTrueDegrees,
            env.WindDirectionDegreesTrue,
            env.WindVelocityKnots,
            speeds.TrueAirspeedKnots);

        var visibility = ProjectVisibility(env.VisibilityMeters);
        var cloudCover = SystemsAvailability.Unavailable("CLOUD COVER");
        var cloudBase = SystemsAvailability.Unavailable("CLOUD BASE");
        var precip = ProjectPrecipitation(env.PrecipRate, env.PrecipState);
        var turbulence = SystemsAvailability.Unavailable("TURBULENCE");
        var icing = SystemsAvailability.Cell("ICING", env.StructuralIcePercent, "0.0", "%");
        var inCloud = SystemsAvailability.Cell("IN CLOUD", env.InCloud, "YES", "NO");
        var conditions = ProjectGeneralConditions(env);

        var zulu = ProjectClock("UTC / ZULU", time.ZuluTime);
        var local = ProjectClock("LOCAL", time.LocalTime);
        var sunrise = SystemsAvailability.Unavailable("SUNRISE");
        var sunset = SystemsAvailability.Unavailable("SUNSET");
        // Prefer Unavailable without sunrise/sunset — coarse hour heuristics are not honest enough.
        var dayNight = SystemsAvailability.Unavailable("DAY / NIGHT");

        var status = SynthesizeStatus(env, time);

        var overview = new List<SystemsDisplayRow>
        {
            oat,
            pressure,
            windDir,
            windSpd,
            visibility,
            conditions,
            zulu,
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
        };

        var atmosphereRows = new List<SystemsDisplayRow>
        {
            oat,
            sat,
            pressure,
            altimeter,
            densityAlt,
        };

        var windRows = new List<SystemsDisplayRow>
        {
            windDir,
            windSpd,
            windX,
            windY,
            windZ,
            gusts,
            wca,
        };

        var weatherRows = new List<SystemsDisplayRow>
        {
            visibility,
            cloudCover,
            cloudBase,
            precip,
            turbulence,
            icing,
            inCloud,
            conditions,
        };

        var timeRows = new List<SystemsDisplayRow>
        {
            zulu,
            local,
            sunrise,
            sunset,
            dayNight,
        };

        var statusRows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("STATUS", SystemsAvailability.Label(status)),
            oat,
            pressure,
            windSpd,
            visibility,
            conditions,
            zulu,
            densityAlt,
            wca,
        };

        return new EnvironmentSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            OutsideAirTemperature: oat,
            StaticAirTemperature: sat,
            SeaLevelPressure: pressure,
            AltimeterSetting: altimeter,
            DensityAltitude: densityAlt,
            WindDirection: windDir,
            WindVelocity: windSpd,
            WindX: windX,
            WindY: windY,
            WindZ: windZ,
            Gusts: gusts,
            WindCorrection: wca,
            Visibility: visibility,
            CloudCover: cloudCover,
            CloudBase: cloudBase,
            Precipitation: precip,
            Turbulence: turbulence,
            Icing: icing,
            InCloud: inCloud,
            GeneralConditions: conditions,
            ZuluTime: zulu,
            LocalTime: local,
            Sunrise: sunrise,
            Sunset: sunset,
            DayNight: dayNight,
            OverviewRows: overview,
            AtmosphereRows: atmosphereRows,
            WindRows: windRows,
            WeatherRows: weatherRows,
            TimeRows: timeRows,
            StatusRows: statusRows);
    }

    private static SystemsDisplayRow ProjectDensityAltitude(
        AircraftEnvironmentGroup env,
        AircraftAltitudeGroup alt)
    {
        if (!env.AmbientTemperatureCelsius.HasValue)
        {
            return SystemsAvailability.Unavailable("DENSITY ALT");
        }

        double? pressureAltitude = null;
        if (alt.PressureAltitudeFeet.HasValue)
        {
            pressureAltitude = alt.PressureAltitudeFeet.Value;
        }
        else if (alt.IndicatedAltitudeFeet.HasValue && env.SeaLevelPressureMillibars.HasValue)
        {
            // Approximate PA from indicated + QNH (rule of thumb ~30 ft / mb).
            pressureAltitude = alt.IndicatedAltitudeFeet.Value
                               + 30.0 * (1013.25 - env.SeaLevelPressureMillibars.Value);
        }

        if (pressureAltitude is not { } pa || !double.IsFinite(pa))
        {
            return SystemsAvailability.Unavailable("DENSITY ALT");
        }

        var oat = env.AmbientTemperatureCelsius.Value;
        var isa = 15.0 - 1.98 * (pa / 1000.0);
        var densityAltitude = pa + 120.0 * (oat - isa);
        if (!double.IsFinite(densityAltitude))
        {
            return SystemsAvailability.Unavailable("DENSITY ALT");
        }

        var stale = env.AmbientTemperatureCelsius.Quality == TelemetryValueQuality.Stale
                    || alt.PressureAltitudeFeet.Quality == TelemetryValueQuality.Stale
                    || alt.IndicatedAltitudeFeet.Quality == TelemetryValueQuality.Stale
                    || env.SeaLevelPressureMillibars.Quality == TelemetryValueQuality.Stale;

        return new SystemsDisplayRow(
            "DENSITY ALT",
            string.Create(CultureInfo.InvariantCulture, $"{densityAltitude:0} ft"),
            IsAvailable: true,
            QualityHint: stale ? "Stale" : "Current",
            Unit: "ft");
    }

    /// <summary>Same WCA formula as <see cref="NavigationSystemsProjector"/> wind correction.</summary>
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
            return SystemsAvailability.Unavailable("WCA");
        }

        var relativeRad = DegreesToRadians(NormalizeHeading(windDirTrue.Value - headingTrue.Value));
        var ratio = windSpeed.Value / tas.Value * Math.Sin(relativeRad);
        if (Math.Abs(ratio) > 1.0)
        {
            return SystemsAvailability.Unavailable("WCA");
        }

        var wca = RadiansToDegrees(Math.Asin(ratio));
        if (!double.IsFinite(wca))
        {
            return SystemsAvailability.Unavailable("WCA");
        }

        var sign = wca >= 0 ? "+" : string.Empty;
        return new SystemsDisplayRow(
            "WCA",
            string.Create(CultureInfo.InvariantCulture, $"{sign}{wca:0.0} °"),
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(windSpeed),
            Unit: "°");
    }

    private static SystemsDisplayRow ProjectVisibility(TelemetryValue<double> meters)
    {
        if (!meters.HasValue)
        {
            return SystemsAvailability.Unavailable("VISIBILITY");
        }

        var m = meters.Value;
        string text;
        if (m >= 1000.0)
        {
            text = string.Create(CultureInfo.InvariantCulture, $"{m / 1000.0:0.0} km");
        }
        else
        {
            text = string.Create(CultureInfo.InvariantCulture, $"{m:0} m");
        }

        return new SystemsDisplayRow(
            "VISIBILITY",
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(meters));
    }

    private static SystemsDisplayRow ProjectPrecipitation(
        TelemetryValue<double> rate,
        TelemetryValue<double> state)
    {
        if (!rate.HasValue && !state.HasValue)
        {
            return SystemsAvailability.Unavailable("PRECIPITATION");
        }

        if (rate.HasValue && rate.Value <= 0.001 && (!state.HasValue || state.Value < 0.5))
        {
            return new SystemsDisplayRow(
                "PRECIPITATION",
                "None",
                IsAvailable: true,
                QualityHint: TelemetryDisplay.QualityHint(rate));
        }

        if (rate.HasValue)
        {
            return new SystemsDisplayRow(
                "PRECIPITATION",
                string.Create(CultureInfo.InvariantCulture, $"{rate.Value:0.00} mm/h"),
                IsAvailable: true,
                QualityHint: TelemetryDisplay.QualityHint(rate));
        }

        return new SystemsDisplayRow(
            "PRECIPITATION",
            string.Create(CultureInfo.InvariantCulture, $"State {state.Value:0}"),
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(state));
    }

    private static SystemsDisplayRow ProjectGeneralConditions(AircraftEnvironmentGroup env)
    {
        var parts = new List<string>(3);
        if (env.InCloud is { HasValue: true, Value: true })
        {
            parts.Add("In cloud");
        }

        if (env.PrecipRate is { HasValue: true, Value: > 0.001 }
            || env.PrecipState is { HasValue: true, Value: >= 0.5 })
        {
            parts.Add("Precip");
        }

        if (env.VisibilityMeters.HasValue)
        {
            var m = env.VisibilityMeters.Value;
            parts.Add(m < 1000 ? "Low vis" : m < 5000 ? "Reduced vis" : "Clear vis");
        }

        if (parts.Count == 0)
        {
            return SystemsAvailability.Unavailable("CONDITIONS");
        }

        return SystemsAvailability.Text("CONDITIONS", string.Join(" · ", parts));
    }

    private static SystemsDisplayRow ProjectClock(string label, TelemetryValue<DateTimeOffset> clock)
    {
        if (!clock.HasValue)
        {
            return SystemsAvailability.Unavailable(label);
        }

        return new SystemsDisplayRow(
            label,
            clock.Value.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(clock));
    }

    private static SystemsFacetStatus SynthesizeStatus(
        AircraftEnvironmentGroup env,
        AircraftTime time)
    {
        var qualities = new[]
        {
            env.AmbientTemperatureCelsius.Quality,
            env.SeaLevelPressureMillibars.Quality,
            env.WindVelocityKnots.Quality,
            env.WindDirectionDegreesTrue.Quality,
            time.ZuluTime.Quality,
        };
        return SystemsAvailability.SynthesizeFromQualities(qualities, coreExpected: 5);
    }

    private static EnvironmentSystemsPresentation EmptyUnavailable()
    {
        var u = SystemsAvailability.Unavailable;
        return new EnvironmentSystemsPresentation(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: "Unavailable",
            OutsideAirTemperature: u("OAT"),
            StaticAirTemperature: u("SAT"),
            SeaLevelPressure: u("PRESSURE / QNH"),
            AltimeterSetting: u("ALTIMETER"),
            DensityAltitude: u("DENSITY ALT"),
            WindDirection: u("WIND DIR"),
            WindVelocity: u("WIND SPD"),
            WindX: u("WIND X"),
            WindY: u("WIND Y"),
            WindZ: u("WIND Z"),
            Gusts: u("GUSTS"),
            WindCorrection: u("WCA"),
            Visibility: u("VISIBILITY"),
            CloudCover: u("CLOUD COVER"),
            CloudBase: u("CLOUD BASE"),
            Precipitation: u("PRECIPITATION"),
            Turbulence: u("TURBULENCE"),
            Icing: u("ICING"),
            InCloud: u("IN CLOUD"),
            GeneralConditions: u("CONDITIONS"),
            ZuluTime: u("UTC / ZULU"),
            LocalTime: u("LOCAL"),
            Sunrise: u("SUNRISE"),
            Sunset: u("SUNSET"),
            DayNight: u("DAY / NIGHT"),
            OverviewRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ],
            AtmosphereRows: [u("OAT"), u("SAT"), u("PRESSURE / QNH"), u("ALTIMETER"), u("DENSITY ALT")],
            WindRows: [u("WIND DIR"), u("WIND SPD"), u("WIND X"), u("WIND Y"), u("WIND Z"), u("GUSTS"), u("WCA")],
            WeatherRows:
            [
                u("VISIBILITY"), u("CLOUD COVER"), u("CLOUD BASE"), u("PRECIPITATION"),
                u("TURBULENCE"), u("ICING"), u("IN CLOUD"), u("CONDITIONS"),
            ],
            TimeRows: [u("UTC / ZULU"), u("LOCAL"), u("SUNRISE"), u("SUNSET"), u("DAY / NIGHT")],
            StatusRows:
            [
                SystemsAvailability.Text("STATUS", "Unavailable"),
                SystemsAvailability.Text("AIRCRAFT STATE", "Missing", isAvailable: false),
            ]);
    }

    private static double NormalizeHeading(double degrees)
    {
        var h = degrees % 360.0;
        if (h < 0)
        {
            h += 360.0;
        }

        return h;
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);

    private static double RadiansToDegrees(double radians) => radians * (180.0 / Math.PI);
}
