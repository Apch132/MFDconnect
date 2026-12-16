using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// In-process hardware input fan-out. Thread-safe publish; subscriber exceptions are isolated.
/// </summary>
public sealed class HardwareInputBus : IHardwareInputBus
{
    public event EventHandler<HardwareInputEvent>? InputReceived;

    public void Publish(HardwareInputEvent inputEvent)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);

        var handlers = InputReceived;
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<HardwareInputEvent> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, inputEvent);
            }
            catch
            {
                // Never let a subscriber fault the input path.
            }
        }
    }
}
