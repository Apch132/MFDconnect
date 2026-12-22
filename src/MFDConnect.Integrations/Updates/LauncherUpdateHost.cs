using System.Diagnostics;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Integrations.Updates;

public sealed class LauncherUpdateHost : IUpdateHost
{
    private readonly ILauncherSessionOrchestrator _session;

    /// <summary>Queues work on the window thread; returns false when it cannot be queued.</summary>
    public Func<Action, bool>? Dispatch { get; set; }

    public Action? Exit { get; set; }

    public LauncherUpdateHost(ILauncherSessionOrchestrator session)
    {
        _session = session;
        _session.StateChanged += (_, _) => SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? SessionChanged;

    public bool SessionActive => _session.State is SessionState.Starting or SessionState.Running or SessionState.Stopping;

    public int LauncherInstanceCount
    {
        get
        {
            var processes = Process.GetProcessesByName("MFDConnect.Launcher");
            foreach (var process in processes) process.Dispose();
            return processes.Length;
        }
    }

    public int LauncherProcessId => Environment.ProcessId;

    public string LauncherPath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "MFDConnect.Launcher.exe");

    public Task<bool> RequestExitAsync(Func<bool> commit)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = Dispatch is { } dispatch && dispatch(() =>
        {
            try
            {
                if (SessionActive || Exit is null || !commit())
                {
                    completion.TrySetResult(false);
                    return;
                }

                Exit();
                completion.TrySetResult(true);
            }
            catch (Exception)
            {
                completion.TrySetResult(false);
            }
        });
        if (!queued) completion.TrySetResult(false);
        return completion.Task;
    }
}
