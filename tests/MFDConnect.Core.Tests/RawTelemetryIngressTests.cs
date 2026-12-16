using System.Collections.Concurrent;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Tests;

public sealed class RawTelemetryIngressTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-20T02:00:00Z");

    private static RawTelemetryFrame Frame(long seq, double lat) =>
        new(
            FrameSequence: seq,
            SourceTimestampUtc: T0.AddMilliseconds(seq),
            SimulatorPresent: true,
            SessionTitle: RawTelemetryValue<string>.Received("S", T0),
            AircraftTitle: RawTelemetryValue<string>.Received("A", T0),
            AtcId: RawTelemetryValue<string>.Received("N", T0),
            IsReplay: RawTelemetryValue<bool>.Received(false, T0),
            ZuluTime: RawTelemetryValue<DateTimeOffset>.Received(T0, T0),
            LocalTime: RawTelemetryValue<DateTimeOffset>.Received(T0, T0),
            LatitudeDegrees: RawTelemetryValue<double>.Received(lat, T0),
            LongitudeDegrees: RawTelemetryValue<double>.Received(0, T0),
            AltitudeFeet: RawTelemetryValue<double>.Received(0, T0),
            PitchDegrees: RawTelemetryValue<double>.Received(0, T0),
            BankDegrees: RawTelemetryValue<double>.Received(0, T0),
            HeadingTrueDegrees: RawTelemetryValue<double>.Received(0, T0),
            HeadingMagneticDegrees: RawTelemetryValue<double>.Received(0, T0),
            IndicatedAirspeedKnots: RawTelemetryValue<double>.Received(0, T0),
            TrueAirspeedKnots: RawTelemetryValue<double>.Received(0, T0),
            GroundSpeedKnots: RawTelemetryValue<double>.Received(0, T0),
            VerticalSpeedFeetPerMinute: RawTelemetryValue<double>.Received(0, T0),
            IndicatedAltitudeFeet: RawTelemetryValue<double>.Received(0, T0),
            RadioAltitudeFeet: RawTelemetryValue<double>.Absent(),
            PressureAltitudeFeet: RawTelemetryValue<double>.Received(0, T0),
            WindVelocityKnots: RawTelemetryValue<double>.Received(0, T0),
            WindDirectionDegreesTrue: RawTelemetryValue<double>.Received(0, T0),
            AmbientTemperatureCelsius: RawTelemetryValue<double>.Received(15, T0),
            SeaLevelPressureMillibars: RawTelemetryValue<double>.Received(1013.25, T0),
            OnGround: RawTelemetryValue<bool>.Received(true, T0),
            EngineCount: RawTelemetryValue<int>.Received(1, T0),
            ThrottleNormalized: RawTelemetryValue<double>.Received(0.2, T0),
            EngineRpmOrN1Normalized: RawTelemetryValue<double>.Received(0.2, T0),
            ElevatorNormalized: RawTelemetryValue<double>.Received(0, T0),
            AileronNormalized: RawTelemetryValue<double>.Received(0, T0),
            RudderNormalized: RawTelemetryValue<double>.Received(0, T0),
            ElevatorTrimNormalized: RawTelemetryValue<double>.Received(0, T0),
            NextWaypointIdent: RawTelemetryValue<string>.Absent(),
            DistanceToWaypointNauticalMiles: RawTelemetryValue<double>.Absent(),
            GpsModeLabel: RawTelemetryValue<string>.Absent());

    private static FakeTelemetryOptions Manual(ControllableTimeProvider clock) =>
        new()
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            ReconnectDelay = TimeSpan.Zero,
            TimeProvider = clock,
        };

    [Fact]
    public void Ingress_LatestWins_AndStableOrder()
    {
        var ingress = new RawTelemetryIngress();
        ingress.Submit(Frame(1, 10));
        ingress.Submit(Frame(2, 20));
        ingress.Submit(Frame(3, 30));
        Assert.True(ingress.TryGetLatest(out var latest));
        Assert.Equal(3, latest.FrameSequence);
        Assert.Equal(30, latest.LatitudeDegrees.Value);
        Assert.Equal(2, ingress.CoalescedDropCount);
    }

    [Fact]
    public void Ingress_IgnoresOlderFrames()
    {
        var ingress = new RawTelemetryIngress();
        ingress.Submit(Frame(5, 50));
        ingress.Submit(Frame(3, 30));
        Assert.True(ingress.TryGetLatest(out var latest));
        Assert.Equal(5, latest.FrameSequence);
        Assert.Equal(50, latest.LatitudeDegrees.Value);
        Assert.Equal(1, ingress.CoalescedDropCount);
    }

    [Fact]
    public void Ingress_Cancellation_Throws()
    {
        var ingress = new RawTelemetryIngress();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => ingress.Submit(Frame(1, 1), cts.Token));
    }

    [Fact]
    public void Ingress_IsThreadSafe_LatestWins()
    {
        var ingress = new RawTelemetryIngress();
        Parallel.For(1, 201, i => ingress.Submit(Frame(i, i)));
        Assert.True(ingress.TryGetLatest(out var latest));
        Assert.Equal(200, latest.FrameSequence);
        Assert.Equal(200, latest.LatitudeDegrees.Value);
    }

    [Fact]
    public async Task ReceiveFasterThanPublish_LatestWins_AndMonotonicSequence()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        var genBefore = provider.GenerationSequence;
        for (var i = 0; i < 5; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(10));
            provider.GenerateNextSample(clock.GetUtcNow());
        }

        Assert.Equal(genBefore + 5, provider.GenerationSequence);
        Assert.True(provider.RawIngressCoalescedDropCount >= 4);

        clock.Advance(TimeSpan.FromMilliseconds(50));
        var snap = provider.PublishCurrentWorkingSnapshot(clock.GetUtcNow());
        Assert.NotNull(snap);
        Assert.Equal(2, snap!.Metadata.Sequence); // connect + this publish
        Assert.True(snap.Metadata.Sequence >= 1);
    }

    [Fact]
    public async Task PublishBand_10_to_20_Hz_Measurable()
    {
        var clock = new ControllableTimeProvider(T0);
        var options = new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            NominalPublishHz = 20,
            TimeProvider = clock,
        };

        await using var provider = new FakeTelemetryProvider(options);
        await provider.StartAsync();

        for (var i = 0; i < 20; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(50));
            provider.PublishNextSnapshot(clock.GetUtcNow());
        }

        var hz = provider.Health.EffectivePublishHz;
        Assert.NotNull(hz);
        Assert.InRange(hz!.Value, 10, 20);
    }

    [Fact]
    public async Task MultiConsumers_SameSequence_ViaCoordinator()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        var coordinator = new AircraftStateCoordinator(provider);
        await provider.StartAsync();

        var a = new ConcurrentQueue<long>();
        var b = new ConcurrentQueue<long>();
        using var sa = coordinator.AddSnapshotConsumer(s => a.Enqueue(s.Metadata.Sequence));
        using var sb = coordinator.AddSnapshotConsumer(s => b.Enqueue(s.Metadata.Sequence));

        provider.PublishNextSnapshot(clock.GetUtcNow());
        provider.PublishNextSnapshot(clock.GetUtcNow().AddMilliseconds(50));

        Assert.Equal(a.ToArray(), b.ToArray());
        Assert.True(a.Count >= 2);
        Assert.True(a.ToArray().Zip(a.Skip(1).ToArray(), (x, y) => y > x).All(x => x));
    }

    [Fact]
    public async Task Stop_PreventsFurtherPublication()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();
        await provider.StopAsync();

        Assert.Null(provider.PublishNextSnapshot(clock.GetUtcNow()));
        Assert.Null(provider.PublishCurrentWorkingSnapshot(clock.GetUtcNow()));
    }

    [Fact]
    public async Task Dispose_StopsPublication()
    {
        var clock = new ControllableTimeProvider(T0);
        var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();
        await provider.DisposeAsync();

        Assert.Throws<ObjectDisposedException>(() => provider.PublishNextSnapshot(clock.GetUtcNow()));
    }

    [Fact]
    public void SharedAndCore_HaveNoSimConnectSdkTypes()
    {
        var shared = typeof(AircraftStateSnapshot).Assembly;
        var core = typeof(FakeTelemetryProvider).Assembly;
        Assert.DoesNotContain(shared.GetReferencedAssemblies(), a =>
            a.Name is not null && a.Name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase)
            && !a.Name.Equals("MFDConnect.SimConnect", StringComparison.Ordinal));
        Assert.DoesNotContain(core.GetReferencedAssemblies(), a =>
            a.Name is not null && a.Name.Contains("FlightSimulator", StringComparison.OrdinalIgnoreCase));
        Assert.Null(shared.GetType("Microsoft.FlightSimulator.SimConnect.SimConnect", throwOnError: false));
        Assert.Null(core.GetType("Microsoft.FlightSimulator.SimConnect.SimConnect", throwOnError: false));
    }
}
