using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO.Compression;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Tests;

public sealed class RunwaySceneTests
{
    private const double Lat = 43.6, Lon = 4.5;
    private const double MetresPerDegree = TerrainView.Rad * TerrainView.Earth;

    private static double Latitude(double north) => Lat+north/MetresPerDegree;
    private static double Longitude(double east) => Lon+east/(Math.Cos(Lat*TerrainView.Rad)*MetresPerDegree);

    private static CivilRunway Runway(string first,string second,int surface,double heading=0,
        double east=0,double north=0,double length=2350,double width=46,double slope=.5,double elevation=93) =>
        new(first+"/"+second,heading,length)
        {
            PrimaryIdent=first, SecondaryIdent=second, Surface=surface, WidthMeters=width,
            Latitude=Latitude(north), Longitude=Longitude(east), ElevationMeters=elevation,
            PrimaryThresholdMeters=125, SecondaryThresholdMeters=0, SlopeDegrees=slope
        };

    private static ImmutableArray<CivilAirport> Airport(params CivilRunway[] runways) =>
        [new("TEST","LF",Lat,Lon,93/.3048) { Runways=[..runways] }];

    private static TerrainView View(double east,double north,double heading=0) =>
        new(1,"RUNWAY FIXTURE",Latitude(north),Longitude(east),heading,10);

    private static TerrainCache Dem(Func<double,double,float> height) => new((tile,_) =>
    {
        var (cx,cy)=PfdTerrain.World(Lat,Lon,tile.Z);
        double spacing=Math.Cos(Lat*TerrainView.Rad)*2*Math.PI*TerrainView.Earth/(1<<tile.Z);
        var data=new float[65536];
        for (int y=0;y<256;y++)
        for (int x=0;x<256;x++)
            data[y*256+x]=height((tile.X+(x+.5)/256-cx)*spacing,(cy-tile.Y-(y+.5)/256)*spacing);
        return Task.FromResult(data);
    });

    private static int Different(int[] a,int[] b)
    {
        int count=0;
        for (int i=0;i<a.Length;i++) if (a[i]!=b[i]) count++;
        return count;
    }

    [Fact]
    public async Task ProductionFramesAreLocalAndPolarityIsExact()
    {
        var view=View(0,-2100);
        var dem=Dem((e,n)=>112+3*(float)Math.Sin(e/400)* (float)Math.Cos(n/350));
        var color=(await PfdTerrain.Load(view,false,dem,default))!;
        var thermal=(await PfdTerrain.Load(view,false,dem,default,thermal:true))!;
        var runway=Airport(Runway("36","18",4));
        var scene=new PfdScene();
        scene.Render(-3,6,view,165/.3048,color,null);
        var bare=scene.Pixels.ToArray();
        scene.Render(-3,6,view,165/.3048,color,null,airports:runway);
        int changed=Different(bare,scene.Pixels);
        Assert.InRange(changed,500,70000);
        Assert.True(bare.AsSpan(0,768*160).SequenceEqual(scene.Pixels.AsSpan(0,768*160)));
        var far=Airport(Runway("36","18",4,north:100_000));
        scene.Render(-3,6,view,165/.3048,color,null,airports:far);
        Assert.Equal(0,Different(bare,scene.Pixels));
        scene.RenderFlir(3,-6,view,165/.3048,thermal,null,null,false,768,768,default,runway);
        var white=scene.Pixels.ToArray();
        scene.RenderFlir(3,-6,view,165/.3048,thermal,null,null,false,768,768,default);
        Assert.InRange(Different(white,scene.Pixels),400,90000);
        scene.RenderFlir(3,-6,view,165/.3048,thermal,null,null,true,768,768,default,runway);
        for (int i=0;i<white.Length;i++)
        {
            int gray=white[i]&255;
            if (white[i]!=(unchecked((int)0xff000000)|gray*0x010101) ||
                (white[i]^scene.Pixels[i])!=0x00ffffff) Assert.Fail($"FLIR material/polarity at pixel {i}");
        }
    }

    [Fact]
    public async Task ForegroundTerrainOccludesGradedRunway()
    {
        var view=View(0,-4100);
        var dem=Dem((_,n)=>112+420*(float)Math.Exp(-Math.Pow((n+2850)/230,2)));
        var color=(await PfdTerrain.Load(view,false,dem,default))!;
        var thermal=(await PfdTerrain.Load(view,false,dem,default,thermal:true))!;
        var runway=Airport(Runway("36","18",0,length:1750,slope:0));
        var scene=new PfdScene();
        scene.Render(0,0,view,186/.3048,color,null);
        var bare=scene.Pixels.ToArray();
        scene.Render(0,0,view,186/.3048,color,null,airports:runway);
        Assert.Equal(0,Different(bare,scene.Pixels));
        scene.RenderFlir(0,0,view,186/.3048,thermal,null,null,false,768,768,default);
        var normal=scene.Pixels.ToArray();
        scene.RenderFlir(0,0,view,186/.3048,thermal,null,null,false,768,768,default,runway);
        Assert.Equal(0,Different(normal,scene.Pixels));
        Capture("08-ridge-svs",scene:bare);
        Capture("08-ridge-whot",scene:normal);
    }

    [Fact]
    public async Task LocalGradingPreservesTheSurveyedSlopeAndUnchangedDistantDem()
    {
        var view=View(0,0);
        var field=(await PfdTerrain.Load(view,false,Dem((_,_)=>171),default))!;
        var patches=new PfdRunways();
        patches.Prepare(Airport(Runway("36","18",4,slope:1.2)),field.At(view),view,0,1);
        float Height(float east,float north) => patches.Elevation(east,north,171,patches.Slice(north).Mask);
        Assert.Equal(93,Height(0,0));
        Assert.InRange(Height(0,-500),82.50f,82.55f);
        Assert.InRange(Height(0,500),103.45f,103.50f);
        Assert.Equal(171,Height(400,0));
        Assert.Equal(171,Height(0,2000));
        float previous=Height(0,0);
        for (int east=1;east<=400;east++)
        {
            float next=Height(east,0);
            Assert.InRange(next-previous,0,1);
            previous=next;
        }
    }

    [Fact]
    public async Task RunwayRemainsVisibleAcrossAnAttitudeSweep()
    {
        var view=View(0,-1950);
        var dem=Dem((_,_)=>123);
        var color=(await PfdTerrain.Load(view,false,dem,default))!;
        var thermal=(await PfdTerrain.Load(view,false,dem,default,thermal:true))!;
        var runway=Airport(Runway("36","18",4));
        var scene=new PfdScene();
        int previous=0;
        for (int i=0;i<13;i++)
        {
            double pitch=-5+i*.83, bank=-21+i*3.5;
            var camera=View(i*4-24,-1950+i*14,i*.4-2.4);
            scene.Render(pitch,bank,camera,168/.3048,color,null,airports:runway);
            int visible=scene.Pixels.Count(rgb=>
            {
                int r=rgb>>>16&255,g=rgb>>>8&255,b=rgb&255;
                return r is >40 and <115 && g-r is >2 and <14 && b-g is >2 and <14;
            });
            Assert.InRange(visible,380,5000);
            if (previous>0) Assert.InRange((double)visible/previous,.65,1.55);
            previous=visible;
            scene.RenderFlir(-pitch,-bank,camera,168/.3048,thermal,null,null,false,768,768,default,runway);
            Assert.InRange(scene.Pixels.Count(rgb=>(rgb&255) is >=80 and <135),160,4000);
            if (i%3==0)
                Capture($"10-sweep-whot-{i:00}",scene.Pixels);
        }
    }

    [Fact]
    public async Task CaptureAndMeasureProductionPipeline()
    {
        // All captures are raw PfdScene buffers from SDK-shaped fixtures, no UI/simulator stand-in.
        // The dial and HUD instrument layers are not part of this buffer.
        string? output=Environment.GetEnvironmentVariable("MFD_RUNWAY_CAPTURES");
        if (string.IsNullOrWhiteSpace(output)) return;
        var asphalt=Runway("36L","18R",4);
        var concrete=Runway("36R","18L",0,east:345,north:145,length:1820,slope:-.3);
        var grass=Runway("08","26",1,81,east:-220,north:350,length:970,width:28,slope:0);
        var dirt=Runway("14","32",12,141,east:-480,north:-300,length:410,width:23,slope:0);
        var dem=Dem((e,n)=>130+11*(float)Math.Sin(e/1600)* (float)Math.Sin(n/890)
            +95*(float)Math.Exp(-Math.Pow((e-1600)/420,2)-Math.Pow((n-2000)/2400,2)));
        var loadAt=View(0,-1450);
        var wide=(await PfdTerrain.Load(loadAt,false,dem,default))!;
        var near=(await PfdTerrain.Load(loadAt,true,dem,default))!;
        var thermal=(await PfdTerrain.Load(loadAt,false,dem,default,thermal:true))!;
        var thermalNear=(await PfdTerrain.Load(loadAt,true,dem,default,thermal:true))!;
        var cases=new[]
        {
            ("01-aligned",View(0,-2660),183d,-3d,0d,Airport(asphalt)),
            ("02-offset",View(-440,-1890,18),175,-6,14,Airport(asphalt,concrete)),
            ("03-overflight",View(20,-1100,6),1300,-27d,-18d,Airport(asphalt,concrete,grass,dirt)),
            ("04-final",View(0,-1520),118,-3d,0d,Airport(asphalt,concrete)),
            ("05-ground",View(2,-960),96,0d,0d,Airport(asphalt)),
            ("06-crossing",View(-540,-1480,25),250,-10d,10d,Airport(asphalt,grass,dirt)),
            ("07-positive-pitch",View(0,-1550),145,6d,-20d,Airport(asphalt)),
            ("09-markings",View(-12,-1220,4),149,-17d,-2d,Airport(asphalt,concrete))
        };
        var scene=new PfdScene();
        foreach (var (name,view,alt,pitch,bank,data) in cases)
        {
            var detail=near.Origin.SameArea(view,.3) ? near : null;
            var thermalDetail=detail==null ? null : thermalNear;
            double? agl=name=="05-ground" ? 5 : null;
            scene.Render(pitch,bank,view,alt/.3048,wide,detail,agl,data);
            Capture(name+"-svs",scene.Pixels);
            scene.RenderFlir(-pitch,-bank,view,alt/.3048,thermal,thermalDetail,agl,false,768,768,default,data);
            Capture(name+"-whot",scene.Pixels);
            if (name is "04-final" or "06-crossing" or "09-markings")
            {
                scene.RenderFlir(-pitch,-bank,view,alt/.3048,thermal,thermalDetail,agl,true,768,768,default,data);
                Capture(name+"-bhot",scene.Pixels);
            }
        }
        var moving=Airport(asphalt,concrete,grass,dirt);
        Action<bool,int,bool> frame=(withRunways,i,flir) =>
        {
            var view=View(-80+i*9,-1850+i*19,4+i*.31);
            var data=withRunways ? moving : default;
            if (flir) scene.RenderFlir(3+i*.16,-12+i,view,155/.3048,thermal,thermalNear,null,false,768,768,default,data);
            else scene.Render(-3-i*.16,12-i,view,155/.3048,wide,near,airports:data);
        };
        Directory.CreateDirectory(output);
        using var report=File.CreateText(Path.Combine(output,"production-benchmark.txt"));
        using var process=Process.GetCurrentProcess();
        foreach (bool flir in new[]{ false,true })
        foreach (bool loaded in new[]{ false,true })
        {
            for(int i=0;i<30;i++) frame(loaded,i,flir);
            var samples=new double[120];
            var cpu=process.TotalProcessorTime;
            var memory=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<samples.Length;i++)
            {
                long start=Stopwatch.GetTimestamp();
                frame(loaded,i%30,flir);
                samples[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            long allocated=GC.GetAllocatedBytesForCurrentThread()-memory;
            double cpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds/samples.Length;
            Array.Sort(samples);
            report.WriteLine(FormattableString.Invariant(
                $"{(flir ? "WHOT" : "SVS")} runways={loaded}: p50={samples[60]:F2}ms p95={samples[114]:F2}ms avg={samples.Average():F2}ms CPU={cpuMs:F2}ms/frame, allocation={allocated/samples.Length}B/frame"));
        }
    }

    private static void Capture(string name,int[] scene)
    {
        string? output=Environment.GetEnvironmentVariable("MFD_RUNWAY_CAPTURES");
        if (string.IsNullOrWhiteSpace(output)) return;
        Directory.CreateDirectory(output);
        using var file=File.Create(Path.Combine(output,name+".png"));
        file.Write(new byte[]{137,80,78,71,13,10,26,10});
        Span<byte> header=stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header,768);
        BinaryPrimitives.WriteInt32BigEndian(header[4..],768);
        header[8]=8; header[9]=2;
        Chunk("IHDR"u8,header);
        using var compressed=new MemoryStream();
        using (var z=new ZLibStream(compressed,CompressionLevel.Fastest,true))
        {
            var row=new byte[1+768*3];
            for (int y=0;y<768;y++)
            {
                for (int x=0;x<768;x++)
                {
                    int rgb=scene[y*768+x], at=1+3*x;
                    row[at]=(byte)(rgb>>>16); row[at+1]=(byte)(rgb>>>8); row[at+2]=(byte)rgb;
                }
                z.Write(row);
            }
        }
        Chunk("IDAT"u8,compressed.GetBuffer().AsSpan(0,(int)compressed.Length));
        Chunk("IEND"u8,[]);
        void Chunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            var payload=new byte[4+data.Length];
            type.CopyTo(payload);
            data.CopyTo(payload.AsSpan(4));
            Span<byte> word=stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word,data.Length);
            file.Write(word);
            file.Write(payload);
            BinaryPrimitives.WriteUInt32BigEndian(word,Terrarium.Crc(payload));
            file.Write(word);
        }
    }
}
