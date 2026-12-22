using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.UI.Dispatching;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Hardware.DependencyInjection;
using MFDConnect.Hardware.Discovery;
using MFDConnect.Hardware;
using MFDConnect.Launcher.Display;
using MFDConnect.Launcher.Runtime;
using MFDConnect.Launcher.Threading;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Integrations.Updates;
using MFDConnect.Shared.Contracts;
using MFDConnect.UI.Updates;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.SimConnect.DependencyInjection;
using MFDConnect.UI.DependencyInjection;

namespace MFDConnect.Launcher.Hosting;

/// <summary>
/// Composition root. Adapter projects are referenced by the Launcher for DI registration.
/// </summary>
public static class ServiceRegistration
{
    public static ServiceProvider BuildServiceProvider(DispatcherQueue? dispatcherQueue = null)
    {
        var services = new ServiceCollection();
        ConfigureServices(services, dispatcherQueue);
        return services.BuildServiceProvider();
    }

    public static void ConfigureServices(IServiceCollection services, DispatcherQueue? dispatcherQueue = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Persistence before Core so the configuration service can resolve ILauncherConfigurationStore.
        services.AddMfdPersistence();
        services.AddMfdCore();
        services.AddMfdUi();
        services.AddSingleton<SoftwareUpdatePreferences>();
        services.AddSingleton<IIntegrityVerifier, Sha256Verifier>();
        services.AddSingleton<IFreeSpaceProbe, DriveFreeSpaceProbe>();
        services.AddSingleton<IReleaseClient>(_ => new GitHubReleaseClient());
        services.AddSingleton<IUpdateDownloader>(sp => new GitHubAssetDownloader(
            sp.GetRequiredService<IFreeSpaceProbe>(), sp.GetRequiredService<IIntegrityVerifier>()));
        services.AddSingleton<LauncherUpdateHost>();
        services.AddSingleton<IUpdateHost>(sp => sp.GetRequiredService<LauncherUpdateHost>());
        services.AddSingleton<IInstallSupervisor>(sp => new NsisInstallSupervisor(
            sp.GetRequiredService<IIntegrityVerifier>(),
            sp.GetRequiredService<IUpdateHost>(),
            Path.Combine(AppContext.BaseDirectory, "Update-Supervisor.ps1"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MFDConnect", "Updates")));
        services.AddSingleton<ISoftwareUpdateService, SoftwareUpdateService>();

        // 006.7 — real SimConnect provider (set MFDCONNECT_TELEMETRY=Fake to keep Core Fake).
        services.AddSingleton<MFDConnect.Core.Map.CivilAirportSource>();
        services.AddSingleton<ICivilAirportSource>(sp=>sp.GetRequiredService<MFDConnect.Core.Map.CivilAirportSource>());
        services.AddSingleton<ICivilAirportFeed>(sp=>sp.GetRequiredService<MFDConnect.Core.Map.CivilAirportSource>());
        services.UseMfdSimConnectTelemetry();
        services.AddSingleton<SimConnect.Efb.EfbHost>();
        services.AddSingleton<IEfbStatus>(sp=>sp.GetRequiredService<SimConnect.Efb.EfbHost>());
        // Native MSFS checklist is the default in real sessions; Fake retains demo behavior.
        if (!SimConnectServiceCollectionExtensions.PreferFakeTelemetrySource())
        {
            services.RemoveAll<IChecklistEngine>();
            services.AddSingleton<IChecklistEngine>(_=>new MFDConnect.Core.Checklist.ChecklistEngine(
                new MFDConnect.Shared.Models.Checklist.ChecklistCatalog("msfs.native","MSFS native","N/A",[])));
            services.AddSingleton<INativeChecklistSource,SimConnect.Checklist.NativeChecklistSource>();
        }

        // 004.5 — replace fake display enumeration and fake runtime with Windows / WinUI adapters.
        services.RemoveAll<IDisplayProvider>();
        services.AddSingleton<IDisplayProvider, WindowsDisplayProvider>();

        services.RemoveAll<IMfdRuntimeInstanceFactory>();
        var queue = dispatcherQueue ?? DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("A DispatcherQueue is required to create MFD windows.");
        services.AddSingleton<IMfdRuntimeInstanceFactory>(sp =>
            new WinUiMfdRuntimeInstanceFactory(queue, sp.GetRequiredService<IDisplayProvider>()));

        // 008.6F — UI-thread marshaler for runtime snapshot projections (avoids COM 0x8001010E).
        services.RemoveAll<IUiThreadMarshaler>();
        services.AddSingleton<IUiThreadMarshaler>(_ => new DispatcherQueueUiThreadMarshaler(queue));

        // 005.1 — replace fake hardware with real HID discovery (HidSharp).
        services.RemoveAll<IHardwareProvider>();
        services.AddSingleton<IHidEnumerationSource, HidSharpEnumerationSource>();
        services.AddSingleton<HidHardwareProvider>(sp =>
            new HidHardwareProvider(
                sp.GetRequiredService<IHidEnumerationSource>(),
                sp.GetRequiredService<IHardwareDeviceClassifier>()));
        services.AddSingleton<IHardwareProvider>(sp => sp.GetRequiredService<HidHardwareProvider>());
        services.AddSingleton<IHardwareDiscoveryDiagnostics>(sp => sp.GetRequiredService<HidHardwareProvider>());

        // 009.2 — continuous CarrierAce HID reader → IHardwareInputBus.
        services.AddMfdHardwareInputReading();

        // Re-bind diagnostics after real hardware + telemetry so labels stay honest and share RuntimeStateAuthority.
        services.RemoveAll<IDiagnosticService>();
        services.AddSingleton<IDiagnosticService>(sp =>
            new MFDConnect.Core.Fakes.FakeDiagnosticService(
                sp.GetRequiredService<IHardwareProvider>(),
                sp.GetRequiredService<IHardwareDiscoveryDiagnostics>(),
                sp.GetRequiredService<ITelemetryProvider>(),
                sp.GetRequiredService<ILauncherSessionOrchestrator>(),
                sp.GetRequiredService<AircraftStateService>(),
                sp.GetRequiredService<IRuntimeStateAuthority>(),
                sp.GetRequiredService<IRuntimeDiagnosticLog>(),
                sp.GetRequiredService<IDisplayProvider>(),
                sp.GetRequiredService<IProfileService>(),
                sp.GetService<IBuilderLoadDiagnostics>(),
                sp.GetService<IKeymapRuntimeInputBridge>(),
                sp.GetService<IKeymapRuntimeProfileManager>()));
    }
}
