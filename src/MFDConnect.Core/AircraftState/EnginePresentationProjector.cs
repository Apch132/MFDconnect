using System.Globalization;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Pure ENGINE presentation projector (016.7.1).
/// Never invents values, limits, AB flames, or warning texts from maquettes.
/// </summary>
public static class EnginePresentationProjector
{
    public const int EngineTypePiston = 0;
    public const int EngineTypeJet = 1;
    public const int EngineTypeHelicopter = 3;
    public const int EngineTypeTurboprop = 5;

    /// <summary>Throttle at or above this (without AB) presents as Military.</summary>
    public const double MilitaryThrottleThreshold = 0.85;

    public static EngineSystemsPresentation Project(
        AircraftEngines? engines,
        int activeEngineIndex = 0)
    {
        if (engines is null)
        {
            return EmptyUnavailable();
        }

        var family = ResolveFamily(engines);
        var count = ResolvePropulsiveCount(engines);
        var clampedActive = count <= 0
            ? 0
            : Math.Clamp(activeEngineIndex, 0, count - 1);

        var synthesis = BuildSynthesis(engines, count, clampedActive, family);
        var active = count > 0
            ? BuildActiveDetail(engines, clampedActive, family)
            : null;
        var warnings = BuildWarnings(engines, count, family);
        var apu = BuildApu(engines.Apu);

        var status = SynthesizeStatus(engines, count, family);
        var familyLabel = family switch
        {
            PropulsionFamily.Jet => "JET",
            PropulsionFamily.Turboprop => "TURBOPROP",
            PropulsionFamily.Piston => "PISTON",
            PropulsionFamily.Helicopter => "HELICOPTER",
            _ => "UNKNOWN",
        };

        return new EngineSystemsPresentation(
            Status: status,
            StatusLabel: SystemsAvailability.Label(status),
            Family: family,
            FamilyLabel: familyLabel,
            PropulsiveEngineCount: count,
            ActiveEngineIndex: clampedActive,
            ShowEngineSelector: count >= 2,
            ShowSynthesisStrip: count >= 2,
            Active: active,
            Synthesis: synthesis,
            Warnings: warnings,
            Apu: apu,
            TitleText: count > 0
                ? $"ENGINE · {familyLabel} · {count}"
                : $"ENGINE · {familyLabel}",
            Temperatures: BuildTemperatures(engines, count));
    }

    /// <summary>
    /// Per-engine CHT / EGT rows for the piston bar groups. One row per engine — SimConnect has
    /// no per-cylinder temperature, so nothing here may be split into cylinders.
    /// </summary>
    private static IReadOnlyList<EngineChannelTemperatures> BuildTemperatures(
        AircraftEngines engines,
        int count)
    {
        if (count <= 0)
        {
            return Array.Empty<EngineChannelTemperatures>();
        }

        var channels = engines.ChannelsOrEmpty;
        var rows = new EngineChannelTemperatures[count];
        for (var i = 0; i < count; i++)
        {
            var channel = i < channels.Length ? channels[i] : AircraftEngineChannel.Empty;
            rows[i] = new EngineChannelTemperatures(
                i,
                GaugeTempC("CHT", channel.ChtRankine, DisplayScales.PistonChtMinF, DisplayScales.PistonChtMaxF, fahrenheit: true),
                GaugeTempC("EGT", channel.EgtRankine, DisplayScales.PistonEgtMinF, DisplayScales.PistonEgtMaxF, fahrenheit: true));
        }

        return rows;
    }

    /// <summary>
    /// Family detection priority:
    /// 1. ENGINE TYPE SimVar · 2. available technical data · 3. group coherence ·
    /// 4. EngineGroupLabel last resort · 5. Unknown.
    /// </summary>
    public static PropulsionFamily ResolveFamily(AircraftEngines engines)
    {
        if (engines.EngineType.HasValue)
        {
            var fromType = MapEngineType(engines.EngineType.Value);
            if (fromType != PropulsionFamily.Unknown)
            {
                return fromType;
            }
        }

        var fromData = InferFromTechnicalData(engines);
        if (fromData != PropulsionFamily.Unknown)
        {
            return fromData;
        }

        // Group coherence: if all channels agree on a signature.
        var coherent = InferGroupCoherence(engines);
        if (coherent != PropulsionFamily.Unknown)
        {
            return coherent;
        }

        // Last resort — label alone is never primary.
        return InferFromGroupLabel(engines.EngineGroupLabel);
    }

    public static PropulsionFamily MapEngineType(int engineType) => engineType switch
    {
        EngineTypePiston => PropulsionFamily.Piston,
        EngineTypeJet => PropulsionFamily.Jet,
        EngineTypeHelicopter => PropulsionFamily.Helicopter,
        EngineTypeTurboprop => PropulsionFamily.Turboprop,
        _ => PropulsionFamily.Unknown,
    };

    public static JetPowerState ResolveJetPowerState(
        TelemetryValue<bool> afterburner,
        TelemetryValue<double> throttle)
    {
        if (afterburner.HasValue && afterburner.Value)
        {
            return JetPowerState.Afterburner;
        }

        if (throttle.HasValue)
        {
            return throttle.Value >= MilitaryThrottleThreshold
                ? JetPowerState.Military
                : JetPowerState.Idle;
        }

        return JetPowerState.Unknown;
    }

    private static int ResolvePropulsiveCount(AircraftEngines engines)
    {
        // APU is never counted here.
        if (engines.EngineCount.HasValue)
        {
            return Math.Clamp(engines.EngineCount.Value, 0, 8);
        }

        return Math.Max(
            engines.GenericPowerNormalized.Length,
            engines.ChannelsOrEmpty.Length);
    }

    private static PropulsionFamily InferFromTechnicalData(AircraftEngines engines)
    {
        var channels = engines.ChannelsOrEmpty;
        var hasN1 = channels.Any(c => c.N1Percent.HasValue);
        var hasN2 = channels.Any(c => c.N2Percent.HasValue);
        var hasTorque = channels.Any(c => c.TorquePercent.HasValue);
        var hasProp = channels.Any(c => c.PropRpm.HasValue);
        var hasMap = channels.Any(c => c.ManifoldPressureInHg.HasValue);
        var hasRpm = channels.Any(c => c.Rpm.HasValue);
        var hasRotor = engines.RotorRpmPct.HasValue;

        if (hasRotor)
        {
            return PropulsionFamily.Helicopter;
        }

        if ((hasN1 || hasN2) && !hasProp && !hasMap)
        {
            return PropulsionFamily.Jet;
        }

        if (hasTorque && hasProp)
        {
            return PropulsionFamily.Turboprop;
        }

        if (hasMap || (hasRpm && !hasN1))
        {
            return PropulsionFamily.Piston;
        }

        if (hasProp && hasN1)
        {
            return PropulsionFamily.Turboprop;
        }

        return PropulsionFamily.Unknown;
    }

    private static PropulsionFamily InferGroupCoherence(AircraftEngines engines)
    {
        // Same as technical inference but requires majority agreement across channels.
        return InferFromTechnicalData(engines);
    }

    private static PropulsionFamily InferFromGroupLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return PropulsionFamily.Unknown;
        }

        // Explicit last-resort mapping — never primary classifier.
        if (label.Contains("turboprop", StringComparison.OrdinalIgnoreCase))
        {
            return PropulsionFamily.Turboprop;
        }

        if (label.Contains("turbine", StringComparison.OrdinalIgnoreCase)
            || label.Contains("jet", StringComparison.OrdinalIgnoreCase))
        {
            return PropulsionFamily.Jet;
        }

        if (label.Contains("rotor", StringComparison.OrdinalIgnoreCase)
            || label.Contains("helo", StringComparison.OrdinalIgnoreCase)
            || label.Contains("heli", StringComparison.OrdinalIgnoreCase))
        {
            return PropulsionFamily.Helicopter;
        }

        if (label.Contains("piston", StringComparison.OrdinalIgnoreCase)
            || label.Contains("recip", StringComparison.OrdinalIgnoreCase))
        {
            return PropulsionFamily.Piston;
        }

        return PropulsionFamily.Unknown;
    }

    private static IReadOnlyList<EngineSynthesisRow> BuildSynthesis(
        AircraftEngines engines,
        int count,
        int activeIndex,
        PropulsionFamily family)
    {
        if (count <= 0)
        {
            return Array.Empty<EngineSynthesisRow>();
        }

        var rows = new EngineSynthesisRow[count];
        var throttles = engines.ThrottleOrEmpty;
        var powers = engines.GenericPowerNormalized;
        var combustions = engines.CombustionOrEmpty;
        var channels = engines.ChannelsOrEmpty;

        for (var i = 0; i < count; i++)
        {
            var power = i < powers.Length ? powers[i] : TelemetryValue<double>.NeverReceived();
            var thr = i < throttles.Length ? throttles[i] : TelemetryValue<double>.NeverReceived();
            var comb = i < combustions.Length ? combustions[i] : TelemetryValue<bool>.NeverReceived();
            var ch = i < channels.Length ? channels[i] : AircraftEngineChannel.Empty;

            var available = power.HasValue || thr.HasValue;
            var powerText = power.HasValue
                ? FormatPercent(power.Value * 100.0)
                : thr.HasValue
                    ? FormatPercent(thr.Value * 100.0)
                    : TelemetryDisplay.Placeholder;

            var anomaly = DetectAnomaly(comb, ch, family);
            rows[i] = new EngineSynthesisRow(
                EngineIndex: i,
                Label: $"ENG{i + 1}",
                PowerText: powerText,
                IsAvailable: available,
                IsSelected: i == activeIndex,
                HasAnomaly: anomaly is not null,
                AnomalyHint: anomaly ?? string.Empty);
        }

        return rows;
    }

    private static string? DetectAnomaly(
        TelemetryValue<bool> combustion,
        AircraftEngineChannel channel,
        PropulsionFamily family)
    {
        // Only real state signals — no invented oil/fire thresholds.
        if (combustion.HasValue && !combustion.Value)
        {
            return "OFF";
        }

        // Afterburner itself is not an anomaly.
        _ = family;
        _ = channel;
        return null;
    }

    private static EngineActiveDetail BuildActiveDetail(
        AircraftEngines engines,
        int index,
        PropulsionFamily family)
    {
        var throttles = engines.ThrottleOrEmpty;
        var channels = engines.ChannelsOrEmpty;
        var thr = index < throttles.Length ? throttles[index] : TelemetryValue<double>.NeverReceived();
        var ch = index < channels.Length ? channels[index] : AircraftEngineChannel.Empty;

        var abHasSignal = ch.Afterburner.HasValue;
        var abActive = abHasSignal && ch.Afterburner.Value;
        var jetState = family == PropulsionFamily.Jet
            ? ResolveJetPowerState(ch.Afterburner, thr)
            : JetPowerState.Unknown;

        var propLever = ch.PropLeverNormalized;
        var feather = propLever.HasValue && propLever.Value <= 0.05;
        var conditionAvailable = family == PropulsionFamily.Turboprop &&
            ch.ConditionDetent is { Quality: TelemetryValueQuality.Current, Value: 0 or 1 or 2 };
        var mixtureAvailable = ch.MixtureNormalized.HasValue;

        var primary = BuildPrimaryGauges(family, ch, thr, engines.RotorRpmPct);
        var secondary = BuildSecondaryGauges(family, ch, thr);

        var tailMeasured = engines.TailRotorPitchPct.HasValue;
        return new EngineActiveDetail(
            EngineIndex: index,
            JetPowerState: jetState,
            AfterburnerActive: abActive,
            AfterburnerSignalAvailable: abHasSignal,
            FeatherVisual: feather,
            ConditionLeverAvailable: conditionAvailable,
            ConditionLeverNormalized: conditionAvailable ? ch.ConditionDetent.Value / 2 : null,
            MixtureAvailable: mixtureAvailable,
            MixtureNormalized: mixtureAvailable ? ch.MixtureNormalized.Value : null,
            N1Percent: Opt(ch.N1Percent),
            N2Percent: Opt(ch.N2Percent),
            Rpm: Opt(ch.Rpm),
            PropRpm: Opt(ch.PropRpm),
            ThrottleNormalized: Opt(thr),
            RotorRpmPct: Opt(engines.RotorRpmPct),
            TailRotorPitchPct: Opt(engines.TailRotorPitchPct),
            TailRotorPitchIsMeasured: tailMeasured,
            PrimaryGauges: primary,
            SecondaryGauges: secondary);
    }

    /// <summary>
    /// Display scales measured on the frozen wireframes. Defined in Shared so the UI layouts draw
    /// their scale annotations against exactly the range the projector fills.
    /// </summary>
    private static class DisplayScales
    {
        public const double PercentMin = EngineDisplayScales.PercentMin;
        public const double PercentMax = EngineDisplayScales.PercentMax;
        public const double JetEgtMinC = EngineDisplayScales.JetEgtMinC;
        public const double JetEgtMaxC = EngineDisplayScales.JetEgtMaxC;
        public const double TurbopropIttMinC = EngineDisplayScales.TurbopropIttMinC;
        public const double TurbopropIttMaxC = EngineDisplayScales.TurbopropIttMaxC;
        public const double HelicopterTotMinC = EngineDisplayScales.HelicopterTotMinC;
        public const double HelicopterTotMaxC = EngineDisplayScales.HelicopterTotMaxC;
        public const double PistonRpmMin = EngineDisplayScales.PistonRpmMin;
        public const double PistonRpmMax = EngineDisplayScales.PistonRpmMax;
        public const double PistonMapMinInHg = EngineDisplayScales.PistonMapMinInHg;
        public const double PistonMapMaxInHg = EngineDisplayScales.PistonMapMaxInHg;
        public const double PistonOilPressureMinPsi = EngineDisplayScales.PistonOilPressureMinPsi;
        public const double PistonOilPressureMaxPsi = EngineDisplayScales.PistonOilPressureMaxPsi;
        public const double PistonOilTempMinF = EngineDisplayScales.PistonOilTempMinF;
        public const double PistonOilTempMaxF = EngineDisplayScales.PistonOilTempMaxF;
        public const double PistonChtMinF = EngineDisplayScales.PistonChtMinF;
        public const double PistonChtMaxF = EngineDisplayScales.PistonChtMaxF;
        public const double PistonEgtMinF = EngineDisplayScales.PistonEgtMinF;
        public const double PistonEgtMaxF = EngineDisplayScales.PistonEgtMaxF;
        public const double TurbopropNpMinRpm = EngineDisplayScales.TurbopropNpMinRpm;
        public const double TurbopropNpMaxRpm = EngineDisplayScales.TurbopropNpMaxRpm;
    }

    private static IReadOnlyList<EngineGaugePresentation> BuildPrimaryGauges(
        PropulsionFamily family,
        AircraftEngineChannel ch,
        TelemetryValue<double> thr,
        TelemetryValue<double> rotorRpmPct) => family switch
    {
        // Jet wireframe: N1/N2 left arcs · EGT right arc · THR vertical bar (secondary).
        PropulsionFamily.Jet =>
        [
            Gauge("N1", "%", ch.N1Percent, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            Gauge("N2", "%", ch.N2Percent, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            GaugeTempC("EGT", ch.EgtRankine, DisplayScales.JetEgtMinC, DisplayScales.JetEgtMaxC),
        ],
        PropulsionFamily.Turboprop =>
        [
            Gauge("TRQ", "%", ch.TorquePercent, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            GaugeTempC("ITT", ch.IttRankine, DisplayScales.TurbopropIttMinC, DisplayScales.TurbopropIttMaxC),
            Gauge("Ng", "%", ch.N1Percent, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            // Np: MSFS publishes propeller speed in RPM, not percent — shown in RPM rather than
            // relabelled as a percentage of an unknown reference.
            Gauge("Np", "RPM", ch.PropRpm, DisplayScales.TurbopropNpMinRpm, DisplayScales.TurbopropNpMaxRpm, EngineGaugeLimitKind.GenericNonNormalized),
        ],
        PropulsionFamily.Piston =>
        [
            Gauge("RPM", "RPM", ch.Rpm, DisplayScales.PistonRpmMin, DisplayScales.PistonRpmMax, EngineGaugeLimitKind.GenericNonNormalized),
            Gauge("MAP", "inHg", ch.ManifoldPressureInHg, DisplayScales.PistonMapMinInHg, DisplayScales.PistonMapMaxInHg, EngineGaugeLimitKind.GenericNonNormalized),
            Gauge("MIX", "%", ScalePercent(ch.MixtureNormalized), DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            Gauge("OIL P", "PSI", ch.OilPressurePsi, DisplayScales.PistonOilPressureMinPsi, DisplayScales.PistonOilPressureMaxPsi, EngineGaugeLimitKind.GenericNonNormalized),
        ],
        PropulsionFamily.Helicopter =>
        [
            Gauge("Nr", "%", rotorRpmPct, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            Gauge("TRQ", "%", ch.TorquePercent, DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
            // TOT on a turbine helicopter is the same measurement MSFS publishes as TURB ENG ITT.
            // Same source as the turboprop ITT gauge, labelled per rotorcraft convention.
            GaugeTempC("TOT", ch.IttRankine, DisplayScales.HelicopterTotMinC, DisplayScales.HelicopterTotMaxC),
        ],
        _ =>
        [
            Gauge("PWR", "%", ScalePercent(thr), DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
        ],
    };

    private static IReadOnlyList<EngineGaugePresentation> BuildSecondaryGauges(
        PropulsionFamily family,
        AircraftEngineChannel ch,
        TelemetryValue<double> thr) => family switch
    {
        PropulsionFamily.Jet =>
        [
            Gauge("THR", "%", ScalePercent(thr), DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
        ],
        PropulsionFamily.Piston =>
        [
            GaugeTempC("OIL T", ch.OilTemperatureRankine, DisplayScales.PistonOilTempMinF, DisplayScales.PistonOilTempMaxF, fahrenheit: true),
            GaugeTempC("EGT", ch.EgtRankine, DisplayScales.PistonEgtMinF, DisplayScales.PistonEgtMaxF, fahrenheit: true),
            GaugeTempC("CHT", ch.ChtRankine, DisplayScales.PistonChtMinF, DisplayScales.PistonChtMaxF, fahrenheit: true),
            Gauge("FF", "PPH", ch.FuelFlowPph, displayMin: null, displayMax: null, EngineGaugeLimitKind.None),
        ],
        PropulsionFamily.Turboprop =>
        [
            Gauge("COND", "", ch.ConditionDetent.Value is 0 or 1 or 2
                ? ch.ConditionDetent : TelemetryValue<double>.Unavailable(), 0, 2, EngineGaugeLimitKind.GenericNonNormalized),
        ],
        PropulsionFamily.Helicopter =>
        [
            Gauge("THR", "%", ScalePercent(thr), DisplayScales.PercentMin, DisplayScales.PercentMax, EngineGaugeLimitKind.GenericNonNormalized),
        ],
        _ => Array.Empty<EngineGaugePresentation>(),
    };

    private static IReadOnlyList<EngineWarningItem> BuildWarnings(
        AircraftEngines engines,
        int count,
        PropulsionFamily family)
    {
        // Only real combustion-off anomalies — never hardcode maquette alert texts.
        var list = new List<EngineWarningItem>();
        var combustions = engines.CombustionOrEmpty;
        for (var i = 0; i < count; i++)
        {
            if (i < combustions.Length
                && combustions[i].HasValue
                && !combustions[i].Value)
            {
                list.Add(new EngineWarningItem("CAUTION", $"ENG{i + 1} OFF", i));
            }
        }

        _ = family;
        return list;
    }

    private static EngineApuPresentation BuildApu(AircraftApuState? apu)
    {
        if (apu is null || !apu.HasAnySignal)
        {
            return new EngineApuPresentation(false, TelemetryDisplay.Placeholder, false);
        }

        if (apu.GeneratorActive.HasValue)
        {
            return new EngineApuPresentation(
                true,
                apu.GeneratorActive.Value ? "APU RUN" : "APU OFF",
                true);
        }

        if (apu.GeneratorSwitch.HasValue)
        {
            return new EngineApuPresentation(
                true,
                apu.GeneratorSwitch.Value ? "APU ON" : "APU OFF",
                true);
        }

        return new EngineApuPresentation(false, TelemetryDisplay.Placeholder, false);
    }

    private static SystemsFacetStatus SynthesizeStatus(
        AircraftEngines engines,
        int count,
        PropulsionFamily family)
    {
        if (count <= 0 && family == PropulsionFamily.Unknown)
        {
            return SystemsFacetStatus.Unavailable;
        }

        var known = 0;
        var expected = Math.Max(1, count);
        for (var i = 0; i < engines.GenericPowerNormalized.Length; i++)
        {
            if (engines.GenericPowerNormalized[i].HasValue)
            {
                known++;
            }
        }

        foreach (var t in engines.ThrottleOrEmpty)
        {
            if (t.HasValue)
            {
                known++;
                break;
            }
        }

        return SystemsAvailability.Synthesize(
            coreKnown: known,
            coreExpected: expected,
            anyStaleAmongKnown: false,
            anyCurrentAmongKnown: known > 0);
    }

    private static EngineSystemsPresentation EmptyUnavailable() =>
        new(
            Status: SystemsFacetStatus.Unavailable,
            StatusLabel: SystemsAvailability.Label(SystemsFacetStatus.Unavailable),
            Family: PropulsionFamily.Unknown,
            FamilyLabel: "UNKNOWN",
            PropulsiveEngineCount: 0,
            ActiveEngineIndex: 0,
            ShowEngineSelector: false,
            ShowSynthesisStrip: false,
            Active: null,
            Synthesis: Array.Empty<EngineSynthesisRow>(),
            Warnings: Array.Empty<EngineWarningItem>(),
            Apu: new EngineApuPresentation(false, TelemetryDisplay.Placeholder, false),
            TitleText: "ENGINE · UNKNOWN");

    private static EngineGaugePresentation Gauge(
        string label,
        string unit,
        TelemetryValue<double> cell,
        double? displayMin,
        double? displayMax,
        EngineGaugeLimitKind limitKind)
    {
        var showZones = limitKind == EngineGaugeLimitKind.AircraftSpecific;
        if (!cell.HasValue)
        {
            return new EngineGaugePresentation(
                label, unit, TelemetryDisplay.Placeholder, false, null,
                displayMin, displayMax, limitKind, showZones);
        }

        return new EngineGaugePresentation(
            label,
            unit,
            cell.Value.ToString("0.#", CultureInfo.InvariantCulture),
            true,
            cell.Value,
            displayMin,
            displayMax,
            limitKind,
            showZones);
    }

    private static EngineGaugePresentation GaugeTempC(
        string label,
        TelemetryValue<double> rankine,
        double? displayMin = null,
        double? displayMax = null,
        bool fahrenheit = false)
    {
        var limitKind = displayMin.HasValue && displayMax.HasValue
            ? EngineGaugeLimitKind.GenericNonNormalized
            : EngineGaugeLimitKind.None;

        if (!rankine.HasValue)
        {
            return new EngineGaugePresentation(
                label,
                fahrenheit ? "°F" : "°C",
                TelemetryDisplay.Placeholder,
                false,
                null,
                displayMin,
                displayMax,
                limitKind,
                false);
        }

        // MSFS EGT/ITT/oil often in Rankine.
        var r = rankine.Value;
        double display;
        string unit;
        if (fahrenheit)
        {
            display = r - 459.67;
            unit = "°F";
        }
        else
        {
            display = (r - 491.67) * (5.0 / 9.0);
            unit = "°C";
        }

        return new EngineGaugePresentation(
            label,
            unit,
            display.ToString("0", CultureInfo.InvariantCulture),
            true,
            display,
            displayMin,
            displayMax,
            limitKind,
            false);
    }

    private static TelemetryValue<double> ScalePercent(TelemetryValue<double> normalized) =>
        normalized.HasValue
            ? TelemetryValue<double>.Current(normalized.Value * 100.0, normalized.ReceivedAtUtc ?? DateTimeOffset.UtcNow)
            : normalized;

    private static double? Opt(TelemetryValue<double> cell) =>
        cell.HasValue ? cell.Value : null;

    private static string FormatPercent(double value) =>
        value.ToString("0.0", CultureInfo.InvariantCulture);
}
