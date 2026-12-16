using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Map;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>011.6 — Structural freeze guards for module 011 MAP (UI boundaries).</summary>
public sealed class MapFreeze0116Tests
{
    [Fact]
    public void ProductInfo_Is_0_11_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void UiAssembly_DoesNotReferenceSimConnectOrMapLibre()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "MapLibre",
            "Mapbox",
            "MFDConnect.Hardware",
            "MFDConnect.Integrations",
            "HidSharp",
        };

        var refs = typeof(MapPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Di_Registers_MapPageViewModel_AndCoordinator()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(MapPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(IMapRuntimeCoordinator));
        Assert.Contains(services, d => d.ServiceType == typeof(IMapOverlayManager));
    }

    [Fact]
    public void Bridge_ExposesIncrementalRuntimeApplyPlan()
    {
        var planType = typeof(MapBridge.RuntimeApplyPlan);
        Assert.True(planType.IsClass);
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendTheme)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendProvider)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendTrail)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendOverlays)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendFlightPlan)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendWaypoints)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendTraffic)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendWeather)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendNavigation)));
        Assert.NotNull(planType.GetProperty(nameof(MapBridge.RuntimeApplyPlan.SendAirspaces)));
        Assert.Equal("1", MapBridge.MessageSchemaVersion);
    }

    [Fact]
    public void MapPageViewModel_DependsOnCoordinatorNotSimConnect()
    {
        var ctor = typeof(MapPageViewModel).GetConstructors().Single();
        var paramTypes = ctor.GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Contains(typeof(IMapRuntimeCoordinator), paramTypes);
        Assert.DoesNotContain(paramTypes, t => t.Name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(paramTypes, t => t.Name.Contains("Telemetry", StringComparison.OrdinalIgnoreCase));
    }
}
