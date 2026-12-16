using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Persistence.Stores;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Persistence.DependencyInjection;

/// <summary>
/// DI registration for Persistence adapters. Composition root: Launcher.
/// </summary>
public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddMfdPersistence(
        this IServiceCollection services,
        string? configurationFilePath = null,
        string? builderDefinitionFilePath = null,
        string? keymapDefinitionFilePath = null,
        string? mfdLayoutDefinitionFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = ProductInfo.Name;

        var path = string.IsNullOrWhiteSpace(configurationFilePath)
            ? LauncherConfigurationPaths.DefaultFilePath
            : configurationFilePath;

        var builderPath = string.IsNullOrWhiteSpace(builderDefinitionFilePath)
            ? BuilderDefinitionPaths.DefaultFilePath
            : builderDefinitionFilePath;

        var keymapPath = string.IsNullOrWhiteSpace(keymapDefinitionFilePath)
            ? KeymapDefinitionPaths.DefaultFilePath
            : keymapDefinitionFilePath;

        var layoutPath = string.IsNullOrWhiteSpace(mfdLayoutDefinitionFilePath)
            ? MfdLayoutDefinitionPaths.DefaultFilePath
            : mfdLayoutDefinitionFilePath;

        services.AddSingleton<ILauncherConfigurationStore>(_ => new FileLauncherConfigurationStore(path));
        services.AddSingleton<IEfbInstaller>(_ => new EfbInstaller(Path.Combine(AppContext.BaseDirectory,"EfbBridge"),
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "efb-install.v1.json")));
        services.AddSingleton<IAircraftIconStore>(_ => new FileAircraftIconStore(
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "aircraft-icons.v1.json")));
        services.AddSingleton<IBuilderDefinitionStore>(_ => new FileBuilderDefinitionStore(builderPath));
        services.AddSingleton<IKeymapDefinitionStore>(_ => new FileKeymapDefinitionStore(keymapPath));
        services.AddSingleton<IMfdLayoutDefinitionStore>(_ => new FileMfdLayoutDefinitionStore(layoutPath));
        return services;
    }
}
