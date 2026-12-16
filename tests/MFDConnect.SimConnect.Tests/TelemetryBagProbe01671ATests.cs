using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

/// <summary>TEMPORARY 016.7.1A — bag probe triage helpers.</summary>
public sealed class TelemetryBagProbe01671ATests
{
    [Fact]
    public void Triage_PushDead_WhenNoRealtimeCache()
    {
        var probe = TelemetryBagProbeBuilder.Build(
            new Dictionary<string, SimConnectCatalogCachedValue>(StringComparer.OrdinalIgnoreCase),
            DateTimeOffset.UtcNow,
            hasRealtimeCache: false,
            residualCatalogScheduled: false,
            residualCatalogRunning: false,
            lastResidualCatalogUtc: null,
            residualKickCount: 0,
            lastResidualCatalogFault: null);

        Assert.Equal("push-realtime-never-alive → residual-gated-off", probe.TriageHint);
        Assert.Equal(0, probe.TotalBagKeys);
    }

    [Fact]
    public void Triage_EnginesStarved_WhenControlsPresent()
    {
        var at = DateTimeOffset.UtcNow;
        var bag = new Dictionary<string, SimConnectCatalogCachedValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["controls.brake-left-pct"] = new(
                "controls.brake-left-pct", "BRAKE LEFT", null, 0.1, at, false, null),
            ["controls.elevator-trim"] = new(
                "controls.elevator-trim", "ELEV TRIM", null, 0.0, at, false, null),
        };

        var probe = TelemetryBagProbeBuilder.Build(
            bag,
            at,
            hasRealtimeCache: true,
            residualCatalogScheduled: true,
            residualCatalogRunning: false,
            lastResidualCatalogUtc: at,
            residualKickCount: 3,
            lastResidualCatalogFault: null);

        Assert.Equal(2, probe.ControlsPrefixCount);
        Assert.Equal(0, probe.EnginesPrefixCount);
        Assert.Equal("residual-ran-but-engines-starved", probe.TriageHint);
    }

    [Fact]
    public void Dump_Format_IncludesPrefixes()
    {
        var at = DateTimeOffset.UtcNow;
        var bag = new Dictionary<string, SimConnectCatalogCachedValue>(StringComparer.OrdinalIgnoreCase)
        {
            ["engines.type"] = new("engines.type", "ENGINE TYPE", null, 1.0, at, false, null),
            ["engines.turb-n1#1"] = new("engines.turb-n1", "TURB ENG N1:1", 1, 85.0, at, false, null),
        };

        var probe = TelemetryBagProbeBuilder.Build(
            bag, at, true, true, false, at, 1, null);
        var text = TelemetryBagProbeBuilder.FormatDump(probe, bag);

        Assert.Contains("HasRealtimeCache=True", text, StringComparison.Ordinal);
        Assert.Contains("engines.*=2", text, StringComparison.Ordinal);
        Assert.Contains("engines.type", text, StringComparison.Ordinal);
        Assert.Contains("engines-keys-present-in-bag", text, StringComparison.Ordinal);
    }
}
