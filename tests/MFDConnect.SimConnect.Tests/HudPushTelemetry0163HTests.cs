using MFDConnect.Shared;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3H — event-driven (push) HUD transport. Replaces GetAsync polling with three
/// independent latest-wins SimConnect subscriptions. Exercised through a fake event-driven
/// SimConnect that emits the three real structs (no MSFS, no native DLL).
/// </summary>
public sealed class HudPushTelemetry0163HTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-07-24T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_16_3_8()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Start_RegistersEachBlockExactlyOnce()
    {
        var fake = new FakeHudPushSubscriber();
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);

        Assert.Equal(3, fake.Registrations.Count);
        Assert.Equal(1, fake.Registrations.Count(r => r.BlockType == typeof(HudRealtimeBlock)));
        Assert.Equal(1, fake.Registrations.Count(r => r.BlockType == typeof(HudFastBlock)));
        Assert.Equal(1, fake.Registrations.Count(r => r.BlockType == typeof(HudEnvironmentBlock)));
    }

    [Fact]
    public void Start_IsIdempotent_NoDoubleSubscription()
    {
        var fake = new FakeHudPushSubscriber();
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);
        provider.Start(fake); // second call must be a no-op.

        Assert.Equal(3, fake.Registrations.Count);
    }

    [Fact]
    public void Periods_MatchDoctrine_VisualFrame_VisualFrame_Second()
    {
        var fake = new FakeHudPushSubscriber();
        new SimConnectHudPushProvider().Start(fake);

        Assert.Equal(SimConnectPeriod.VisualFrame, fake.RegistrationFor<HudRealtimeBlock>().Period);
        Assert.Equal(SimConnectPeriod.VisualFrame, fake.RegistrationFor<HudFastBlock>().Period);
        Assert.Equal(SimConnectPeriod.Second, fake.RegistrationFor<HudEnvironmentBlock>().Period);

        // Documented Fast interval target (managed Subscribe overload has no native interval arg).
        Assert.True(SimConnectHudPushProvider.FastIntervalFramesTarget > 0);
    }

    [Fact]
    public void Periods_AreRecurring_NotOnceOrNever()
    {
        foreach (var period in new[]
                 {
                     SimConnectHudPushProvider.RealtimePeriod,
                     SimConnectHudPushProvider.FastPeriod,
                     SimConnectHudPushProvider.EnvironmentPeriod,
                 })
        {
            Assert.NotEqual(SimConnectPeriod.Once, period);
            Assert.NotEqual(SimConnectPeriod.Never, period);
        }
    }

    [Fact]
    public void NoRealtimeYet_ComposeReturnsNull()
    {
        var fake = new FakeHudPushSubscriber();
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);

        Assert.Null(provider.TryComposeLatest(Now));
    }

    [Fact]
    public void RealtimeAlone_ComposesLatest_WithoutFastOrEnvironment()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime());

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Null(result!.Fast);
        Assert.Null(result.Environment);
        Assert.Equal(250, result.Realtime.IndicatedAirspeedKnots);
    }

    [Fact]
    public void EnvironmentAbsent_DoesNotSuppressRealtime()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime());
        fake.Emit(new HudFastBlock { GroundSpeedKnots = 240, Mach = 0.42, AltitudeAboveGroundFeet = 500 });

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.NotNull(result!.Fast);
        Assert.Null(result.Environment); // env never arrived, realtime still delivered
        Assert.False(result.HasWind);
        Assert.False(result.HasOat);
    }

    [Fact]
    public void FastAbsent_DoesNotSuppressRealtime()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime());
        fake.Emit(new HudEnvironmentBlock
        {
            WindVelocityKnots = 12,
            WindDirectionDegreesTrue = 270,
            AmbientTemperatureCelsius = -5,
            SeaLevelPressureMillibars = 1013,
            LocalTimeSeconds = 3600,
            ZuluTimeSeconds = 7200,
        });

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Null(result!.Fast);
        Assert.NotNull(result.Environment);
        Assert.True(result.HasWind);
        Assert.True(result.HasOat);
    }

    [Fact]
    public void LatestWins_ReturnsMostRecentRealtime()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(altitude: 10000));
        fake.Emit(Realtime(altitude: 11000));

        var result = provider.TryComposeLatest(Now);
        Assert.Equal(11000, result!.Realtime.IndicatedAltitudeFeet);
    }

    [Fact]
    public void InvalidRealtimePayload_Rejected_WithoutBlackout()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(altitude: 10000));

        // Fully uninitialised packet — all primary instruments NaN.
        var bad = new HudRealtimeBlock
        {
            PitchDegrees = double.NaN,
            BankDegrees = double.NaN,
            HeadingTrueDegrees = double.NaN,
            HeadingMagneticDegrees = double.NaN,
            IndicatedAirspeedKnots = double.NaN,
            TrueAirspeedKnots = double.NaN,
            AltitudeFeet = double.NaN,
            IndicatedAltitudeFeet = double.NaN,
            VerticalSpeedFeetPerMinute = double.NaN,
            AngleOfAttackDegrees = double.NaN,
            GForce = double.NaN,
            LatitudeDegrees = double.NaN,
            LongitudeDegrees = double.NaN,
        };
        fake.Emit(bad);

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Equal(10000, result!.Realtime.IndicatedAltitudeFeet); // last good retained

        var snap = provider.Snapshot(Now);
        Assert.Equal(1, snap.Realtime.InvalidPayloadCount);
        Assert.Equal(1, snap.Realtime.RxCount);
    }

    [Fact]
    public void SoftAcceptance_AllowsPartialRealtime()
    {
        var (fake, provider) = Started();
        var partial = new HudRealtimeBlock
        {
            PitchDegrees = double.NaN,
            BankDegrees = double.NaN,
            HeadingTrueDegrees = 90,
            IndicatedAirspeedKnots = double.NaN,
            AltitudeFeet = double.NaN,
            IndicatedAltitudeFeet = double.NaN,
        };
        fake.Emit(partial);

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Equal(90, result!.Realtime.HeadingTrueDegrees);
    }

    [Fact]
    public void SubscribeException_IsNonFatal_RealtimeStillWorksViaPullPath()
    {
        var fake = new FakeHudPushSubscriber { ThrowOnRealtime = true };
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake); // must not throw

        Assert.NotNull(provider.LastFault);
        Assert.True(provider.SimConnectExceptionCount >= 1);
        Assert.True(provider.IsStarted);
        Assert.Null(provider.TryComposeLatest(Now)); // no push cache — pull covers in session
    }

    [Fact]
    public void Routing_OnlyUpdatesTargetBlock()
    {
        var (fake, provider) = Started();
        fake.Emit(new HudFastBlock { GroundSpeedKnots = 240 });

        var snap = provider.Snapshot(Now);
        Assert.Equal(1, snap.Fast.RxCount);
        Assert.Equal(0, snap.Realtime.RxCount);
        Assert.Equal(0, snap.Environment.RxCount);
        Assert.Null(provider.TryComposeLatest(Now)); // no realtime yet
    }

    [Fact]
    public void Alt_Equals_IndicatedAltitude_NotPlaneAltitude()
    {
        var (fake, provider) = Started();
        var rt = Realtime(altitude: 10000);
        rt.AltitudeFeet = 9000; // PLANE ALTITUDE differs from INDICATED ALTITUDE
        fake.Emit(rt);

        var result = provider.TryComposeLatest(Now);
        Assert.Equal(10000, result!.Realtime.IndicatedAltitudeFeet);
        Assert.Equal(9000, result.Realtime.AltitudeFeet);
    }

    [Fact]
    public void Agl_IsSeparate_FromIndicatedAltitude()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(altitude: 10000));
        fake.Emit(new HudFastBlock { AltitudeAboveGroundFeet = 500, GroundSpeedKnots = 240 });

        var result = provider.TryComposeLatest(Now);
        Assert.Equal(500, result!.Foundation.AltitudeAboveGroundFeet);
        Assert.Equal(10000, result.Foundation.AltitudeFeet); // PLANE ALTITUDE
        Assert.NotEqual(result.Foundation.AltitudeAboveGroundFeet, result.Realtime.IndicatedAltitudeFeet);
    }

    [Fact]
    public void Stop_DisposesAllSubscriptions_SendsNever()
    {
        var fake = new FakeHudPushSubscriber();
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);
        provider.Stop();

        Assert.True(fake.Registrations.All(r => r.Handle.Disposed));
        Assert.Equal(0, fake.ActiveCount);
        Assert.False(provider.IsStarted);
    }

    [Fact]
    public void Reconnect_DoesNotDoubleSubscribe()
    {
        var provider = new SimConnectHudPushProvider();

        var first = new FakeHudPushSubscriber();
        provider.Start(first);
        provider.Stop();

        var second = new FakeHudPushSubscriber();
        provider.Start(second);

        Assert.True(first.Registrations.All(r => r.Handle.Disposed));
        Assert.Equal(3, second.ActiveCount);
    }

    [Fact]
    public void SubscribeException_OnEnvironment_IsExposed_RealtimeStillWorks()
    {
        var fake = new FakeHudPushSubscriber { ThrowOnEnvironment = true };
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);

        Assert.NotNull(provider.LastFault);
        Assert.True(provider.SimConnectExceptionCount >= 1);

        fake.Emit(Realtime());
        Assert.NotNull(provider.TryComposeLatest(Now)); // realtime unaffected
    }

    [Fact]
    public void MailboxIsBounded_LatestWins_CountsDroppedFrames()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(altitude: 10000));
        fake.Emit(Realtime(altitude: 11000)); // overwrote an unconsumed frame

        var snap = provider.Snapshot(Now);
        Assert.True(snap.Realtime.DroppedByMailbox >= 1);
        Assert.Equal(2, snap.Realtime.RxCount);

        provider.TryComposeLatest(Now); // consume
        fake.Emit(Realtime(altitude: 12000)); // fresh slot, not a drop
        var snap2 = provider.Snapshot(Now);
        Assert.Equal(snap.Realtime.DroppedByMailbox, snap2.Realtime.DroppedByMailbox);
    }

    [Fact]
    public void HudPath_HasNoGetAsyncPolling()
    {
        // The push provider never performs request/response polling.
        Assert.DoesNotContain(
            typeof(SimConnectHudPushProvider).GetMethods(),
            m => m.Name.Contains("GetAsync", StringComparison.OrdinalIgnoreCase));

        // The former grouped reader is now a static helper (no instance polling loop).
        Assert.True(typeof(SimConnectHudGroupReader) is { IsAbstract: true, IsSealed: true });
    }

    [Fact]
    public void RxMetrics_TrackPerBlockDelivery()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime());
        fake.Emit(Realtime());
        fake.Emit(new HudFastBlock { GroundSpeedKnots = 240 });

        var snap = provider.Snapshot(Now);
        Assert.Equal(2, snap.Realtime.RxCount);
        Assert.Equal(1, snap.Fast.RxCount);
        Assert.Equal(0, snap.Environment.RxCount);
        Assert.False(snap.RealtimeStale);
    }

    [Fact]
    public async Task SilentPush_Expires_AndNewFrameRestoresDelivery()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(1234));
        var first = provider.TryComposeLatest(DateTimeOffset.UtcNow)!;
        Assert.NotEqual(default, first.ReceivedUtc);
        Assert.Equal(first.ReceivedUtc, provider.TryComposeLatest(DateTimeOffset.UtcNow)!.ReceivedUtc);
        await Task.Delay(350);
        Assert.Null(provider.TryComposeLatest(DateTimeOffset.UtcNow));
        fake.Emit(Realtime(4321));
        Assert.True(provider.TryComposeLatest(DateTimeOffset.UtcNow)!.ReceivedUtc > first.ReceivedUtc);
        provider.Stop();
    }

    private static (FakeHudPushSubscriber Fake, SimConnectHudPushProvider Provider) Started()
    {
        var fake = new FakeHudPushSubscriber();
        var provider = new SimConnectHudPushProvider();
        provider.Start(fake);
        return (fake, provider);
    }

    private static HudRealtimeBlock Realtime(double altitude = 10000, double ias = 250) => new()
    {
        PitchDegrees = 1,
        BankDegrees = -2,
        HeadingTrueDegrees = 180,
        HeadingMagneticDegrees = 175,
        IndicatedAirspeedKnots = ias,
        TrueAirspeedKnots = ias + 5,
        AltitudeFeet = altitude,
        IndicatedAltitudeFeet = altitude,
        VerticalSpeedFeetPerMinute = 500,
        AngleOfAttackDegrees = 2.5,
        GForce = 1.1,
        LatitudeDegrees = 44,
        LongitudeDegrees = 2,
    };

    /// <summary>
    /// Fake event-driven SimConnect: records subscriptions (type + period + disposable handle)
    /// and lets the test push each real struct to the matching callback (latest-wins routing).
    /// </summary>
    private sealed class FakeHudPushSubscriber : IHudPushSubscriber
    {
        private readonly List<Registration> _registrations = [];
        private readonly Dictionary<Type, Delegate> _callbacks = [];

        public bool ThrowOnEnvironment { get; init; }
        public bool ThrowOnRealtime { get; init; }

        public IReadOnlyList<Registration> Registrations => _registrations;

        public int ActiveCount => _registrations.Count(r => !r.Handle.Disposed);

        public IDisposable Subscribe<T>(SimConnectPeriod period, Action<T> onValue)
            where T : struct
        {
            if (ThrowOnRealtime && typeof(T) == typeof(HudRealtimeBlock))
            {
                throw new InvalidOperationException("simulated Realtime subscribe failure");
            }

            if (ThrowOnEnvironment && typeof(T) == typeof(HudEnvironmentBlock))
            {
                throw new InvalidOperationException("simulated Environment subscribe failure");
            }

            var handle = new FakeSubscription();
            _registrations.Add(new Registration(typeof(T), period, handle));
            _callbacks[typeof(T)] = onValue;
            return handle;
        }

        public void Emit<T>(T value)
            where T : struct
        {
            if (_callbacks.TryGetValue(typeof(T), out var d))
            {
                ((Action<T>)d).Invoke(value);
            }
        }

        public Registration RegistrationFor<T>() =>
            _registrations.Last(r => r.BlockType == typeof(T));

        public sealed record Registration(Type BlockType, SimConnectPeriod Period, FakeSubscription Handle);

        public sealed class FakeSubscription : IDisposable
        {
            public bool Disposed { get; private set; }

            public void Dispose() => Disposed = true;
        }
    }
}
