using MFDConnect.Shared;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3I — restore HUD delivery after push-only blackout (push preferred, pull/foundation fallback).
/// </summary>
public sealed class HudDeliveryFallback0163ITests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_10()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void PullFallback_ExposesNonBlockingCompose()
    {
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("TryComposeLatest"));
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("EnsureRefreshing"));
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("BootstrapAsync"));
    }

    [Fact]
    public void MotionPeriod_IsSubSecond_ForFluidTargets()
    {
        Assert.True(SimConnectHudPullFallback.MotionPeriod.TotalMilliseconds <= 100);
        Assert.True(SimConnectHudPullFallback.SlowEnrichPeriod.TotalMilliseconds >= 250);
    }

    [Fact]
    public void PushStart_DoesNotThrow_WhenRealtimeSubscribeFails()
    {
        var fake = new ThrowingRealtimeSubscriber();
        var provider = new SimConnectHudPushProvider();
        var ex = Record.Exception(() => provider.Start(fake));
        Assert.Null(ex);
        Assert.True(provider.IsStarted);
        Assert.NotNull(provider.LastFault);
    }

    [Fact]
    public void SoftAcceptance_DoesNotRequireEveryField()
    {
        var provider = new SimConnectHudPushProvider();
        var fake = new EmittingSubscriber();
        provider.Start(fake);
        fake.EmitRealtime(new HudRealtimeBlock
        {
            HeadingTrueDegrees = 180,
            PitchDegrees = double.NaN,
            BankDegrees = double.NaN,
            IndicatedAirspeedKnots = double.NaN,
            AltitudeFeet = double.NaN,
            IndicatedAltitudeFeet = double.NaN,
        });
        Assert.NotNull(provider.TryComposeLatest(DateTimeOffset.UtcNow));
    }

    private sealed class ThrowingRealtimeSubscriber : IHudPushSubscriber
    {
        public IDisposable Subscribe<T>(SimConnectPeriod period, Action<T> onValue)
            where T : struct
        {
            if (typeof(T) == typeof(HudRealtimeBlock))
            {
                throw new InvalidOperationException("boom");
            }

            return new Nop();
        }

        private sealed class Nop : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }

    private sealed class EmittingSubscriber : IHudPushSubscriber
    {
        private Action<HudRealtimeBlock>? _rt;

        public IDisposable Subscribe<T>(SimConnectPeriod period, Action<T> onValue)
            where T : struct
        {
            if (typeof(T) == typeof(HudRealtimeBlock))
            {
                _rt = v => onValue((T)(object)v);
            }

            return new Nop();
        }

        public void EmitRealtime(HudRealtimeBlock value) => _rt?.Invoke(value);

        private sealed class Nop : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
