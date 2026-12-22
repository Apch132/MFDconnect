using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>010.5 — Structural freeze guards for module 010 Core Pages (UI catalogue / boundaries).</summary>
public sealed class CorePagesFreeze0105Tests
{
    private static readonly MfdPageKey[] Module010Pages =
    [
        MfdPageKey.Environment,
        MfdPageKey.Checklist,
        MfdPageKey.Map,
        MfdPageKey.Settings,
        MfdPageKey.Hardware,
    ];

    [Fact]
    public void ProductInfo_Is_0_10_5()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_ContainsSeventeenOperationalPages_IncludingModule010()
    {
        Assert.Equal(17, MfdPageCatalog.Phase1.Count);
        Assert.Equal(17, MfdPageCatalog.Phase1.Select(p => p.Key).Distinct().Count());
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Radar && d.IsAvailable);
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Home);
        foreach (var page in Module010Pages)
        {
            Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == page && d.IsAvailable);
        }

        Assert.Equal(MfdPageFamily.Action, MfdPageCatalog.Find(MfdPageKey.Environment)!.Family);
        Assert.Equal(MfdPageFamily.Action, MfdPageCatalog.Find(MfdPageKey.Checklist)!.Family);
        Assert.Equal(MfdPageFamily.Action, MfdPageCatalog.Find(MfdPageKey.Map)!.Family);
        Assert.Equal(MfdPageFamily.Selection, MfdPageCatalog.Find(MfdPageKey.Settings)!.Family);
        Assert.Equal(MfdPageFamily.Selection, MfdPageCatalog.Find(MfdPageKey.Hardware)!.Family);
    }

    [Fact]
    public void Di_RegistersFactoryAndModule010ViewModels()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(IMfdPageFactory));
        Assert.Contains(services, d => d.ServiceType == typeof(EnvironmentSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(ChecklistPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(MapPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(SettingsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(HardwareRuntimePageViewModel));
    }

    [Fact]
    public void Navigation_OpensAllModule010Pages_AndReturnsHome()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        foreach (var page in Module010Pages)
        {
            Assert.True(navigation.Navigate(page));
            Assert.Equal(page, navigation.CurrentPage);
            Assert.True(navigation.GoBack());
            Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        }

        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void UiAssembly_DoesNotReferenceForbiddenInfrastructure()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
            "MFDConnect.Persistence",
            "MFDConnect.Hardware",
            "MFDConnect.Integrations",
        };

        var refs = typeof(MapPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void SettingsAndHardwareRuntime_AreDistinctFromLauncherPages()
    {
        Assert.NotEqual(typeof(SettingsPageViewModel), typeof(HardwarePageViewModel));
        Assert.NotEqual(typeof(HardwareRuntimePageViewModel), typeof(HardwarePageViewModel));
        Assert.Equal("MFDConnect.UI.ViewModels.Mfd", typeof(SettingsPageViewModel).Namespace);
        Assert.Equal("MFDConnect.UI.ViewModels.Mfd", typeof(HardwareRuntimePageViewModel).Namespace);
        Assert.Equal("MFDConnect.UI.ViewModels.Launcher", typeof(HardwarePageViewModel).Namespace);
    }

    [Fact]
    public void ActionCatalog_AndOperationalCatalog_StayCoherent()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        var catalog = provider.GetRequiredService<IMfdPageActionCatalog>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Home);
        foreach (var page in Module010Pages)
        {
            Assert.Contains(navigation.Catalog, d => d.Key == page);
            Assert.NotNull(catalog.ForPage(page));
        }
    }
}
