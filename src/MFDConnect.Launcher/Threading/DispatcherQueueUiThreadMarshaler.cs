using Microsoft.UI.Dispatching;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Launcher.Threading;

/// <summary>WinUI DispatcherQueue marshaler — prevents COM RPC_E_WRONG_THREAD (0x8001010E) on UI bindings.</summary>
public sealed class DispatcherQueueUiThreadMarshaler : IUiThreadMarshaler
{
    private readonly DispatcherQueue _queue;

    public DispatcherQueueUiThreadMarshaler(DispatcherQueue queue)
    {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
    }

    public bool CheckAccess() => _queue.HasThreadAccess;

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_queue.HasThreadAccess)
        {
            try
            {
                action();
            }
            catch
            {
                // Subscriber/UI failures must not fault the publisher.
            }

            return;
        }

        _ = _queue.TryEnqueue(() =>
        {
            try
            {
                action();
            }
            catch
            {
                // Same isolation on the UI queue.
            }
        });
    }
}
