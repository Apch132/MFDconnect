using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// Resilient animation clock for animated systems pages (016.7.1C).
/// <para>
/// Owns a <see cref="CompositionTarget.Rendering"/> subscription bound to a host element's
/// load state. Three hardening rules over a plain Loaded/Unloaded pair, each of which caused
/// the observed permanent 0 FPS on ENGINE:
/// </para>
/// <list type="number">
/// <item>Unloaded is deferred-verified: the MFD shell re-hosts the content zone when it
/// switches to under-chrome mode, which raises Unloaded on an element that is still in the
/// tree. Detaching on that event stopped the loop for good.</item>
/// <item>A watchdog re-subscribes when the loop is attached but no frame arrived, instead of
/// silently reporting 0 FPS forever.</item>
/// <item>Frame exceptions are caught and recorded, so one bad frame cannot kill the
/// subscription without a trace.</item>
/// </list>
/// <para>Frame cadence is fully independent of telemetry cadence: the callback fires on every
/// compositor frame and receives the elapsed time, never a telemetry sample.</para>
/// </summary>
public sealed class SystemsRenderLoop : IDisposable
{
    /// <summary>Watchdog interval — also the maximum time a stall can go unnoticed.</summary>
    private static readonly TimeSpan WatchdogInterval = TimeSpan.FromMilliseconds(1000);

    private readonly FrameworkElement _host;
    private readonly Action<double> _onFrame;
    private readonly EngineRendererDiagnostics _diagnostics;
    private readonly DispatcherQueueTimer? _watchdog;
    private long _lastFrameTicks;
    private bool _subscribed;
    private bool _disposed;
    private int _selfHeals;

    public SystemsRenderLoop(
        FrameworkElement host,
        Action<double> onFrame,
        EngineRendererDiagnostics? diagnostics = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _onFrame = onFrame ?? throw new ArgumentNullException(nameof(onFrame));
        _diagnostics = diagnostics ?? EngineRendererDiagnostics.Current;

        _host.Loaded += OnHostLoaded;
        _host.Unloaded += OnHostUnloaded;

        var queue = _host.DispatcherQueue;
        if (queue is not null)
        {
            _watchdog = queue.CreateTimer();
            _watchdog.Interval = WatchdogInterval;
            _watchdog.IsRepeating = true;
            _watchdog.Tick += OnWatchdogTick;
        }
    }

    /// <summary>True while the compositor callback is subscribed.</summary>
    public bool IsRunning => _subscribed;

    /// <summary>Number of times the watchdog had to re-subscribe a stalled loop.</summary>
    public int SelfHealCount => _selfHeals;

    /// <summary>Raised after every successful frame batch — used by page-level probes.</summary>
    public event Action? Ticked;

    /// <summary>Starts the loop when the host is already loaded (page cache re-entry).</summary>
    public void StartIfHostLoaded()
    {
        if (_host.IsLoaded)
        {
            Start("host already loaded");
        }
    }

    public void Start(string reason)
    {
        if (_disposed || _subscribed)
        {
            return;
        }

        CompositionTarget.Rendering += OnRendering;
        _subscribed = true;
        _lastFrameTicks = Environment.TickCount64;
        _diagnostics.BeginSession();
        _diagnostics.SetAttached(true, $"attached: {reason}");
        _diagnostics.SetPageState(_host.IsLoaded, _host.Visibility == Visibility.Visible);
        _watchdog?.Start();
    }

    public void Stop(string reason)
    {
        if (!_subscribed)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRendering;
        _subscribed = false;
        _watchdog?.Stop();
        _diagnostics.SetAttached(false, $"detached: {reason}");
        _diagnostics.SetPageState(_host.IsLoaded, false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop("disposed");
        _host.Loaded -= OnHostLoaded;
        _host.Unloaded -= OnHostUnloaded;
        if (_watchdog is not null)
        {
            _watchdog.Tick -= OnWatchdogTick;
        }
    }

    private void OnHostLoaded(object sender, RoutedEventArgs e) => Start("host Loaded");

    private void OnHostUnloaded(object sender, RoutedEventArgs e)
    {
        // The shell re-parents the content zone when ENGINE switches to under-chrome mode.
        // That raises Unloaded while the page stays in the tree, so confirm on the next
        // dispatcher pass before giving up the compositor callback.
        var queue = _host.DispatcherQueue;
        if (queue is null)
        {
            Stop("host Unloaded (no dispatcher)");
            return;
        }

        queue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (_disposed)
            {
                return;
            }

            if (_host.IsLoaded)
            {
                // Re-hosted, not navigated away — keep animating.
                _diagnostics.SetPageState(true, _host.Visibility == Visibility.Visible);
                return;
            }

            Stop("host Unloaded (confirmed)");
        });
    }

    private void OnWatchdogTick(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !_subscribed)
        {
            return;
        }

        _diagnostics.SetPageState(_host.IsLoaded, _host.Visibility == Visibility.Visible);
        if (!_diagnostics.IsStalled)
        {
            return;
        }

        // Attached but no frames: re-subscribe once per stall so the page recovers
        // instead of sitting at 0 FPS until the next navigation.
        _selfHeals++;
        CompositionTarget.Rendering -= OnRendering;
        CompositionTarget.Rendering += OnRendering;
        _lastFrameTicks = Environment.TickCount64;
        _diagnostics.SetAttached(true, $"re-attached by watchdog (#{_selfHeals})");
    }

    private void OnRendering(object? sender, object e)
    {
        var now = Environment.TickCount64;
        var dt = Math.Clamp((now - _lastFrameTicks) / 1000.0, 0, 0.05);
        _lastFrameTicks = now;
        _diagnostics.RecordTick(dt);

        try
        {
            _onFrame(dt);
            Ticked?.Invoke();
        }
        catch (Exception ex)
        {
            // A throwing frame must never silently kill the subscription.
            _diagnostics.RecordFrameFault(ex);
        }
    }
}
