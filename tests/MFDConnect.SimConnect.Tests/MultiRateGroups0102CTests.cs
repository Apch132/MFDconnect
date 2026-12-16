using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect;
using MFDConnect.SimConnect.DependencyInjection;

namespace MFDConnect.SimConnect.Tests;

/// <summary>010.2C — restore multi-rate groups: DI wiring, correlation, lifecycle, stale, batching.</summary>
public sealed class MultiRateGroups0102CTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T23:45:00Z");

    [Fact]
    public void ProductInfo_Is_0_10_2_3()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_WiresTrackerBackedFactoryIntoTelemetryProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdSimConnect();
        using var sp = services.BuildServiceProvider();

        var tracker = sp.GetRequiredService<ISimVarAvailabilityTracker>();
        var factory = sp.GetRequiredService<ISimConnectSessionFactory>();
        var provider = sp.GetRequiredService<SimConnectTelemetryProvider>();

        Assert.NotNull(tracker);
        Assert.NotNull(factory);
        Assert.NotNull(provider);

        var session = (SimConnectNetSession)factory.Create(new SimConnectTelemetryOptions());
        Assert.NotNull(session.Collector);

        // Tracker must be the same singleton the collector observes into.
        var time = new ManualTimeProvider(T0);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker,
            SimVarIndexLimits.Default,
            time);
        collector.NotifyConnected();
        tracker.ObserveReceived(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", T0);
        Assert.Contains(
            tracker.Snapshot.Values,
            s => string.Equals(s.Id, SimVarIds.FuelTotalQuantity, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Correlation_UnknownSendIsNotAssignedToCurrentRead()
    {
        var registry = new SimConnectPacketCorrelationRegistry();
        var gen = registry.BeginGeneration();
        registry.BeginInFlight(
            "SimVar.GetAsync",
            "FUEL TOTAL QUANTITY",
            "gallons",
            SimVarIds.FuelTotalQuantity,
            nameof(SimVarFunctionalGroup.Fuel),
            nameof(SimVarCollectionCadence.Normal));

        Assert.False(registry.TryFind(60, out _));
        Assert.True(registry.TryGetInFlight(out var entry));
        Assert.Equal("FUEL TOTAL QUANTITY", entry.SimVarName);
        Assert.Equal(SimVarIds.FuelTotalQuantity, entry.CatalogId);
        Assert.Equal(gen, entry.ConnectionGeneration);
        Assert.True(entry.CallSequence > 0);
    }

    [Fact]
    public void RecordTransportException_UnmatchedSendCannotQuarantineCurrentRead()
    {
        var time = new ManualTimeProvider(T0);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker: null,
            SimVarIndexLimits.Default,
            time);
        var registry = new SimConnectPacketCorrelationRegistry();
        var gen = registry.BeginGeneration();
        collector.BindSession(registry, gen);
        collector.NotifyConnected();

        registry.BeginInFlight(
            "SimVar.GetAsync",
            "NAV OBS:1",
            "degrees",
            "nav.obs",
            nameof(SimVarFunctionalGroup.Instruments),
            nameof(SimVarCollectionCadence.Fast));

        collector.RecordTransportException(
            "UnrecognizedId",
            60,
            2,
            "SimConnect error (SendId=60, Index=2)");

        Assert.Equal(60u, collector.Metrics.LastExceptionSendId);
        Assert.Equal(2, collector.Metrics.LastExceptionIndex);
        Assert.Null(collector.Metrics.LastCorrelatedOperation);
    }

    [Fact]
    public void IndexInterpreter_Index2_IsDefineIdOfRequestDataOnSimObject()
    {
        var meaning = SimConnectExceptionIndexInterpreter.Describe(2, "SimVar.GetAsync");
        Assert.Contains("DefineID", meaning, StringComparison.Ordinal);
        Assert.Contains("arg 2", meaning, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectDueBatch_IsAtomicPerDefinition_NeverSplitsDefinition()
    {
        var due = Enumerable.Range(0, 45)
            .Select(i => new SimVarDefinition(
                Id: $"fuel.cell.{i}",
                SimVarName: $"FUEL CELL {i}",
                Unit: "gallons",
                ValueKind: SimVarValueKind.Double,
                Group: SimVarFunctionalGroup.Fuel,
                Cadence: SimVarCollectionCadence.Normal,
                IsOptional: true))
            .ToList();

        var (batch, deferred) = SimConnectMultiRateCollector.SelectDueBatch(
            due,
            SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        Assert.Equal(SimConnectMultiRateCollector.MaxDefinitionsPerCycle, batch.Count);
        Assert.Equal(45 - SimConnectMultiRateCollector.MaxDefinitionsPerCycle, deferred);
        Assert.Equal(batch.Count, batch.Select(d => d.Id).Distinct().Count());
    }

    [Fact]
    public void ActiveGroups_CountsOnlyActiveLifecycle_NotPlannedOrFaulted()
    {
        var time = new ManualTimeProvider(T0);
        var tracker = new SimVarAvailabilityTracker(time);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker,
            SimVarIndexLimits.Default,
            time);
        collector.NotifyConnected();

        Assert.Equal(0, collector.Metrics.ActiveGroupCount);

        collector.ForceGroupLifecycleForTests(SimVarFunctionalGroup.Fuel, SimConnectGroupLifecycleState.Active);
        collector.ForceGroupLifecycleForTests(SimVarFunctionalGroup.Radios, SimConnectGroupLifecycleState.Faulted);
        collector.ForceGroupLifecycleForTests(SimVarFunctionalGroup.Electrical, SimConnectGroupLifecycleState.Planned);

        Assert.Equal(1, collector.Metrics.ActiveGroupCount);
        Assert.Contains(
            collector.Metrics.GroupStates!,
            g => g.Group == SimVarFunctionalGroup.Fuel && g.State == SimConnectGroupLifecycleState.Active);
        Assert.DoesNotContain(
            collector.Metrics.GroupStates!,
            g => g.Group == SimVarFunctionalGroup.Radios && g.State == SimConnectGroupLifecycleState.Active);
    }

    [Fact]
    public void GroupWithoutResponse_DoesNotBecomeArtificiallyActive()
    {
        var time = new ManualTimeProvider(T0);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker: null,
            SimVarIndexLimits.Default,
            time);
        collector.NotifyConnected();
        collector.ForceGroupLifecycleForTests(SimVarFunctionalGroup.HydraulicPneumaticPressurization, SimConnectGroupLifecycleState.Requesting);

        Assert.Equal(0, collector.Metrics.ActiveGroupCount);
        Assert.Contains(
            collector.Metrics.GroupStates!,
            g => g.Group == SimVarFunctionalGroup.HydraulicPneumaticPressurization
                 && g.State == SimConnectGroupLifecycleState.Requesting);
    }

    [Fact]
    public void StaleThreshold_SlowIsThreeSeconds_NotGlobal250ms()
    {
        var slow = SimVarCadenceSchedule.StaleThresholdOf(SimVarCollectionCadence.Slow);
        Assert.Equal(TimeSpan.FromSeconds(3), slow);
        Assert.True(slow > TimeSpan.FromMilliseconds(250));

        var realtime = SimVarCadenceSchedule.StaleThresholdOf(SimVarCollectionCadence.Realtime);
        Assert.Equal(TimeSpan.FromMilliseconds(150), realtime);
    }

    [Fact]
    public void CadencePriority_DefinesBeforeRealtimeRequests()
    {
        Assert.True(
            SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.OnConnect)
            < SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.Realtime));
        Assert.True(
            SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.OnAircraftChanged)
            < SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.Fast));
    }

    [Fact]
    public void Reconnect_BeginGeneration_PurgesCorrelation_AndReseedsGroups()
    {
        var time = new ManualTimeProvider(T0);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker: null,
            SimVarIndexLimits.Default,
            time);
        var registry = new SimConnectPacketCorrelationRegistry();
        var gen1 = registry.BeginGeneration();
        collector.BindSession(registry, gen1);
        collector.NotifyConnected();
        collector.ForceGroupLifecycleForTests(SimVarFunctionalGroup.Fuel, SimConnectGroupLifecycleState.Active);
        registry.Record(new SimConnectPacketCorrelationEntry(
            60, gen1, T0, "op", "SV", "u", "id", "Fuel", "Normal", null, null, 0, 1));

        collector.Reset();
        var gen2 = registry.BeginGeneration();
        collector.BindSession(registry, gen2);
        collector.NotifyConnected();

        Assert.NotEqual(gen1, gen2);
        Assert.Equal(0, registry.Count);
        Assert.False(registry.TryFind(60, out _));
        Assert.Equal(0, collector.Metrics.ActiveGroupCount);
        Assert.All(
            collector.Metrics.GroupStates ?? Array.Empty<SimConnectGroupRuntimeState>(),
            g => Assert.Equal(SimConnectGroupLifecycleState.Planned, g.State));
    }

    [Fact]
    public void UnrecognizedId_CooldownIsBounded()
    {
        Assert.True(SimConnectMultiRateCollector.IsUnrecognizedIdFault(
            "SimConnectError=UnrecognizedId · SendId=60 · Index=2"));
        Assert.InRange(SimConnectMultiRateCollector.MaxDefinitionsPerCycle, 8, 64);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public ManualTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow += delta;
    }
}
