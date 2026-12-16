using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class HardwareRuntime0104Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_4()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_Hardware_OpenSections_AndHonestPlaceholders()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Hardware));
        Assert.Equal(MfdPageKey.Hardware, navigation.CurrentPage);
        Assert.Equal(HardwareRuntimeSection.Root, page.CurrentSection);
        Assert.Equal(MfdPageFamily.Selection, navigation.CurrentFamily);

        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Mfd));
        Assert.Equal(HardwareRuntimeSection.Mfd, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "CONNECTION");
        Assert.Contains(page.Rows, r => r.Label == "IDENTITY");
        Assert.Contains(page.Rows, r => r.Label == "INPUT STREAM");

        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Back));
        Assert.Equal(HardwareRuntimeSection.Root, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Display));
        Assert.Equal(HardwareRuntimeSection.Display, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "D1");
        Assert.Contains(
            page.Rows,
            r => r.Id == "d1.window" && r.Capability == HardwareRuntimeItemCapability.NotImplemented);
        Assert.Contains(
            page.Rows,
            r => r.Id == "d1.viewport-ref"
                 && r.ValueText == HardwareRuntimePresentationProjector.ViewportReferenceLabel);

        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Inputs));
        Assert.Equal(HardwareRuntimeSection.Inputs, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "BUTTONS");
        Assert.Contains(page.Rows, r => r.Label == "AXIS");
        Assert.Contains(page.Rows, r => r.Label == "3-POS SWITCH");
        Assert.Contains(
            page.Rows,
            r => r.Id == "inputs.calibrate" && r.Capability == HardwareRuntimeItemCapability.NotImplemented);

        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Diagnostics));
        Assert.Equal(HardwareRuntimeSection.Diagnostics, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "HEALTH");
        Assert.Contains(page.Rows, r => r.Label == "VERSION" && r.ValueText == ProductInfo.Version);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Hardware_ProjectsConnectedMfdFromFakeProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Hardware);
        navigation.InvokePageAction(HardwareRuntimeActionIds.Mfd);

        Assert.Contains(page.Rows, r => r.Label == "CONNECTION" && r.ValueText == "CONNECTED");
        Assert.Contains(
            page.Rows,
            r => r.Label == "IDENTITY" && r.ValueText.Contains("CarrierAce", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            page.Rows,
            r => r.Label == "INPUT STREAM"
                 && r.ValueText == HardwareRuntimePresentationProjector.UnavailableLabel
                 && r.Capability == HardwareRuntimeItemCapability.Unavailable);
    }

    [Fact]
    public async Task Hardware_ProjectsDisconnectedWhenNoDevices()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var hardware = provider.GetRequiredService<IHardwareProvider>();
        Assert.IsType<FakeHardwareProvider>(hardware);
        ((FakeHardwareProvider)hardware).SimulateTopologyChange([]);

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Hardware);
        navigation.InvokePageAction(HardwareRuntimeActionIds.Mfd);

        Assert.Contains(page.Rows, r => r.Label == "CONNECTION" && r.ValueText == "DISCONNECTED");
    }

    [Fact]
    public async Task Hardware_ProjectsD1FromFakeDisplayProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Hardware);
        navigation.InvokePageAction(HardwareRuntimeActionIds.Display);

        Assert.Contains(page.Rows, r => r.Label == "D1" && r.ValueText.Contains("DETECTED", StringComparison.Ordinal));
        Assert.Contains(page.Rows, r => r.Label == "RESOLUTION" && r.ValueText == "768×1024");
    }

    [Fact]
    public async Task Refresh_RescansProviders()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var hardware = (FakeHardwareProvider)provider.GetRequiredService<IHardwareProvider>();
        hardware.SimulateTopologyChange([]);
        Assert.True(hardware.HasPendingHardwareChange);

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Hardware);
        Assert.True(navigation.InvokePageAction(HardwareRuntimeActionIds.Refresh));
        Assert.False(hardware.HasPendingHardwareChange);
        Assert.Contains("REFRESH", page.StatusLabel, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BusActivity_UpdatesLastEvent()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var bus = provider.GetRequiredService<IHardwareInputBus>();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Hardware);
        navigation.InvokePageAction(HardwareRuntimeActionIds.Inputs);

        bus.Publish(new ButtonPressedEvent(
            DeviceId: "mfd-sim-1",
            ControlId: "carrierace/button/Left1",
            TimestampUtc: DateTimeOffset.UtcNow,
            SequenceNumber: 1,
            Source: "test",
            RawHidIndex: null));

        // Allow UI marshaler to flush.
        await Task.Yield();
        await Task.Delay(20);

        Assert.Contains(
            page.Rows,
            r => r.Label == "LAST EVENT" && r.ValueText.Contains("BTN", StringComparison.Ordinal));
    }

    [Fact]
    public void HardwareViewModel_HasNoSimConnectOrHidOrPersistenceDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
            "MFDConnect.Persistence",
            "MFDConnect.Hardware",
        };

        var refs = typeof(HardwareRuntimePageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(HardwareRuntimeActionIds.Refresh));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(HardwareRuntimeActionIds.Select));
    }

    [Fact]
    public void Catalog_IncludesHardware()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hardware);
        Assert.Equal(MfdPageFamily.Selection, navigation.Catalog.Single(d => d.Key == MfdPageKey.Hardware).Family);
    }

    [Fact]
    public void Home_OpenHardware_CommandExists()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Hardware));
        Assert.Equal(MfdPageKey.Hardware, navigation.CurrentPage);
    }

    [Fact]
    public void ActionCatalog_IncludesHardware_AndPageHardwareIntent()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Hardware);
        Assert.Contains(surface.Actions, a => a.ActionId == HardwareRuntimeActionIds.Select);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageHardware, out var intent));
        Assert.Equal(MfdPageKey.Hardware, intent.Page);
    }

    [Fact]
    public async Task ExistingPages_StillNavigate_IncludingSettings_NonRegression()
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
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hardware));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void Hardware_DoesNotDuplicateLauncherConfigUi()
    {
        var root = HardwareRuntimePresentationProjector.ProjectRoot(0);
        Assert.DoesNotContain(root, r => r.Label.Contains("KEYMAP", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("BUILDER", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("ASSOCIATE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("PROFILE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("HID", StringComparison.OrdinalIgnoreCase));
    }
}
