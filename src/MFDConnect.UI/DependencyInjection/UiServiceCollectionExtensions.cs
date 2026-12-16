using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Shared.Contracts;
using MFDConnect.UI.LayoutBuilder;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.UI.Views;
using MFDConnect.UI.Views.Launcher;
using MFDConnect.UI.Views.Launcher.Pages;
using MFDConnect.UI.Views.Mfd;
using MFDConnect.UI.Views.Mfd.Pages;

namespace MFDConnect.UI.DependencyInjection;

/// <summary>
/// DI registration surface for UI ViewModels and related UI services.
/// </summary>
public static class UiServiceCollectionExtensions
{
    public static IServiceCollection AddMfdUi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // MFD development shell (003.1) — retained for future MFD window hosting.
        services.AddTransient<ShellViewModel>();
        services.AddTransient<ShellView>();

        // Launcher configurator (004.1)
        services.AddSingleton<ILauncherNavigationService, LauncherNavigationService>();
        services.AddTransient<LauncherViewModel>();
        services.AddTransient<LauncherView>();

        // MFD Layout Builder (014.0) — UI services + ViewModel; consumes IMfdLayoutService only.
        services.AddSingleton<IMfdLayoutBuilderNavigationService, MfdLayoutBuilderNavigationService>();
        services.AddSingleton<IMfdLayoutBuilderSelectionService, MfdLayoutBuilderSelectionService>();
        services.AddSingleton<IMfdLayoutBuilderProjectionService, MfdLayoutBuilderProjectionService>();

        services.AddTransient<HomePageViewModel>();
        services.AddSingleton<DisplaysPageViewModel>();
        services.AddSingleton<HardwarePageViewModel>();
        services.AddTransient<MfdLayoutViewModel>();
        services.AddTransient<DiagnosticsPageViewModel>();
        services.AddTransient<AboutPageViewModel>();

        services.AddTransient<HomePage>();
        services.AddTransient<DisplaysPage>();
        services.AddTransient<HardwarePage>();
        services.AddTransient<LauncherSettingsPage>();
        services.AddSingleton<LauncherPreferences>();
        services.AddTransient<MfdLayoutPage>();
        services.AddTransient<DiagnosticsPage>();
        services.AddTransient<AboutPage>();

        // Operational MFD pages + routing (009.0)
        services.AddSingleton<IMfdPageFactory, MfdPageFactory>();
        services.AddTransient<IMfdNavigationService, MfdNavigationService>();
        services.AddTransient<MfdWorkspaceView>();
        services.AddTransient<MfdHomePageViewModel>();
        services.AddTransient<HudPageViewModel>();
        services.AddTransient<EnginePageViewModel>();
        services.AddTransient<SimStatusPageViewModel>();
        services.AddTransient<FuelSystemsPageViewModel>();
        services.AddTransient<ElectricalSystemsPageViewModel>();
        services.AddTransient<HydraulicsSystemsPageViewModel>();
        services.AddTransient<GearSystemsPageViewModel>();
        services.AddTransient<RadiosSystemsPageViewModel>();
        services.AddTransient<AutopilotSystemsPageViewModel>();
        services.AddTransient<NavigationSystemsPageViewModel>();
        services.AddTransient<EnvironmentSystemsPageViewModel>();
        services.AddTransient<ChecklistPageViewModel>();
        services.AddTransient<MapPageViewModel>();
        services.AddTransient<SettingsPageViewModel>();
        services.AddTransient<HardwareRuntimePageViewModel>();
        services.AddTransient<MfdHomePage>();
        services.AddTransient<HudPage>();
        services.AddTransient<EnginePage>();
        services.AddTransient<SimStatusPage>();
        services.AddTransient<FuelSystemsPage>();
        services.AddTransient<ElectricalSystemsPage>();
        services.AddTransient<HydraulicsSystemsPage>();
        services.AddTransient<GearSystemsPage>();
        services.AddTransient<RadiosSystemsPage>();
        services.AddTransient<AutopilotSystemsPage>();
        services.AddTransient<NavigationSystemsPage>();
        services.AddTransient<EnvironmentSystemsPage>();
        services.AddTransient<ChecklistPage>();
        services.AddTransient<MapPage>();
        services.AddTransient<SettingsPage>();
        services.AddTransient<HardwareRuntimePage>();

        return services;
    }
}
