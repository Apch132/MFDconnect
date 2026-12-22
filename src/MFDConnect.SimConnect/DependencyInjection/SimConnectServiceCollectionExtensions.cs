using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect.DependencyInjection;

/// <summary>
/// Registers the real SimConnect telemetry provider. Composition root (Launcher) calls this
/// to replace the Core Fake while keeping Fake selectable via <c>MFDCONNECT_TELEMETRY=Fake</c>.
/// </summary>
public static class SimConnectServiceCollectionExtensions
{
    public const string TelemetrySourceEnvironmentVariable = "MFDCONNECT_TELEMETRY";

    public static bool PreferFakeTelemetrySource()
    {
        var value = Environment.GetEnvironmentVariable(TelemetrySourceEnvironmentVariable);
        return string.Equals(value, "Fake", StringComparison.OrdinalIgnoreCase);
    }

    public static IServiceCollection AddMfdSimConnect(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<SimConnectTelemetryOptions>();
        services.TryAddSingleton(SimVarIndexLimits.Default);
        services.TryAddSingleton<ISimConnectSessionFactory>(sp =>
            new SimConnectNetSessionFactory(
                sp.GetService<ISimVarCatalog>() ?? SimVarCatalog.Default,
                sp.GetService<ISimVarAvailabilityTracker>(),
                sp.GetService<SimVarIndexLimits>() ?? SimVarIndexLimits.Default)
            { Traffic = sp.GetService<IMapTrafficSource>() as IMapTrafficFeed,
                Navaids = sp.GetService<IMapNavigationSource>() as IMapNavigationFeed, Airports = sp.GetService<ICivilAirportFeed>() });
        // Explicit factory — the options-only ctor would ignore ISimConnectSessionFactory
        // and leave the availability tracker unwired (ActiveGroups=0 / AVAILABLE=0).
        services.TryAddSingleton<SimConnectTelemetryProvider>(sp =>
            new SimConnectTelemetryProvider(
                sp.GetService<SimConnectTelemetryOptions>() ?? new SimConnectTelemetryOptions(),
                sp.GetRequiredService<ISimConnectSessionFactory>()));
        return services;
    }

    /// <summary>
    /// Replaces <see cref="ITelemetryProvider"/> / <see cref="ISimulatorCommandPort"/> with the real adapter.
    /// Does nothing when <see cref="PreferFakeTelemetrySource"/> is true.
    /// </summary>
    public static IServiceCollection UseMfdSimConnectTelemetry(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (PreferFakeTelemetrySource())
        {
            return services;
        }

        services.AddMfdSimConnect();
        services.RemoveAll<ITelemetryProvider>();
        services.RemoveAll<ISimulatorCommandPort>();
        services.RemoveAll<ITelemetryBagProbe>();
        services.AddSingleton<ITelemetryProvider>(sp => sp.GetRequiredService<SimConnectTelemetryProvider>());
        services.AddSingleton<ISimulatorCommandPort>(sp => sp.GetRequiredService<SimConnectTelemetryProvider>());
        services.AddSingleton<ITelemetryBagProbe>(sp => sp.GetRequiredService<SimConnectTelemetryProvider>());
        return services;
    }
}
