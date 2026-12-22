using MFDConnect.SimConnect.Acquisition;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry.Raw;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Map;
using Xunit;

namespace MFDConnect.SimConnect.Tests;

public class CivilHsiTests
{
    [Fact]
    public void Hsi_channels_appear_once_in_the_existing_acquisition()
    {
        var fields=BlockPlan.Initial(SimVarCatalog.Default).SelectMany(b=>b.Fields).ToArray();
        Assert.Equal("GPS DRIVES NAV1",Assert.Single(fields,f=>f.Id==SimVarIds.GpsDrivesNav1).Name);
        Assert.Equal("GPS CDI NEEDLE",Assert.Single(fields,f=>f.Id==SimVarIds.GpsCdiNeedle).Name);
    }

    [Theory]
    [InlineData("GPS","GPS",310.0,-.5)]
    [InlineData("NAV1","NAV1",43.0,1.0)]
    [InlineData("NONE","SRC —",null,null)]
    [InlineData("EXPIRED","SRC —",null,null)]
    [InlineData("NO PLAN","GPS",310.0,null)]
    [InlineData("NO SIGNAL","NAV1",43.0,null)]
    [InlineData("STALE","SRC —",null,null)]
    public void Live_source_selects_course_and_needle_without_an_ap_mode(string scenario,string source,
        double? course,double? deviation)
    {
        var at=DateTimeOffset.UtcNow;
        var bag=new SimConnectCatalogValueBag();
        void Set(string id,object val,bool timedOut=false)=>bag.Set(new(id,id,null,val,at,timedOut,null));
        if(scenario!="NONE") Set(SimVarIds.GpsDrivesNav1,scenario is "NAV1" or "NO SIGNAL"?0:1,scenario=="EXPIRED");
        Set(SimVarIds.GpsCdiNeedle,-63.5);
        Set(SimVarIds.GpsWpDesiredTrack,310);
        Set(SimVarIds.NavCdi,127);
        Set(SimVarIds.NavObs,43);
        Set(SimVarIds.NavToFrom,scenario=="NO SIGNAL"?0:1);
        var systems=SimConnectSystemsProjector.FromBag(bag,at);
        var sample=new SimConnectAircraftSample(at,"Test","CIV",45.105,7.327,5400,-2,0,270,270,123,130,128,360,
            5400,3000,5,1013,false,0,0,0,0,0,Systems:systems,NextWaypointIdent:scenario=="NO PLAN"?null:"TOR");
        var frame=SimConnectRawFrameBuilder.ToFrame(1,sample,"Test");
        var snapshot=TelemetryDtoMapper.Map(frame,1,at,20,scenario=="STALE"?at.AddMinutes(2):at,TimeSpan.FromSeconds(2));
        var state=AircraftStateProjector.Project(snapshot,SimulatorConnectionState.Connected,at);
        var result=HsiGuidance.Read(state.Navigation,state.Systems?.Radios);
        Assert.Equal(source,result.Source);
        Assert.Equal(course,result.Course);
        Assert.Equal(deviation,result.Deviation);
    }
}
