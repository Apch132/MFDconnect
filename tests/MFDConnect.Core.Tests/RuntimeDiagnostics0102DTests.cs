using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Diagnostics;
using MFDConnect.Core.Fakes;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Core.Tests;

public sealed class RuntimeDiagnostics0102DTests
{
    [Fact]
    public void ProductInfo_Is_0_10_2_4()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void RuntimeLogBuffer_BoundsCapacity_AndNormalizesLevels()
    {
        var log = new RuntimeDiagnosticLogBuffer(capacity: 8);
        for (var i = 0; i < 12; i++)
        {
            log.Append("Session", i % 2 == 0 ? "Warn" : "info", $"msg-{i}");
        }

        Assert.Equal(8, log.Count);
        var recent = log.GetRecent();
        Assert.Equal(8, recent.Count);
        Assert.Equal("msg-4", recent[0].Message);
        Assert.Equal("Warning", recent[0].Level);
        Assert.Equal("Info", recent[1].Level);
        Assert.Equal("msg-11", recent[^1].Message);
    }

    [Fact]
    public void DiagnosticService_UsesRuntimeLog_NotSimulatedPlaceholders()
    {
        var log = new RuntimeDiagnosticLogBuffer();
        var diagnostics = new FakeDiagnosticService(
            hardware: null,
            discovery: null,
            telemetry: null,
            session: null,
            aircraftState: null,
            runtimeState: null,
            log);

        var entries = diagnostics.GetRecentLogs();
        Assert.NotEmpty(entries);
        Assert.Contains(entries, e => e.Source == "Lifecycle");
        Assert.DoesNotContain(entries, e => e.Message.Contains("simulated", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            diagnostics.GetServiceStatuses(),
            s => s.Name == "RuntimeDiagnosticLog" && s.Status.StartsWith("OK", StringComparison.Ordinal));
    }

    [Fact]
    public void Catalog_UsesOfficialCgLimitSimVarNames()
    {
        Assert.True(SimVarCatalog.Default.TryGet(SimVarIds.CgFwdLimit, out var fwd));
        Assert.Equal("CG FWD LIMIT", fwd!.SimVarName);
        Assert.DoesNotContain("MAX", fwd.SimVarName, StringComparison.OrdinalIgnoreCase);

        Assert.True(SimVarCatalog.Default.TryGet(SimVarIds.CgAftLimit, out var aft));
        Assert.Equal("CG AFT LIMIT", aft!.SimVarName);
        Assert.DoesNotContain("MAX", aft.SimVarName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CoreDi_RegistersRuntimeDiagnosticLog()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IRuntimeDiagnosticLog>());
        Assert.NotEmpty(provider.GetRequiredService<IDiagnosticService>().GetRecentLogs());
    }
}
