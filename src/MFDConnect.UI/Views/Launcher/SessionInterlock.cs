namespace MFDConnect.UI.Views.Launcher;

// User intent survives stale snapshots and the asynchronous startup gate.
// No timer, polling or second session owner.
internal sealed class SessionInterlock
{
    internal enum Action { None, Start, Stop }
    internal bool Open { get; private set; }
    internal bool Starting { get; private set; }
    internal bool Stopping { get; private set; }
    internal bool StopRequested { get; private set; }
    internal bool IsOn(bool running) => Open && !StopRequested && !Stopping && (running || Starting);

    internal Action Cover(bool canStop)
    {
        Open = !Open;
        return Open ? Action.None : RequestOff(canStop);
    }

    internal Action Toggle(bool canStart, bool canStop)
    {
        if (!Open || Stopping || StopRequested) return Action.None;
        if (Starting || canStop) return RequestOff(canStop);
        if (!canStart) return Action.None;
        Starting = true;
        return Action.Start;
    }

    // Classic uses conventional controls, but shares the same intent/transition gate.
    internal Action StartDirect(bool canStart, bool canStop)
    {
        if (!canStart || canStop || Starting || Stopping || StopRequested) return Action.None;
        Open = true;
        Starting = true;
        return Action.Start;
    }

    internal Action StopDirect(bool canStop) => RequestOff(canStop);

    private Action RequestOff(bool canStop)
    {
        StopRequested |= Starting || canStop;
        return Synchronize(canStop);
    }

    internal Action Synchronize(bool canStop)
    {
        if (Stopping) return Action.None;
        if (!StopRequested)
        {
            if (canStop) Open = true;
            return Action.None;
        }
        if (!canStop) return Action.None;
        Stopping = true;
        return Action.Stop;
    }

    internal Action Finished(Action action, bool canStop)
    {
        if (action == Action.Start)
        {
            Starting = false;
            if (!canStop && !Stopping) StopRequested = false;
        }
        else if (action == Action.Stop)
        {
            Stopping = false;
            StopRequested = false;
            if (canStop) Open = true; // Stop failed. Expose lever for immediate retry.
        }
        return Synchronize(canStop);
    }
}
