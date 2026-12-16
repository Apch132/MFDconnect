using MFDConnect.Core.Map;
using NavaidProbe;
using System.Buffers.Binary;

namespace MFDConnect.SimConnect.Tests;

public class NavaidProbeTests
{
    // Deliberately synthetic codes. Only abi.cpp may provide the Windows schema.
    private readonly Scan scan=new(Abi.Parse("101 102 103 104 8 9 80 44 37"));
    private static void Put(byte[] b,int at,uint n)=>BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at),n);
    private static byte[] Packet(uint kind,uint id,int size)
    {
        var b=new byte[size];
        Put(b,0,(uint)size); Put(b,8,kind); Put(b,12,id);
        return b;
    }
    private static byte[] List(uint id,bool v,string region="AA",uint part=0,uint count=1)
    {
        var b=Packet(v?101u:102u,id,region==""?28:v?108:72);
        Put(b,16,region==""?0u:1u); Put(b,20,part); Put(b,24,count);
        if (region!="")
        {
            "ABC"u8.CopyTo(b.AsSpan(28));
            System.Text.Encoding.ASCII.GetBytes(region).CopyTo(b,37);
            if (v) Put(b,72,1);
        }
        return b;
    }
    private void Detail(uint id,bool v,uint value,int epoch=1,long now=10)
    {
        var b=Packet(103,id,v?65:57);
        Put(b,24,v?8u:9u); Put(b,53,value);
        if (v) { Put(b,57,2); Put(b,61,1); }
        scan.Receive(b,epoch,now);
        scan.Receive(Packet(104,id,16),epoch,now);
    }

    [Fact]
    public void ReorderedSegmentsDeduplicateAndKeepRegionAndKind()
    {
        var (v,n)=scan.Start(1,0);
        scan.Receive(List(v,true,"BB",2,3),1,0);
        scan.Receive(List(v,true,"AA",1,3),1,0);
        Assert.Empty(scan.Cache);
        scan.Receive(List(v,true,"AA",0,3),1,0);
        scan.Receive(List(n,false),1,0);
        Assert.Equal(3,scan.Cache.Count);
        Assert.Equal(1,scan.Duplicates);
        for (int i=0;i<3;i++)
        {
            var w=scan.Tick(i*250)!.Value;
            Assert.Null(scan.Tick(i*250+1));
            bool vor=w.Key.Kind=='V';
            Detail(w.Id,vor,vor?113500000u:350500u,1,i*250+5);
        }
        Assert.Equal("CANDIDATES",scan.Status);
        var source=new MapNavigationSource();
        int a=0,b=0;
        source.Changed+=(_,_)=>a++;
        source.Changed+=(_,_)=>b++;
        source.SetNavigation(scan.Cache.Values.Select(x=>x.Preview(true)).ToArray());
        Assert.Equal((1,1),(a,b));
        Assert.Equal(3,source.Navigation.Features.Length);
        Assert.Contains(source.Navigation.Features,x=>x.Properties["name"]=="ABC NDB\n350.5 kHz");
        Assert.Contains(source.Navigation.Features,x=>x.Properties["name"]=="ABC VOR\n113.50 MHz");
        Assert.All(scan.Cache.Values,x=>Assert.DoesNotContain("Hz",x.Preview(false).Properties!["name"]));
    }

    [Theory]
    [InlineData(0,200)]
    [InlineData(16,257)]
    [InlineData(20,1)]
    [InlineData(24,17)]
    [InlineData(24,0)]
    [InlineData(8,102)]
    public void InvalidSegmentIsNotEmpty(int offset,uint number)
    {
        var (v,n)=scan.Start(1,0);
        var b=List(v,true); Put(b,offset,number);
        scan.Receive(b,1,1);
        scan.Receive(List(n,false,""),1,1);
        Assert.Equal("PARTIAL",scan.Status);
        Assert.Empty(scan.Cache);
    }

    [Theory]
    [InlineData(true,80)]
    [InlineData(false,44)]
    public void NativeListExtraSlotIsNotAStation(bool vor,int stride)
    {
        var ids=scan.Start(1,0);
        uint id=vor?ids.Vor:ids.Ndb;
        var packet=List(id,vor);
        int compact=packet.Length;
        Array.Resize(ref packet,compact+stride);
        Put(packet,0,(uint)packet.Length);
        // Additional slot is ignored, even when it contains a second plausible record.
        packet.AsSpan(28,stride).CopyTo(packet.AsSpan(compact));
        scan.Receive(packet,1,1);
        Assert.Single(scan.Cache);
        Assert.Equal(0,scan.Invalid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(160)]
    public void UnexpectedTrailingBytesAreRejected(int extra)
    {
        var ids=scan.Start(1,0);
        var packet=List(ids.Vor,true);
        Array.Resize(ref packet,packet.Length+extra);
        Put(packet,0,(uint)packet.Length);
        scan.Receive(packet,1,1);
        Assert.Empty(scan.Cache);
        Assert.Equal(1,scan.Invalid);
    }

    [Fact]
    public void TimeoutRetryAndGenerationNeverResurrectOldStations()
    {
        var (v,n)=scan.Start(1,0);
        scan.Receive(List(v,true),1,0);
        scan.Receive(List(n,false,""),1,0);
        var first=scan.Tick(0)!.Value;
        var retry=scan.Tick(3000)!.Value;
        Detail(first.Id,true,113500000,1,3010);
        Assert.Null(scan.Tick(6000));
        Assert.Equal(2,scan.Timeouts);
        Assert.Equal("PARTIAL",scan.Status);
        var ids=scan.Start(2,6100);
        Detail(retry.Id,true,113500000,1,6200);
        scan.Receive(List(v,true),2,6200);
        Assert.Empty(scan.Cache);
        scan.Receive(List(ids.Vor,true,""),2,6200);
        scan.Receive(List(ids.Ndb,false,""),2,6200);
        Assert.Equal("EMPTY",scan.Status);
        scan.Start(3,7000);
        scan.Tick(12000);
        Assert.Equal("UNAVAILABLE",scan.Status);
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(113500000,114000000)]
    [InlineData(0,11350)]
    public void ZeroConflictAndUnscaledValuesStayUnknown(uint raw,uint detail)
    {
        var ids=scan.Start(1,0);
        var b=List(ids.Vor,true); Put(b,68,raw);
        scan.Receive(b,1,0);
        Detail(scan.Tick(0)!.Value.Id,true,detail);
        Assert.Equal("ABC VOR",Assert.Single(scan.Cache.Values).Preview(true).Properties!["name"]);
    }

    [Theory]
    [InlineData(1,0,0,"VOR")]
    [InlineData(1,1,0,"VOR/DME")]
    [InlineData(1,1,1,"VORTAC")]
    [InlineData(0,1,1,"TACAN")]
    [InlineData(0,1,0,"EXCLUDED")]
    [InlineData(0,0,0,"EXCLUDED")]
    public void ExtendedClassificationUsesExplicitNativeFlags(int nav,int dme,int tacan,string expected)
    {
        var extendedScan=new Scan(Abi.Parse("101 102 103 104 8 9 80 44 37"),true);
        var ids=extendedScan.Start(1,0);
        var list=List(ids.Vor,true);
        Put(list,72,(uint)(nav|(dme<<3)));
        BinaryPrimitives.WriteDoubleLittleEndian(list.AsSpan(40),43);
        BinaryPrimitives.WriteDoubleLittleEndian(list.AsSpan(48),7);
        Put(list,68,113500000);
        extendedScan.Receive(list,1,0);
        extendedScan.Receive(List(ids.Ndb,false,""),1,0);
        var work=extendedScan.Tick(0)!.Value;
        var b=Packet(103,work.Id,89);
        Put(b,24,8);
        BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(37),43);
        BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(45),7);
        Put(b,53,113500000); Put(b,57,nav==1?2u:0u);
        Put(b,61,(uint)nav); Put(b,65,(uint)dme); Put(b,69,(uint)tacan);
        BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(73),43);
        BinaryPrimitives.WriteDoubleLittleEndian(b.AsSpan(81),7);
        extendedScan.Receive(b,1,10);
        extendedScan.Receive(Packet(104,work.Id,16),1,10);
        Assert.Equal(0,extendedScan.Invalid);
        if (expected=="EXCLUDED")
        {
            Assert.Empty(extendedScan.Cache);
            Assert.Equal(1,extendedScan.Excluded);
        }
        else
        {
            var station=Assert.Single(extendedScan.Cache.Values);
            Assert.Equal(expected,station.Classification);
            Assert.Equal(tacan==1,station.HasTacan);
            if (expected=="TACAN") Assert.Null(station.Matching);
            else Assert.Equal("113.50 MHz",station.Matching);
        }
    }

    [Theory]
    [InlineData(108000000,"17X")]
    [InlineData(109000000,"27X")]
    [InlineData(112250000,"59Y")]
    [InlineData(112300000,"70X")]
    [InlineData(115150000,"98Y")]
    [InlineData(117950000,"126Y")]
    [InlineData(108010000,null)]
    [InlineData(0,null)]
    public void StandardPairingIsBounded(uint hz,string? expected)
        => Assert.Equal(expected,Station.PairedChannel(hz));

    [Fact]
    public void RuntimeTacanIsExplicitCandidateAndUsesTacanPosition()
    {
        var row=new Station(new Key('V',"ABC","AA"),43,7,109000000,109000000,"TACAN",43.1,7.1);
        var f=row.ToRuntimeFeature(DateTimeOffset.UtcNow)!;
        Assert.Equal(MFDConnect.Shared.Models.Map.MapNavigationAidKind.Tacan,f.AidKind);
        Assert.Equal(7.1,f.Coordinates[0][0]);
        Assert.Contains("27X?",f.Properties!["name"]);
        Assert.Null((row with {DetailRaw=null}).ToRuntimeFeature(DateTimeOffset.UtcNow));
        Assert.Null((row with {TacanLat=null}).ToRuntimeFeature(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RegionalRefreshReusesOnlyUnchangedValidatedDetail()
    {
        var ids=scan.Start(1,0);
        var packet=List(ids.Vor,true); Put(packet,68,113500000);
        scan.Receive(packet,1,0); scan.Receive(List(ids.Ndb,false,""),1,0);
        Detail(scan.Tick(0)!.Value.Id,true,113500000);
        var previous=new Dictionary<Key,Station>(scan.Cache);
        var old=Assert.Single(previous.Values);
        previous[old.Key]=old with {Classification="VOR"};
        ids=scan.Start(1,20000,previous);
        packet=List(ids.Vor,true); Put(packet,68,113500000);
        scan.Receive(packet,1,20000); scan.Receive(List(ids.Ndb,false,""),1,20000);
        Assert.True(scan.Done);
        Assert.Null(scan.Tick(20000));
        Assert.Equal("113.50 MHz",Assert.Single(scan.Cache.Values).Matching);
        ids=scan.Start(1,40000,previous);
        packet=List(ids.Vor,true); Put(packet,68,114000000);
        scan.Receive(packet,1,40000); scan.Receive(List(ids.Ndb,false,""),1,40000);
        Assert.NotNull(scan.Tick(40000));
    }

    [Fact]
    public void SharedDemandConfirmedEmptyAndOldEpoch()
    {
        var source=new MapNavigationSource();
        using var a=source.RequestNavigation();
        using var b=source.RequestNavigation();
        int epoch=source.DemandEpoch;
        source.PostNavigation([],false,epoch);
        Assert.True(SpinWait.SpinUntil(()=>source.Navigation.IsAvailable,2000));
        Assert.Empty(source.Navigation.Features);
        Assert.Equal("NAVAID 0",source.Navigation.StatusLabel);
        a.Dispose();
        Assert.True(source.IsRequested);
        Assert.Equal(epoch,source.DemandEpoch);
        b.Dispose();
        Assert.False(source.IsRequested);
        Assert.NotEqual(epoch,source.DemandEpoch);
        using var c=source.RequestNavigation();
        source.PostNavigation([],false,epoch);
        Assert.True(SpinWait.SpinUntil(()=>!source.Navigation.IsAvailable,2000));
        source.PostNavigation([],false,source.DemandEpoch);
        Assert.True(SpinWait.SpinUntil(()=>source.Navigation.IsAvailable,2000));
        source.RefreshFreshness(DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.False(source.Navigation.IsAvailable);
    }

    [Fact]
    public void FourOutstandingStopAndRejectLocalizer()
    {
        var ids=scan.Start(1,0);
        var loc=List(ids.Vor,true); Put(loc,72,3);
        scan.Receive(loc,1,0);
        for (uint i=0;i<6;i++) scan.Receive(List(ids.Ndb,false,"A"+i,i,6),1,0);
        for (int i=0;i<4;i++) Assert.NotNull(scan.Tick(i*250));
        Assert.Null(scan.Tick(1000));
        Assert.Equal(4,scan.InFlight);
        Assert.Equal(1,scan.Excluded);
        scan.Stop();
        Assert.Null(scan.Tick(2000));
        Assert.Empty(scan.Cache);
        Assert.Equal("UNAVAILABLE",scan.Status);
    }
}
