using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;
using static MFDConnect.SimConnect.Tests.NativePlanTests;

namespace MFDConnect.SimConnect.Tests;

public sealed class NativeFreshnessTests
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(Milliseconds);
    }

    private static TelemetryValueQuality Quality<TValue>(RawTelemetryValue<TValue> value) =>
        TelemetryDtoMapper.MapValue(value, DateTimeOffset.UnixEpoch.AddDays(-1), TimeSpan.FromMilliseconds(250)).Quality;

    [Fact]
    public void UndatedValueCannotBecomeCurrent()
    {
        Assert.NotEqual(TelemetryValueQuality.Current,
            Quality(new RawTelemetryValue<double>(RawTelemetryValuePresence.Received, 1, null)));
    }

    [Fact]
    public async Task CachedMotionCannotBecomeFreshWithNewWeatherOrWallClockRollback()
    {
        var clock = new Clock();
        await using var session = new SimConnectNetSession(new() { TimeProvider = clock });
        var plan = Plan();
        var api = new Link();
        api.Start(plan);
        RawTelemetryFrame Frame() => RawTelemetryNormalizer.Normalize(
            SimConnectRawFrameBuilder.ToFrame(1, session.Project(plan)!, "test"));
        var rt = api.Calls.First();
        plan.Receive(rt.Packet(10), T);
        Assert.Equal(TelemetryValueQuality.Current, Quality(Frame().HeadingTrueDegrees));
        clock.Milliseconds = 251;
        plan.Receive(api.Calls[2].Packet(20), new(1, 251, clock.GetUtcNow()));
        var frame = Frame();
        Assert.Equal(T.Utc, frame.PitchDegrees.ReceivedAtUtc);
        Assert.Equal(TelemetryValueQuality.Stale, Quality(frame.HeadingTrueDegrees));
        Assert.Equal(TelemetryValueQuality.Current, Quality(frame.AmbientTemperatureCelsius));
        plan.Receive(rt.Packet(10), new(1, 251, clock.GetUtcNow()));
        Assert.Equal(TelemetryValueQuality.Current, Quality(Frame().PitchDegrees));
        clock.Milliseconds = 3252;
        Assert.Equal(TelemetryValueQuality.Stale, Quality(Frame().AmbientTemperatureCelsius));
        plan.Reset(api, T with { Generation = 2 });
        Assert.Null(session.Project(plan));
        Assert.Equal(0, session.Collector.ValueBag.Count);
    }

    [Fact]
    public async Task EngineChannelsAndTotalsAgeIndependentlyOfMotion()
    {
        var clock = new Clock();
        await using var session = new SimConnectNetSession(new() { TimeProvider = clock });
        var plan = Plan();
        var api = new Link();
        api.Start(plan);
        foreach (var c in api.Calls.Where(c => c.Period == Acquisition.WirePeriod.Once))
            plan.Receive(c.Packet(2), T);
        api.Flush(plan);
        void Send(int index)
        {
            foreach (var call in api.Calls.Where(c => c.Fields.Contains($"GENERAL ENG RPM:{index}") ||
                         c.Fields.Contains($"ENG FUEL FLOW PPH:{index}")))
                plan.Receive(call.Packet(100), new(1, clock.Milliseconds, clock.GetUtcNow()));
        }
        Send(1);
        clock.Milliseconds = 4000;
        Send(2);
        var sample = session.Project(plan)!;
        Assert.Equal(clock.GetUtcNow(), sample.Times!.EngineUtc);
        var frame = SimConnectRawFrameBuilder.ToFrame(2, sample, "test");
        Assert.Equal(TelemetryValueQuality.Stale, Quality(frame.EngineDetailChannels![0].Rpm));
        Assert.Equal(TelemetryValueQuality.Current, Quality(frame.EngineDetailChannels[1].Rpm));
        Assert.Equal(TelemetryValueQuality.Stale, Quality(frame.Systems!.FuelTotalFlowPoundsPerHour));
        Assert.Equal(TelemetryValueQuality.Current, Quality(frame.EngineCount));
    }
}
