using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Builder;
using MFDConnect.Core.Checklist;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.Diagnostics;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Map;
using MFDConnect.Core.Navigation;
using MFDConnect.Core.Session;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Core.Telemetry;
using MFDConnect.Core.Threading;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Core.DependencyInjection;

/// <summary>
/// DI registration surface for Core. Domain services are added by later modules.
/// </summary>
public static class CoreServiceCollectionExtensions
{
    public static IServiceCollection AddMfdCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Anchors Shared in Core metadata; composition root remains the Launcher.
        _ = ProductInfo.Name;

        // 004.2/004.3 — configuration service owns the model; optional ILauncherConfigurationStore is an adapter.
        services.AddSingleton<ILauncherConfigurationService>(sp =>
        {
            var store = sp.GetService<ILauncherConfigurationStore>();
            return store is null
                ? new InMemoryLauncherConfigurationService()
                : new InMemoryLauncherConfigurationService(store);
        });

        // 008.6A — physical D1 / hardware auto-setup coordinator.
        services.AddSingleton<LauncherPhysicalSetupService>();

        // 004.1/004.5/005.0 — observed providers (fake by default; Launcher replaces display + hardware + runtime).
        services.AddSingleton<IDisplayProvider, FakeDisplayProvider>();
        services.AddSingleton<IHardwareProvider, FakeHardwareProvider>();
        services.AddSingleton<IProfileService, FakeProfileService>();

        // 006.3 — enriched fake telemetry pipeline + AircraftState coordination (real adapter replaces provider later).
        services.AddSingleton<FakeTelemetryOptions>();
        services.AddSingleton<FakeTelemetryProvider>();
        services.AddSingleton<ITelemetryProvider>(sp => sp.GetRequiredService<FakeTelemetryProvider>());
        services.AddSingleton<ISimulatorCommandPort>(sp => sp.GetRequiredService<FakeTelemetryProvider>());
        services.AddSingleton<AircraftStateCoordinator>(sp =>
        {
            var options = sp.GetRequiredService<FakeTelemetryOptions>();
            return new AircraftStateCoordinator(
                sp.GetRequiredService<ITelemetryProvider>(),
                options.EventMailboxCapacity, isolate: sp.GetRequiredService<ITelemetryProvider>() is not FakeTelemetryProvider);
        });

        // 007.4 — one shared domain facade per process/session; Start/Stop remain on telemetry shared resources.
        // Projector / degradation policy are static; store + diagnostics live on the service instance.
        services.AddSingleton<AircraftStateService>(sp =>
            new AircraftStateService(sp.GetRequiredService<AircraftStateCoordinator>(),
                isolateConsumers: sp.GetRequiredService<ITelemetryProvider>() is not FakeTelemetryProvider));
        services.AddSingleton<IAircraftStateService>(sp =>
            sp.GetRequiredService<AircraftStateService>());

        // 009.7A — fuel consumption / range estimate (observes AircraftState; does not mutate it).
        services.AddSingleton<FuelConsumptionOptions>();
        services.AddSingleton<FuelConsumptionTracker>(sp =>
            new FuelConsumptionTracker(
                sp.GetRequiredService<IAircraftStateService>(),
                sp.GetRequiredService<FuelConsumptionOptions>()));
        services.AddSingleton<IFuelConsumptionTracker>(sp =>
            sp.GetRequiredService<FuelConsumptionTracker>());
        services.AddSingleton<IFuelRangeEstimateProvider>(sp =>
            sp.GetRequiredService<FuelConsumptionTracker>());

        // 010.1 — checklist engine (in-memory DEMO catalogue; independent of SimConnect / AircraftState).
        services.AddSingleton<IChecklistEngine, ChecklistEngine>();

        // 010.2 — map projection (AircraftState → camera/ownship; no WebView2 / MapLibre in Core).
        services.AddSingleton<IMapProjectionService, MapProjectionService>();

        // 011.0 / 011.1 / 011.2 — tracking, trail, themes, tiles, FPL/waypoints, overlay manager.
        services.AddSingleton<MapTrackingOptions>();
        services.AddSingleton<FlightTrailOptions>();
        services.AddSingleton<IAircraftMapTracker>(sp =>
            new AircraftMapTracker(sp.GetRequiredService<MapTrackingOptions>()));
        services.AddSingleton<IFlightTrailRecorder>(sp =>
            new FlightTrailRecorder(sp.GetRequiredService<FlightTrailOptions>()));
        services.AddSingleton<IMapFlightPlanSource, MapFlightPlanSource>();
        services.AddSingleton<IMapTrafficSource, MapTrafficSource>();
        services.AddSingleton<IMapWeatherSource, MapWeatherSource>();
        services.AddSingleton<IMapNavigationSource, MapNavigationSource>();
        services.AddSingleton<IMapAirspaceSource, MapAirspaceSource>();
        services.AddSingleton<IMapThemeManager, MapThemeManager>();
        services.AddSingleton<IMapTileProvider, GeoLibreTileProvider>();
        services.AddSingleton<IMapTileProviderCatalog>(sp =>
            new MapTileProviderCatalog(sp.GetServices<IMapTileProvider>()));
        services.AddSingleton<MapOverlayManager>(sp =>
            new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(
                sp.GetRequiredService<IMapFlightPlanSource>(),
                sp.GetRequiredService<IMapTrafficSource>(),
                sp.GetRequiredService<IMapWeatherSource>(),
                sp.GetRequiredService<IMapNavigationSource>(),
                sp.GetRequiredService<IMapAirspaceSource>())));
        services.AddSingleton<IMapOverlayManager>(sp => sp.GetRequiredService<MapOverlayManager>());
        services.AddSingleton<IMapOverlayComposer>(sp =>
            new MapOverlayComposer(sp.GetRequiredService<MapOverlayManager>()));
        services.AddSingleton<IMapRuntimeCoordinator>(sp =>
            new MapRuntimeCoordinator(
                sp.GetRequiredService<IAircraftStateService>(),
                sp.GetRequiredService<IAircraftMapTracker>(),
                sp.GetRequiredService<IFlightTrailRecorder>(),
                sp.GetRequiredService<IMapOverlayComposer>(),
                sp.GetRequiredService<IMapProjectionService>(),
                sp.GetRequiredService<IMapThemeManager>(),
                sp.GetRequiredService<IMapTileProviderCatalog>(),
                sp.GetRequiredService<IMapOverlayManager>(),
                sp.GetRequiredService<MapTrackingOptions>(),
                sp.GetRequiredService<IMapFlightPlanSource>(),
                sp.GetRequiredService<IMapTrafficSource>(),
                sp.GetRequiredService<IMapWeatherSource>(),
                sp.GetRequiredService<IMapNavigationSource>(),
                sp.GetRequiredService<IMapAirspaceSource>()));

        // 004.5 — pure display classification / resolution (no Win32).
        services.AddSingleton<ID1DisplayClassifier, D1DisplayClassifier>();
        services.AddSingleton<IDisplayTargetResolver, DisplayTargetResolver>();

        // 005.0 — pure hardware classification / resolution / binding (no HID).
        services.AddSingleton<IHardwareDeviceClassifier, HardwareDeviceClassifier>();
        services.AddSingleton<IHardwareTargetResolver, HardwareTargetResolver>();
        services.AddSingleton<IFunctionBindingResolver, FunctionBindingResolver>();
        services.AddSingleton<CarrierAceStateDiffer>();
        services.AddSingleton<ICarrierAceStateDiffer>(sp => sp.GetRequiredService<CarrierAceStateDiffer>());

        // 009.4 / 009.5 — global SimVar catalogue + availability / capability tracking + index limits.
        services.AddSingleton<ISimVarCatalog>(_ => SimVarCatalog.Default);
        services.AddSingleton<ISimVarAvailabilityTracker, SimVarAvailabilityTracker>();
        services.AddSingleton(SimVarIndexLimits.Default);

        // 009.1 — OSB → per-instance MFD navigation (hardware events → IMfdNavigationService).
        services.AddSingleton<IHardwareInputBus, HardwareInputBus>();
        services.AddSingleton<IMfdNavigationEndpointRegistry, MfdNavigationEndpointRegistry>();
        services.AddSingleton<IPhysicalInputAdapter, PhysicalInputAdapter>();
        services.AddSingleton<KeymapRuntimeBridgeDiagnosticsTracker>();
        // IMfdOsbNavigationBridge / IKeymapRuntimeInputBridge registered after Keymap (013.2).

        // 009.4 — contextual page actions (HOME/BACK global · pages hardware-free).
        // Page-level navigation function resolution is owned by Builder (012.1).
        services.AddSingleton<IMfdPageActionCatalog, MfdPageActionCatalog>();

        // 012.0 / 012.1 — Builder V1 (definitions · persistence load · validation · runtime catalogue · navigation).
        services.AddSingleton<IBuilderDefinitionValidator, BuilderDefinitionValidator>();
        services.AddSingleton<IBuilderDefinitionSource>(sp =>
            new StoreBackedBuilderDefinitionSource(
                sp.GetRequiredService<IBuilderDefinitionValidator>(),
                sp.GetService<IBuilderDefinitionStore>()));
        services.AddSingleton<IBuilderRuntimeService, BuilderRuntimeService>();
        services.AddSingleton<IBuilderLoadDiagnostics>(sp =>
            (IBuilderLoadDiagnostics)sp.GetRequiredService<IBuilderRuntimeService>());
        services.AddSingleton<IBuilderRuntimeCatalog, BuilderRuntimeCatalog>();
        services.AddSingleton<IBuilderNavigationService, BuilderNavigationService>();

        // 013.0 / 013.1 — Keymap Builder V1 (contracts · store-backed load · validation · resolution · persistence).
        services.AddSingleton<IKeymapDefinitionValidator, KeymapDefinitionValidator>();
        services.AddSingleton<StoreBackedKeymapDefinitionSource>(sp =>
            new StoreBackedKeymapDefinitionSource(
                sp.GetRequiredService<IKeymapDefinitionValidator>(),
                sp.GetService<IKeymapDefinitionStore>()));
        services.AddSingleton<IKeymapDefinitionSource>(sp =>
            sp.GetRequiredService<StoreBackedKeymapDefinitionSource>());
        services.AddSingleton<IKeymapLoadDiagnostics>(sp =>
            sp.GetRequiredService<StoreBackedKeymapDefinitionSource>());
        services.AddSingleton<IKeymapDefinitionPersistence>(sp =>
            new KeymapDefinitionPersistenceService(
                sp.GetRequiredService<IKeymapDefinitionValidator>(),
                sp.GetService<IKeymapDefinitionStore>(),
                sp.GetRequiredService<StoreBackedKeymapDefinitionSource>()));
        services.AddSingleton<IKeymapRuntimeService, KeymapRuntimeService>();
        services.AddSingleton<IKeymapRuntimeProfileManager, KeymapRuntimeProfileManager>();
        services.AddSingleton<IKeymapResolver>(sp =>
            new KeymapResolver(sp.GetRequiredService<IKeymapRuntimeService>()));
        services.AddSingleton<IKeymapRuntimeCatalog>(sp =>
            new KeymapRuntimeCatalog(
                sp.GetRequiredService<IKeymapRuntimeService>(),
                sp.GetRequiredService<IKeymapResolver>(),
                sp.GetRequiredService<IKeymapRuntimeProfileManager>()));

        // 013.2 — HID → Keymap → Builder Runtime bridge (single dispatcher entry).
        // 013.3 — Runtime Profile Manager (activate · reload · rollback).
        services.AddSingleton<MfdOsbNavigationBridge>();
        services.AddSingleton<IMfdOsbNavigationBridge>(sp => sp.GetRequiredService<MfdOsbNavigationBridge>());
        services.AddSingleton<IKeymapRuntimeInputBridge>(sp => sp.GetRequiredService<MfdOsbNavigationBridge>());

        // 013.4 residual (013.6 temporary gateway) — internal Keymap editor only.
        // Official user model is Layout; Launcher must not use this as product SoT.
        services.AddSingleton<IKeymapAssignmentService>(sp =>
            new KeymapAssignmentService(
                sp.GetRequiredService<IKeymapRuntimeService>(),
                sp.GetRequiredService<IKeymapRuntimeProfileManager>(),
                sp.GetRequiredService<IKeymapDefinitionPersistence>(),
                sp.GetRequiredService<IKeymapDefinitionValidator>(),
                sp.GetRequiredService<IPhysicalInputAdapter>(),
                sp.GetService<IHardwareInputBus>(),
                sp.GetService<IKeymapRuntimeInputBridge>()));

        // 013.5 / 013.6 — MFD layout model (unique user SoT) → Keymap Runtime projection.
        services.AddSingleton<IMfdLayoutPageCatalog, DefaultMfdLayoutPageCatalog>();
        services.AddSingleton<IMfdLayoutDefinitionValidator>(sp =>
            new MfdLayoutDefinitionValidator(sp.GetRequiredService<IMfdLayoutPageCatalog>()));
        services.AddSingleton<IMfdLayoutProjector, MfdLayoutProjector>();
        services.AddSingleton<IMfdLayoutKeymapMigrator>(sp =>
            new MfdLayoutKeymapMigrator(sp.GetRequiredService<IMfdLayoutPageCatalog>()));
        services.AddSingleton<StoreBackedMfdLayoutDefinitionSource>(sp =>
            new StoreBackedMfdLayoutDefinitionSource(
                sp.GetRequiredService<IMfdLayoutDefinitionValidator>(),
                sp.GetService<IMfdLayoutDefinitionStore>(),
                migrator: sp.GetRequiredService<IMfdLayoutKeymapMigrator>(),
                legacyKeymapLoader: () =>
                {
                    var keymapStore = sp.GetService<IKeymapDefinitionStore>();
                    if (keymapStore is null || !keymapStore.Exists())
                    {
                        return null;
                    }

                    var load = keymapStore.LoadAsync().GetAwaiter().GetResult();
                    return load.Status == KeymapDefinitionStoreLoadStatus.Loaded
                        ? load.Definition
                        : null;
                }));
        services.AddSingleton<IMfdLayoutDefinitionSource>(sp =>
            sp.GetRequiredService<StoreBackedMfdLayoutDefinitionSource>());
        services.AddSingleton<IMfdLayoutLoadDiagnostics>(sp =>
            sp.GetRequiredService<StoreBackedMfdLayoutDefinitionSource>());
        services.AddSingleton<IMfdLayoutDefinitionPersistence>(sp =>
            new MfdLayoutDefinitionPersistenceService(
                sp.GetRequiredService<IMfdLayoutDefinitionValidator>(),
                sp.GetService<IMfdLayoutDefinitionStore>(),
                sp.GetRequiredService<StoreBackedMfdLayoutDefinitionSource>()));
        services.AddSingleton<IMfdLayoutService>(sp =>
            new MfdLayoutService(
                sp.GetRequiredService<IMfdLayoutDefinitionSource>(),
                sp.GetRequiredService<IMfdLayoutDefinitionValidator>(),
                sp.GetRequiredService<IMfdLayoutDefinitionPersistence>(),
                sp.GetRequiredService<IMfdLayoutProjector>(),
                sp.GetRequiredService<IMfdLayoutPageCatalog>(),
                sp.GetRequiredService<IMfdLayoutKeymapMigrator>(),
                sp.GetService<IKeymapDefinitionPersistence>(),
                sp.GetService<IKeymapRuntimeProfileManager>(),
                sp.GetService<IKeymapRuntimeService>(),
                sp.GetService<IPhysicalInputAdapter>(),
                sp.GetService<IHardwareInputBus>(),
                sp.GetService<IKeymapRuntimeInputBridge>()));

        // 004.4/004.5/006.6 — session orchestration; shared resources own telemetry Start/Stop.
        services.AddSingleton<ISessionStartValidator, SessionStartValidator>();
        services.AddSingleton<ISessionPlanner, SessionPlanner>();
        services.AddSingleton<ISessionSharedResourceFactory>(sp =>
            new TelemetrySessionSharedResourceFactory(sp.GetRequiredService<ITelemetryProvider>()));
        services.AddSingleton<IMfdRuntimeInstanceFactory, FakeMfdRuntimeInstanceFactory>();
        services.AddSingleton<ILauncherSessionOrchestrator, LauncherSessionOrchestrator>();

        // 008.6F — single runtime state authority + default immediate UI marshaler (Launcher replaces marshaler).
        services.AddSingleton<IUiThreadMarshaler>(_ => ImmediateUiThreadMarshaler.Instance);
        services.AddSingleton<RuntimeStateAuthority>(sp =>
            new RuntimeStateAuthority(
                sp.GetService<ILauncherSessionOrchestrator>(),
                sp.GetService<ITelemetryProvider>()));
        services.AddSingleton<IRuntimeStateAuthority>(sp => sp.GetRequiredService<RuntimeStateAuthority>());

        // 010.2D — bounded runtime diagnostic event log (shared by DiagnosticService + future exporters).
        services.AddSingleton<IRuntimeDiagnosticLog, RuntimeDiagnosticLogBuffer>();

        // Diagnostics after session + aircraft state + runtime authority so labels share one snapshot (008.6F).
        services.AddSingleton<IDiagnosticService>(sp =>
            new FakeDiagnosticService(
                sp.GetService<IHardwareProvider>(),
                discovery: null,
                sp.GetService<ITelemetryProvider>(),
                sp.GetService<ILauncherSessionOrchestrator>(),
                sp.GetService<AircraftStateService>(),
                sp.GetService<IRuntimeStateAuthority>(),
                sp.GetRequiredService<IRuntimeDiagnosticLog>(),
                sp.GetService<IDisplayProvider>(),
                sp.GetService<IProfileService>(),
                sp.GetService<IBuilderLoadDiagnostics>(),
                sp.GetService<IKeymapRuntimeInputBridge>(),
                sp.GetService<IKeymapRuntimeProfileManager>(),
                sp.GetService<IKeymapAssignmentService>(),
                sp.GetService<IMfdLayoutService>()));

        return services;
    }
}
