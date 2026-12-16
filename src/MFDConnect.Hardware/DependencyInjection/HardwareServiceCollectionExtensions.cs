using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Hardware.Discovery;
using MFDConnect.Hardware.Input;
using MFDConnect.Hardware.Parsing;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Hardware.DependencyInjection;

/// <summary>DI helpers for the real HID hardware adapter (composition root: Launcher).</summary>
public static class HardwareServiceCollectionExtensions
{
    public static IServiceCollection AddMfdHardware(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IHidEnumerationSource, HidSharpEnumerationSource>();
        services.AddSingleton<IHardwareProvider, HidHardwareProvider>();
        services.AddSingleton<CarrierAceParser>();
        services.AddSingleton<IHidReportStreamFactory, HidSharpReportStreamFactory>();
        services.AddSingleton<IHardwareInputReaderHost, HardwareInputReaderHost>();
        return services;
    }

    /// <summary>
    /// Registers live HID input reader services without replacing an existing <see cref="IHardwareProvider"/>.
    /// Used by the Launcher after it wires discovery itself.
    /// </summary>
    public static IServiceCollection AddMfdHardwareInputReading(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<CarrierAceParser>();
        services.AddSingleton<IHidReportStreamFactory, HidSharpReportStreamFactory>();
        services.AddSingleton<IHardwareInputReaderHost, HardwareInputReaderHost>();
        return services;
    }
}
