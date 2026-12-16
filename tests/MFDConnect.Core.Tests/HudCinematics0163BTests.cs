using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

/// <summary>016.3B — attitude projection direction and interpolation cadence (cinematics).</summary>
public sealed class HudCinematics0163BTests
{
    private const double Px = 7.5;

    [Theory]
    [InlineData(-3, 2.5, 22.5, 18.75)]
    [InlineData(-12, 2.5, 90, 18.75)]
    [InlineData(12, 2.5, -90, 18.75)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, -2, 0, -15)]
    public void HorizonFollowsPitch_MarkerFollowsIncidenceRelativeToNose(
        double rawPitch,double aoa,double expectedHorizon,double expectedFpm)
    {
        Assert.Equal(expectedHorizon,HudAttitudeConventions.HorizonOffsetY(rawPitch,Px),3);
        Assert.Equal(expectedFpm,HudAttitudeConventions.FlightPathOffsetY(aoa,Px),3);
    }

    [Fact]
    public void RightRoll_TiltsHorizonLeft()
    {
        // Raw bank < 0 = right wing down → counter-clockwise (negative) WinUI rotation.
        Assert.True(HudAttitudeConventions.AttitudeRotateDegrees(-20) < 0);
        Assert.True(HudAttitudeConventions.AttitudeRotateDegrees(20) > 0);
    }

    [Fact]
    public void PitchLadder_IsSolidaryWithHorizon()
    {
        // A climb rung (+10) sits above the horizon; a dive rung (−10) below.
        Assert.True(HudAttitudeConventions.PitchLadderMarkOffsetY(10, Px) < 0);
        Assert.True(HudAttitudeConventions.PitchLadderMarkOffsetY(-10, Px) > 0);
    }

    [Fact]
    public void Interpolator_MovesGraduallyTowardTarget_NotInstant()
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(WithPitch(0));
        interp.Tick(1.0);

        interp.SetTarget(WithPitch(20));
        interp.Tick(0.016); // one ~60 FPS frame

        var displayed = interp.Displayed.PitchDegrees;
        Assert.True(displayed > 0 && displayed < 20, $"Interpolation should be partial after one frame, got {displayed}.");
    }

    [Fact]
    public void Interpolator_Converges_OverManyFrames()
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(WithPitch(0));
        interp.Tick(1.0);

        interp.SetTarget(WithPitch(20));
        for (var i = 0; i < 120; i++)
        {
            interp.Tick(0.016);
        }

        Assert.Equal(20, interp.Displayed.PitchDegrees, 1);
    }

    private static HudSymbologyModel WithPitch(double pitch) =>
        HudSymbologyModel.Empty with { HasAttitude = true, PitchDegrees = pitch, BankDegrees = 0 };
}
