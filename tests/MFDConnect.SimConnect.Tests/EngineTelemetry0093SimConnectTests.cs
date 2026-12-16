using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.SimConnect.Tests;

public sealed class EngineTelemetry0093SimConnectTests
{
    [Theory]
    [InlineData(0, 1350, double.NaN, 0.5)] // piston RPM / 2700
    [InlineData(1, double.NaN, 80, 0.8)] // jet N1 %
    [InlineData(5, 900, 0, 0.5)] // turboprop RPM / 1800 when N1 absent/zero
    [InlineData(1, 5000, 90, 0.9)] // jet prefers N1
    public void ResolvePowerNormalized_PistonTurbineStrategy(
        int engineType,
        double rpm,
        double n1Percent,
        double expected)
    {
        var power = SimConnectEngineTelemetry.ResolvePowerNormalized(engineType, rpm, n1Percent);
        Assert.Equal(expected, power, precision: 3);
    }

    [Fact]
    public void ResolveGroupLabel_MapsKnownTypes()
    {
        Assert.Equal("engine-kernel:piston", SimConnectEngineTelemetry.ResolveGroupLabel(0));
        Assert.Equal("engine-kernel:turbine", SimConnectEngineTelemetry.ResolveGroupLabel(1));
        Assert.Equal("engine-kernel:turboprop", SimConnectEngineTelemetry.ResolveGroupLabel(5));
    }

    [Fact]
    public void SimVarFault_RewritesGenericDoubleTimeout()
    {
        var ex = new TimeoutException("Request 'Double' timed out after 00:00:10 (RequestId=42)");
        var fault = SimConnectSimVarReader.FormatFault(
            ex,
            "GENERAL ENG THROTTLE LEVER POSITION:1",
            "percent");

        Assert.Contains("GENERAL ENG THROTTLE LEVER POSITION:1", fault);
        Assert.Contains("timed out", fault);
        Assert.DoesNotContain("Request 'Double'", fault);
    }

    [Fact]
    public void RawFrameBuilder_MapsEngineChannels()
    {
        var at = DateTimeOffset.Parse("2026-07-21T12:00:00Z");
        var sample = new SimConnectAircraftSample(
            CapturedAtUtc: at,
            Title: "C172",
            AtcId: "N1",
            LatitudeDegrees: 47,
            LongitudeDegrees: -122,
            AltitudeFeet: 1000,
            PitchDegrees: 0,
            BankDegrees: 0,
            HeadingTrueDegrees: 90,
            HeadingMagneticDegrees: 88,
            IndicatedAirspeedKnots: 100,
            TrueAirspeedKnots: 105,
            GroundSpeedKnots: 98,
            VerticalSpeedFeetPerMinute: 0,
            IndicatedAltitudeFeet: 1000,
            RadioAltitudeFeet: 900,
            AmbientTemperatureCelsius: 15,
            SeaLevelPressureMillibars: 1013,
            OnGround: false,
            ThrottleNormalized: 0.6,
            ElevatorNormalized: 0,
            AileronNormalized: 0,
            RudderNormalized: 0,
            ElevatorTrimNormalized: 0,
            EngineCount: 2,
            EngineType: 0,
            EngineGroupLabel: "engine-kernel:piston",
            Engines:
            [
                new SimConnectEngineSample(0.4, 0.5, 1.0),
                new SimConnectEngineSample(0.7, 0.8, 0.0),
            ]);

        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MFDConnect");
        Assert.Equal(2, frame.EngineCount.Value);
        Assert.Equal(2, frame.EnginePowerChannels!.Count);
        Assert.Equal(0.4, frame.EnginePowerChannels[0].Value);
        Assert.Equal(0.7, frame.EnginePowerChannels[1].Value);
        Assert.True(frame.EngineCombustionChannels![0].Value);
        Assert.False(frame.EngineCombustionChannels[1].Value);
        Assert.Equal("engine-kernel:piston", frame.EngineGroupLabel);
    }

    [Fact]
    public async Task ScriptedSample_PublishesEngineFacet_WithoutBlockingHud()
    {
        var session = new ScriptedSimConnectSession();
        session.Samples.Enqueue(ScriptedSimConnectSession.CreateDefaultSample());
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                SamplePeriod = TimeSpan.FromMilliseconds(20),
                SnapshotPeriod = TimeSpan.FromMilliseconds(50),
                AutoReconnectOnLoss = false,
                AutoWaitForSimulator = false,
            },
            session);

        AircraftStateSnapshot? latest = null;
        provider.SnapshotUpdated += (_, snap) => latest = snap;

        await provider.StartAsync();
        await WaitUntilAsync(() => latest is not null, TimeSpan.FromSeconds(2));

        Assert.NotNull(latest);
        Assert.True(latest!.Engines.EngineCount.HasValue);
        Assert.Equal(1, latest.Engines.EngineCount.Value);
        Assert.NotEmpty(latest.Engines.GenericPowerNormalized);
        Assert.True(latest.Engines.GenericPowerNormalized[0].HasValue);
        Assert.True(latest.Speeds.IndicatedAirspeedKnots.HasValue);
        Assert.Equal(1, provider.Health.DetectedEngineCount);
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.EngineGroupLabel));

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < timeout)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(condition(), "Condition not met before timeout.");
    }
}
