using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Routes physical OSB / hardware events to the matching instance <see cref="IMfdNavigationService"/>.
/// Views and page ViewModels never call this with HID types — only the bus / readers publish events.
/// </summary>
public interface IMfdOsbNavigationBridge
{
    /// <summary>Handles one hardware event (also subscribed from <see cref="IHardwareInputBus"/>).</summary>
    void Handle(HardwareInputEvent inputEvent);
}
