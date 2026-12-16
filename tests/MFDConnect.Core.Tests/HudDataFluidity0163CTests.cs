using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

/// <summary>016.3C — interpolator carries time / position cells and holds them briefly.</summary>
public sealed class HudDataFluidity0163CTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_3()
    {
        Assert.Equal("1.0.0", MFDConnect.Shared.ProductInfo.Version);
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
}
