using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Process-wide fan-out for typed hardware input events.
/// Readers / fakes publish; navigation bridge and diagnostics subscribe.
/// </summary>
public interface IHardwareInputBus
{
    event EventHandler<HardwareInputEvent>? InputReceived;

    void Publish(HardwareInputEvent inputEvent);
}
