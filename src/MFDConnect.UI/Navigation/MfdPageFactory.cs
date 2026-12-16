using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.UI.Views.Mfd.Pages;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// Builds page + ViewModel graphs, injecting the owning navigation instance.
/// </summary>
public sealed class MfdPageFactory : IMfdPageFactory
{
    private readonly IServiceProvider _services;

    public MfdPageFactory(IServiceProvider services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    public FrameworkElement Create(MfdPageKey key, IMfdNavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);

        return key switch
        {
            MfdPageKey.Home => new MfdHomePage(
                ActivatorUtilities.CreateInstance<MfdHomePageViewModel>(_services, navigation)),
            MfdPageKey.Hud => new HudPage(
                ActivatorUtilities.CreateInstance<HudPageViewModel>(_services, navigation)),
            MfdPageKey.Engine => new EnginePage(
                ActivatorUtilities.CreateInstance<EnginePageViewModel>(_services), navigation),
            MfdPageKey.Info => new SimStatusPage(
                ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(_services, navigation)),
            MfdPageKey.Fuel => new FuelSystemsPage(
                ActivatorUtilities.CreateInstance<FuelSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Electrical => new ElectricalSystemsPage(
                ActivatorUtilities.CreateInstance<ElectricalSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Hydraulics => new HydraulicsSystemsPage(
                ActivatorUtilities.CreateInstance<HydraulicsSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Gear => new GearSystemsPage(
                ActivatorUtilities.CreateInstance<GearSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Radios => new RadiosSystemsPage(
                ActivatorUtilities.CreateInstance<RadiosSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Autopilot => new AutopilotSystemsPage(
                ActivatorUtilities.CreateInstance<AutopilotSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Hsi => new NavigationSystemsPage(
                ActivatorUtilities.CreateInstance<NavigationSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Radar => new RadarPage(_services.GetRequiredService<IAircraftStateService>(), navigation,
                _services.GetRequiredService<ITelemetryProvider>() is MFDConnect.Core.Fakes.FakeTelemetryProvider),
            MfdPageKey.Environment => new EnvironmentSystemsPage(
                ActivatorUtilities.CreateInstance<EnvironmentSystemsPageViewModel>(_services, navigation)),
            MfdPageKey.Checklist => new ChecklistPage(
                ActivatorUtilities.CreateInstance<ChecklistPageViewModel>(_services, navigation)),
            MfdPageKey.Map => new MapPage(
                ActivatorUtilities.CreateInstance<MapPageViewModel>(_services, navigation)),
            MfdPageKey.Settings => new SettingsPage(
                ActivatorUtilities.CreateInstance<SettingsPageViewModel>(_services, navigation)),
            MfdPageKey.Hardware => new HardwareRuntimePage(
                ActivatorUtilities.CreateInstance<HardwareRuntimePageViewModel>(_services, navigation)),
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown MFD page."),
        };
    }
}
