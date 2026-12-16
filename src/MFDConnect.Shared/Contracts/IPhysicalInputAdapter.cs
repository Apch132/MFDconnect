using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Translates raw <see cref="HardwareInputEvent"/> values into catalogue-backed
/// <see cref="NormalizedPhysicalInputEvent"/> instances.
/// Does not resolve Keymap bindings or dispatch Builder functions.
/// </summary>
public interface IPhysicalInputAdapter
{
    /// <summary>
    /// Attempts to normalize a hardware bus event.
    /// Returns false for lifecycle-only events or unknown physical ids.
    /// </summary>
    bool TryNormalize(HardwareInputEvent inputEvent, out NormalizedPhysicalInputEvent normalized);
}
