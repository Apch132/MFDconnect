using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Domain aircraft-state facade: projects coordinator snapshots, applies degradation policy,
/// and publishes immutable states to multi-window consumers (push / latest-wins).
/// Does not own SimConnect Start/Stop.
/// </summary>
public sealed class AircraftStateService : IAircraftStateService, IDisposable
{
    private void Notify<T>(EventHandler<T>? handlers, T value)
    {
        foreach (var callback in Delegate.EnumerateInvocationList(handlers))
        {
            try { callback(this, value); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError($"Observer failed: {ex}"); }
        }
    }

    private void Notify(EventHandler? handlers, EventArgs value)
    {
        foreach (var callback in Delegate.EnumerateInvocationList(handlers))
        {
            try { callback(this, value); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError($"Observer failed: {ex}"); }
        }
    }

    private readonly AircraftStateCoordinator _coordinator;
    private readonly AircraftStateStore _store;
    private readonly TimeProvider _time;
    private readonly IDisposable _snapshotSubscription;
    private readonly IDisposable _connectionSubscription;
    private bool _disposed;
    private readonly bool _isolated;

    public AircraftStateService(
        AircraftStateCoordinator coordinator,
        TimeProvider? timeProvider = null, bool isolateConsumers = false)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _time = timeProvider ?? TimeProvider.System;
        _isolated = isolateConsumers;
        _store = new AircraftStateStore(isolateConsumers, generation =>
            generation == 0 || _coordinator.Current?.Metadata.AcquisitionGeneration == generation);

        _store.StateChanged += OnStoreStateChanged;
        _store.AvailabilityChanged += OnStoreAvailabilityChanged;
        _store.DegradationChanged += OnStoreDegradationChanged;

        var initial = AircraftDegradationPolicy.EvaluateBeforeProjection(_coordinator.ConnectionState);
        _store.SetPreProjectionAggregates(initial.Availability, initial.Degradation);

        _snapshotSubscription = _coordinator.AddSnapshotConsumer(OnSnapshot);
        _connectionSubscription = _coordinator.AddConnectionStateConsumer(OnConnectionState);

        if (_coordinator.Current is { } existing)
        {
            PublishProjection(existing, _coordinator.ConnectionState);
        }
    }

    public DomainAircraftState? Current => _store.Current;

    public AircraftStateAvailability Availability => _store.Availability;

    public AircraftDegradationLevel Degradation => _store.Degradation;

    public SimulatorConnectionState ConnectionState => _coordinator.ConnectionState;

    /// <summary>Underlying latest-wins store / domain bus (diagnostics / tests).</summary>
    public AircraftStateStore Store => _store;

    /// <summary>Bounded domain-bus counters (Core-only; Launcher projects via diagnostics bridge).</summary>
    public AircraftStateDiagnostics Diagnostics => _store.Diagnostics;

    public event EventHandler<DomainAircraftState>? StateChanged;

    public event EventHandler? AvailabilityChanged;

    public event EventHandler? DegradationChanged;

    public IDisposable Subscribe(Action<DomainAircraftState> consumer)
    {
        ThrowIfDisposed();
        return _store.Subscribe(consumer);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _snapshotSubscription.Dispose();
        _connectionSubscription.Dispose();
        _store.StateChanged -= OnStoreStateChanged;
        _store.AvailabilityChanged -= OnStoreAvailabilityChanged;
        _store.DegradationChanged -= OnStoreDegradationChanged;
    }

    private void OnSnapshot(AircraftStateSnapshot snapshot)
    {
        if (_disposed)
        {
            return;
        }

        if (snapshot.Metadata.AcquisitionGeneration != 0 &&
            snapshot.Metadata.AcquisitionGeneration != _coordinator.Current?.Metadata.AcquisitionGeneration) return;
        PublishProjection(snapshot, _coordinator.ConnectionState);
    }

    private void OnConnectionState(SimulatorConnectionState connectionState)
    {
        if (_disposed)
        {
            return;
        }

        if (_isolated && (connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
            || _coordinator.Current == null)) _store.Invalidate();
        var current = _store.Current;
        if (current is null)
        {
            var assessment = AircraftDegradationPolicy.EvaluateBeforeProjection(connectionState);
            _store.SetPreProjectionAggregates(assessment.Availability, assessment.Degradation);
            return;
        }

        var reassessment = AircraftDegradationPolicy.Evaluate(connectionState, current);
        if (current.Meta.ConnectionState == connectionState
            && current.Meta.Availability == reassessment.Availability
            && current.Meta.Degradation == reassessment.Degradation)
        {
            return;
        }

        var rebound = AircraftStateProjector.RebindMeta(
            current,
            connectionState,
            _time.GetUtcNow());
        _store.Publish(rebound);
    }

    private void PublishProjection(
        AircraftStateSnapshot snapshot,
        SimulatorConnectionState connectionState)
    {
        var projected = AircraftStateProjector.Project(
            snapshot,
            connectionState,
            _time.GetUtcNow());
        _store.Publish(projected);
    }

    private void OnStoreStateChanged(object? sender, DomainAircraftState state) =>
        Notify(StateChanged, state);

    private void OnStoreAvailabilityChanged(object? sender, EventArgs e) =>
        Notify(AvailabilityChanged, EventArgs.Empty);

    private void OnStoreDegradationChanged(object? sender, EventArgs e) =>
        Notify(DegradationChanged, EventArgs.Empty);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
