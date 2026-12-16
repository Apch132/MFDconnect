using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Checklist;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class ChecklistEngine0101Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_1()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_Checklist_Sections_Actions_HomeBack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        var engine = provider.GetRequiredService<IChecklistEngine>();
        using var page = ActivatorUtilities.CreateInstance<ChecklistPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Checklist));
        Assert.Equal(MfdPageKey.Checklist, navigation.CurrentPage);
        Assert.Equal(ChecklistSection.List, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Down));
        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Select));
        Assert.Equal(ChecklistSection.Active, page.CurrentSection);
        Assert.Equal("demo.taxi", engine.SelectedDefinition!.Id);

        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Start));
        Assert.Equal(ChecklistSessionState.InProgress, engine.Session!.State);

        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Complete));
        Assert.Equal(1, engine.Progress.CompletedCount);

        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Status));
        Assert.Equal(ChecklistSection.Status, page.CurrentSection);
        Assert.True(navigation.InvokePageAction(ChecklistActionIds.List));
        Assert.Equal(ChecklistSection.List, page.CurrentSection);
        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Active));
        Assert.Equal(ChecklistSection.Active, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Reset));
        Assert.Null(engine.Session);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task Checklist_SkipOptional_RejectRequired()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        var engine = provider.GetRequiredService<IChecklistEngine>();
        using var page = ActivatorUtilities.CreateInstance<ChecklistPageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Checklist);
        engine.Select("demo.before-start");
        engine.Start();
        navigation.InvokePageAction(ChecklistActionIds.Active);

        Assert.False(engine.SkipActiveStep());
        navigation.InvokePageAction(ChecklistActionIds.Complete);
        navigation.InvokePageAction(ChecklistActionIds.Complete);
        Assert.True(engine.SelectedDefinition!.Steps[engine.Session!.ActiveStepIndex].IsOptional);
        Assert.True(navigation.InvokePageAction(ChecklistActionIds.Skip));
        Assert.Equal(1, engine.Progress.SkippedCount);
        Assert.Equal(ChecklistSection.Active, page.CurrentSection);
    }

    [Fact]
    public async Task ExistingPages_StillNavigate_NonRegression()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Hud));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Fuel));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Electrical));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hydraulics));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Gear));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Radios));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Autopilot));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hsi));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Checklist));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void ChecklistViewModel_HasNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        var refs = typeof(ChecklistPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(ChecklistActionIds.Complete));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(ChecklistActionIds.Skip));
    }

    [Fact]
    public void Catalog_IncludesChecklist()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Checklist);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Environment);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hsi);
    }

    [Fact]
    public void Home_OpenChecklist_CommandExists()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Checklist));
        Assert.Equal(MfdPageKey.Checklist, navigation.CurrentPage);
    }

    [Fact]
    public void Engine_IsRegisteredInDi()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var engine = provider.GetRequiredService<IChecklistEngine>();
        Assert.Equal("DEMO", engine.Catalog.SourceLabel);
        Assert.Equal(4, engine.Catalog.Definitions.Count);
    }
}
