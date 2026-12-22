using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>One selector per display. Initial neutral falls back to the existing military HOME.</summary>
public sealed class CivilModeState
{
    private int _active;
    public bool Active => Volatile.Read(ref _active) != 0;

    public bool Select(SwitchLogicalPosition position)
    {
        var next = position switch
        {
            SwitchLogicalPosition.Position1 => 1,
            SwitchLogicalPosition.Position3 => 0,
            _ => -1
        };
        return next >= 0 && Interlocked.Exchange(ref _active, next) != next;
    }
}

public interface ICivilEndpoint
{
    bool Civil { get; }
    event Action? ModeChanged;
    void SelectPosition(SwitchLogicalPosition position);
}
