using MFDConnect.Shared;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3 gel (0.16.3.11) — freeze guards for the stable HUD baseline.
/// Docs / contracts / transport invariants only — no runtime behaviour change.
/// ProductInfo may advance past the gel (016.4+); gel markers stay at 0.16.3.11.
/// </summary>
public sealed class HudFreeze016311Tests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-07-24T16:00:00Z");

    [Fact]
    public void ProductInfo_Is_Current()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Hud_Docs_Describe_Current_Native_Acquisition()
    {
        var root = FindRepoRoot();
        var doctrine = File.ReadAllText(Path.Combine(root, "docs", "Doctrine", "hud.md"));
        Assert.Contains("full-bleed", doctrine, StringComparison.Ordinal);
        Assert.Contains("HudAttitudeConventions", doctrine, StringComparison.Ordinal);
        Assert.Contains("shared native acquisition", doctrine, StringComparison.Ordinal);
        Assert.Contains("No independent HUD polling loop", doctrine, StringComparison.Ordinal);
        var simconnect = File.ReadAllText(Path.Combine(root, "docs", "simconnect.md"));
        Assert.Contains("single native C# x64 SimConnect connection", simconnect, StringComparison.Ordinal);
        Assert.Contains("NativeTransport", simconnect, StringComparison.Ordinal);
    }

    [Fact]
    public void StableProvider_Is_SimConnectTelemetryProvider_NoExperimentalType()
    {
        Assert.NotNull(typeof(SimConnectTelemetryProvider));
        Assert.Null(Type.GetType(
            "MFDConnect.SimConnect.SimConnectTelemetryProviderPushExperimental, MFDConnect.SimConnect"));
        Assert.Null(Type.GetType(
            "MFDConnect.SimConnect.SimConnectTelemetryProviderStable, MFDConnect.SimConnect"));
    }

    [Fact]
    public void Session_UsesNativePumpWithoutCompetingPull()
    {
        var session = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.SimConnect", "SimConnectNetSession.cs"));
        Assert.Contains("new NativeTransport()", session);
        Assert.DoesNotContain("SimConnectHudPullFallback", session);
        Assert.DoesNotContain("KickResidualCatalog", session);
    }

    [Fact]
    public async Task FuelArrivesWithoutMotion()
    {
        var plan = NativePlanTests.Plan();
        var api = new NativePlanTests.Link();
        api.Start(plan);
        plan.Receive(api.Calls.First(c => c.Fields.Contains("FUEL TOTAL QUANTITY")).Packet(42), NativePlanTests.T);
        await using var session = new SimConnectNetSession(new());
        var sample = Assert.IsType<SimConnectAircraftSample>(session.Project(plan));
        Assert.False(sample.HasMotion);
        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MSFS");
        Assert.False(frame.PitchDegrees.HasReceivedValue);
        Assert.Equal(42, frame.Systems!.FuelTotalQuantityGallons.Value);
    }

    [Fact]
    public void PullFallback_ExposesNonBlockingCompose_AndMotionRefresh()
    {
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("TryComposeLatest"));
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("EnsureRefreshing"));
        Assert.NotNull(typeof(SimConnectHudPullFallback).GetMethod("BootstrapAsync"));
        Assert.True(SimConnectHudPullFallback.MotionPeriod.TotalMilliseconds <= 100);
    }

    [Fact]
    public void RealtimeAlone_ComposesHudPrimaryInstruments()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime());

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Equal(250, result!.Realtime.IndicatedAirspeedKnots);
        Assert.Equal(10000, result.Realtime.IndicatedAltitudeFeet);
        Assert.Equal(1, result.Realtime.PitchDegrees);
        Assert.Equal(-2, result.Realtime.BankDegrees);
        Assert.Equal(44, result.Realtime.LatitudeDegrees);
        Assert.Equal(2, result.Realtime.LongitudeDegrees);
    }

    [Fact]
    public void MissingFastOrEnvironment_DoesNotEmptyRealtime()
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
    public void InvalidRealtime_RetainsLastValidState()
    {
        var (fake, provider) = Started();
        fake.Emit(Realtime(altitude: 10000));
        fake.Emit(new HudRealtimeBlock
        {
            PitchDegrees = double.NaN,
            BankDegrees = double.NaN,
            HeadingTrueDegrees = double.NaN,
            IndicatedAirspeedKnots = double.NaN,
            AltitudeFeet = double.NaN,
            IndicatedAltitudeFeet = double.NaN,
            LatitudeDegrees = double.NaN,
            LongitudeDegrees = double.NaN,
        });

        var result = provider.TryComposeLatest(Now);
        Assert.NotNull(result);
        Assert.Equal(10000, result!.Realtime.IndicatedAltitudeFeet);
        Assert.Equal(250, result.Realtime.IndicatedAirspeedKnots);
    }

    [Fact]
    public void PushSubscribeFailure_IsNonFatal_PullRemainsAvailable()
    {
        var fake = new FakeHudPushSubscriber { ThrowOnRealtime = true };
        var provider = new SimConnectHudPushProvider();
        var ex = Record.Exception(() => provider.Start(fake));
        Assert.Null(ex);
        Assert.True(provider.IsStarted);
        Assert.Null(provider.TryComposeLatest(Now));
        Assert.NotNull(typeof(SimConnectHudPullFallback));
    }

    [Fact]
    public void SysAlone_IsNeverNominal_PrimaryInstrumentsRequired()
    {
        // SYS clock alone (no Realtime instruments) must not count as a deliverable HUD sample.
        var provider = new SimConnectHudPushProvider();
        provider.Start(new FakeHudPushSubscriber());
        Assert.Null(provider.TryComposeLatest(Now));
    }

    [Fact]
    public void Start_Stop_Start_RestoresSubscriptions()
    {
        var provider = new SimConnectHudPushProvider();
        var first = new FakeHudPushSubscriber();
        provider.Start(first);
        provider.Stop();

        var second = new FakeHudPushSubscriber();
        provider.Start(second);
        second.Emit(Realtime());

        Assert.True(first.Registrations.All(r => r.Handle.Disposed));
        Assert.Equal(3, second.ActiveCount);
        Assert.NotNull(provider.TryComposeLatest(Now));
    }

    [Fact]
    public void Layout_HudSymbology_MarkersUnchanged()
    {
        var root = FindRepoRoot();
        var cs = File.ReadAllText(Path.Combine(
            root, "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml.cs"));
        var xaml = File.ReadAllText(Path.Combine(
            root, "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml"));

        Assert.Contains("HudSymbologyModel", cs, StringComparison.Ordinal);
        Assert.Contains("HasFlightPathMarker", cs, StringComparison.Ordinal);
        Assert.Contains("Black", xaml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NoMandatoryPush_FallbackTypesRegisteredInAssembly()
    {
        var asm = typeof(SimConnectTelemetryProvider).Assembly;
        Assert.NotNull(asm.GetType("MFDConnect.SimConnect.SimConnectHudPushProvider", throwOnError: false));
        Assert.NotNull(asm.GetType("MFDConnect.SimConnect.SimConnectHudPullFallback", throwOnError: false));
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

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class FakeHudPushSubscriber : IHudPushSubscriber
    {
        private readonly List<Registration> _registrations = [];
        private readonly Dictionary<Type, Delegate> _callbacks = [];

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

        public sealed record Registration(Type BlockType, SimConnectPeriod Period, FakeSubscription Handle);

        public sealed class FakeSubscription : IDisposable
        {
            public bool Disposed { get; private set; }

            public void Dispose() => Disposed = true;
        }
    }
}
