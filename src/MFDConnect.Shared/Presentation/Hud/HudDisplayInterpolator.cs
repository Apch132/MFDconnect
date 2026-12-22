namespace MFDConnect.Shared.Presentation.Hud;

/// <summary>
/// Separates telemetry cadence from display cadence (~60 Hz UI).
/// Interpolates toward targets; never invents absent cells; short sticky hold avoids flicker.
/// </summary>
public sealed class HudDisplayInterpolator
{
    public const double DefaultHoldSeconds = 0.45;

    /// <summary>
    /// Effective exponential-smoothing rate (Hz). Tuned low enough (~100 ms time constant) that
    /// motion stays continuous even when SimConnect delivers a few samples per second, so the
    /// 60 Hz display loop — not the telemetry cadence — drives perceived fluidity.
    /// </summary>
    public const double DefaultSmoothHz = 10;

    private HudSymbologyModel _target = HudSymbologyModel.Empty;
    private HudSymbologyModel _displayed = HudSymbologyModel.Empty;
    private readonly Dictionary<string, double> _holdRemaining = new(StringComparer.Ordinal);

    public HudSymbologyModel Target => _target;

    public HudSymbologyModel Displayed => _displayed;

    public void SetTarget(HudSymbologyModel target)
    {
        _target = target ?? HudSymbologyModel.Empty;
        foreach (var key in AllKeys)
        {
            if (HasKey(_target, key))
            {
                _holdRemaining[key] = DefaultHoldSeconds;
            }
        }
    }

    public bool Tick(double dtSeconds, double smoothHz = DefaultSmoothHz)
    {
        if (dtSeconds < 0)
        {
            dtSeconds = 0;
        }

        foreach (var key in AllKeys)
        {
            if (!HasKey(_target, key) && _holdRemaining.TryGetValue(key, out var rem) && rem > 0)
            {
                _holdRemaining[key] = Math.Max(0, rem - dtSeconds);
            }
        }

        var alpha = 1d - Math.Exp(-Math.Max(1, smoothHz) * dtSeconds);
        var next = Blend(_displayed, _target, alpha);
        var changed = !VisuallyEqual(_displayed, next);
        _displayed = next;
        return changed;
    }

    private static readonly string[] AllKeys =
    [
        "attitude", "heading", "ias", "mach", "gs", "alt", "agl", "vs",
        "aoa", "g", "fpm", "ap", "at", "wind", "qnh", "oat",
        "ztime", "ltime", "pos",
    ];

    private bool Alive(string key) =>
        HasKey(_target, key) || (_holdRemaining.TryGetValue(key, out var rem) && rem > 0);

    private static bool HasKey(HudSymbologyModel m, string key) => key switch
    {
        "attitude" => m.HasAttitude,
        "heading" => m.HasHeading,
        "ias" => m.HasIas,
        "mach" => m.HasMach,
        "gs" => m.HasGroundSpeed,
        "alt" => m.HasAltitude,
        "agl" => m.HasAgl,
        "vs" => m.HasVerticalSpeed,
        "aoa" => m.HasAoa,
        "g" => m.HasGLoad,
        "fpm" => m.HasFlightPathMarker,
        "ap" => m.HasAutopilot,
        "at" => m.HasAutothrottle,
        "wind" => m.HasWind,
        "qnh" => m.HasQnh,
        "oat" => m.HasOat,
        "ztime" => m.HasZuluTime,
        "ltime" => m.HasLocalTime,
        "pos" => m.HasPosition,
        _ => false,
    };

    private HudSymbologyModel Blend(HudSymbologyModel from, HudSymbologyModel to, double a)
    {
        double V(string key, Func<HudSymbologyModel, double> read) =>
            HasKey(to, key) ? Lerp(read(from), read(to), a)
            : Alive(key) ? read(from)
            : read(from);

        return new HudSymbologyModel(
            HasAttitude: Alive("attitude"),
            PitchDegrees: V("attitude", m => m.PitchDegrees),
            BankDegrees: HasKey(to, "attitude")
                ? LerpBank(from.BankDegrees, to.BankDegrees, a)
                : from.BankDegrees,
            HasHeading: Alive("heading"),
            HeadingMagneticDegrees: HasKey(to, "heading")
                ? LerpHeading(from.HeadingMagneticDegrees, to.HeadingMagneticDegrees, a)
                : from.HeadingMagneticDegrees,
            HasIas: Alive("ias"),
            IndicatedAirspeedKnots: V("ias", m => m.IndicatedAirspeedKnots),
            HasMach: Alive("mach"),
            Mach: V("mach", m => m.Mach),
            HasGroundSpeed: Alive("gs"),
            GroundSpeedKnots: V("gs", m => m.GroundSpeedKnots),
            HasAltitude: Alive("alt"),
            IndicatedAltitudeFeet: V("alt", m => m.IndicatedAltitudeFeet),
            HasAgl: Alive("agl"),
            RadioAltitudeFeet: V("agl", m => m.RadioAltitudeFeet),
            HasVerticalSpeed: Alive("vs"),
            VerticalSpeedFeetPerMinute: V("vs", m => m.VerticalSpeedFeetPerMinute),
            HasAoa: Alive("aoa"),
            AngleOfAttackDegrees: V("aoa", m => m.AngleOfAttackDegrees),
            HasGLoad: Alive("g"),
            GLoad: V("g", m => m.GLoad),
            HasFlightPathMarker: Alive("fpm"),
            FlightPathPitchDegrees: V("fpm", m => m.FlightPathPitchDegrees),
            HasAutopilot: Alive("ap"),
            AutopilotEngaged: HasKey(to, "ap") ? to.AutopilotEngaged : from.AutopilotEngaged,
            HasAutothrottle: Alive("at"),
            AutothrottleArmed: HasKey(to, "at") ? to.AutothrottleArmed : from.AutothrottleArmed,
            HasWind: Alive("wind"),
            WindVelocityKnots: V("wind", m => m.WindVelocityKnots),
            WindDirectionDegreesTrue: HasKey(to, "wind")
                ? LerpHeading(from.WindDirectionDegreesTrue, to.WindDirectionDegreesTrue, a)
                : from.WindDirectionDegreesTrue,
            HasQnh: Alive("qnh"),
            QnhMillibars: V("qnh", m => m.QnhMillibars),
            HasOat: Alive("oat"),
            OatCelsius: V("oat", m => m.OatCelsius),
            HasZuluTime: Alive("ztime"),
            ZuluTime: HasKey(to, "ztime") ? to.ZuluTime : from.ZuluTime,
            HasLocalTime: Alive("ltime"),
            LocalTime: HasKey(to, "ltime") ? to.LocalTime : from.LocalTime,
            HasPosition: Alive("pos"),
            LatitudeDegrees: V("pos", m => m.LatitudeDegrees),
            LongitudeDegrees: V("pos", m => m.LongitudeDegrees));
    }

    private static double Lerp(double from, double to, double a) => from + ((to - from) * a);

    private static double LerpBank(double from, double to, double a) =>
        Math.IEEERemainder(from + (HudAttitudeConventions.ShortestBankDeltaDegrees(from, to) * a), 360d);

    private static double LerpHeading(double from, double to, double a)
    {
        var delta = ((to - from + 540d) % 360d) - 180d;
        var h = (from + (delta * a)) % 360d;
        return h < 0 ? h + 360d : h;
    }

    private static bool VisuallyEqual(HudSymbologyModel a, HudSymbologyModel b) =>
        a.HasAttitude == b.HasAttitude
        && Near(a.PitchDegrees, b.PitchDegrees, 0.05)
        && Math.Abs(HudAttitudeConventions.ShortestBankDeltaDegrees(a.BankDegrees, b.BankDegrees)) < 0.05
        && a.HasHeading == b.HasHeading
        && Near(a.HeadingMagneticDegrees, b.HeadingMagneticDegrees, 0.1)
        && a.HasIas == b.HasIas
        && Near(a.IndicatedAirspeedKnots, b.IndicatedAirspeedKnots, 0.25)
        && a.HasAltitude == b.HasAltitude
        && Near(a.IndicatedAltitudeFeet, b.IndicatedAltitudeFeet, 0.5)
        && a.HasVerticalSpeed == b.HasVerticalSpeed
        && Near(a.VerticalSpeedFeetPerMinute, b.VerticalSpeedFeetPerMinute, 5)
        && a.HasAoa == b.HasAoa
        && (!a.HasAoa || Near(a.AngleOfAttackDegrees, b.AngleOfAttackDegrees, 0.02))
        && a.HasGLoad == b.HasGLoad
        && a.HasFlightPathMarker == b.HasFlightPathMarker
        && a.HasMach == b.HasMach
        && a.HasGroundSpeed == b.HasGroundSpeed
        && a.HasAgl == b.HasAgl
        && a.HasAutopilot == b.HasAutopilot
        && a.AutopilotEngaged == b.AutopilotEngaged
        && a.HasAutothrottle == b.HasAutothrottle
        && a.AutothrottleArmed == b.AutothrottleArmed
        && a.HasWind == b.HasWind
        && a.HasQnh == b.HasQnh
        && a.HasOat == b.HasOat
        && a.HasZuluTime == b.HasZuluTime
        && a.ZuluTime.Equals(b.ZuluTime)
        && a.HasLocalTime == b.HasLocalTime
        && a.LocalTime.Equals(b.LocalTime)
        && a.HasPosition == b.HasPosition
        && Near(a.LatitudeDegrees, b.LatitudeDegrees, 0.00002)
        && Near(a.LongitudeDegrees, b.LongitudeDegrees, 0.00002);

    private static bool Near(double x, double y, double eps) => Math.Abs(x - y) < eps;
}
