using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Aircraft;

/// <summary>Projects live aircraft state into the shared ENGINE display contract.</summary>
public static class EngineMonitor
{
    private static double? Read(TelemetryValue<double> v) =>
        v.Quality == TelemetryValueQuality.Current && double.IsFinite(v.Value) ? v.Value : null;
    private static bool? Read(TelemetryValue<bool> v) =>
        v.Quality == TelemetryValueQuality.Current ? v.Value : null;
    private static double? Celsius(TelemetryValue<double> v) => Read(v) is > 0 and var r ? r * 5 / 9 - 273.15 : null;
    private static EngineFlag Switch(string name, bool? value, string on = "ON", string off = "OFF") =>
        new(name, value switch { true => on, false => off, _ => "N/A" },
            value switch { true => EngineTone.Active, false => EngineTone.Neutral, _ => EngineTone.Unknown });

    private static bool? Failed(AircraftEngineChannel d) =>
        (Read(d.EngineFailed), Read(d.GeneralFailed)) switch
        {
            (true, _) or (_, true) => true,
            (false, false) => false,
            _ => null
        };

    private static EngineSummary SummaryFor(AircraftEngineChannel d, bool? lit, EngineMeter power)
    {
        List<string> alerts = [];
        if (Read(d.Fire) == true) alerts.Add("FIRE");
        if (Failed(d) == true) alerts.Add("FAIL");
        bool warning = alerts.Count != 0;
        if (Read(d.OilLeaked) > 0) alerts.Add("OIL LOSS");
        // Configuration references are not certified overheat annunciators.
        if (Read(d.MaxOilRankine) is > 0 and var max && Read(d.OilTemperatureRankine) > max) alerts.Add("OIL > REF");
        if (Read(d.MaxEgtRankine) is > 0 and var peak && Read(d.EgtRankine) > peak) alerts.Add("EGT > REF");
        if (alerts.Count > 0) return new(alerts[0], warning ? EngineTone.Warning : EngineTone.Caution, power, alerts.ToArray());
        if (Read(d.Starting) == true) return new("START", EngineTone.Active, power, []);
        if (lit == false) return new("NO COMB", EngineTone.Neutral, power, []);
        if (lit != true) return new("N/A", EngineTone.Unknown, power, []);
        return new(Read(d.Afterburner) == true ? "A/B" : "RUN", EngineTone.Active, power, []);
    }

    public static EngineMonitorPresentation? Project(AircraftEngines? engines, int selected)
    {
        if (engines?.EngineCount is not { Quality: TelemetryValueQuality.Current, Value: >= 1 and <= 4 } count ||
            engines.EngineType.Quality != TelemetryValueQuality.Current) return null;
        var family = engines.EngineType.Value switch
        {
            0 => PropulsionFamily.Piston,
            1 => PropulsionFamily.Jet,
            3 => PropulsionFamily.Helicopter,
            5 => PropulsionFamily.Turboprop,
            _ => PropulsionFamily.Unknown
        };
        if (family == PropulsionFamily.Unknown) return null;
        // A rotorcraft can carry a piston or turboprop engine. Never guess from a stopped rotor.
        if (engines.ChannelsOrEmpty.FirstOrDefault()?.Category is { Quality: TelemetryValueQuality.Current } category &&
            string.Equals(category.Value?.Trim(), "Helicopter", StringComparison.OrdinalIgnoreCase))
            family = PropulsionFamily.Helicopter;
        if ((uint)selected >= count.Value) selected = 0;
        bool jet = family == PropulsionFamily.Jet, piston = family == PropulsionFamily.Piston, helo = family == PropulsionFamily.Helicopter;
        bool recip = engines.EngineType.Value == 0;
        var channels = engines.ChannelsOrEmpty;
        AircraftEngineChannel At(int i) => i < channels.Length ? channels[i] : AircraftEngineChannel.Empty;
        bool? Comb(int i) => i < engines.CombustionOrEmpty.Length ? Read(engines.CombustionOrEmpty[i]) : null;
        EngineMeter Power(AircraftEngineChannel ch) => jet ? new("N1", Read(ch.N1Percent), "%", 110, 1)
            : recip ? new("RPM", Read(ch.Rpm), "RPM", 3200) : new("TRQ", Read(ch.TorquePercent), "%", 120, 1);
        var all = new EngineSummary[count.Value];
        for (int i = 0; i < all.Length; i++) all[i] = SummaryFor(At(i), Comb(i), Power(At(i)));
        var d = At(selected);
        var primary = all[selected].Power;
        var n1 = new EngineMeter("N1", Read(d.N1Percent), "%", 110, 1);
        var n2 = new EngineMeter("N2", Read(d.N2Percent), "%", 110, 1);
        var thr = new EngineMeter("THR", selected < engines.ThrottleOrEmpty.Length ? Read(engines.ThrottleOrEmpty[selected]) * 100 : null, "%", 100);
        var nr = new EngineMeter("Nr", Read(engines.RotorRpmPct) * 100, "%", 110, 1);
        var np = new EngineMeter("Np", Read(d.PropRpm), "RPM", 2100);
        var pitch = new EngineMeter("PITCH", Read(d.BladeAngle) * 180 / Math.PI, "°", 90, 1);
        var egt = new EngineMeter("EGT", Celsius(d.EgtRankine), "°C", 1200);
        var itt = new EngineMeter("ITT", Celsius(d.IttRankine), "°C", 1100);
        var turbine = new EngineMeter("TURB T", Read(d.TurbineTemp16K) / 16384, "°C", 1100);
        var cht = new EngineMeter("CHT", Celsius(d.ChtRankine), "°C", 300);
        var map = new EngineMeter("MAP", Read(d.ManifoldPressureInHg), "inHg", 40, 1);
        var mix = new EngineMeter("MIX", Read(d.MixtureNormalized) * 100, "%", 100);
        var oil = new EngineMeter("OIL P", Read(d.OilPressurePsi), "PSI", 120, 1);
        var temp = new EngineMeter("OIL T", Celsius(d.OilTemperatureRankine), "°C", 180);
        var qty = new EngineMeter("OIL QTY", Read(d.OilQuantity) * 100, "%", 100, 1);
        var ff = new EngineMeter("FUEL FLOW", Read(d.FuelFlowPph) * 0.45359237, "KG/H", jet ? 5000 : piston ? 100 : 600, 1);
        var fp = new EngineMeter("FUEL P", Read(d.FuelPressure), "PSI", 100, 1);
        var vib = new EngineMeter("VIB", recip ? Read(d.Vibration) : Read(d.TurbineVibration) ?? Read(d.Vibration), "IDX", 10, 2);
        var trans = new EngineMeter("XMSN T", Celsius(d.RotorTemperature), "°C", 180);
        var press = new EngineMeter("XMSN P", Read(d.Transmission16K) / 16384, "PSI", 120, 1);
        var tail = new EngineMeter("R2", Read(d.SecondRotorSpeed), "RPM", 3000);
        var nozzle = new EngineMeter("NOZ THR", Read(d.PrimaryNozzle) * 100, "%", 100, 1);
        var apu = new EngineMeter("APU RPM", Read(d.ApuSpeed) * 100, "%", 110, 1);
        var main = family switch
        {
            PropulsionFamily.Jet => new[] { n1, n2, egt, thr },
            PropulsionFamily.Turboprop => [primary, itt, n1, np],
            PropulsionFamily.Piston => [primary, map, mix, cht],
            _ when recip => [nr, primary, cht, map],
            _ => [nr, primary, turbine, n1]
        };
        EngineMeter[] secondary = jet ? [ff, oil, temp] : piston ? [oil, temp, ff] : helo ? [trans, press, ff] : [ff, pitch, oil];
        EngineMeter[] left = jet ? [n1, n2, egt, thr, nozzle, apu] : piston ? [primary, map, cht, egt, mix, pitch] :
            helo ? [nr, primary, main[2], main[3], new("R1", Read(d.MainRotorSpeed), "RPM", 700), tail] : [primary, itt, n1, np, pitch, n2];
        EngineMeter[] right = helo ? [oil, temp, trans, press, ff, new("TAIL P", Read(engines.TailRotorPitchPct) * 100, "%", 100, 1)]
            : [oil, temp, qty, ff, fp, vib];
        EngineFlag Alarm(string name, bool? value) => value == true ? new(name, name, EngineTone.Warning)
            : Switch(name, value, off: "CLR");
        var flags = new List<EngineFlag>
        {
            Switch("COMB",Comb(selected)),Switch("START",Read(d.Starting)),
            recip?Switch("MAG L",Read(d.MagLeft)):Switch("IGN",Read(d.Igniting)),
            Alarm("FIRE",Read(d.Fire)), Alarm("FAIL",Failed(d)),
            Read(d.OilLeaked) is >0 ? new("OIL","LOSS",EngineTone.Caution) :
                Read(d.OilWarning)==true ? new("OIL SYS","WARN",EngineTone.Caution) : Switch("OIL SYS",Read(d.OilWarning),off:"CLR")
        };
        if (piston) flags.AddRange([Switch("MAG R", Read(d.MagRight)), Switch("FTHR", Read(d.Feathered)), Switch("REV", Read(d.ReverseEngaged))]);
        else if (jet) flags.AddRange([Switch("A/B",Read(d.Afterburner)),Switch("REV",Read(d.ReverseEngaged)),
            Switch("APU GEN",engines.Apu is {} a ? Read(a.GeneratorActive) : null)]);
        else if (helo) flags.AddRange([recip ? Switch("MAG R", Read(d.MagRight)) : new("APU RPM", apu.Value is double rpm ? rpm.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "%" : "N/A"), new("VIB", vib.Value?.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) ?? "N/A"), Switch("APU GEN", engines.Apu is { } h ? Read(h.GeneratorActive) : null)]);
        else flags.AddRange([new("COND",Read(d.ConditionDetent) switch {0=>"CUT",1=>"LO",2=>"HI",_=>"N/A"}),
            Switch("FTHR",Read(d.Feathered)),Switch("REV",Read(d.ReverseEngaged))]);
        var motion = new EngineMotion(n1.Value, n2.Value, np.Value, Read(d.MainRotorSpeed), tail.Value, pitch.Value,
            jet ? nozzle.Value : null, helo ? Read(engines.TailRotorPitchPct) : null,
            Read(d.Feathered), Comb(selected), jet ? Read(d.Afterburner) : null, main[piston ? 3 : jet || helo ? 2 : 1].Value, Read(d.Fire) == true);
        return new(family, selected, main, secondary, left, right, flags.ToArray(), all, motion, Read(d.OilWarning));
    }
}
