using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>In-memory runtime instance — no WinUI, handles, or Windows API.</summary>
public sealed class FakeMfdRuntimeInstance : IMfdRuntimeInstance
{
    private MfdRuntimeInstanceSnapshot _snapshot;

    public FakeMfdRuntimeInstance(MfdRuntimeInstanceSnapshot snapshot)
    {
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
    }

    public MfdRuntimeInstanceSnapshot Snapshot => _snapshot;

    public event EventHandler? SnapshotChanged;

    /// <summary>Test hook: simulate user closing the window while the session is live.</summary>
    public void SimulateUserClose()
    {
        _snapshot = _snapshot with
        {
            LifecycleState = RuntimeInstanceLifecycleState.Stopped,
            CreationStatus = "Closed (user)",
            IsVisible = false,
            IsClosed = true,
            LastWindowTransition = "Closed",
            LastWindowError = null,
        };
        SnapshotChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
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

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>
/// Fake runtime factory. Supports test hooks for delay / per-instance failure without Windows APIs.
/// Ready is published only when WindowCreated and IsVisible are both true (010.2B).
/// </summary>
public sealed class FakeMfdRuntimeInstanceFactory : IMfdRuntimeInstanceFactory
{
    /// <summary>
    /// When returning non-null, that instance creation fails with the exception.
    /// </summary>
    public Func<PlannedMfdInstance, Exception?>? FailWhen { get; set; }

    public TimeSpan CreationDelay { get; set; }

    /// <summary>When false, creation throws (no window object).</summary>
    public bool SimulateWindowCreated { get; set; } = true;

    /// <summary>When false after a successful create path, instance is Faulted (never Ready).</summary>
    public bool SimulateVisible { get; set; } = true;

    /// <summary>When true, requested placement is treated as off-screen and DesktopFallback is used.</summary>
    public bool ForcePlacementFallback { get; set; }

    public int ActivateCallCount { get; private set; }

    public IReadOnlyList<IMfdRuntimeInstance> CreatedInstances => _created;

    private readonly List<IMfdRuntimeInstance> _created = [];

    public Task<IMfdRuntimeInstance> CreateAsync(
        PlannedMfdInstance planned,
        ISessionSharedResources sharedResources,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(planned);
        ArgumentNullException.ThrowIfNull(sharedResources);
        return CreateCoreAsync(planned, cancellationToken);
    }

    private async Task<IMfdRuntimeInstance> CreateCoreAsync(
        PlannedMfdInstance planned,
        CancellationToken cancellationToken)
    {
        if (CreationDelay > TimeSpan.Zero)
        {
            await Task.Delay(CreationDelay, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var failure = FailWhen?.Invoke(planned);
        if (failure is not null)
        {
            throw failure;
        }

        if (!SimulateWindowCreated)
        {
            throw new InvalidOperationException("Fake window was not created.");
        }

        // Logical Activate step (must happen before Ready).
        ActivateCallCount++;

        var now = DateTimeOffset.UtcNow;
        var display = planned.ResolvedTarget?.ObservedDisplay;
        var requested = planned.ResolvedTarget?.Placement;
        var requestedBounds = requested is null
            ? null
            : new DisplayRectangle(
                requested.WindowX,
                requested.WindowY,
                requested.WindowWidth,
                requested.WindowHeight).ToBoundsString();

        var active = display is null ? Array.Empty<DisplayInfo>() : new[] { display };
        WindowPlacementProposal? appliedProposal = requested;
        var fallbackUsed = ForcePlacementFallback;
        string? appliedBounds = requestedBounds;
        string transition = "Activate→Visible";

        if (requested is not null && display is not null)
        {
            var validation = ForcePlacementFallback
                ? WindowPlacementValidator.Validate(
                    requested,
                    targetDisplay: null,
                    activeDisplays: Array.Empty<DisplayInfo>())
                : WindowPlacementValidator.Validate(requested, display, active);

            // Force fallback path for tests when requested: empty active list → fallback needs a host.
            if (ForcePlacementFallback)
            {
                var host = display;
                appliedProposal = WindowPlacementProposal.ForDesktopFallback(
                    host.WorkArea.IsEmpty ? host.Bounds : host.WorkArea);
                fallbackUsed = true;
                appliedBounds = new DisplayRectangle(
                    appliedProposal.WindowX,
                    appliedProposal.WindowY,
                    appliedProposal.WindowWidth,
                    appliedProposal.WindowHeight).ToBoundsString();
                transition = "Activate→Visible (DesktopFallback)";
            }
            else if (validation.IsValid)
            {
                appliedProposal = validation.Applied;
                fallbackUsed = validation.FallbackUsed;
                appliedBounds = new DisplayRectangle(
                    appliedProposal.WindowX,
                    appliedProposal.WindowY,
                    appliedProposal.WindowWidth,
                    appliedProposal.WindowHeight).ToBoundsString();
                if (fallbackUsed)
                {
                    transition = "Activate→Visible (DesktopFallback)";
                }
            }
        }

        var isVisible = SimulateVisible;
        if (!isVisible)
        {
            throw new InvalidOperationException("Fake window created but not visible after Activate.");
        }

        var displayStatus = planned.ResolvedTarget is { IsResolved: true, ObservedDisplay: { } obs }
            ? $"{obs.WindowsDisplayLabel} · {planned.ResolvedTarget.Method} (fake)"
            : "Fake · associated";

        var modeLabel = fallbackUsed
            ? "DesktopFallback"
            : planned.DisplayMode.ToString();

        var snapshot = new MfdRuntimeInstanceSnapshot(
            RuntimeId: MfdRuntimeInstanceId.CreateNew(),
            ConfigurationInstanceId: planned.ConfigurationInstanceId,
            DisplayName: planned.DisplayName,
            LifecycleState: RuntimeInstanceLifecycleState.Ready,
            CurrentDestinationKey: planned.InitialDestination.Key,
            DisplayAvailabilityStatus: displayStatus,
            HardwareAvailabilityStatus: "Fake · associated",
            CreationStatus: $"Ready · {modeLabel} · {appliedBounds}",
            LocalError: null,
            CreatedAtUtc: now,
            WindowCreated: true,
            Hwnd: "0xFAKE",
            AppWindowId: "fake-app-window",
            DispatcherThreadId: Environment.CurrentManagedThreadId,
            TargetDisplay: display?.WindowsDisplayLabel,
            RequestedBounds: requestedBounds,
            AppliedBounds: appliedBounds,
            IsVisible: true,
            IsClosed: false,
            LastWindowTransition: transition,
            LastWindowError: null,
            PlacementFallbackUsed: fallbackUsed);

        var instance = new FakeMfdRuntimeInstance(snapshot);
        _created.Add(instance);
        return instance;
    }
}
