using System.Globalization;
using System.Text;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.SimConnect;

/// <summary>TEMPORARY (016.7.1A) — builds bag / residual triage snapshots.</summary>
internal static class TelemetryBagProbeBuilder
{
    private static readonly string[] WatchedEngineKeys =
    [
        "engines.count",
        "engines.type",
        "engines.turb-n1#1",
        "engines.turb-n2#1",
        "engines.throttle#1",
        "engines.combustion#1",
        "engines.general-rpm#1",
        "engines.afterburner#1",
    ];

    public static TelemetryBagProbeSnapshot Build(
        IReadOnlyDictionary<string, SimConnectCatalogCachedValue> bag,
        DateTimeOffset at,
        bool hasRealtimeCache,
        bool residualCatalogScheduled,
        bool residualCatalogRunning,
        DateTimeOffset? lastResidualCatalogUtc,
        int residualKickCount,
        string? lastResidualCatalogFault)
    {
        var engines = 0;
        var controls = 0;
        var weather = 0;
        var fuel = 0;
        var electrical = 0;
        var gear = 0;
        var systems = 0;

        foreach (var key in bag.Keys)
        {
            if (StartsWithPrefix(key, "engines."))
            {
                engines++;
            }
            else if (StartsWithPrefix(key, "controls."))
            {
                controls++;
            }
            else if (StartsWithPrefix(key, "weather."))
            {
                weather++;
            }
            else if (StartsWithPrefix(key, "fuel."))
            {
                fuel++;
            }
            else if (StartsWithPrefix(key, "electrical."))
            {
                electrical++;
            }
            else if (StartsWithPrefix(key, "gear."))
            {
                gear++;
            }
            else if (StartsWithPrefix(key, "systems."))
            {
                systems++;
            }
        }

        var sample = new List<TelemetryBagProbeEngineKey>(WatchedEngineKeys.Length);
        foreach (var watch in WatchedEngineKeys)
        {
            if (bag.TryGetValue(watch, out var cached))
            {
                sample.Add(ToEngineKey(watch, cached, at));
            }
            else
            {
                sample.Add(new TelemetryBagProbeEngineKey(
                    watch, "Absent", null, null, null));
            }
        }

        // Also surface any other engines.* keys actually present (cap 12 extra).
        var extra = 0;
        foreach (var (key, cached) in bag.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!StartsWithPrefix(key, "engines."))
            {
                continue;
            }

            if (WatchedEngineKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            sample.Add(ToEngineKey(key, cached, at));
            if (++extra >= 12)
            {
                break;
            }
        }

        var hint = Triage(
            hasRealtimeCache,
            residualKickCount,
            lastResidualCatalogUtc,
            engines,
            controls);

        return new TelemetryBagProbeSnapshot(
            CapturedAtUtc: at,
            HasRealtimeCache: hasRealtimeCache,
            ResidualCatalogScheduled: residualCatalogScheduled,
            ResidualCatalogRunning: residualCatalogRunning,
            LastResidualCatalogUtc: lastResidualCatalogUtc,
            ResidualKickCount: residualKickCount,
            TotalBagKeys: bag.Count,
            EnginesPrefixCount: engines,
            ControlsPrefixCount: controls,
            WeatherPrefixCount: weather,
            FuelPrefixCount: fuel,
            ElectricalPrefixCount: electrical,
            GearPrefixCount: gear,
            SystemsPrefixCount: systems,
            EngineKeysSample: sample,
            LastResidualCatalogFault: lastResidualCatalogFault,
            TriageHint: hint);
    }

    public static string FormatDump(TelemetryBagProbeSnapshot probe, IReadOnlyDictionary<string, SimConnectCatalogCachedValue> bag)
    {
        var sb = new StringBuilder(8_192);
        sb.AppendLine("MFDConnect — TEMPORARY Telemetry Bag Dump (016.7.1A)");
        sb.AppendLine($"CapturedAtUtc={probe.CapturedAtUtc:O}");
        sb.AppendLine($"HasRealtimeCache={probe.HasRealtimeCache}");
        sb.AppendLine($"ResidualCatalogScheduled={probe.ResidualCatalogScheduled}");
        sb.AppendLine($"ResidualCatalogRunning={probe.ResidualCatalogRunning}");
        sb.AppendLine($"LastResidualCatalogUtc={probe.LastResidualCatalogUtc?.ToString("O") ?? "null"}");
        sb.AppendLine($"ResidualKickCount={probe.ResidualKickCount}");
        sb.AppendLine($"LastResidualCatalogFault={probe.LastResidualCatalogFault ?? "null"}");
        sb.AppendLine($"TriageHint={probe.TriageHint}");
        sb.AppendLine($"TotalBagKeys={probe.TotalBagKeys}");
        sb.AppendLine($"engines.*={probe.EnginesPrefixCount}");
        sb.AppendLine($"controls.*={probe.ControlsPrefixCount}");
        sb.AppendLine($"weather.*={probe.WeatherPrefixCount}");
        sb.AppendLine($"fuel.*={probe.FuelPrefixCount}");
        sb.AppendLine($"electrical.*={probe.ElectricalPrefixCount}");
        sb.AppendLine($"gear.*={probe.GearPrefixCount}");
        sb.AppendLine($"systems.*={probe.SystemsPrefixCount}");
        sb.AppendLine();
        sb.AppendLine("--- Engine key sample ---");
        foreach (var eng in probe.EngineKeysSample)
        {
            sb.AppendLine(
                $"{eng.Key} | {eng.Quality} | age={eng.AgeSeconds?.ToString("0.000", CultureInfo.InvariantCulture) ?? "n/a"}s | value={eng.ValuePreview ?? "-"} | fault={eng.Fault ?? "-"}");
        }

        sb.AppendLine();
        sb.AppendLine("--- Full bag keys (sorted) ---");
        foreach (var (key, cached) in bag.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            var age = (probe.CapturedAtUtc - cached.ReceivedAtUtc).TotalSeconds;
            sb.AppendLine(
                $"{key} | timedOut={cached.TimedOut} | age={age:0.000}s | value={FormatValue(cached.Value)} | fault={cached.Fault ?? "-"} | sim={cached.SimVarName}");
        }

        return sb.ToString();
    }

    public static string FormatLogLine(TelemetryBagProbeSnapshot probe) =>
        $"BAG-PROBE HasRealtimeCache={probe.HasRealtimeCache} " +
        $"ResidualScheduled={probe.ResidualCatalogScheduled} " +
        $"ResidualRunning={probe.ResidualCatalogRunning} " +
        $"LastResidualUtc={probe.LastResidualCatalogUtc?.ToString("O") ?? "null"} " +
        $"KickCount={probe.ResidualKickCount} " +
        $"BagKeys={probe.TotalBagKeys} " +
        $"engines={probe.EnginesPrefixCount} controls={probe.ControlsPrefixCount} " +
        $"weather={probe.WeatherPrefixCount} fuel={probe.FuelPrefixCount} " +
        $"electrical={probe.ElectricalPrefixCount} gear={probe.GearPrefixCount} " +
        $"systems={probe.SystemsPrefixCount} " +
        $"fault={probe.LastResidualCatalogFault ?? "none"} " +
        $"triage={probe.TriageHint}";

    private static string Triage(
        bool hasRealtimeCache,
        int kickCount,
        DateTimeOffset? lastResidualUtc,
        int engines,
        int controls)
    {
        if (!hasRealtimeCache && kickCount > 0)
        {
            return engines > 0
                ? "pull-engines-only-residual-alive"
                : "pull-engines-only-residual-ran-but-engines-empty";
        }

        if (!hasRealtimeCache)
        {
            return "push-realtime-never-alive → residual-gated-off";
        }

        if (kickCount <= 0 || lastResidualUtc is null)
        {
            return "push-alive-but-residual-never-launched";
        }

        if (engines == 0 && controls > 0)
        {
            return "residual-ran-but-engines-starved";
        }

        if (engines == 0 && controls == 0)
        {
            return "residual-ran-but-bag-empty-of-engines-and-controls";
        }

        return "engines-keys-present-in-bag";
    }

    private static TelemetryBagProbeEngineKey ToEngineKey(
        string key,
        SimConnectCatalogCachedValue cached,
        DateTimeOffset at)
    {
        var age = (at - cached.ReceivedAtUtc).TotalSeconds;
        string quality;
        if (cached.TimedOut)
        {
            quality = "TimedOut";
        }
        else if (!string.IsNullOrWhiteSpace(cached.Fault))
        {
            quality = "Fault";
        }
        else if (cached.Value is null)
        {
            quality = "NullValue";
        }
        else
        {
            quality = "Present";
        }

        return new TelemetryBagProbeEngineKey(
            key,
            quality,
            age,
            FormatValue(cached.Value),
            cached.Fault);
    }

    private static string? FormatValue(object? value) => value switch
    {
        null => null,
        double d => d.ToString("0.###", CultureInfo.InvariantCulture),
        float f => f.ToString("0.###", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };

    private static bool StartsWithPrefix(string key, string prefix)
    {
        var id = key;
        var hash = key.IndexOf('#');
        if (hash >= 0)
        {
            id = key[..hash];
        }

        return id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
