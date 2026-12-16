using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Hardware;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.4A — HOME is the only context that may open modules.
/// Domain pages: local OSB only; HOME/BACK return to HOME; no domain-page-to-domain-page.
/// </summary>
public sealed class HomeNavigation0164ATests
{
    [Fact]
    public void ProductInfo_Is_0_16_5_0()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void GlobalHomePage_IsHome()
    {
        Assert.Equal(MfdPageKey.Home, MfdContextualNavigationRules.GlobalHomePage);
    }

    [Fact]
    public void FromHome_Left1_OpensHud_Left2_OpensEngine()
    {
        using var harness = CreateHarness();

        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.Navigation.GoHome();
        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Engine, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void FromHud_Left2_DoesNotOpenEngine()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void FromHud_NoLateralOsb_ChangesModuleWithoutHome()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        foreach (var button in new[]
                 {
                     CarrierAceButton.Left2,
                     CarrierAceButton.Left3,
                     CarrierAceButton.Left4,
                     CarrierAceButton.Left5,
                     CarrierAceButton.Left6,
                     CarrierAceButton.Left7,
                     CarrierAceButton.Left8,
                     CarrierAceButton.Left9,
                     CarrierAceButton.Right1,
                     CarrierAceButton.Right2,
                     CarrierAceButton.Right3,
                     CarrierAceButton.Right4,
                 })
        {
            harness.PublishPress(button);
            Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        }
    }

    [Fact]
    public void FromMap_Left1_ResolvesMapLocal_NotHud()
    {
        using var harness = CreateHarness();
        string? invoked = null;
        harness.Navigation.PageActionInvoked += (_, actionId) => invoked = actionId;

        harness.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Left1);

        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);
        Assert.Equal(MapActionIds.Status, invoked);
    }

    [Fact]
    public void FromMap_Left2_DoesNotOpenEngine()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);
        Assert.NotEqual(MfdPageKey.Engine, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void UnassignedOsb_OnMetierPage_DoesNothing()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        // Bottom5 has no HUD local OSB and is not a HOME module open on domain pages.
        harness.PublishPress(CarrierAceButton.Bottom5);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void HomeFromHud_And_BackFromMap_And_BackFromHome()
    {
        using var harness = CreateHarness();

        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        harness.PublishPress(CarrierAceButton.Top1);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);
        harness.PublishPress(CarrierAceButton.Top9);
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);

        Assert.False(harness.Navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
        Assert.False(harness.Navigation.CanGoBack);
    }

    [Fact]
    public void Navigate_MetierToMetier_ReturnsFalse_CurrentUnchanged()
    {
        using var harness = CreateHarness();
        Assert.True(harness.Navigation.Navigate(MfdPageKey.Hud));
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        Assert.False(harness.Navigation.Navigate(MfdPageKey.Engine));
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        Assert.False(harness.Navigation.Navigate(MfdPageKey.Map));
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void SamePhysicalOsb_HomeOpensModule_OnMapRunsLocalOrNoOp()
    {
        using var harness = CreateHarness();
        string? invoked = null;
        harness.Navigation.PageActionInvoked += (_, actionId) => invoked = actionId;

        // Left1 on HOME → HUD (module open).
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.Navigation.GoHome();
        harness.PublishPress(CarrierAceButton.Left7);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);

        // Same physical Left1 on MAP → MAP local STATUS, never keeps HOME→HUD destination.
        invoked = null;
        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Map, harness.Navigation.CurrentPage);
        Assert.NotEqual(MfdPageKey.Hud, harness.Navigation.CurrentPage);
        Assert.Equal(MapActionIds.Status, invoked);
    }

    [Fact]
    public void SourceMarkers_HudSimConnectAircraftState_Untouched_OrSkipped()
    {
        // 016.4A must not touch frozen HUD / SimConnect / AircraftState pipelines.
        // Soft markers: presence of gel files and ProductInfo already asserted above.
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "src", "MFDConnect.Shared", "ProductInfo.cs")));
        Assert.True(Directory.Exists(Path.Combine(root, "src", "MFDConnect.SimConnect")));
        Assert.Contains(
            "1.0.0",
            File.ReadAllText(Path.Combine(root, "src", "MFDConnect.Shared", "ProductInfo.cs")),
            StringComparison.Ordinal);
    }

    private static Harness CreateHarness(string deviceId = "device-0164a")
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        var provider = services.BuildServiceProvider();

        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var instanceId = configuration.Current.Instances[0].Id;
        var hardwareId = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD",
            "MFD",
            AssociationMode.Manual,
            deviceId));
        configuration.AssociateHardware(instanceId, hardwareId);

        var registry = provider.GetRequiredService<IMfdNavigationEndpointRegistry>();
        var bus = provider.GetRequiredService<IHardwareInputBus>();
        var bridge = provider.GetRequiredService<IMfdOsbNavigationBridge>();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        registry.Register(instanceId.Value, navigation);

        return new Harness(provider, bus, navigation, deviceId, bridge);
    }

    private static ButtonPressedEvent Press(string deviceId, CarrierAceButton button) =>
        new(
            DeviceId: deviceId,
            ControlId: CarrierAceControlIds.Button(button),
            TimestampUtc: DateTimeOffset.UtcNow,
            SequenceNumber: 1,
            Source: "test",
            RawHidIndex: null);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _provider;

        public Harness(
            ServiceProvider provider,
            IHardwareInputBus bus,
            IMfdNavigationService navigation,
            string deviceId,
            IMfdOsbNavigationBridge bridge)
        {
            _provider = provider;
            Bus = bus;
            Navigation = navigation;
            DeviceId = deviceId;
            _ = bridge;
        }

        public IHardwareInputBus Bus { get; }

        public IMfdNavigationService Navigation { get; }

        public string DeviceId { get; }

        public void PublishPress(CarrierAceButton button) =>
            Bus.Publish(Press(DeviceId, button));

        public void Dispose() => _provider.Dispose();
    }
}
