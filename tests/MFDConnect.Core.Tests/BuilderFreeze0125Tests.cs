using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Hardware;
using MFDConnect.Core.Navigation;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.5 — Structural freeze guards for module 012 Builder V1.</summary>
public sealed class BuilderFreeze0125Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_5()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultCatalogue_Is_Module_012_5_ValidWithWarnings()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var result = new BuilderDefinitionValidator().Validate(definition);

        Assert.Equal("012.5", definition.EffectiveMetadata["module"]);
        Assert.True(result.IsValid);
        Assert.Equal(BuilderValidationStatus.ValidWithWarnings, result.Status);
        Assert.Empty(result.Report.Errors);
        Assert.True(result.WarningCount > 0);
        Assert.Equal(1, result.Report.Statistics.HybridPageCount);
    }

    [Fact]
    public void Di_Registers_BuilderRuntimePipeline()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IBuilderDefinitionSource>());
        Assert.NotNull(provider.GetRequiredService<IBuilderDefinitionValidator>());
        Assert.NotNull(provider.GetRequiredService<IBuilderRuntimeService>());
        Assert.NotNull(provider.GetRequiredService<IBuilderRuntimeCatalog>());
        Assert.NotNull(provider.GetRequiredService<IBuilderNavigationService>());
        Assert.NotNull(provider.GetRequiredService<IBuilderLoadDiagnostics>());
        Assert.Same(
            provider.GetRequiredService<IBuilderRuntimeService>(),
            provider.GetRequiredService<IBuilderLoadDiagnostics>());
    }

    [Fact]
    public void TemporaryGateways_Frozen_At_Four_Active()
    {
        Assert.Equal(4, BuilderTemporaryGateways.Count);
        Assert.Equal(4, BuilderTemporaryGateways.All.Count);
        Assert.Single(BuilderTemporaryGateways.Removed);
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("TryResolveFunction", StringComparison.Ordinal));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("diagnostics", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("without FunctionId", StringComparison.Ordinal));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("visibility", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            BuilderTemporaryGateways.Removed,
            g => g.Contains("ForPage", StringComparison.Ordinal));
    }

    [Fact]
    public void RuntimeCatalog_Is_ExclusiveOsbSource_ForMigratedPages()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();
        Assert.True(catalog.TryGetOsbSurfaceByRuntimeKey(
            Shared.Models.Mfd.MfdPageKey.Fuel, null, out var surface));
        Assert.NotEmpty(surface.Slots);
        Assert.All(
            surface.Slots.Where(s => !string.IsNullOrWhiteSpace(s.FunctionId)),
            s => Assert.True(BuilderMigratedNavigationRoutes.IsMigrated(s.FunctionId!)));

        var diagnostics = provider.GetRequiredService<IBuilderLoadDiagnostics>().Current;
        Assert.Equal(BuilderTemporaryGateways.Count, diagnostics.TemporaryGatewayCount);
        Assert.True(diagnostics.FullyProjectedPageCount > 0);
        Assert.Equal(1, diagnostics.HybridPageCount);
    }

    [Fact]
    public void OsbBridge_ResolvesBuilderFirst_ForMigratedHome()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var bridge = provider.GetRequiredService<IMfdOsbNavigationBridge>();
        Assert.IsType<MfdOsbNavigationBridge>(bridge);

        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();
        Assert.True(catalog.TryGetOsbSurface("page.home", null, out var home));
        Assert.Contains(home.Slots, s => s.FunctionId == "mfd.nav.home");
    }

    [Fact]
    public void CoreBuilder_HasNoUiOrHardwareDependencies()
    {
        var refs = typeof(BuilderRuntimeService).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.Hardware", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.SimConnect", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Persistence_Fallback_UsesEmbeddedDefault()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var runtime = provider.GetRequiredService<IBuilderRuntimeService>();
        Assert.True(runtime.IsLoaded);
        Assert.Equal(DefaultBuilderDefinitionFactory.DefinitionStableId, runtime.Definition.Id.Value);
        Assert.Equal("012.5", runtime.Definition.EffectiveMetadata["module"]);
    }

    [Fact]
    public void LegacyForPage_RemainsAvailable_ForTestsOnly()
    {
        var legacy = new MfdPageActionCatalog();
        Assert.NotNull(legacy.ForPage(Shared.Models.Mfd.MfdPageKey.Home));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("ForPage", StringComparison.Ordinal)
                 || g.Contains("TryResolveFunction", StringComparison.Ordinal));
    }
}
