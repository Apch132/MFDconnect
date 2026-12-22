using MFDConnect.Core.Map;
using MFDConnect.Core.Radar;
using Xunit;

namespace MFDConnect.Core.Tests;

public class CivilPfdTests
{
    private static readonly TerrainView View=new(1,"CIV",45.105,7.327,90,10);

    [Fact]
    public void Route_crossing_aperture_survives_two_offscreen_endpoints()
    {
        var segment=HsiGuidance.Clip(-280,0,270,0);
        Assert.True(segment.HasValue);
        Assert.Equal(-130,segment.Value.X,6);
        Assert.Equal(130,segment.Value.U,6);
        Assert.Null(HsiGuidance.Clip(-200,140,270,140));
        Assert.Null(HsiGuidance.Clip(22,0,22,0));
    }

    [Fact]
    public void North_wrap_and_anti_meridian_do_not_reverse_heading()
    {
        Assert.Equal("360°",HsiGuidance.Degrees(0,true));
        Assert.Equal("000°",HsiGuidance.Degrees(359.9));
        Assert.Equal("—",HsiGuidance.Degrees(double.NaN));
        var p=HsiGuidance.Project(View with { Lat=0,Lon=179.99 },5,0,-179.99);
        Assert.Equal(0,p.X,5);
        Assert.Equal(-31.68,p.Y,5);
    }

    [Theory]
    [InlineData(1.25)]
    [InlineData(2.5)]
    [InlineData(5.0)]
    [InlineData(10.0)]
    public async Task Map_without_waypoints_stays_centered_rotates_and_clips(double range)
    {
        var tile=new HsiVectorTile();
        for(int i=0;i<tile.Ink.Length;i++) tile.Ink[i]=unchecked((int)0xff000000)+(i%256)*65536+(i/256)*256;
        var map=await HsiBasemap.Build(View,range,(_,_,_)=>Task.FromResult<HsiVectorTile?>(tile));
        Assert.NotNull(map);
        Assert.False(map.Partial);
        Assert.False(map.Covers(View with {Generation=2},range,.2));
        Assert.False(map.Covers(View,range*2,.2));
        Assert.False(map.Covers(View with {Lat=47},range,.2));
        var a=new int[768*768];
        var b=new int[a.Length];
        map.Draw(a,View);
        map.Draw(b,View with {Heading=270});
        int center=570*768+384;
        Assert.NotEqual(0,a[center]);
        Assert.Equal(0,a[center+133]);
        Assert.NotEqual(0,a[center-132]);
        Assert.Equal(a[center],b[center]);
        Assert.Equal(a[center+49],b[center-49]);
        Assert.Equal(a[center-75*768],b[center+75*768]);
        var forward=HsiGuidance.Project(View,range,View.Lat,View.Lon+range/(60*Math.Cos(View.Lat*Math.PI/180)));
        Assert.Equal(-132,forward.Y,5);
        map.Draw(b,View with {Lat=View.Lat+range*.1/60});
        Assert.NotEqual(a[center],b[center]);
    }

    [Fact]
    public async Task Missing_center_is_unavailable_and_bad_vector_data_is_rejected()
    {
        Assert.Null(await HsiBasemap.Build(View,5,(_,_,_)=>Task.FromResult<HsiVectorTile?>(null)));
        Assert.Throws<InvalidDataException>(()=>HsiVectorTile.Decode([26,55,1]));
        Assert.Throws<InvalidDataException>(()=>HsiVectorTile.Decode([128]));
    }

    [Fact]
    public void Hsi_only_and_terr_keep_their_aperture_and_thresholds()
    {
        var scene=new PfdScene();
        scene.Render(0,0,View,1100,null,null);
        int outside=570*768+520,center=570*768+384;
        int original=scene.Pixels[outside];
        scene.Rose(View,1100,null,null,5,0);
        Assert.Equal(original,scene.Pixels[outside]);
        var grid=new short[193*193];
        foreach(var (feet,color) in new[]{ (99,0xac2816),(100,0xa56c17),(1099,0xa56c17),(1100,0x125536) })
        {
            scene.Rose(View,feet,View,grid,5,2);
            Assert.Equal(color,scene.Pixels[center]&0xffffff);
            Assert.Equal(original,scene.Pixels[outside]);
        }
    }

    [Fact]
    public void Hsi_only_preserves_85_percent_of_the_background()
    {
        var scene=new PfdScene();
        int background=unchecked((int)0xffb0c0d0);
        Array.Fill(scene.Pixels,background);
        scene.Rose(View,1100,null,null,5,0);
        int center=570*768+384;
        Assert.Equal(PfdScene.Mix(background,unchecked((int)0xff041528),38),scene.Pixels[center]);
        Assert.Equal(background,scene.Pixels[center+133]);
        Array.Fill(scene.Pixels,background);
        scene.Rose(View,1100,null,null,5,1);
        Assert.Equal(PfdScene.Mix(background,unchecked((int)0xff041528),244),scene.Pixels[center]);
        Array.Fill(scene.Pixels,background);
        scene.Rose(View,1100,null,null,5,2);
        Assert.Equal(PfdScene.Mix(background,unchecked((int)0xff041528),244),scene.Pixels[center]);
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(30,-30)]
    [InlineData(-30,30)]
    [InlineData(70,-60)]
    [InlineData(-70,60)]
    public void Bank_pointer_tracks_the_horizon_on_the_fixed_arc(double bank,double expectedAngle)
    {
        var marker=PfdRollIndex.Triangle(bank);
        double x=marker.Tip.X-384,y=marker.Tip.Y-288;
        Assert.Equal(183,Math.Sqrt(x*x+y*y),8);
        Assert.Equal(expectedAngle,Math.Atan2(x,-y)*180/Math.PI,8);
        Assert.Equal(164*164+81,Math.Pow(marker.Left.X-384,2)+Math.Pow(marker.Left.Y-288,2),6);
        Assert.Equal(164*164+81,Math.Pow(marker.Right.X-384,2)+Math.Pow(marker.Right.Y-288,2),6);
    }

    [Fact]
    public async Task Terrain_mesh_has_depth_and_no_holes_during_roll()
    {
        var cache=new TerrainCache((key,token)=>
        {
            var samples=new float[65536];
            for(int i=0;i<samples.Length;i++)
                samples[i]=450+220*MathF.Sin(i%256*MathF.PI/64)+160*MathF.Cos(i/256*MathF.PI/64);
            return Task.FromResult(samples);
        });
        var field=await PfdTerrain.Load(View,false,cache,default);
        Assert.NotNull(field);
        var scene=new PfdScene();
        foreach(int bank in new[]{0,38,-53,90,179})
        {
            scene.Render(2,bank,View,3200,field,null);
            Assert.True(Array.TrueForAll(scene.Pixels,pixel=>(pixel>>>24)==255));
            Assert.True(scene.Pixels.Distinct().Take(600).Count()>=600);
        }
    }

    [Theory]
    [InlineData(-12,1)]
    [InlineData(0,1)]
    [InlineData(12,1)]
    [InlineData(-12,-1)]
    [InlineData(0,-1)]
    [InlineData(12,-1)]
    public async Task Svs_horizon_follows_civil_attitude_through_inverted_flight_and_full_roll(double pitch,int direction)
    {
        var cache=new TerrainCache((_,_)=>Task.FromResult(new float[256*256]));
        var field=await PfdTerrain.Load(View,false,cache,default);
        Assert.NotNull(field);
        var scene=new PfdScene();
        double[] roll=[0,30,60,90,120,150,179.8,-179.9,179.7,-179.8,179.9,-179.7,-150,-120,-90,-60,-30,0];
        foreach(double sample in roll)
        {
            double bank=direction*sample;
            scene.Render(pitch,bank,View,10,field,null,10);
            // Same pivot and handedness as the CIV ladder, independent of the terrain rasterizer.
            var (sin,cos)=Math.SinCos(-bank*TerrainView.Rad);
            double horizon=PfdScene.Focal*Math.Tan(pitch*TerrainView.Rad);
            foreach(int along in new[]{-140,0,140})
            foreach(int side in new[]{-1,1})
            {
                double y=horizon+10*side;
                int xPixel=(int)Math.Round(384+along*cos-y*sin);
                int yPixel=(int)Math.Round(288+along*sin+y*cos);
                int blue=scene.Pixels[yPixel*768+xPixel]&255;
                if(side<0) Assert.InRange(blue,200,246);
                else Assert.InRange(blue,0,150);
            }
        }
    }
}
