using MFDConnect.SimConnect.Acquisition;
using System.Buffers.Binary;

namespace MFDConnect.SimConnect.Tests;

public sealed class TrafficScanTests
{
    private sealed class Clock : TimeProvider { public override long TimestampFrequency => 1000; }
    private sealed class Api : ISimConnectTransport
    {
        public uint Send;
        public List<uint> Calls = [];
        public uint Nearby(uint request,uint definition,uint radius,uint type)
        {
            Assert.True((type==0 && radius==0) || (type==2 && radius==20000));
            Calls.Add(request);
            return ++Send;
        }
        public void Open(string name) { }
        public void Dispose() { }
        public uint Event(uint id,string name) => ++Send;
        public void CheckConnection() { }
        public uint Add(uint definition,string variable,string unit,bool text) => ++Send;
        public uint Clear(uint definition) => throw new NotSupportedException();
        public uint Request(uint request,uint definition,WirePeriod period) => throw new NotSupportedException();
        public int Next(byte[] buffer) => 0;
    }
    private readonly Api _api = new();
    private readonly TrafficScan _scan;
    private readonly List<TrafficResult> _results = [];
    private bool _on=true;
    private static Reception At(long ms,int generation=7) => new(generation,ms,DateTimeOffset.UnixEpoch.AddMilliseconds(ms));
    public TrafficScanTests()
    {
        _scan = new(new Clock(),()=>_on,_results.Add);
        _scan.Reset(7);
        _scan.Tick(_api,At(0));
    }
    private byte[] Packet(int slot,uint id,uint index=1,uint total=1,double lat=43,bool self=false)
    {
        byte[] b=new byte[slot<2?72:48];
        uint[] h=[(uint)b.Length,0,9,_api.Calls[slot],id,TrafficScan.Definition+(uint)Math.Max(slot,1),
            0,index,total,slot<2?4u:1u];
        Buffer.BlockCopy(h,0,b,0,40);
        BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(40),slot>=2?123:self?1:0);
        if (slot<2) BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(48),lat);
        return b;
    }
    private void User()=>_scan.Receive(Packet(0,77,self:true),At(1));

    [Fact]
    public void Reordered_packets_and_optional_failure_preserve_the_other_aircraft()
    {
        User();
        _scan.Receive(Packet(2,10),At(2));
        _scan.Receive(Packet(1,10,2,2),At(3));
        _scan.Receive(Packet(1,77,1,2,self:true),At(4));
        Assert.True(_scan.Fault(_api.Send));
        _scan.Tick(_api,At(600));
        var c=Assert.Single(_results.Single().Contacts!);
        Assert.Equal(123,c.HeadingTrueDegrees);
        Assert.Equal(0,c.AltitudeFeet);
        Assert.Null(c.Callsign);
        Assert.Null(c.GroundSpeedKnots);
        Assert.Equal("UNKNOWN",c.Tag);
        Assert.Equal(At(3).Utc,c.ObservedAtUtc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Incomplete_invalid_or_conflicting_is_not_empty(int fault)
    {
        if (fault!=0) User();
        var p=Packet(1,fault==1?77u:2u,total:fault==2?2u:fault==3?257u:1u,lat:fault==4?91:0);
        _scan.Receive(fault==5?p[..60]:p,At(3));
        if(fault==6) _scan.Receive(p,At(4));
        _scan.Tick(_api,At(600));
        Assert.Null(Assert.Single(_results).Contacts);
    }

    [Fact]
    public void Empty_requires_complete_ownship_only_reply()
    {
        User();
        _scan.Receive(Packet(1,77,self:true),At(3));
        _scan.Tick(_api,At(600));
        Assert.Empty(_results.Single().Contacts!);
    }

    [Fact]
    public void Removal_expiry_reuse_and_generation_clear_old_metadata()
    {
        User();
        var old=Packet(2,42);
        _scan.Receive(old,At(2));
        _scan.Receive(Packet(1,42),At(3));
        _scan.Tick(_api,At(600));
        uint[] h=[28,0,5,0,TrafficScan.Removed,42,2];
        var b=new byte[28];
        Buffer.BlockCopy(h,0,b,0,28);
        _scan.Receive(b,At(700));
        Assert.Empty(_results.Last().Contacts!);
        _api.Calls.Clear();
        _scan.Tick(_api,At(1000));
        User();
        _scan.Receive(old,At(1010));
        _scan.Receive(Packet(1,42),At(1020));
        _scan.Tick(_api,At(1600));
        Assert.Null(Assert.Single(_results.Last().Contacts!).HeadingTrueDegrees);
        _scan.Reset(8);
        _api.Calls.Clear();
        _scan.Tick(_api,At(2000,8));
        _scan.Receive(Packet(1,42),At(2020,7));
        _scan.Tick(_api,At(2600,8));
        Assert.Null(_results.Last().Contacts);
        _on=false;
        _scan.Tick(_api,At(2700,8));
        _scan.Tick(_api,At(5000,8));
        Assert.Equal(6,_api.Calls.Count);
        Assert.Equal("RESET",_results.Last().Status);
    }

    [Fact]
    public void Diagnostic_counts_raw_and_late_without_disclosing_positions()
    {
        _api.Calls.Clear();
        var probe = new TrafficScan(new Clock(),()=>true,_results.Add,diagnostics:true);
        probe.Reset(7);
        probe.Tick(_api,At(0));
        probe.Receive(Packet(0,77,self:true),At(1));
        var old = Packet(1,111111111,lat:43.123456);
        probe.Receive(old,At(510));
        probe.Tick(_api,At(600));
        var report = _results.Single().Detail;
        Assert.Contains("slots=1/1,1/1",report);
        Assert.Contains("lastMs=510",report);
        Assert.DoesNotContain("43.123456",report);
        Assert.DoesNotContain("111111111",report);
        probe.Receive(old,At(650));
        probe.Tick(_api,At(1000));
        probe.Tick(_api,At(1600));
        Assert.Contains("lateTotal=1",_results.Last().Detail);
        Assert.Null(_results.Last().Contacts);
    }

    [Fact]
    public void Optional_missing_does_not_invent_heading_or_identity()
    {
        User();
        _scan.Receive(Packet(1,2),At(100));
        _scan.Tick(_api,At(600));
        var contact = Assert.Single(_results.Single().Contacts!);
        Assert.Null(contact.HeadingTrueDegrees);
        Assert.Null(contact.Callsign);
        Assert.Null(contact.AircraftModel);
    }

    [Fact]
    public void One_invalid_position_does_not_remove_other_valid_targets()
    {
        User();
        _scan.Receive(Packet(1,2,1,2),At(5));
        _scan.Receive(Packet(1,3,2,2,lat:double.NaN),At(20));
        _scan.Tick(_api,At(600));
        Assert.Equal("DEGRADED",_results.Single().Status);
        Assert.Equal("7/2",Assert.Single(_results.Single().Contacts!).ContactId);
    }

    [Fact]
    public void Missing_positions_keep_original_age_then_expire_and_never_report_zero()
    {
        User();
        _scan.Receive(Packet(1,2),At(10));
        _scan.Tick(_api,At(600));
        foreach (int t in new[]{1000,6000,15000})
        {
            _api.Calls.Clear();
            _scan.Tick(_api,At(t));
            _scan.Receive(Packet(0,77,self:true),At(t+1));
            _scan.Tick(_api,At(t+600));
            if(t<15000)
            {
                Assert.Equal("DEGRADED",_results.Last().Status);
                Assert.Equal(At(10).Utc,Assert.Single(_results.Last().Contacts!).ObservedAtUtc);
            }
        }
        Assert.Null(_results.Last().Contacts);
    }

    [Fact]
    public void Demand_epoch_invalidates_even_if_off_on_occurs_between_ticks()
    {
        _api.Calls.Clear();
        int epoch=1;
        var scan=new TrafficScan(new Clock(),()=>true,_results.Add,demandEpoch:()=>epoch);
        scan.Reset(7);
        scan.Tick(_api,At(0));
        scan.Receive(Packet(0,77,self:true),At(1));
        scan.Receive(Packet(1,2),At(3));
        epoch++;
        scan.Tick(_api,At(600));
        Assert.Equal("RESET",_results.Last().Status);
        Assert.Null(_results.Last().Contacts);
    }

    [Fact]
    public void Utf8_title_reaches_existing_resolver_without_affecting_position()
    {
        User();
        _scan.Receive(Packet(1,2),At(2));
        var title=Packet(4,2);
        Array.Resize(ref title,296);
        BinaryPrimitives.WriteUInt32LittleEndian(title,296);
        var label="Rafale école "+new string('x',130);
        System.Text.Encoding.UTF8.GetBytes(label).CopyTo(title,40);
        _scan.Receive(title,At(3));
        _scan.Tick(_api,At(600));
        Assert.Equal(label,Assert.Single(_results.Single().Contacts!).AircraftModel);
    }

    [Theory]
    [InlineData(5000)]
    [InlineData(20000)]
    [InlineData(50000)]
    [InlineData(100000)]
    public void Great_circle_units_and_antimeridian(double metres)
    {
        double arc=metres/6371000*180/Math.PI;
        Assert.Equal(metres,TrafficScan.Distance(0,0,arc,0),5);
        Assert.Equal(metres,TrafficScan.Distance(0,180-arc/2,0,-180+arc/2),5);
        Assert.Equal(0,TrafficScan.Distance(90,180,90,-180),5);
        Assert.Equal(6371000*Math.PI,TrafficScan.Distance(-90,0,90,0),4);
    }

    private readonly List<TrafficSurvey> _samples=[];
    private TrafficScan Probe(bool candidate=false)
    {
        _api.Calls.Clear();
        var probe=new TrafficScan(new Clock(),()=>true,_results.Add,survey:_samples.Add,aiState:candidate);
        probe.Reset(7);
        probe.Tick(_api,At(0));
        probe.Receive(Packet(0,77,self:true),At(1));
        return probe;
    }

    [Theory]
    [InlineData(20999.99,true)]
    [InlineData(21000.01,false)]
    public void Range_filter_keeps_raw_distance_and_inventory(double meters,bool accepted)
    {
        var probe=Probe();
        probe.Receive(Packet(1,2,lat:43+meters/6371000*180/Math.PI),At(16));
        probe.Tick(_api,At(599));
        Assert.Empty(_samples);
        probe.Tick(_api,At(600));
        var s=Assert.Single(_samples);
        Assert.True(s.InventoryComplete);
        Assert.Equal(accepted ? "OK" : "OUTSIDE_ONLY",s.Status);
        Assert.Equal(accepted,Assert.Single(s.Objects).Published);
        Assert.Equal(meters,s.Objects[0].DistanceM!.Value,4);
        Assert.Equal(584,s.Objects[0].AgeMs!.Value);
        Assert.Equal(16,s.LastMs);
        if (!accepted) Assert.Null(s.Published);
    }

    [Fact]
    public void Mixed_complete_inventory_is_usable_even_when_runtime_degraded()
    {
        var probe=Probe(true);
        Assert.Equal(7,_api.Calls.Count);
        Assert.True(probe.Fault(_api.Send,11));
        probe.Receive(Packet(1,77,1,3,self:true),At(4));
        probe.Receive(Packet(1,12,2,3,lat:43.012345),At(8));
        probe.Receive(Packet(1,15,3,3,lat:47),At(10));
        probe.Tick(_api,At(600));
        var s=Assert.Single(_samples);
        Assert.Equal("FILTERED",s.Status);
        Assert.Equal("DEGRADED",s.RuntimeStatus);
        Assert.Equal(2,s.ExternalUnique);
        Assert.Equal(1,s.Published);
        Assert.Equal("error",s.Objects[0].AiState);
        Assert.Equal("UNKNOWN",Assert.Single(_results.Single().Contacts!).Tag);
        Assert.Equal(3,s.SlotSkewMs!.Value);
        var report=new TrafficSurveyReport();
        report.Record(s);
        Assert.Equal(0,report.ExitCode(false,0));
        Assert.Equal(1,report.ExitCode(true,0));
        Assert.Equal(1,report.ExitCode(false,1));
        var safe=TrafficSurveyReport.Json(s,false);
        Assert.DoesNotContain("LatitudeDeg",safe);
        Assert.DoesNotContain(s.Objects[0].Alias,safe);
        Assert.Contains("43.012345",TrafficSurveyReport.Json(s,true));
    }

    [Fact]
    public void Removed_event_between_cycles_is_counted_once_and_alias_survives_reuse()
    {
        var probe=Probe();
        probe.Receive(Packet(1,12,lat:43.01),At(10));
        probe.Tick(_api,At(600));
        uint[] h=[28,0,5,0,TrafficScan.Removed,12,2];
        var b=new byte[28];
        Buffer.BlockCopy(h,0,b,0,28);
        probe.Receive(b,At(705));
        Assert.Single(_samples);
        for (int t=1000;t<=2000;t+=1000)
        {
            _api.Calls.Clear();
            probe.Tick(_api,At(t));
            probe.Receive(Packet(0,77,self:true),At(t+1));
            probe.Receive(Packet(1,12,lat:43.02),At(t+10));
            probe.Tick(_api,At(t+600));
        }
        var e=Assert.Single(_samples.SelectMany(s=>s.Events));
        Assert.True(e.Related);
        Assert.False(e.Added);
        Assert.Equal(_samples[0].Objects[0].Alias,e.Alias);
        Assert.Equal("unknown",_samples[1].Objects[0].Motion);
        Assert.Equal("stationary",_samples[2].Objects[0].Motion);
    }

    [Fact]
    public void Complete_empty_is_distinct_from_invalid_and_transport_gap()
    {
        var probe=Probe();
        probe.Receive(Packet(1,77,self:true),At(2));
        probe.Tick(_api,At(600));
        var s=_samples.Single();
        Assert.Equal("EMPTY",s.Status);
        Assert.Empty(s.Objects);
        var report=new TrafficSurveyReport();
        report.Record(s);
        Assert.Equal(0,report.ExitCode(false,0));
        foreach (var t in new[]{1000,2000,3000})
        {
            _api.Calls.Clear();
            probe.Tick(_api,At(t));
            probe.Receive(Packet(0,77,self:true),At(t+1));
            if (t==1000) probe.Receive(Packet(1,12,lat:91),At(t+2));
            if (t==2000) probe.Receive(Packet(1,12,total:257),At(t+2));
            probe.Tick(_api,At(t+600));
        }
        Assert.Equal("REJECTED",_samples[1].Status);
        Assert.Null(Assert.Single(_samples[1].Objects).DistanceM);
        Assert.True(_samples[2].Saturated);
        Assert.Equal("INVALID",_samples[2].Status);
        Assert.Equal("INCOMPLETE",_samples[3].Status);
        Assert.All(_samples.Skip(1),item=>{Assert.Null(item.Published);Assert.False(item.RangeEligible);});
    }

    [Fact]
    public void Stats_ignore_missing_values_and_use_nearest_rank_p95()
    {
        var s=DistanceStats.From([0,1000,5000,10000,20000,50000,100000,100001,null,double.NaN]);
        Assert.Equal(8,s.N);
        Assert.Equal(15000,s.MedianM);
        Assert.Equal(100001,s.P95M);
        Assert.Equal(new[]{1,1,1,1,1,2,1},s.Bins);
        Assert.Null(DistanceStats.From([]).MaxM);
    }

    [Fact]
    public void State_candidate_is_not_a_classifier_and_absent_position_is_not_freshened()
    {
        var probe=Probe(true);
        probe.Receive(Packet(1,2,lat:43.01),At(10));
        var state=Packet(6,2);
        Array.Resize(ref state,296);
        BinaryPrimitives.WriteUInt32LittleEndian(state,296);
        System.Text.Encoding.ASCII.GetBytes("Taxi\0").CopyTo(state,40);
        probe.Receive(state,At(11));
        probe.Tick(_api,At(600));
        Assert.Equal("taxi",_samples.Single().Objects.Single().AiState);
        Assert.Equal("UNKNOWN",_results.Single().Contacts!.Single().Tag);
        _api.Calls.Clear();
        probe.Tick(_api,At(1000));
        probe.Receive(Packet(0,77,self:true),At(1001));
        probe.Tick(_api,At(1600));
        var held=_samples.Last();
        Assert.False(held.InventoryComplete);
        Assert.False(held.RangeEligible);
        Assert.True(held.Objects.Single().Retained);
        Assert.Equal(1590,held.Objects.Single().AgeMs!.Value);
    }

    [Fact]
    public void Same_position_is_retained_and_suspect_then_jump_is_reported()
    {
        var probe=Probe();
        probe.Receive(Packet(1,12),At(10));
        probe.Tick(_api,At(600));
        var s=_samples.Single();
        Assert.True(s.Objects.Single().SameLatLon);
        Assert.Equal(1,s.Published);
        Assert.False(s.RangeEligible);
        _api.Calls.Clear();
        probe.Tick(_api,At(1000));
        probe.Receive(Packet(0,77,self:true),At(1001));
        probe.Receive(Packet(1,12,lat:43.1),At(1004));
        probe.Tick(_api,At(1600));
        Assert.Equal("jump",_samples.Last().Objects.Single().Motion);
        Assert.False(_samples.Last().RangeEligible);
    }

    [Fact]
    public void Limit_is_not_range_evidence_and_events_are_bounded()
    {
        var probe=Probe();
        for(uint i=1;i<=256;i++)
            probe.Receive(Packet(1,1000+i,i,256,43.01),At(20));
        for(uint i=0;i<257;i++)
        {
            uint[] h=[28,0,5,0,TrafficScan.Added,1001+i,2];
            var b=new byte[28];
            Buffer.BlockCopy(h,0,b,0,28);
            probe.Receive(b,At(30));
        }
        probe.Tick(_api,At(600));
        var s=Assert.Single(_samples);
        Assert.True(s.Saturated);
        Assert.True(s.InventoryComplete);
        Assert.False(s.RangeEligible);
        Assert.Equal(256,s.Events.Length);
        Assert.Equal(1,s.DroppedEvents);
        Assert.All(s.Events,e=>Assert.True(e.Added && e.Related));
    }

    [Fact]
    public void Remote_zero_is_not_range_evidence_but_local_zero_can_be_real()
    {
        var probe=Probe();
        probe.Receive(Packet(1,2,1,3,43.01),At(2));
        probe.Receive(Packet(1,3,2,3,0),At(3));
        probe.Receive(Packet(1,4,3,3,44),At(4));
        probe.Tick(_api,At(600));
        var sample=_samples.Single();
        Assert.True(sample.InventoryComplete);
        Assert.False(sample.RangeEligible);
        Assert.Equal(1,sample.Published);
        using var doc=System.Text.Json.JsonDocument.Parse(TrafficSurveyReport.Json(sample,false));
        var json=doc.RootElement;
        Assert.Equal(1,json.GetProperty("RemoteZeroPairs").GetInt32());
        Assert.Equal(1,json.GetProperty("Optional").GetProperty("PublishedMissingTitle").GetInt32());
        Assert.InRange(json.GetProperty("Received").GetProperty("MaxM").GetDouble(),111000,112000);
        Assert.InRange(json.GetProperty("UsableDistances").GetProperty("MaxM").GetDouble(),1100,1120);
        Assert.Equal(1,json.GetProperty("RejectedDistances").GetProperty("N").GetInt32());
        Assert.DoesNotContain("LatitudeDeg",json.GetRawText());
        _api.Calls.Clear();
        probe.Tick(_api,At(1000));
        probe.Receive(Packet(0,77,lat:0.01,self:true),At(1001));
        probe.Receive(Packet(1,3,lat:0),At(1002));
        probe.Tick(_api,At(1600));
        using var near=System.Text.Json.JsonDocument.Parse(TrafficSurveyReport.Json(_samples.Last(),false));
        Assert.Equal(1,near.RootElement.GetProperty("UsableDistances").GetProperty("N").GetInt32());
        Assert.Equal(0,near.RootElement.GetProperty("RemoteZeroPairs").GetInt32());
        Assert.False(_samples.Last().RangeEligible);
    }
}
