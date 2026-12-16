using MFDConnect.Core.Radar;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Tests;

public class RadarSweepTests
{
    private static byte[] Frame(byte value) =>
        Enumerable.Repeat(value, Terrain.Width * Terrain.Width * 4).ToArray();

    private readonly MemoryStream _pixels = new(new byte[Terrain.Width*RadarSweep.Rows*4]);
    private byte Sample(int x, int forward) =>
        _pixels.ToArray()[((160-forward)*Terrain.Width+160+x)*4];

    [Fact]
    public void Fan_masks_sides_and_rear_and_preserves_radial_scale()
    {
        Assert.True(RadarSweep.Contains(0,0));
        Assert.True(RadarSweep.Contains(0,160));
        Assert.False(RadarSweep.Contains(1,160));
        Assert.False(RadarSweep.Contains(0,-1));
        Assert.False(RadarSweep.Contains(87,50));
        Assert.True(RadarSweep.Contains(-86,50));
        foreach (var range in new[] {5,10,20,40,80})
        {
            var (right,forward) = RadarSweep.Project(60,range);
            Assert.Equal(range/2.0, forward, 8);
            Assert.Equal((double)range, double.Hypot(right,forward), 8);
        }
    }

    [Fact]
    public void Rain_then_confirmed_clear_changes_only_crossed_strips()
    {
        var s = new RadarSweep();
        Assert.False(s.HasSource);
        Assert.True(s.Offer(Frame(255),0,10000,0));
        s.Advance(600);
        Assert.True(s.Flush(_pixels));
        Assert.Equal(255,Sample(-80,80));
        Assert.Equal(0,Sample(80,80));
        Assert.Equal(0,Sample(-90,30));
        s.Advance(1800);
        Assert.Equal(60,s.Angle);
        Assert.True(s.Offer(Frame(0),1800,8000,1800));
        s.Advance(2400);
        s.Flush(_pixels);
        Assert.True(s.HasSource);
        Assert.Equal(255,Sample(-80,80));
        Assert.Equal(0,Sample(80,80));
        s.Advance(3600);
        s.Flush(_pixels);
        Assert.Equal(0,Sample(-80,80));
        Assert.Equal(-60,s.Angle);
    }

    [Fact]
    public void Skipped_turns_and_late_arrival_do_not_backfill_the_past()
    {
        var s = new RadarSweep();
        s.Advance(1200);
        Assert.True(s.Offer(Frame(12),1500,10000,1500));
        s.Advance(2100);
        s.Flush(_pixels);
        Assert.Equal(12,Sample(80,80));
        Assert.Equal(0,Sample(0,80));
        s.Advance(8100);
        s.Flush(_pixels);
        Assert.Equal(12,Sample(-80,80));
        Assert.Equal(0,s.Angle);
        Assert.False(s.Flush(_pixels));
    }

    [Fact]
    public void Source_expiration_is_per_strip_and_replays_cannot_extend_it()
    {
        var s = new RadarSweep();
        var frame = Frame(17);
        Assert.False(s.Offer(new byte[8],0,50,0));
        Assert.False(s.Offer(frame,2,100,1));
        Assert.True(s.Offer(frame,10,2000,10));
        s.Advance(1800);
        Assert.True(s.Offer(Frame(33),1800,4000,1800));
        Assert.False(s.Offer(frame,10,5000,1801));
        s.Advance(2400);
        s.Flush(_pixels);
        Assert.Equal(0,Sample(-80,80));
        Assert.Equal(33,Sample(80,80));
        s.Advance(4000);
        s.Flush(_pixels);
        Assert.False(s.HasSource);
        Assert.Equal(0,Sample(80,80));
    }

    [Fact]
    public void Purge_keeps_phase_and_reset_is_local_to_one_display()
    {
        var a = new RadarSweep();
        var b = new RadarSweep();
        var f = Frame(20);
        Assert.True(a.Offer(f,0,5000,0));
        Assert.True(b.Offer(f,0,5000,0));
        a.Advance(900);
        a.Purge(910);
        Assert.False(a.Offer(f,900,5000,920));
        a.Advance(1800);
        Assert.Equal(60,a.Angle);
        a.Reset(1800);
        a.Flush(_pixels);
        Assert.All(_pixels.ToArray().Distinct(), value => Assert.Equal(0,value));
        b.Advance(1800);
        b.Flush(_pixels);
        Assert.Equal(20,Sample(0,100));
        Assert.Equal(-60,a.Angle);
    }

    [Fact]
    public void Range_and_return_use_the_same_actions_in_both_modes()
    {
        var a = new RadarControls();
        Assert.False(a.Apply(RadarIncrease));
        foreach (string mode in new[] {RadarWeather,RadarTerrain})
        {
            Assert.True(a.Apply(mode));
            Assert.True(a.Actions().Single(x => x.ActionId == RadarIncrease).IsEnabled);
            Assert.True(a.Apply(RadarIncrease));
            Assert.True(a.Apply(RadarDecrease));
            Assert.Equal(20,a.RangeNm);
            Assert.True(a.Apply(RadarBack));
            Assert.Equal(RadarMode.Menu,a.Mode);
        }
    }
}
