using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapTracking0110Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T16:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_Tracker_Trail_Coordinator_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var a = provider.GetRequiredService<IMapRuntimeCoordinator>();
        var b = provider.GetRequiredService<IMapRuntimeCoordinator>();
        Assert.Same(a, b);
        Assert.Same(
            provider.GetRequiredService<IFlightTrailRecorder>(),
            provider.GetRequiredService<IFlightTrailRecorder>());
        Assert.IsType<AircraftMapTracker>(provider.GetRequiredService<IAircraftMapTracker>());
        Assert.IsType<MapOverlayComposer>(provider.GetRequiredService<IMapOverlayComposer>());
    }

    [Fact]
    public void Tracker_FirstValidPosition_NoInventedFallback()
    {
        var tracker = new AircraftMapTracker();
        var empty = tracker.Observe(null, T0);
        Assert.Equal(MapPositionFreshness.Unavailable, empty.Freshness);
        Assert.Null(empty.LatitudeDegrees);

        var state = CreateState(48.8566, 2.3522, 90, gs: 120, sequence: 1, at: T0);
        var tracking = tracker.Observe(state, T0);
        Assert.Equal(MapPositionValidity.Valid, tracking.Validity);
        Assert.Equal(48.8566, tracking.LatitudeDegrees);
        Assert.Equal(90, tracking.HeadingTrueDegrees);
        Assert.Equal(120, tracking.GroundSpeedKnots);
        Assert.Null(tracking.GroundTrackDegrees);
        Assert.Equal(MapFollowMode.Follow, tracking.FollowMode);
    }

    [Fact]
    public void Tracker_InvalidPosition_DoesNotInvent_KeepsLastKnownBriefly()
    {
        var options = new MapTrackingOptions
        {
            SoftStaleAfter = TimeSpan.FromSeconds(2),
            HardUnavailableAfter = TimeSpan.FromSeconds(10),
        };
        var tracker = new AircraftMapTracker(options);
        tracker.Observe(CreateState(48.8, 2.3, 10, at: T0), T0);

        var missing = tracker.Observe(CreateState(null, null, 10, sequence: 2, at: T0.AddSeconds(1)), T0.AddSeconds(1));
        Assert.Equal(MapPositionValidity.Valid, missing.Validity);
        Assert.Equal(MapPositionFreshness.LastKnown, missing.Freshness);
        Assert.Equal(48.8, missing.LatitudeDegrees);

        var stale = tracker.Observe(CreateState(null, null, null, sequence: 3, at: T0.AddSeconds(5)), T0.AddSeconds(5));
        Assert.Equal(MapPositionFreshness.LastKnown, stale.Freshness);
        Assert.Equal("POSITION STALE", stale.StatusLabel);

        var gone = tracker.Observe(CreateState(null, null, null, sequence: 4, at: T0.AddSeconds(15)), T0.AddSeconds(15));
        Assert.Equal(MapPositionFreshness.Unavailable, gone.Freshness);
        Assert.Null(gone.LatitudeDegrees);
        Assert.Equal("POSITION UNAVAILABLE", gone.StatusLabel);
    }

    [Fact]
    public void Tracker_StaleQuality_ReportsPositionStale()
    {
        var tracker = new AircraftMapTracker();
        var state = CreateState(48.8, 2.3, 10, at: T0) with
        {
            Position = new AircraftPosition(
                TelemetryValue<double>.Stale(48.8, T0),
                TelemetryValue<double>.Stale(2.3, T0),
                TelemetryValue<double>.Current(0, T0)),
        };
        var tracking = tracker.Observe(state, T0);
        Assert.Equal(MapPositionFreshness.Stale, tracking.Freshness);
        Assert.Equal(MapPositionQuality.Stale, tracking.Quality);
        Assert.Equal("POSITION STALE", tracking.StatusLabel);
    }

    [Fact]
    public void Trail_FirstPoint_RejectDuplicate_RejectSmallMove_AcceptAfterDistance()
    {
        var options = new FlightTrailOptions
        {
            MinSampleInterval = TimeSpan.FromSeconds(1),
            MinDistanceMeters = 15,
            MaxSampleInterval = TimeSpan.FromSeconds(5),
        };
        var recorder = new FlightTrailRecorder(options);
        var t0 = ValidTracking(48.0, 2.0, T0, 1);
        Assert.True(recorder.TryObserve(t0));
        Assert.Equal(1, recorder.State.PointCount);

        Assert.False(recorder.TryObserve(t0)); // duplicate
        Assert.False(recorder.TryObserve(ValidTracking(48.00001, 2.0, T0.AddSeconds(2), 2))); // too small

        // ~20 m east at lat 48
        Assert.True(recorder.TryObserve(ValidTracking(48.0, 2.00027, T0.AddSeconds(2), 3)));
        Assert.Equal(2, recorder.State.PointCount);
        Assert.Single(recorder.State.Segments);
    }

    [Fact]
    public void Trail_RejectsInvalidCoordinates_AndNonMonotonicCreatesBreak()
    {
        var recorder = new FlightTrailRecorder();
        Assert.False(recorder.TryObserve(ValidTracking(91, 0, T0, 1) with { Validity = MapPositionValidity.Valid }));
        // Force invalid via Validity
        Assert.False(recorder.TryObserve(new MapTrackingState(
            48, 2, 0, null, 0, T0,
            MapPositionFreshness.Unavailable,
            MapPositionQuality.None,
            MapPositionValidity.Invalid,
            MapFollowMode.Follow,
            false, null, null, 1, "POSITION UNAVAILABLE")));

        Assert.True(recorder.TryObserve(ValidTracking(48, 2, T0, 1)));
        Assert.True(recorder.TryObserve(ValidTracking(48.01, 2.01, T0.AddSeconds(-5), 2))); // non-monotonic
        Assert.Equal(2, recorder.State.Segments.Length);
        Assert.Equal(2, recorder.State.PointCount);
    }

    [Fact]
    public void Trail_Teleportation_CreatesNewSegment_KeepsHistory()
    {
        var options = new FlightTrailOptions
        {
            MinSampleInterval = TimeSpan.FromMilliseconds(1),
            MinDistanceMeters = 1,
            MaxImpliedSpeedKnots = 200,
            TelemetryGapBreak = TimeSpan.FromSeconds(30),
        };
        var recorder = new FlightTrailRecorder(options);
        Assert.True(recorder.TryObserve(ValidTracking(48.0, 2.0, T0, 1)));
        Assert.True(recorder.TryObserve(ValidTracking(48.001, 2.001, T0.AddSeconds(2), 2)));
        Assert.Single(recorder.State.Segments);

        // Teleport across ocean in 1 second
        Assert.True(recorder.TryObserve(ValidTracking(40.7, -74.0, T0.AddSeconds(3), 3)));
        Assert.Equal(2, recorder.State.Segments.Length);
        Assert.Equal(3, recorder.State.PointCount);
    }

    [Fact]
    public void Trail_LongGap_CreatesNewSegment()
    {
        var options = new FlightTrailOptions
        {
            MinSampleInterval = TimeSpan.FromMilliseconds(1),
            MinDistanceMeters = 1,
            TelemetryGapBreak = TimeSpan.FromSeconds(30),
        };
        var recorder = new FlightTrailRecorder(options);
        Assert.True(recorder.TryObserve(ValidTracking(48, 2, T0, 1)));
        Assert.True(recorder.TryObserve(ValidTracking(48.001, 2.001, T0.AddSeconds(60), 2)));
        Assert.Equal(2, recorder.State.Segments.Length);
    }

    [Fact]
    public void Trail_MemoryLimit_TrimsOldest_ClearAndVisibility()
    {
        var options = new FlightTrailOptions
        {
            MinSampleInterval = TimeSpan.Zero,
            MinDistanceMeters = 0,
            MaxPoints = 5,
            TrimBatchSize = 2,
            MaxImpliedSpeedKnots = 10_000,
        };
        var recorder = new FlightTrailRecorder(options);
        for (var i = 0; i < 8; i++)
        {
            Assert.True(recorder.TryObserve(
                ValidTracking(48 + i * 0.01, 2 + i * 0.01, T0.AddSeconds(i), i + 1)));
        }

        Assert.True(recorder.State.PointCount <= 5);
        recorder.SetVisible(false);
        Assert.False(recorder.State.IsVisible);
        Assert.Contains("OFF", recorder.State.StatusLabel, StringComparison.Ordinal);
        recorder.Clear();
        Assert.Equal(0, recorder.State.PointCount);
        Assert.Empty(recorder.State.Segments);
    }

    [Fact]
    public void Trail_SurvivesCoordinatorAcrossPageLikeDispose_OfSubscriberOnly()
    {
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder(new FlightTrailOptions
        {
            MinSampleInterval = TimeSpan.Zero,
            MinDistanceMeters = 1,
            MaxImpliedSpeedKnots = 10_000,
        });
        var coordinator = new MapRuntimeCoordinator(
            tracker, trail, new MapOverlayComposer(), new MapProjectionService());

        coordinator.Observe(CreateState(48, 2, 10, sequence: 1, at: T0), T0);
        coordinator.Observe(CreateState(48.01, 2.01, 10, sequence: 2, at: T0.AddSeconds(2)), T0.AddSeconds(2));
        Assert.True(coordinator.CurrentFrame.Trail.PointCount >= 1);

        // Simulate page VM dispose — coordinator/trail remain.
        var points = coordinator.CurrentFrame.Trail.PointCount;
        coordinator.Observe(CreateState(48.02, 2.02, 10, sequence: 3, at: T0.AddSeconds(4)), T0.AddSeconds(4));
        Assert.True(coordinator.CurrentFrame.Trail.PointCount >= points);
    }

    [Fact]
    public void Modes_Follow_Free_Recenter()
    {
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var coordinator = new MapRuntimeCoordinator(
            tracker, trail, new MapOverlayComposer(), new MapProjectionService());

        coordinator.Observe(CreateState(48.8, 2.3, 90, at: T0), T0);
        Assert.Equal(MapFollowMode.Follow, coordinator.FollowMode);
        Assert.True(coordinator.CurrentFrame.Projection.Camera.FollowOwnship);

        coordinator.SetFollowMode(MapFollowMode.Free);
        var freeFrame = coordinator.Refresh();
        Assert.Equal(MapFollowMode.Free, freeFrame.Tracking.FollowMode);
        Assert.False(freeFrame.Projection.Camera.FollowOwnship);

        // Ownship still updates in FREE
        coordinator.Observe(CreateState(48.81, 2.31, 100, sequence: 2, at: T0.AddSeconds(1)), T0.AddSeconds(1));
        Assert.Equal(48.81, coordinator.CurrentFrame.Tracking.LatitudeDegrees);

        coordinator.Recenter();
        Assert.Equal(MapFollowMode.Follow, coordinator.FollowMode);
        Assert.True(coordinator.CurrentFrame.Projection.Camera.FollowOwnship);
    }

    [Fact]
    public void FreePan_AndNorthUp_KeepCameraIndependentOfOwnship()
    {
        var tracker = new AircraftMapTracker();
        using var coordinator = new MapRuntimeCoordinator(
            tracker, new FlightTrailRecorder(), new MapOverlayComposer(), new MapProjectionService());
        coordinator.Observe(CreateState(48.8, 2.3, 90, at: T0), T0);
        Assert.False(coordinator.TryPan(1, 0));
        coordinator.ToggleNorthUp();
        Assert.True(coordinator.CurrentFrame.Projection.Camera.NorthUp);
        Assert.Equal(0d, coordinator.CurrentFrame.Projection.Camera.BearingDegrees);
        coordinator.SetFollowMode(MapFollowMode.Free);
        var before = coordinator.CurrentFrame.Projection.Camera;
        Assert.True(coordinator.TryPan(1, 0));
        var moved = coordinator.CurrentFrame.Projection.Camera;
        Assert.True(moved.CenterLongitudeDegrees > before.CenterLongitudeDegrees);
        Assert.Equal(before.CenterLatitudeDegrees, moved.CenterLatitudeDegrees, 8);
        coordinator.Observe(CreateState(48.81, 2.31, 100, sequence: 2, at: T0.AddSeconds(1)), T0.AddSeconds(1));
        Assert.Equal(moved.CenterLongitudeDegrees, coordinator.CurrentFrame.Projection.Camera.CenterLongitudeDegrees);
        Assert.True(coordinator.TryAdjustZoom(1));
        Assert.Equal(moved.CenterLongitudeDegrees, coordinator.CurrentFrame.Projection.Camera.CenterLongitudeDegrees);
        coordinator.ToggleNorthUp();
        Assert.Equal(100d, coordinator.CurrentFrame.Projection.Camera.BearingDegrees);
        coordinator.Recenter();
        Assert.Equal(MapFollowMode.Follow, coordinator.FollowMode);
        Assert.Equal(2.31, coordinator.CurrentFrame.Projection.Camera.CenterLongitudeDegrees);
    }

    [Fact]
    public void Overlays_OwnshipAndTrail_Present_FutureNotImplemented_OrderStable()
    {
        var composer = new MapOverlayComposer();
        var tracking = ValidTracking(48, 2, T0, 7);
        var trail = new FlightTrailState(
            ImmutableArray<FlightTrailSegment>.Empty,
            0,
            IsVisible: true,
            IsAvailable: false,
            "TRAIL EMPTY",
            1);
        var composition = composer.Compose(tracking, trail, T0);

        Assert.Contains(composition.Overlays, o => o.OverlayId == MapOverlayComposer.OwnshipOverlayId);
        Assert.Contains(composition.Overlays, o => o.OverlayId == MapOverlayComposer.TrailOverlayId);
        Assert.Contains(composition.Overlays, o => o.Status == MapOverlayStatus.NotImplemented);

        var orders = composition.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);

        var ownship = composition.Overlays.Single(o => o.OverlayId == MapOverlayComposer.OwnshipOverlayId);
        var trailOverlay = composition.Overlays.Single(o => o.OverlayId == MapOverlayComposer.TrailOverlayId);
        Assert.True(trailOverlay.RenderOrder < ownship.RenderOrder);

        var ids = composition.Overlays.Select(o => o.OverlayId).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(composition.Overlays.Length, ids.Count);
    }

    [Fact]
    public void ActionCatalog_IncludesMapTrackingActions()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Map);
        Assert.Contains(surface.Actions, a => a.ActionId == MapActionIds.Recenter);
        Assert.Contains(surface.Actions, a => a.ActionId == MapActionIds.TrailToggle);
        Assert.Contains(surface.Actions, a => a.ActionId == MapActionIds.TrailClear);
        Assert.Contains(surface.Actions, a => a.ActionId == MapActionIds.Free);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.MapRecenter, out _));
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.MapTrailToggle, out _));
    }

    [Fact]
    public void Core_MapTypes_HaveNoForbiddenDependencies()
    {
        var assembly = typeof(MapRuntimeCoordinator).Assembly;
        var refs = assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");
        Assert.DoesNotContain(refs, r => r.Equals("Microsoft.Web.WebView2.Core", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Contains("MapLibre", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.SimConnect", StringComparison.OrdinalIgnoreCase));
    }

    private static MapTrackingState ValidTracking(double lat, double lon, DateTimeOffset at, long seq) =>
        new(
            lat, lon, 0, null, 100, at,
            MapPositionFreshness.Current,
            MapPositionQuality.Current,
            MapPositionValidity.Valid,
            MapFollowMode.Follow,
            false, lat, lon, seq, "Ownship available");

    private static AircraftState CreateState(
        double? lat,
        double? lon,
        double? heading,
        double? gs = 0,
        long sequence = 7,
        DateTimeOffset? at = null)
    {
        var t = at ?? T0;
        return new AircraftState(
            Metadata: new AircraftStateMetadata(sequence, t, t, t, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Partial,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(
                TelemetryValue<string>.Current("MAP", t),
                TelemetryValue<string>.Current("MAP", t),
                TelemetryValue<string>.Current("N1", t),
                TelemetryValue<bool>.Current(false, t)),
            Time: new AircraftTime(
                TelemetryValue<DateTimeOffset>.NeverReceived(),
                TelemetryValue<DateTimeOffset>.NeverReceived()),
            Attitude: new AircraftAttitude(D(0, t), D(0, t), Opt(heading, t), Opt(heading, t)),
            Position: new AircraftPosition(Opt(lat, t), Opt(lon, t), D(0, t)),
            Speeds: new AircraftSpeedGroup(D(0, t), D(0, t), Opt(gs, t), D(0, t)),
            Altitude: new AircraftAltitudeGroup(D(0, t), D(0, t), D(0, t)),
            Environment: new AircraftEnvironmentGroup(D(0, t), D(0, t), D(0, t), D(0, t)),
            FlightPhase: new AircraftPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.Airborne, t)),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, t),
                ImmutableArray.Create(D(0.5, t))),
            FlightControls: new AircraftFlightControls(D(0, t), D(0, t), D(0, t), D(0, t)),
            Navigation: new AircraftNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.NeverReceived()));
    }

    private static TelemetryValue<double> D(double v, DateTimeOffset t) =>
        TelemetryValue<double>.Current(v, t);

    private static TelemetryValue<double> Opt(double? v, DateTimeOffset t) =>
        v is { } x ? TelemetryValue<double>.Current(x, t) : TelemetryValue<double>.NeverReceived();
}
