using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Runtime;
using MFDConnect.UI.Views.Runtime;
using Windows.Graphics;
using WinRT.Interop;

namespace MFDConnect.Launcher.Runtime;

/// <summary>
/// Creates WinUI MFD windows for PhysicalD1 (borderless fullscreen) or DesktopFallback (resizable) — 008.6F / 010.2B.
/// Hosts <see cref="MfdRuntimeHostView"/> — never the development ShellView Viewbox preview.
/// Ready is published only after HWND + AppWindow visibility are confirmed.
/// </summary>
public sealed class WinUiMfdRuntimeInstanceFactory : IMfdRuntimeInstanceFactory
{
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly IDisplayProvider _displayProvider;

    public WinUiMfdRuntimeInstanceFactory(DispatcherQueue dispatcherQueue, IDisplayProvider displayProvider)
    {
        _dispatcherQueue = dispatcherQueue ?? throw new ArgumentNullException(nameof(dispatcherQueue));
        _displayProvider = displayProvider ?? throw new ArgumentNullException(nameof(displayProvider));
    }

    public Task<IMfdRuntimeInstance> CreateAsync(
        PlannedMfdInstance planned,
        ISessionSharedResources sharedResources,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(sharedResources);

        if (!planned.IsPlacementReady || planned.ResolvedTarget?.Placement is null)
        {
            return Task.FromException<IMfdRuntimeInstance>(
                new InvalidOperationException("Cannot create MFD window without resolved placement."));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var tcs = new TaskCompletionSource<IMfdRuntimeInstance>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = _dispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var instance = CreateOnUiThread(planned);
                tcs.TrySetResult(instance);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        if (!queued)
        {
            tcs.TrySetException(new InvalidOperationException("Failed to marshal MFD window creation to the UI thread."));
        }

        return tcs.Task.WaitAsync(cancellationToken);
    }

    private WinUiMfdRuntimeInstance CreateOnUiThread(PlannedMfdInstance planned)
    {
        var requested = planned.ResolvedTarget!.Placement!.WithCalibration(planned.Calibration);
        var targetDisplay = planned.ResolvedTarget.ObservedDisplay!;
        var requestedBounds = new DisplayRectangle(
            requested.WindowX,
            requested.WindowY,
            requested.WindowWidth,
            requested.WindowHeight).ToBoundsString();
        var threadId = Environment.CurrentManagedThreadId;

        _displayProvider.Refresh();
        var activeDisplays = _displayProvider.GetDisplays();
        var validation = WindowPlacementValidator.Validate(requested, targetDisplay, activeDisplays);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(validation.Reason);
        }

        var placement = validation.Applied;
        var fallbackUsed = validation.FallbackUsed;
        var mode = fallbackUsed ? MfdDisplayMode.DesktopFallback : planned.DisplayMode;

        var host = new MfdRuntimeHostView
        {
            InstanceTitle = $"MFDConnect — {planned.DisplayName}",
            DisplayMode = mode,
            ConfigurationInstanceId = planned.ConfigurationInstanceId.Value,
        };
        host.ApplyPlacement(placement, planned.Calibration);

        var window = new Window
        {
            Title = $"MFDConnect — {planned.DisplayName}",
            Content = host,
            SystemBackdrop = null,
        };
        // Absolute black client fill — no green theme bleed around the viewport.
        host.Background = new SolidColorBrush(Colors.Black);

        var appWindow = window.AppWindow;
        if (mode == MfdDisplayMode.DesktopFallback)
        {
            ConfigureDesktopPresenter(appWindow);
        }
        else
        {
            ConfigureBorderlessPresenter(appWindow);
        }

        // Activate first so HWND / compositor surface exist before secondary-monitor MoveAndResize.
        window.Activate();

        var rect = new RectInt32(
            placement.WindowX,
            placement.WindowY,
            placement.WindowWidth,
            placement.WindowHeight);
        appWindow.MoveAndResize(rect);
        appWindow.Show();
        window.Activate();
        // Second apply after Activate — RasterizationScale / DisplayArea often settle only then.
        appWindow.MoveAndResize(rect);
        host.ApplyPlacement(placement, planned.Calibration);

        var hwnd = WindowNative.GetWindowHandle(window);
        var isVisible = appWindow.IsVisible && hwnd != IntPtr.Zero;

        // Last-chance visible fallback if PhysicalD1 activate still yields a non-visible window.
        if (!isVisible && !fallbackUsed)
        {
            var primary = activeDisplays.FirstOrDefault(d => d.IsAvailable && d.IsPrimary)
                ?? activeDisplays.FirstOrDefault(d => d.IsAvailable)
                ?? targetDisplay;
            var hostBounds = primary.WorkArea.IsEmpty ? primary.Bounds : primary.WorkArea;
            placement = WindowPlacementProposal.ForDesktopFallback(hostBounds);
            fallbackUsed = true;
            mode = MfdDisplayMode.DesktopFallback;
            host.DisplayMode = mode;
            ConfigureDesktopPresenter(appWindow);
            rect = new RectInt32(
                placement.WindowX,
                placement.WindowY,
                placement.WindowWidth,
                placement.WindowHeight);
            appWindow.MoveAndResize(rect);
            appWindow.Show();
            window.Activate();
            host.ApplyPlacement(placement, planned.Calibration);
            hwnd = WindowNative.GetWindowHandle(window);
            isVisible = appWindow.IsVisible && hwnd != IntPtr.Zero;
        }

        var appliedBounds = new DisplayRectangle(
            placement.WindowX,
            placement.WindowY,
            placement.WindowWidth,
            placement.WindowHeight).ToBoundsString();
        var modeLabel = mode == MfdDisplayMode.DesktopFallback ? "DesktopFallback" : "PhysicalD1";
        var hwndStr = hwnd == IntPtr.Zero ? null : $"0x{hwnd.ToInt64():X}";
        var transition = isVisible
            ? (fallbackUsed ? "Activate→Visible (DesktopFallback)" : "Activate→Visible")
            : "Activate→NotVisible";

        if (!isVisible)
        {
            try
            {
                window.Close();
            }
            catch
            {
                // Best-effort.
            }

            throw new InvalidOperationException(
                $"MFD window not visible after Activate/MoveAndResize. "
                + $"Requested={requestedBounds}; Applied={appliedBounds}; "
                + $"HWND={hwndStr ?? "none"}; AppWindow.IsVisible={appWindow.IsVisible}; "
                + $"FallbackUsed={fallbackUsed}; Validation={validation.Reason}");
        }

        var snapshot = new MfdRuntimeInstanceSnapshot(
            RuntimeId: MfdRuntimeInstanceId.CreateNew(),
            ConfigurationInstanceId: planned.ConfigurationInstanceId,
            DisplayName: planned.DisplayName,
            LifecycleState: RuntimeInstanceLifecycleState.Ready,
            CurrentDestinationKey: planned.InitialDestination.Key,
            DisplayAvailabilityStatus:
                $"{targetDisplay.WindowsDisplayLabel} · {planned.ResolvedTarget.Method} · {modeLabel}"
                + (fallbackUsed ? " · PlacementFallback" : string.Empty),
            HardwareAvailabilityStatus: "Associated",
            CreationStatus: $"Ready · Visible · {modeLabel} · {appliedBounds}"
                + (fallbackUsed ? " · Fallback" : string.Empty),
            LocalError: fallbackUsed ? validation.Reason : null,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            WindowCreated: true,
            Hwnd: hwndStr,
            AppWindowId: appWindow.Id.Value.ToString(),
            DispatcherThreadId: threadId,
            TargetDisplay: targetDisplay.WindowsDisplayLabel,
            RequestedBounds: requestedBounds,
            AppliedBounds: appliedBounds,
            IsVisible: true,
            IsClosed: false,
            LastWindowTransition: transition,
            LastWindowError: null,
            PlacementFallbackUsed: fallbackUsed);

        return new WinUiMfdRuntimeInstance(
            window,
            host,
            snapshot,
            planned.ConfigurationInstanceId,
            placement.AllowManualMove || mode == MfdDisplayMode.DesktopFallback);
    }

    internal static void ConfigureBorderlessPresenter(AppWindow appWindow)
    {
        ArgumentNullException.ThrowIfNull(appWindow);

        appWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        appWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        appWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        appWindow.TitleBar.ButtonForegroundColor = Colors.Transparent;
        appWindow.TitleBar.ButtonInactiveForegroundColor = Colors.Transparent;

        if (appWindow.Presenter is not OverlappedPresenter overlapped)
        {
            appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            overlapped = (OverlappedPresenter)appWindow.Presenter;
        }

        overlapped.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        overlapped.IsResizable = false;
        overlapped.IsMaximizable = false;
        overlapped.IsMinimizable = false;
        overlapped.IsAlwaysOnTop = false;
    }

    internal static void ConfigureDesktopPresenter(AppWindow appWindow)
    {
        ArgumentNullException.ThrowIfNull(appWindow);
        appWindow.TitleBar.ExtendsContentIntoTitleBar = false;

        if (appWindow.Presenter is OverlappedPresenter overlapped)
        {
            overlapped.SetBorderAndTitleBar(true, true);
            overlapped.IsResizable = true;
            overlapped.IsMaximizable = true;
            overlapped.IsMinimizable = true;
        }
    }
}

/// <summary>Owned WinUI MFD window runtime instance with live calibration updates.</summary>
public sealed class WinUiMfdRuntimeInstance : IMfdRuntimeInstance
{
    private readonly Window _window;
    private readonly MfdRuntimeHostView _host;
    private readonly MfdInstanceId _configurationInstanceId;
    private MfdRuntimeInstanceSnapshot _snapshot;
    private bool _disposed;
    private bool _closing;

    public WinUiMfdRuntimeInstance(
        Window window,
        MfdRuntimeHostView host,
        MfdRuntimeInstanceSnapshot snapshot,
        MfdInstanceId configurationInstanceId,
        bool allowManualMove)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _configurationInstanceId = configurationInstanceId;
        AllowManualMove = allowManualMove;
        MfdRuntimeCalibrationHub.Changed += OnCalibrationChanged;
        _window.Closed += OnWindowClosed;
    }

    public bool AllowManualMove { get; }

    public MfdRuntimeInstanceSnapshot Snapshot => _snapshot;

    public event EventHandler? SnapshotChanged;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CloseWindow();
        _snapshot = _snapshot with
        {
            LifecycleState = RuntimeInstanceLifecycleState.Stopped,
            CreationStatus = "Stopped",
            IsVisible = false,
            IsClosed = true,
            LastWindowTransition = "Stop→Closed",
        };
        SnapshotChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        MfdRuntimeCalibrationHub.Changed -= OnCalibrationChanged;
        _window.Closed -= OnWindowClosed;
        CloseWindow();
        return ValueTask.CompletedTask;
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (_closing)
        {
            return;
        }

        _snapshot = _snapshot with
        {
            LifecycleState = RuntimeInstanceLifecycleState.Stopped,
            CreationStatus = "Closed",
            IsVisible = false,
            IsClosed = true,
            LastWindowTransition = "Closed",
        };
        SnapshotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnCalibrationChanged(MfdInstanceId instanceId, D1CalibrationConfiguration calibration, bool showMire)
    {
        if (instanceId != _configurationInstanceId)
        {
            return;
        }

        _host.DispatcherQueue.TryEnqueue(() => _host.ApplyCalibration(calibration, showMire));
    }

    private void CloseWindow()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        try
        {
            _window.Close();
        }
        catch
        {
            // Best-effort close.
        }
    }
}
