using System.Buffers.Binary;
using System.Text;
using MFDConnect.Core.Map;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect.Acquisition;

namespace MFDConnect.SimConnect.Tests;

public sealed class AirportAcquisitionTests
{
    // Synthetic sceneries, not live simulator captures. RECV IDs, packed headers and list
    // member widths are from the MSFS 2024 SimConnect.h (Zwergpro/simconnect-go sdk mirror).
    // Facility data widths/order are from the retail SDK's AddToFacilityDefinition fields.
    private static readonly FieldAirport Lftw = new("LFTW", "LF", 43.76, 4.42, 94.488, "Nîmes");
    private static readonly FieldAirport Lfml = new("LFML", "LF", 43.44, 5.21, 21.336, "Marseille Provence");
    private static readonly FieldAirport Kgjt = new("KGJT", "K2", 39.1224, -108.5267, 1477, "Grand Junction Regional");
    private static readonly FieldAirport Untowered = new("XH000001", "", 39.101, -108.5, 1470, "Test untowered");
    private sealed record FieldAirport(string Ident, string Region, double Lat, double Lon, double Elev, string Name);

    [Fact]
    public void Independent_sdk_fixture_decodes_both_LFTW_and_LFML_and_assigns_children_by_parent_and_definition()
    {
        using var rig = new Rig(Lftw);
        rig.Tick(0);
        var list = Assert.Single(rig.Api.Lists);
        rig.Rx(List(list.Id, 1, 2, Lfml), List(list.Id, 1, 2, Lfml));
        Assert.Empty(rig.Feed.Snapshot.Airports);
        rig.Rx(List(list.Id, 0, 2, Lftw));

        // The native feed alone activated the snapshot; displays are read-only.
        Assert.Equal(new[] { "LFTW", "LFML" }, rig.Feed.Snapshot.Airports.Select(a => a.Ident));

        rig.Tick(1);
        var lftw = Assert.Single(rig.Api.Details);
        Assert.Equal(("LFTW", "LF"), (lftw.Ident, lftw.Region));
        Assert.Contains("TRUE_SLOPE", rig.Api.Fields[lftw.Definition]);
        Assert.Contains("OPEN PRIMARY_THRESHOLD", rig.Api.Fields[lftw.Definition]);
        Assert.DoesNotContain("OPEN SECONDARY_THRESHOLD", rig.Api.Fields[lftw.Definition]);
        rig.Rx(Threshold(lftw.Id, 41, 90), Threshold(lftw.Id, 777, 200),
            Approach(lftw.Id, 41, 7), Vasi(lftw.Id, 41, 8),
            Runway(lftw.Id, 41, 0, 1, Lftw, 18, 0, 36, 0, 2440, 45, -0.75f),
            Frequency(lftw.Id, 0, 4, 6, 125500000, "Tower two"),
            Frequency(lftw.Id, 1, 4, 6, 123205000, "Tower one"),
            Frequency(lftw.Id, 2, 4, 5, 118000000, "Ground"),
            Frequency(lftw.Id, 3, 4, 6, 117900000, "Outside COM range"),
            Root(lftw.Id, Lftw, 1, 4), End(lftw.Id));

        var nimes = rig.Airport(Lftw);
        Assert.True(nimes.DetailAvailable);
        Assert.Equal("Nîmes", nimes.Name);
        Assert.InRange(nimes.ElevationFeet, 309.99, 310.01);
        Assert.Equal(1, nimes.RunwayCount);
        Assert.Equal(CivilAirportRunwayState.Complete, nimes.RunwayState);
        Assert.Equal(CivilAirportTowerState.Available, nimes.TowerState);
        Assert.Equal(123205000u, nimes.TowerHz);
        Assert.Contains(new CivilAirportFrequency(5, 118000000, "Ground"), nimes.Frequencies);
        var runway = Assert.Single(nimes.Runways);
        Assert.Same(runway, nimes.Runway);
        Assert.Equal(("18", "36", "18/36"), (runway.PrimaryIdent, runway.SecondaryIdent, runway.Ident));
        Assert.Equal((Lftw.Lat, Lftw.Lon, Lftw.Elev), (runway.Latitude, runway.Longitude, runway.ElevationMeters));
        Assert.Equal((178d, 2440d, 45d, 4), (runway.HeadingDegreesTrue, runway.LengthMeters, runway.WidthMeters, runway.Surface));
        Assert.Equal(-.75, runway.SlopeDegrees);
        Assert.Equal(((byte?)3, (byte?)2), (runway.EdgeLights, runway.CenterLights));
        Assert.Equal(90, runway.PrimaryThresholdMeters);
        Assert.Null(runway.SecondaryThresholdMeters);
        Assert.Equal(7, runway.PrimaryApproachLights?.System);
        Assert.Equal(8, runway.PrimaryLeftVasi?.Type);

        rig.Tick(151);
        var lfml = rig.Api.Details.Last();
        Assert.Equal("LFML", lfml.Ident);
        rig.Rx(Root(lfml.Id, Lfml, 2, 1),
            Runway(lfml.Id, 41, 1, 2, Lfml, 13, 2, 31, 1, 2370, 45, 0),
            Runway(lfml.Id, 42, 0, 2, Lfml, 13, 1, 31, 2, 3500, 45, 1.25f),
            Threshold(lfml.Id, 41, 150), Threshold(lfml.Id, 42, 80),
            Frequency(lfml.Id, 0, 1, 6, 133100000, "Provence Tower"), End(lfml.Id));
        var marseille = rig.Airport(Lfml);
        Assert.Equal(new[] { "13L/31R", "13R/31L" }, marseille.Runways.Select(r => r.Ident));
        Assert.Equal(new double?[] { 80, 150 }, marseille.Runways.Select(r => r.PrimaryThresholdMeters));
        Assert.Equal("13L/31R", marseille.Runway?.Ident);

        rig.Tick(301);
        var second = rig.Api.Details.Last();
        Assert.Contains("OPEN SECONDARY_THRESHOLD", rig.Api.Fields[second.Definition]);
        Assert.DoesNotContain("OPEN PRIMARY_THRESHOLD", rig.Api.Fields[second.Definition]);
        rig.Rx(Threshold(second.Id, 44, 170), Vasi(second.Id, 44, 7),
            Root(second.Id, Lftw, 1), RunwayKey(second.Id, 44, Lftw), End(second.Id));
        nimes = rig.Airport(Lftw);
        Assert.Equal(90, nimes.Runway?.PrimaryThresholdMeters);
        Assert.Equal(170, nimes.Runway?.SecondaryThresholdMeters);
        Assert.Equal(7, nimes.Runway?.SecondaryLeftVasi?.Type);
        Assert.Equal("AIRPORTS", rig.Feed.Snapshot.Status);
    }

    [Fact]
    public void KGJT_retains_verified_runway_and_channel_on_interruption_then_tunes_only_after_full_frequency_list()
    {
        using var rig = new Rig(Kgjt);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Kgjt));
        rig.Tick(1);
        var request = rig.Api.Details.Last();
        rig.Rx(Root(request.Id, Kgjt, 2, 2),
            Runway(request.Id, 42, 0, 2, Kgjt, 11, 0, 29, 0, 3201, 46, null),
            Frequency(request.Id, 0, 2, 6, 118100000, "Grand Junction Tower"),
            Packet(44, 27, request.Id)); // EVENT_EX1, not airport facility data.
        rig.Tick(4002);

        var airport = rig.Airport(Kgjt);
        Assert.Equal("Grand Junction Regional", airport.Name);
        Assert.Equal(2, airport.RunwayCount);
        Assert.Equal("11/29", Assert.Single(airport.Runways).Ident);
        Assert.Null(airport.Runway?.SlopeDegrees);
        Assert.Null(airport.Runway?.EdgeLights);
        Assert.Null(airport.TowerHz);
        Assert.Equal(CivilAirportTowerState.Unavailable, airport.TowerState);
        Assert.Equal(CivilAirportRunwayState.Partial, airport.RunwayState);
        Assert.Equal(118100000u, Assert.Single(airport.Frequencies).Hertz);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);
        rig.Rx(Frequency(request.Id, 1, 2, 6, 118000000), End(request.Id));
        Assert.Same(airport, rig.Airport(Kgjt));

        rig.Tick(9002);
        var retry = rig.Api.Details.Last();
        Assert.Equal(request.Definition, retry.Definition);
        Assert.NotEqual(request.Id, retry.Id);
        rig.Rx(Root(retry.Id, Kgjt, 2, 2), Frequency(retry.Id, 0, 2, 6, 118100000),
            Frequency(retry.Id, 1, 2, 5, 121700000), End(retry.Id));
        airport = rig.Airport(Kgjt);
        Assert.Equal(CivilAirportRunwayState.Partial, airport.RunwayState);
        Assert.Equal("11/29", airport.Runway?.Ident);
        Assert.Equal(CivilAirportTowerState.Available, airport.TowerState);
        Assert.Equal(118100000u, airport.TowerHz);
        Assert.False(airport.DetailAvailable);
    }

    [Fact]
    public void No_tower_is_explicit_only_for_completed_inventory_and_other_frequency_types_are_not_tower()
    {
        using var rig = new Rig(Untowered);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Untowered));
        rig.Tick(1);
        var request = Assert.Single(rig.Api.Details);
        Assert.Equal("", request.Region);
        rig.Rx(Root(request.Id, Untowered, 0, 2), Frequency(request.Id, 0, 2, 4, 122800000, "CTAF"),
            Frequency(request.Id, 1, 2, 1, 118000000, "ATIS"), End(request.Id));
        var airport = rig.Airport(Untowered);
        Assert.True(airport.DetailAvailable);
        Assert.Equal(CivilAirportTowerState.NoTower, airport.TowerState);
        Assert.Equal(2, airport.Frequencies.Length);
        Assert.Null(airport.TowerHz);
        Assert.Equal(0, airport.RunwayCount);
        Assert.Empty(airport.Runways);
        Assert.Null(airport.Runway);
    }

    [Fact]
    public void Rejected_or_partial_inventory_retries_without_erasing_known_facts_and_reset_drops_stale_packets()
    {
        using var rig = new Rig(Lftw);
        rig.Tick(0);
        var first = rig.Api.Lists.Last();
        Assert.True(rig.Scanner.Fault(first.Send, 1, rig.Clock.Now));
        Assert.Equal("AIRPORT LIST N/A", rig.Feed.Snapshot.Status);
        rig.Tick(4999);
        Assert.Single(rig.Api.Lists);
        rig.Tick(5000);
        var partial = rig.Api.Lists.Last();
        rig.Rx(List(partial.Id, 0, 2, Lftw));
        rig.Tick(10000);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);
        var request = Assert.Single(rig.Api.Details);
        Assert.True(rig.Scanner.Fault(request.Send, 1, rig.Clock.Now));
        Assert.Equal(CivilAirportRunwayState.Unavailable, rig.Airport(Lftw).RunwayState);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);

        rig.Tick(15000);
        var next = rig.Api.Lists.Last();
        var observed = rig.Feed.Snapshot.ObservedAt;
        rig.Tick(20000);
        Assert.Equal(observed, rig.Feed.Snapshot.ObservedAt);
        Assert.Single(rig.Feed.Snapshot.Airports);
        rig.Rx(List(next.Id, 0, 1, Lfml));
        Assert.Equal("LFTW", Assert.Single(rig.Feed.Snapshot.Airports).Ident);

        var previousEpoch = rig.Feed.Demand!.Value.Epoch;
        rig.Scanner.Position(Kgjt.Lat, Kgjt.Lon);
        rig.Tick(20001);
        Assert.NotEqual(previousEpoch, rig.Feed.Demand!.Value.Epoch);
        Assert.Empty(rig.Feed.Snapshot.Airports);
        var replacement = rig.Api.Lists.Last();
        rig.Scanner.Reset();
        rig.Rx(List(replacement.Id, 0, 1, Kgjt), Root(request.Id, Lftw, 0, 0), End(request.Id));
        Assert.Null(rig.Feed.Demand);
        Assert.Equal("NO AIRPORT DATA", rig.Feed.Snapshot.Status);
        Assert.Empty(rig.Feed.Snapshot.Airports);
    }

    [Fact]
    public void Inventory_is_bounded_and_details_are_paced_with_at_most_three_outstanding()
    {
        using var rig = new Rig(Kgjt);
        rig.Tick(0);
        var list = rig.Api.Lists.Last();
        var rows = Enumerable.Range(1, 64).Select(i => Kgjt with
        {
            Ident = $"X{i:D3}", Lat = Kgjt.Lat + i * .0001
        }).Reverse().Append(Kgjt).Append(Lftw).ToArray();
        rig.Rx(List(list.Id, 0, 1, rows));
        Assert.Equal(48, rig.Feed.Snapshot.Airports.Length);
        Assert.Equal("KGJT", rig.Feed.Snapshot.Airports[0].Ident);
        Assert.Equal("X047", rig.Feed.Snapshot.Airports[^1].Ident);
        rig.Tick(1);
        rig.Tick(100);
        Assert.Single(rig.Api.Details);
        rig.Tick(151);
        rig.Tick(301);
        rig.Tick(451);
        Assert.Equal(3, rig.Api.Details.Count);
        rig.Tick(4002);
        Assert.Equal(4, rig.Api.Details.Count);
        Assert.Equal("X003", rig.Api.Details[^1].Ident);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);
    }

    [Fact]
    public void Repeated_partial_list_refreshes_for_other_airports_do_not_keep_an_old_airport_visible()
    {
        using var rig = new Rig(Lftw);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Lftw, Lfml));
        rig.Tick(15000);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 2, Lfml));
        rig.Tick(20000);
        Assert.Equal(2, rig.Feed.Snapshot.Airports.Length);

        rig.Tick(25000);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 2, Lfml));
        rig.Tick(30000);
        Assert.Equal(2, rig.Feed.Snapshot.Airports.Length);
        rig.Tick(35000);
        Assert.Equal("LFML", Assert.Single(rig.Feed.Snapshot.Airports).Ident);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);
    }

    [Fact]
    public void Tower_and_runways_expire_after_repeated_detail_rejections_even_with_a_fresh_regional_list()
    {
        using var rig = new Rig(Kgjt);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Kgjt));
        rig.Tick(1);
        var first = Assert.Single(rig.Api.Details);
        rig.Rx(Root(first.Id, Kgjt, 1, 1), Runway(first.Id, 41, 0, 1, Kgjt, 11, 0, 29, 0, 3201, 46, 0),
            Frequency(first.Id, 0, 1, 6, 118100000, "Grand Junction Tower"), End(first.Id));
        Assert.Equal(118100000u, rig.Airport(Kgjt).TowerHz);

        int seen = 1, mainRejections = 0;
        for (int ms = 15000; ms <= 120000; ms += 15000)
        {
            rig.Tick(ms);
            rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Kgjt));
            foreach (var request in rig.Api.Details.Skip(seen))
            {
                if (request.Definition == first.Definition) mainRejections++;
                Assert.True(rig.Scanner.Fault(request.Send, 1, rig.Clock.Now));
            }
            seen = rig.Api.Details.Count;
        }
        Assert.True(mainRejections >= 2);
        Assert.Equal(118100000u, rig.Airport(Kgjt).TowerHz); // Transient failures keep a recent verified channel.
        Assert.Equal(rig.Clock.Now.Utc, rig.Feed.Snapshot.ObservedAt);

        rig.Tick(121000);
        var airport = rig.Airport(Kgjt);
        Assert.Equal(CivilAirportTowerState.Unavailable, airport.TowerState);
        Assert.Null(airport.TowerHz);
        Assert.Null(airport.RunwayCount);
        Assert.Empty(airport.Frequencies);
        Assert.Empty(airport.Runways);
        Assert.False(airport.DetailAvailable);
        Assert.Equal("AIRPORTS PART", rig.Feed.Snapshot.Status);
    }

    [Fact]
    public void Distant_airports_get_core_detail_and_first_enrichments_but_only_nearby_enrichments_refresh()
    {
        using var rig = new Rig(Lftw);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Lfml));
        rig.Tick(1);
        var first = Assert.Single(rig.Api.Details);
        rig.Rx(Root(first.Id, Lfml, 1, 0), Runway(first.Id, 41, 0, 1, Lfml, 18, 0, 36, 0, 2440, 45, 0), End(first.Id));
        Assert.Equal(CivilAirportRunwayState.Complete, rig.Airport(Lfml).RunwayState);
        for (int ms = 151; ms <= 451; ms += 150)
        {
            rig.Tick(ms);
            var aux = rig.Api.Details.Last();
            Assert.NotEqual(first.Definition, aux.Definition);
            rig.Rx(Root(aux.Id, Lfml, 1), RunwayKey(aux.Id, 41, Lfml), End(aux.Id));
        }
        Assert.Equal(4, rig.Api.Details.Count);

        for (int ms = 15000; ms <= 60000; ms += 15000)
        {
            rig.Tick(ms);
            rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Lfml));
        }
        Assert.Equal(4, rig.Api.Details.Count);
        rig.Tick(60150);
        var refresh = rig.Api.Details.Last();
        Assert.Equal(first.Definition, refresh.Definition);
        rig.Rx(Root(refresh.Id, Lfml, 2, 0), End(refresh.Id));
        var airport = rig.Airport(Lfml);
        Assert.Equal(2, airport.RunwayCount); // A verified, changed announcement invalidates the old completeness claim.
        Assert.Single(airport.Runways); // The earlier known runway is still available.
        Assert.Equal(CivilAirportRunwayState.Partial, airport.RunwayState);

        rig.Tick(60300);
        Assert.Equal(5, rig.Api.Details.Count);
        rig.Scanner.Position(Lfml.Lat, Lfml.Lon);
        rig.Tick(60450);
        Assert.Equal(6, rig.Api.Details.Count);
        Assert.NotEqual(first.Definition, rig.Api.Details.Last().Definition);
    }

    [Fact]
    public void Missing_or_duplicate_designators_keep_geometry_and_auxiliary_join_checks_index_and_dimensions()
    {
        using var rig = new Rig(Kgjt);
        rig.Tick(0);
        rig.Rx(List(rig.Api.Lists.Last().Id, 0, 1, Kgjt));
        rig.Tick(1);
        uint main = rig.Api.Details.Last().Id;
        var displaced = Kgjt with { Lat = Kgjt.Lat + .001 };
        rig.Rx(Root(main, Kgjt, 4, 0),
            Runway(main, 41, 0, 4, Kgjt, 18, 0, 36, 0, 3000, 45, 0),
            Runway(main, 42, 1, 4, displaced, 18, 0, 36, 0, 1900, 30, 0),
            Runway(main, 43, 2, 4, Kgjt, 0, 0, 0, 0, 2320, 44, 0),
            Runway(main, 44, 3, 4, Kgjt, 0, 0, 36, 0, 1700, 30, 0),
            Threshold(main, 41, 90), Threshold(main, 42, 180), End(main));

        var airport = rig.Airport(Kgjt);
        Assert.Equal(4, airport.RunwayCount);
        Assert.Equal(CivilAirportRunwayState.Complete, airport.RunwayState);
        Assert.Equal(new[] { "18/36", "18/36", "", "36" }, airport.Runways.Select(r => r.Ident));
        Assert.Equal(new[] { 3000d, 1900d, 2320d, 1700d }, airport.Runways.Select(r => r.LengthMeters));
        Assert.Equal(("", ""), (airport.Runways[2].PrimaryIdent, airport.Runways[2].SecondaryIdent));
        Assert.Equal(("", "36"), (airport.Runways[3].PrimaryIdent, airport.Runways[3].SecondaryIdent));
        Assert.Equal(new double?[] { 90, 180, null, null }, airport.Runways.Select(r => r.PrimaryThresholdMeters));

        rig.Tick(151);
        uint aux = rig.Api.Details.Last().Id;
        rig.Rx(Root(aux, Kgjt, 4), RunwayKey(aux, 51, Kgjt, 0, 4, 18, 36, 3000, 45),
            RunwayKey(aux, 52, Kgjt, 1, 4, 18, 36, 3000, 45), // Wrong geometry despite matching pair.
            RunwayKey(aux, 53, Kgjt, 2, 4, 0, 0, 2320, 44),
            RunwayKey(aux, 54, Kgjt, 3, 4, 0, 36, 1700, 30),
            Threshold(aux, 51, 120), Threshold(aux, 52, 140), Threshold(aux, 53, 200), End(aux));
        Assert.Equal(new double?[] { 120, null, 200, null }, rig.Airport(Kgjt).Runways.Select(r => r.SecondaryThresholdMeters));
    }

    [Fact]
    public void Native_position_uses_valid_current_generation_samples_not_retired_or_paused_observations()
    {
        var native = NativePlanTests.Plan();
        using var api = new NativePlanTests.Link();
        api.Start(native);
        var realtime = api.Calls.First(c => c.Fields.Contains("PLANE LATITUDE"));
        var sample = realtime.Packet(10);
        D(sample, 40 + 8 * realtime.Fields.IndexOf("PLANE LATITUDE"), Kgjt.Lat);
        D(sample, 40 + 8 * realtime.Fields.IndexOf("PLANE LONGITUDE"), Kgjt.Lon);
        native.Receive(sample, NativePlanTests.T);
        Assert.True(native.TryAirportPosition(NativePlanTests.T, 0, out var lat, out var lon));
        Assert.Equal((Kgjt.Lat, Kgjt.Lon), (lat, lon));
        Assert.False(native.TryAirportPosition(NativePlanTests.T, 1, out _, out _));
        Assert.False(native.TryAirportPosition(NativePlanTests.T with { Generation = 2 }, 0, out _, out _));
        D(sample, 40 + 8 * realtime.Fields.IndexOf("PLANE LATITUDE"), double.NaN);
        native.Receive(sample, NativePlanTests.T);
        Assert.False(native.TryAirportPosition(NativePlanTests.T, 0, out _, out _));
    }

    [Fact]
    public void Airport_position_sampling_waits_for_new_observations_and_rearms_immediately_on_resume()
    {
        var clock = new Clock();
        var native = new NativeAcquisition(SimVarCatalog.Default, SimVarIndexLimits.Default, clock);
        using var api = new NativePlanTests.Link();
        api.Start(native);
        var realtime = api.Calls.First(c => c.Fields.Contains("PLANE LATITUDE"));
        var packet = realtime.Packet(10);
        int latitude = 40 + 8 * realtime.Fields.IndexOf("PLANE LATITUDE");
        int longitude = 40 + 8 * realtime.Fields.IndexOf("PLANE LONGITUDE");
        var sampler = new AirportPositionSampler(clock);
        sampler.Rearm(native, clock.Now);

        void ReceiveAt(int ms, double lat)
        {
            clock.Ms = ms;
            D(packet, latitude, lat);
            D(packet, longitude, Kgjt.Lon);
            native.Receive(packet, clock.Now);
        }

        ReceiveAt(100, Kgjt.Lat);
        Assert.True(sampler.TryRead(native, clock.Now, out var first, out _));
        Assert.Equal(Kgjt.Lat, first);
        Assert.False(sampler.TryRead(native, clock.Now, out _, out _));
        ReceiveAt(110, Kgjt.Lat + .1);
        Assert.False(sampler.TryRead(native, clock.Now, out _, out _));
        ReceiveAt(274, Kgjt.Lat + .2);
        Assert.False(sampler.TryRead(native, clock.Now, out _, out _));
        clock.Ms = 275;
        Assert.True(sampler.TryRead(native, clock.Now, out var second, out _));
        Assert.Equal(Kgjt.Lat + .2, second);

        clock.Ms = 276;
        sampler.Rearm(native, clock.Now);
        Assert.False(sampler.TryRead(native, clock.Now, out _, out _));
        ReceiveAt(277, double.NaN);
        Assert.False(sampler.TryRead(native, clock.Now, out _, out _));
        ReceiveAt(278, Kgjt.Lat + .3);
        Assert.True(sampler.TryRead(native, clock.Now, out var resumed, out _));
        Assert.Equal(Kgjt.Lat + .3, resumed);
    }

    private sealed class Clock : TimeProvider
    {
        internal int Ms;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Ms;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(Ms);
        internal Reception Now => new(1, Ms, GetUtcNow());
    }

    private sealed class Rig : IDisposable
    {
        internal readonly Clock Clock = new();
        internal readonly CivilAirportSource Feed = new();
        internal readonly Transport Api = new();
        internal readonly AirportAcquisition Scanner;
        internal Rig(FieldAirport position)
        {
            Scanner = new(Clock, Feed);
            Scanner.Position(position.Lat, position.Lon);
        }
        internal void Tick(int ms) { Clock.Ms = ms; Scanner.Tick(Api, Clock.Now); }
        internal void Rx(params byte[][] packets) { foreach (var packet in packets) Scanner.Receive(packet, Clock.Now); }
        internal CivilAirport Airport(FieldAirport airport) => Assert.Single(Feed.Snapshot.Airports, a => a.Ident == airport.Ident);
        public void Dispose() => Api.Dispose();
    }

    private sealed record Request(uint Id, uint Send, uint Definition, string Ident, string Region);
    private sealed class Transport : ISimConnectTransport
    {
        private uint _packet;
        internal readonly List<Request> Lists = [], Details = [];
        internal readonly Dictionary<uint, List<string>> Fields = [];
        public void Open(string name) { }
        public void Dispose() { }
        public uint Event(uint id, string name) => ++_packet;
        public void CheckConnection() { }
        public uint Add(uint d, string v, string u, bool t) => ++_packet;
        public uint Request(uint r, uint d, WirePeriod p) => ++_packet;
        public uint Clear(uint d) => ++_packet;
        public int Next(byte[] buffer) => 0;
        public uint FacilityDefinition(uint definition, string field)
        {
            if (!Fields.TryGetValue(definition, out var fields)) Fields.Add(definition, fields = []);
            fields.Add(field);
            return ++_packet;
        }
        public uint FacilityList(uint type, uint request)
        {
            Assert.Equal(0u, type);
            Lists.Add(new(request, ++_packet, 0, "", ""));
            return _packet;
        }
        public uint AirportDetail(uint definition, uint request, string ident, string region)
        {
            Details.Add(new(request, ++_packet, definition, ident, region));
            return _packet;
        }
    }

    private static byte[] Packet(int size, uint kind, uint request)
    {
        var b = new byte[size];
        U(b, 0, (uint)size); U(b, 8, kind); U(b, 12, request);
        return b;
    }
    private static byte[] Detail(uint req, uint kind, int size, uint unique, uint parent, uint index = 0, uint count = 0)
    {
        var b = Packet(40 + size, 28, req);
        U(b, 16, unique); U(b, 20, parent); U(b, 24, kind);
        // DWORD flag, non-zero. A byte-only decoder would incorrectly see 'not a list item'.
        U(b, 28, count == 0 ? 0u : 256u); U(b, 32, index); U(b, 36, count);
        return b;
    }
    private static byte[] End(uint request) => Packet(16, 29, request);
    private static byte[] List(uint id, uint index, uint total, params FieldAirport[] airports)
    {
        var b = Packet(28 + airports.Length * 36 + 2, 18, id);
        U(b, 16, (uint)airports.Length); U(b, 20, index); U(b, 24, total);
        for (int i = 0; i < airports.Length; i++)
        {
            var a = airports[i];
            int offset = 28 + i * 36;
            Text(b, offset, a.Ident); Text(b, offset + 9, a.Region);
            D(b, offset + 12, a.Lat); D(b, offset + 20, a.Lon); D(b, offset + 28, a.Elev);
        }
        return b;
    }

    private static byte[] Root(uint request, FieldAirport a, uint runways, uint? frequencies = null)
    {
        var b = Detail(request, 0, frequencies.HasValue ? 106 : 36, 11, 0);
        D(b, 40, a.Lat); D(b, 48, a.Lon);
        Text(b, 56, a.Ident); Text(b, 64, a.Region); U(b, 72, runways);
        if (frequencies.HasValue) { Text(b, 76, a.Name); U(b, 140, frequencies.Value); }
        return b;
    }

    private static byte[] Runway(uint request, uint runway, uint index, uint count, FieldAirport a,
        uint primary, uint primaryDesignator, uint secondary, uint secondaryDesignator,
        float length, float width, float? slope)
    {
        var b = Detail(request, 1, slope.HasValue ? 65 : 56, runway, 11, index, count);
        D(b, 40, a.Lat); D(b, 48, a.Lon); D(b, 56, a.Elev);
        F(b, 64, 178); F(b, 68, length); F(b, 72, width); U(b, 76, 4);
        U(b, 80, primary); U(b, 84, primaryDesignator); U(b, 88, secondary); U(b, 92, secondaryDesignator);
        if (slope.HasValue) { F(b, 96, slope.Value); b[100] = 3; b[101] = 2; }
        return b;
    }

    private static byte[] RunwayKey(uint request, uint runway, FieldAirport a,
        uint index = 0, uint count = 1, uint primary = 18, uint secondary = 36, float length = 2440, float width = 45)
    {
        var b = Detail(request, 1, 44, runway, 11, index, count);
        U(b, 40, primary); U(b, 48, secondary); D(b, 56, a.Lat); D(b, 64, a.Lon);
        F(b, 72, 178); F(b, 76, length); F(b, 80, width);
        return b;
    }

    private static byte[] Frequency(uint request, uint index, uint count, uint type, uint hz, string? name = null)
    {
        var b = Detail(request, 3, name == null ? 8 : 72, 81 + index, 11, index, count);
        U(b, 40, type); U(b, 44, hz);
        if (name != null) Text(b, 48, name);
        return b;
    }

    private static byte[] Threshold(uint request, uint runway, float meters)
    {
        var b = Detail(request, 23, 8, 61, runway);
        F(b, 40, meters); U(b, 44, 1);
        return b;
    }

    private static byte[] Approach(uint request, uint runway, uint system)
    {
        var b = Detail(request, 24, 40, 62, runway);
        U(b, 40, system); U(b, 44, 5); U(b, 48, 1); U(b, 56, 1); U(b, 60, 1); U(b, 64, 1);
        F(b, 68, 32); F(b, 72, 12); F(b, 76, 0.1f);
        return b;
    }

    private static byte[] Vasi(uint request, uint runway, uint type)
    {
        var b = Detail(request, 25, 20, 63, runway);
        U(b, 40, type); F(b, 44, 10); F(b, 48, 30); F(b, 52, 4); F(b, 56, 3);
        return b;
    }

    private static void U(byte[] b, int at, uint n) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), n);
    private static void D(byte[] b, int at, double n) => BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(at), n);
    private static void F(byte[] b, int at, float n) => BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(at), n);
    private static void Text(byte[] b, int at, string s) => Encoding.UTF8.GetBytes(s).CopyTo(b, at);
}
