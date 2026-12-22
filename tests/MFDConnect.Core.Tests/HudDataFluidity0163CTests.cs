using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

/// <summary>016.3C — interpolator carries time / position cells and holds them briefly.</summary>
public sealed class HudDataFluidity0163CTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_3()
    {
        Assert.Equal("2.0.0", MFDConnect.Shared.ProductInfo.Version);
    }

    [Fact]
    public void Interpolator_CarriesTimeAndPosition()
    {
        var zulu = new DateTimeOffset(2026, 7, 24, 21, 45, 38, TimeSpan.Zero);
        var local = new DateTimeOffset(2026, 7, 24, 23, 45, 38, TimeSpan.FromHours(2));
        var model = HudSymbologyModel.Empty with
        {
            HasZuluTime = true,
            ZuluTime = zulu,
            HasLocalTime = true,
            LocalTime = local,
            HasPosition = true,
            LatitudeDegrees = 43.5,
            LongitudeDegrees = 5.2,
        };

        var interp = new HudDisplayInterpolator();
        interp.SetTarget(model);
        interp.Tick(1.0);

        var d = interp.Displayed;
        Assert.True(d.HasZuluTime);
        Assert.Equal(zulu, d.ZuluTime);
        Assert.True(d.HasLocalTime);
        Assert.Equal(local, d.LocalTime);
        Assert.True(d.HasPosition);
        Assert.Equal(43.5, d.LatitudeDegrees, 2);
        Assert.Equal(5.2, d.LongitudeDegrees, 2);
    }

    [Fact]
    public void Interpolator_DoesNotInventTimeOrPosition()
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(HudSymbologyModel.Empty);
        interp.Tick(0.016);

        Assert.False(interp.Displayed.HasZuluTime);
        Assert.False(interp.Displayed.HasLocalTime);
        Assert.False(interp.Displayed.HasPosition);
    }

    [Fact]
    public void Interpolator_StickyHoldsPosition_ThenDrops()
    {
        var model = HudSymbologyModel.Empty with
        {
            HasPosition = true,
            LatitudeDegrees = 10,
            LongitudeDegrees = 20,
        };

        var interp = new HudDisplayInterpolator();
        interp.SetTarget(model);
        interp.Tick(1.0);
        Assert.True(interp.Displayed.HasPosition);

        interp.SetTarget(HudSymbologyModel.Empty);
        interp.Tick(0.05);
        Assert.True(interp.Displayed.HasPosition, "Position must be held briefly after a data gap.");

        for (var i = 0; i < 20; i++)
        {
            interp.Tick(0.05);
        }

        Assert.False(interp.Displayed.HasPosition);
    }

    [Theory]
    [InlineData(179, -179, 180)]
    [InlineData(-179, 179, -180)]
    [InlineData(180, -180, 180)]
    [InlineData(-180, 180, -180)]
    [InlineData(179.9, -179.9, 180)]
    [InlineData(-2, 4, 1)]
    [InlineData(10, 30, 20)]
    [InlineData(-30, -10, -20)]
    public void Interpolator_BankTakesTheShortestPath(double start, double end, double midpoint)
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(Attitude(start, -10));
        interp.Tick(10);
        interp.SetTarget(Attitude(end, 10));
        interp.Tick(Math.Log(2) / HudDisplayInterpolator.DefaultSmoothHz);

        Assert.True(interp.Displayed.HasAttitude);
        Assert.InRange(interp.Displayed.BankDegrees, -180, 180);
        Assert.Equal(0, Math.IEEERemainder(interp.Displayed.BankDegrees - midpoint, 360), 10);
        Assert.Equal(0, interp.Displayed.PitchDegrees, 10);
        interp.Tick(10);
        Assert.Equal(0, Math.IEEERemainder(interp.Displayed.BankDegrees - end, 360), 10);
    }

    [Theory]
    [InlineData(180, -180, false)]
    [InlineData(-180, 180, false)]
    [InlineData(179.99, -179.99, false)]
    [InlineData(-179.99, 179.99, false)]
    [InlineData(179.9, -179.9, true)]
    public void Interpolator_OnlyReportsVisibleCircularBankChanges(double start, double end, bool changed)
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(Attitude(start));
        interp.Tick(10);
        interp.SetTarget(Attitude(end));
        Assert.Equal(changed, interp.Tick(10));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void Interpolator_HoldsInvertedAttitudeDuringRepeatedWrapAt60Hz(int framesPerSample)
    {
        const double dt = 1d / 60;
        double[] samples = [179.8, -179.9, 179.7, -179.8, 179.9, -179.7];
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(Attitude(samples[0]));
        interp.Tick(1); // The aircraft is already inverted when the noisy samples start.
        var previous = interp.Displayed.BankDegrees;
        for (int frame = 0; frame < 360; frame++)
        {
            double target = samples[(frame / framesPerSample) % samples.Length];
            interp.SetTarget(Attitude(target));
            interp.Tick(dt);
            var bank = interp.Displayed.BankDegrees;
            Assert.True(interp.Displayed.HasAttitude);
            Assert.InRange(Math.Abs(Math.IEEERemainder(bank - 180, 360)), 0, .31);
            Assert.InRange(Math.Abs(Math.IEEERemainder(bank - previous, 360)), 0, .1);
            // Each tick reduces the remaining circular error; a new target can arrive before settling.
            var before = Math.Abs(Math.IEEERemainder(target - previous, 360));
            var after = Math.Abs(Math.IEEERemainder(target - bank, 360));
            Assert.Equal(before * Math.Exp(-HudDisplayInterpolator.DefaultSmoothHz * dt), after, 10);
            previous = bank;
        }

        for (int frame = 0; frame < 60; frame++)
            interp.Tick(dt);
        Assert.InRange(Math.Abs(Math.IEEERemainder(interp.Displayed.BankDegrees - samples[^1], 360)), 0, .0001);
    }

    private static HudSymbologyModel Attitude(double bank, double pitch = 0) =>
        HudSymbologyModel.Empty with { HasAttitude = true, BankDegrees = bank, PitchDegrees = pitch };
}
