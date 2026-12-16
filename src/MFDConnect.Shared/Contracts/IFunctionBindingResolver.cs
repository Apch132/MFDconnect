using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Pure mapping: physical event + bindings → typed command. Does not execute actions.
/// </summary>
public interface IFunctionBindingResolver
{
    ResolvedFunctionCommand Resolve(
        HardwareInputEvent inputEvent,
        IReadOnlyList<FunctionBindingConfiguration> bindings,
        string? instanceId = null);
}
