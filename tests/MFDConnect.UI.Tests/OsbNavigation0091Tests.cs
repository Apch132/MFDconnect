using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Configuration;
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

public sealed class OsbNavigation0091Tests
{
    [Fact]
    public void ProductInfo_Is_0_9_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdCore_RegistersOsbNavigationServices()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(IHardwareInputBus));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdNavigationEndpointRegistry));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdOsbNavigationBridge));
    }

    [Fact]
    public void OsbHome_ReturnsToHome()
    {
        using var harness = CreateHarness();
        harness.Navigation.Navigate(MfdPageKey.Hud);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Top1);

        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
        Assert.False(harness.Navigation.CanGoBack);
    }

    [Fact]
    public void OsbBack_ReturnsHome()
    {
        using var harness = CreateHarness();
        harness.Navigation.Navigate(MfdPageKey.Engine);
        Assert.Equal(MfdPageKey.Engine, harness.Navigation.CurrentPage);

        harness.PublishPress(CarrierAceButton.Top9);

        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
        Assert.False(harness.Navigation.CanGoBack);
    }

    [Fact]
    public void OsbLeftButtons_ChangePageViaNavigationService()
    {
        using var harness = CreateHarness();

        harness.PublishPress(CarrierAceButton.Left1);
        Assert.Equal(MfdPageKey.Hud, harness.Navigation.CurrentPage);

        // 016.4A — domain pages cannot open other modules; return HOME first.
        harness.Navigation.GoHome();
        harness.PublishPress(CarrierAceButton.Left2);
        Assert.Equal(MfdPageKey.Engine, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void NavigationHistory_HomeClearsStack()
    {
        using var harness = CreateHarness();
        harness.Navigation.Navigate(MfdPageKey.Hud);
        Assert.True(harness.Navigation.CanGoBack);

        harness.PublishPress(CarrierAceButton.Top1);

        Assert.Equal(MfdPageKey.Home, harness.Navigation.CurrentPage);
        Assert.False(harness.Navigation.CanGoBack);
    }

    [Fact]
    public void TwoWindows_AreIndependent()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var instanceA = configuration.Current.Instances[0].Id;
        var instanceB = configuration.AddInstance("Second");
        var hwA = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(), "MFD-A", "MFD", AssociationMode.Manual, "device-a"));
        var hwB = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(), "MFD-B", "MFD", AssociationMode.Manual, "device-b"));
        configuration.AssociateHardware(instanceA, hwA);
        configuration.AssociateHardware(instanceB, hwB);

        var registry = provider.GetRequiredService<IMfdNavigationEndpointRegistry>();
        var bus = provider.GetRequiredService<IHardwareInputBus>();
        _ = provider.GetRequiredService<IMfdOsbNavigationBridge>();

        var navA = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        var navB = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        registry.Register(instanceA.Value, navA);
        registry.Register(instanceB.Value, navB);

        bus.Publish(Press("device-a", CarrierAceButton.Left1));
        bus.Publish(Press("device-b", CarrierAceButton.Left2));

        Assert.Equal(MfdPageKey.Hud, navA.CurrentPage);
        Assert.Equal(MfdPageKey.Engine, navB.CurrentPage);

        bus.Publish(Press("device-a", CarrierAceButton.Top1));
        Assert.Equal(MfdPageKey.Home, navA.CurrentPage);
        Assert.Equal(MfdPageKey.Engine, navB.CurrentPage);
    }

    [Fact]
    public void Left3_OpensInfoPage()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left3);
        Assert.Equal(MfdPageKey.Info, harness.Navigation.CurrentPage);
    }

    [Fact]
    public void Left4_OpensHsiPage()
    {
        using var harness = CreateHarness();
        harness.PublishPress(CarrierAceButton.Left4);
        Assert.Equal(MfdPageKey.Hsi, harness.Navigation.CurrentPage);
    }

    private static Harness CreateHarness(string deviceId = "device-1")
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
