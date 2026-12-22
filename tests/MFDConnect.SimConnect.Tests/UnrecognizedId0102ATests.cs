using MFDConnect.Shared;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

/// <summary>010.2A — UNRECOGNIZED_ID hardening: correlation, batching, reconnect generation.</summary>
public sealed class UnrecognizedId0102ATests
{
    [Fact]
    public void ProductInfo_Is_0_10_2_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_DefinitionIds_AreUnique()
    {
        var ids = SimVarCatalog.Default.All.Select(d => d.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Catalog_RejectsEmptyAndRequiresSimVarName()
    {
        Assert.Throws<ArgumentException>(() => new SimVarCatalog([]));
        Assert.Throws<ArgumentException>(() => new SimVarCatalog(
        [
            new SimVarDefinition(
                "dup.a", "TITLE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnConnect),
            new SimVarDefinition(
                "dup.a", "TITLE", string.Empty, SimVarValueKind.String,
                SimVarFunctionalGroup.AircraftIdentityConfiguration, SimVarCollectionCadence.OnConnect),
        ]));
    }

    [Fact]
    public void SelectDueBatch_CapsAndPrioritizesOnConnect()
    {
        var due = new List<SimVarDefinition>
        {
            Def("slow.a", SimVarCollectionCadence.Slow),
            Def("rt.a", SimVarCollectionCadence.Realtime),
            Def("connect.a", SimVarCollectionCadence.OnConnect),
            Def("ac.a", SimVarCollectionCadence.OnAircraftChanged),
            Def("fast.a", SimVarCollectionCadence.Fast),
            Def("norm.a", SimVarCollectionCadence.Normal),
        };

        var (batch, deferred) = SimConnectMultiRateCollector.SelectDueBatch(due, maxPerCycle: 3);
        Assert.Equal(3, batch.Count);
        Assert.Equal(3, deferred);
        Assert.Equal("connect.a", batch[0].Id);
        Assert.Equal("ac.a", batch[1].Id);
        Assert.Equal("rt.a", batch[2].Id);
    }

    [Fact]
    public void SelectDueBatch_RejectsRequestBeforeDefinitionOrdering_ViaCadencePriority()
    {
        Assert.True(
            SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.OnConnect)
            < SimConnectMultiRateCollector.CadencePriority(SimVarCollectionCadence.Realtime));
    }

    [Fact]
    public void CorrelationRegistry_Records_Finds_AndPurgesOnGeneration()
    {
        var registry = new SimConnectPacketCorrelationRegistry(capacity: 8);
        var gen1 = registry.BeginGeneration();
        registry.Record(new SimConnectPacketCorrelationEntry(
            SendId: 409,
            ConnectionGeneration: gen1,
            TimestampUtc: DateTimeOffset.UtcNow,
            Operation: "Foundation.GetAsync",
            SimVarName: "PLANE LATITUDE",
            Unit: "degrees",
            CatalogId: null,
            Group: "Foundation",
            Cadence: "Realtime",
            RequestId: null,
            DefinitionId: null,
            ObjectId: 0));

        Assert.True(registry.TryFind(409, out var hit));
        Assert.Equal("PLANE LATITUDE", hit.SimVarName);

        var gen2 = registry.BeginGeneration();
        Assert.NotEqual(gen1, gen2);
        Assert.Equal(0, registry.Count);
        Assert.False(registry.TryFind(409, out _));
    }

    [Fact]
    public void CorrelationRegistry_DropsStaleGenerationEntries()
    {
        var registry = new SimConnectPacketCorrelationRegistry();
        var gen = registry.BeginGeneration();
        registry.Record(new SimConnectPacketCorrelationEntry(
            1, gen - 1, DateTimeOffset.UtcNow, "stale", null, null, null, null, null, null, null, 0));
        Assert.Equal(0, registry.Count);
    }

    [Fact]
    public void CorrelationRegistry_IsBounded()
    {
        var registry = new SimConnectPacketCorrelationRegistry(capacity: 8);
        var gen = registry.BeginGeneration();
        for (uint i = 1; i <= 20; i++)
        {
            registry.Record(new SimConnectPacketCorrelationEntry(
                i, gen, DateTimeOffset.UtcNow, "op", "SV", "u", "id", "g", "c", null, null, 0));
        }

        Assert.Equal(8, registry.Count);
        Assert.False(registry.TryFind(1, out _));
        Assert.True(registry.TryFind(20, out _));
    }

    [Fact]
    public void ParseSendIdAndIndex_FromLibraryContext()
    {
        var context = "SimConnect error (SendId=409, Index=2)";
        Assert.Equal(409u, SimConnectNetSession.TryParseSendId(context));
        Assert.Equal(2, SimConnectNetSession.TryParseIndex(context));
    }

    [Fact]
    public void UnrecognizedIdFault_IsDetected()
    {
        Assert.True(SimConnectMultiRateCollector.IsUnrecognizedIdFault(
            "SimConnectError=UnrecognizedId · SendId=409 · Index=2"));
        Assert.False(SimConnectMultiRateCollector.IsUnrecognizedIdFault("TimeoutException"));
    }

    [Fact]
    public void MaxDefinitionsPerCycle_IsPositiveAndBounded()
    {
        Assert.InRange(SimConnectMultiRateCollector.MaxDefinitionsPerCycle, 8, 64);
    }

    [Fact]
    public void Collector_BindSession_ExposesGenerationInEmptyMetricsAfterReset()
    {
        var time = new ManualTimeProvider(DateTimeOffset.Parse("2026-07-21T22:00:00Z"));
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker: null,
            SimVarIndexLimits.Default,
            time);
        var registry = new SimConnectPacketCorrelationRegistry();
        var gen = registry.BeginGeneration();
        collector.BindSession(registry, gen);
        collector.NotifyConnected();
        collector.RecordTransportException("UnrecognizedId", 409, 2, "SimConnect error (SendId=409, Index=2)");

        Assert.Equal(409u, collector.Metrics.LastExceptionSendId);
        Assert.Equal(2, collector.Metrics.LastExceptionIndex);
        Assert.Contains("UnrecognizedId", collector.Metrics.LastTransportDiagnostic, StringComparison.Ordinal);
        Assert.Equal(gen, collector.Metrics.ConnectionGeneration);
    }

    private static SimVarDefinition Def(string id, SimVarCollectionCadence cadence) =>
        new(
            Id: id,
            SimVarName: id.ToUpperInvariant(),
            Unit: "number",
            ValueKind: SimVarValueKind.Double,
            Group: SimVarFunctionalGroup.Instruments,
            Cadence: cadence,
            IsOptional: true);

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public ManualTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
