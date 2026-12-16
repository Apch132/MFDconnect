using System.Globalization;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// TEMPORARY ENGINE renderer diagnostics (016.7.1B, extended 016.7.1C).
/// Not part of the final ENGINE visual UI.
/// <para>
/// 016.7.1C — the previous version could only be read from SIM STATUS, which requires
/// leaving ENGINE. Leaving ENGINE detaches the renderer, so the reading was always
/// "attached=false / FPS=0" whatever the real frame rate was. Session totals now survive
/// detach and the values are also surfaced on the ENGINE page itself.
/// </para>
/// </summary>
public sealed class EngineRendererDiagnostics
{
    /// <summary>A renderer attached but silent for longer than this is considered stalled.</summary>
    private static readonly TimeSpan StallThreshold = TimeSpan.FromMilliseconds(750);

    public static EngineRendererDiagnostics Current { get; } = new();

    private readonly object _gate = new();
    private long _windowStartTicks;
    private int _windowFrames;
    private double _sumFrameMs;
    private double _maxFrameMsWindow;

    public bool IsRendererAttached { get; private set; }

    public bool IsPageVisible { get; private set; }

    public bool IsPageLoaded { get; private set; }

    /// <summary>Ticks recorded in the current attach session.</summary>
    public long TotalTicks { get; private set; }

    /// <summary>Ticks recorded since process start, across all attach sessions.</summary>
    public long LifetimeTicks { get; private set; }

    /// <summary>Number of attach sessions since process start (quit/return counter).</summary>
    public int AttachSessions { get; private set; }

    public DateTimeOffset? LastTickUtc { get; private set; }

    /// <summary>FPS of the current session (kept after detach so it can be read off-page).</summary>
    public double MeasuredFps { get; private set; }

    /// <summary>Highest FPS observed since process start.</summary>
    public double PeakFps { get; private set; }

    public double AverageFrameMs { get; private set; }

    public double MaxFrameMs { get; private set; }

    public long GeometryRebuildsThisSession { get; private set; }

    /// <summary>Last exception thrown inside a frame tick — silent frame faults must be visible.</summary>
    public string? LastFrameError { get; private set; }

    public DateTimeOffset? LastFrameErrorUtc { get; private set; }

    /// <summary>Frames dropped because the tick body threw.</summary>
    public long FaultedFrames { get; private set; }

    /// <summary>Why the renderer attached or detached last (lifecycle triage).</summary>
    public string LifecycleNote { get; private set; } = "never attached";

    /// <summary>True when subscribed but no frame arrived recently — the real "0 FPS" symptom.</summary>
    public bool IsStalled
    {
        get
        {
            lock (_gate)
            {
                if (!IsRendererAttached)
                {
                    return false;
                }

                return LastTickUtc is null
                    || DateTimeOffset.UtcNow - LastTickUtc.Value > StallThreshold;
            }
        }
    }

    public void SetAttached(bool attached, string note)
    {
        lock (_gate)
        {
            IsRendererAttached = attached;
            LifecycleNote = note;
            if (attached)
            {
                AttachSessions++;
                _windowStartTicks = Environment.TickCount64;
                _windowFrames = 0;
                _sumFrameMs = 0;
                _maxFrameMsWindow = 0;
            }
        }
    }

    public void SetPageState(bool loaded, bool visible)
    {
        lock (_gate)
        {
            IsPageLoaded = loaded;
            IsPageVisible = visible;
        }
    }

    public void RecordTick(double dtSeconds)
    {
        lock (_gate)
        {
            TotalTicks++;
            LifetimeTicks++;
            LastTickUtc = DateTimeOffset.UtcNow;
            var frameMs = Math.Clamp(dtSeconds, 0, 0.25) * 1000.0;
            _windowFrames++;
            _sumFrameMs += frameMs;
            if (frameMs > _maxFrameMsWindow)
            {
                _maxFrameMsWindow = frameMs;
            }

            var elapsedMs = Environment.TickCount64 - _windowStartTicks;
            if (elapsedMs < 500)
            {
                return;
            }

            MeasuredFps = _windowFrames * 1000.0 / Math.Max(1, elapsedMs);
            if (MeasuredFps > PeakFps)
            {
                PeakFps = MeasuredFps;
            }

            AverageFrameMs = _windowFrames > 0 ? _sumFrameMs / _windowFrames : 0;
            MaxFrameMs = _maxFrameMsWindow;
            _windowStartTicks = Environment.TickCount64;
            _windowFrames = 0;
            _sumFrameMs = 0;
            _maxFrameMsWindow = 0;
        }
    }

    public void RecordFrameFault(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        lock (_gate)
        {
            FaultedFrames++;
            LastFrameError = $"{exception.GetType().Name}: {exception.Message}";
            LastFrameErrorUtc = DateTimeOffset.UtcNow;
        }
    }

    public void RecordGeometryRebuild()
    {
        lock (_gate)
        {
            GeometryRebuildsThisSession++;
        }
    }

    /// <summary>Starts a new attach session. Lifetime counters and peak FPS are preserved.</summary>
    public void BeginSession()
    {
        lock (_gate)
        {
            TotalTicks = 0;
            LastTickUtc = null;
            MeasuredFps = 0;
            AverageFrameMs = 0;
            MaxFrameMs = 0;
            GeometryRebuildsThisSession = 0;
            _windowStartTicks = Environment.TickCount64;
            _windowFrames = 0;
            _sumFrameMs = 0;
            _maxFrameMsWindow = 0;
        }
    }

    /// <summary>Test seam — clears everything including lifetime counters.</summary>
    public void ResetAll()
    {
        lock (_gate)
        {
            BeginSession();
            LifetimeTicks = 0;
            AttachSessions = 0;
            PeakFps = 0;
            FaultedFrames = 0;
            LastFrameError = null;
            LastFrameErrorUtc = null;
            IsRendererAttached = false;
            IsPageLoaded = false;
            IsPageVisible = false;
            LifecycleNote = "never attached";
        }
    }

    public string FormatSummary()
    {
        lock (_gate)
        {
            var inv = CultureInfo.InvariantCulture;
            var last = LastTickUtc?.ToString("HH:mm:ss.fff") ?? "—";
            return
                $"ENGINE RENDER · FPS={MeasuredFps.ToString("0.0", inv)} · peak={PeakFps.ToString("0.0", inv)}" +
                $" · ticks={TotalTicks.ToString(inv)} · lifetime={LifetimeTicks.ToString(inv)}" +
                $" · sessions={AttachSessions.ToString(inv)} · last={last}" +
                $" · avg={AverageFrameMs.ToString("0.1", inv)}ms · max={MaxFrameMs.ToString("0.1", inv)}ms" +
                $" · attached={IsRendererAttached} · loaded={IsPageLoaded} · visible={IsPageVisible} · stalled={IsStalled}" +
                $" · geoRebuilds={GeometryRebuildsThisSession.ToString(inv)} · faults={FaultedFrames.ToString(inv)}" +
                $" · [{LifecycleNote}]" +
                (LastFrameError is null ? string.Empty : $" · err={LastFrameError}");
        }
    }

    /// <summary>Rows for the temporary on-page probe overlay.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> FormatRows()
    {
        lock (_gate)
        {
            var inv = CultureInfo.InvariantCulture;
            return
            (KeyValuePair<string, string>[])[
                new("FPS", $"{MeasuredFps.ToString("0.0", inv)} · peak {PeakFps.ToString("0.0", inv)}" +
                    $" · avg {AverageFrameMs.ToString("0.1", inv)}ms · max {MaxFrameMs.ToString("0.1", inv)}ms"),
                new("TICKS", $"{TotalTicks.ToString(inv)} session · {LifetimeTicks.ToString(inv)} lifetime" +
                    $" · {AttachSessions.ToString(inv)} attach"),
                new("LAST TICK", LastTickUtc?.ToString("HH:mm:ss.fff") ?? "—"),
                new("RENDERER", $"attached={IsRendererAttached} · loaded={IsPageLoaded}" +
                    $" · visible={IsPageVisible} · stalled={IsStalled}"),
                new("GEOMETRY", $"{GeometryRebuildsThisSession.ToString(inv)} rebuilds" +
                    $" · {FaultedFrames.ToString(inv)} faulted frames"),
                new("LIFECYCLE", LifecycleNote),
                new("FRAME ERROR", LastFrameError ?? "none"),
            ];
        }
    }
}
