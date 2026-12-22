using MFDConnect.Core.Radar;
using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

public sealed class HudFlirTests
{
    private static readonly TerrainView View = new(7, "MIL", 45, 7, 0, 10);

    [Fact]
    public async Task PolarityOnlyInvertsRgbAndReusesCivilElevationCache()
    {
        int calls = 0;
        var cache = new TerrainCache((tile, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(new float[256*256]);
        });
        var civil = await PfdTerrain.Load(View, false, cache, default);
        int loaded = calls;
        var field = await PfdTerrain.Load(View, false, cache, default, thermal:true);
        Assert.NotNull(civil);
        Assert.NotNull(field);
        Assert.Equal(loaded, calls);
        var scene = new PfdScene();
        scene.RenderFlir(0,0,View,1400,field,null,null,false,768,768,default);
        var white = scene.Pixels.ToArray();
        Assert.InRange(white[384]&255, 0, 34);
        Assert.InRange(white[700*768+384]&255, 160, 235);
        scene.RenderFlir(0,0,View,1400,field,null,null,true,768,768,default);
        for (int i=0; i<white.Length; i++)
        {
            int gray = white[i]&255;
            if (white[i] != (unchecked((int)0xff000000) | gray*0x010101) ||
                (white[i]^scene.Pixels[i]) != 0x00ffffff) Assert.Fail($"Polarity at pixel {i}");
        }
        Assert.Throws<OperationCanceledException>(() =>
            scene.RenderFlir(0,0,View,1400,field,null,null,true,768,768,new CancellationToken(true)));
    }

    [Theory]
    [InlineData(-12, 0)]
    [InlineData(12, 0)]
    [InlineData(0, 25)]
    [InlineData(0, -25)]
    public async Task LevelPlainFollowsMilitaryLadder(double pitch, double bank)
    {
        var cache = new TerrainCache((_,_) => Task.FromResult(new float[256*256]));
        var field = await PfdTerrain.Load(View, false, cache, default, thermal:true);
        Assert.NotNull(field);
        var scene = new PfdScene();
        scene.RenderFlir(pitch,bank,View,10,field,null,10,false,768,768,default);
        foreach (var x in new[] { 214, 384, 554 })
        {
            var edge = Enumerable.Range(0,768).First(y => (scene.Pixels[y*768+x]&255)>100);
            double raw = HudAttitudeConventions.HorizonOffsetY(pitch, HudSymbologyMetrics.PitchPixelsPerDegree);
            double a = HudAttitudeConventions.AttitudeRotateDegrees(bank)*Math.PI/180;
            double expected = 384 + raw/Math.Cos(a) + (x-384)*Math.Tan(a);
            Assert.InRange(edge-expected,-2,4);
        }
    }

    [Theory]
    [InlineData(-12, 1)]
    [InlineData(0, 1)]
    [InlineData(12, 1)]
    [InlineData(-12, -1)]
    [InlineData(0, -1)]
    [InlineData(12, -1)]
    public async Task AlignedThermalFrameFollowsHudThroughInvertedFlightAndFullRoll(double pitch, int direction)
    {
        var cache = new TerrainCache((_,_) => Task.FromResult(new float[256*256]));
        var field = await PfdTerrain.Load(View, false, cache, default, thermal:true);
        Assert.NotNull(field);
        var scene = new PfdScene();
        double[] roll = [0, 30, 60, 90, 120, 150, 179.8, 180.1, 179.7, 180.2, 179.9, 180.3,
            210, 240, 270, 300, 330, 360];
        const double px = HudSymbologyMetrics.PitchPixelsPerDegree;
        const double framePitchOffset = 1;
        for (int i = 1; i < roll.Length; i++)
        {
            double frameBank = Math.IEEERemainder(direction * roll[i - 1], 360);
            double liveBank = Math.IEEERemainder(direction * roll[i], 360);
            double correction = HudAttitudeConventions.ShortestBankDeltaDegrees(frameBank, liveBank);
            Assert.Equal(direction * (roll[i] - roll[i - 1]), correction, 10);

            var (sin, cos) = Math.SinCos(HudAttitudeConventions.AttitudeRotateDegrees(liveBank) * Math.PI / 180);
            var (undoSin, undoCos) = Math.SinCos(-correction * Math.PI / 180);
            double horizon = HudAttitudeConventions.HorizonOffsetY(pitch, px);
            foreach (bool blackHot in new[] { false, true })
            {
                scene.RenderFlir(pitch + framePitchOffset, frameBank, View, 10, field, null, 10, blackHot, 768, 768, default);
                foreach (int along in new[] { -170, 0, 170 })
                foreach (int side in new[] { -1, 1 })
                {
                    // Sample on each side of the live HUD horizon, undoing the FLIR bitmap's
                    // inter-frame translation and rotation to get the corresponding CPU pixel.
                    double y = horizon + 6 * side;
                    double u = along * cos - y * sin + framePitchOffset * px * sin;
                    double v = along * sin + y * cos - framePitchOffset * px * cos;
                    int xFrame = (int)Math.Round(384 + u * undoCos - v * undoSin);
                    int yFrame = (int)Math.Round(384 + u * undoSin + v * undoCos);
                    int gray = scene.Pixels[yFrame * 768 + xFrame] & 255;
                    if (blackHot) gray = 255 - gray;
                    if (side < 0) Assert.InRange(gray, 0, 40);
                    else Assert.InRange(gray, 100, 235);
                }
            }
        }
    }

    [Fact]
    public async Task MissingCentreDoesNotProduceAField()
    {
        var cache = new TerrainCache((_,_) => Task.FromException<float[]>(new IOException()));
        Assert.Null(await PfdTerrain.Load(View, false, cache, default, thermal:true));
    }
}
