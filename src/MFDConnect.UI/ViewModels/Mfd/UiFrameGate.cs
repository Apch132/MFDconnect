using MFDConnect.Shared.Contracts;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>One pending UI callback per page. Apply reads the latest state at execution time.</summary>
internal sealed class UiFrameGate
{
    private int _queued;

    public void Offer(IUiThreadMarshaler dispatcher, Action apply)
    {
        if (Interlocked.Exchange(ref _queued, 1) != 0) return;
        try
        {
            dispatcher.Post(() =>
            {
                Volatile.Write(ref _queued, 0);
                apply();
            });
        }
        catch
        {
            Volatile.Write(ref _queued, 0);
            throw;
        }
    }
}
