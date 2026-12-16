using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

/// <summary>016.3A — attitude sign conventions, interpolation, sticky hold.</summary>
public sealed class HudCorrection0163ATests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_2()
    {
        Assert.Equal("1.0.0", MFDConnect.Shared.ProductInfo.Version);
    }

    [Fact]
    public void Attitude_NoseUp_MovesHorizonDown()
    {
        // MSFS raw pitch < 0 = nose up → horizon descends (+Y).
        var y = HudAttitudeConventions.HorizonOffsetY(-10, 7.5);
        Assert.True(y > 0, "Nose up (raw pitch < 0) must descend the horizon (+Y).");
        Assert.Equal(75, y, 3);
    }

    [Fact]
    public void Attitude_NoseDown_MovesHorizonUp()
    {
        // MSFS raw pitch > 0 = nose down → horizon rises (−Y).
        var y = HudAttitudeConventions.HorizonOffsetY(10, 7.5);
        Assert.True(y < 0);
    }

    [Fact]
    public void Attitude_RightBank_RotatesCounterClockwise()
    {
        // MSFS raw bank < 0 = right wing down → horizon tilts left (− angle).
        var angle = HudAttitudeConventions.AttitudeRotateDegrees(-30);
        Assert.Equal(-30, angle, 3);
    }

    [Fact]
    public void Attitude_LeftBank_RotatesClockwise()
    {
        // MSFS raw bank > 0 = left wing down → horizon tilts right (+ angle).
        var angle = HudAttitudeConventions.AttitudeRotateDegrees(30);
        Assert.Equal(30, angle, 3);
    }

    [Fact]
    public void PitchLadder_PositiveMarks_SitAboveHorizon()
    {
        var offset = HudAttitudeConventions.PitchLadderMarkOffsetY(10, 7.5);
        Assert.True(offset < 0, "Positive ladder marks must be above horizon (−Y).");
    }

    [Fact]
    public void Interpolator_DoesNotInventAbsentValues()
    {
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(HudSymbologyModel.Empty);
        interp.Tick(0.016);
        Assert.False(interp.Displayed.HasIas);
        Assert.False(interp.Displayed.HasAttitude);
    }

    [Fact]
    public void Interpolator_StickyHold_KeepsLastValidBriefly()
    {
        var nowModel = new HudSymbologyModel(
            HasAttitude: true, PitchDegrees: 5, BankDegrees: 0,
            HasHeading: false, HeadingMagneticDegrees: 0,
            HasIas: true, IndicatedAirspeedKnots: 120,
            HasMach: false, Mach: 0,
            HasGroundSpeed: false, GroundSpeedKnots: 0,
            HasAltitude: false, IndicatedAltitudeFeet: 0,
            HasAgl: false, RadioAltitudeFeet: 0,
            HasVerticalSpeed: false, VerticalSpeedFeetPerMinute: 0,
            HasAoa: false, AngleOfAttackDegrees: 0,
            HasGLoad: false, GLoad: 0,
            HasFlightPathMarker: false, FlightPathPitchDegrees: 0,
            HasAutopilot: false, AutopilotEngaged: false,
            HasAutothrottle: false, AutothrottleArmed: false,
            HasWind: false, WindVelocityKnots: 0, WindDirectionDegreesTrue: 0,
            HasQnh: false, QnhMillibars: 0,
            HasOat: false, OatCelsius: 0);

        var interp = new HudDisplayInterpolator();
        interp.SetTarget(nowModel);
        for (var i = 0; i < 5; i++)
        {
            interp.Tick(0.05);
        }

        Assert.True(interp.Displayed.HasIas);

        interp.SetTarget(HudSymbologyModel.Empty);
        interp.Tick(0.05);
        Assert.True(interp.Displayed.HasIas, "Sticky hold must keep IAS briefly after drop.");

        for (var i = 0; i < 20; i++)
        {
            interp.Tick(0.05);
        }

        Assert.False(interp.Displayed.HasIas);
    }

    [Fact]
    public void Interpolator_HeadingWrapsAcross360()
    {
        var a = EmptyWithHeading(350);
        var b = EmptyWithHeading(10);
        var interp = new HudDisplayInterpolator();
        interp.SetTarget(a);
        interp.Tick(1);
        interp.SetTarget(b);
        interp.Tick(0.5);
        var h = interp.Displayed.HeadingMagneticDegrees;
        Assert.True(h > 350 || h < 20, $"Heading should wrap short way, got {h}");
    }

    private static HudSymbologyModel EmptyWithHeading(double hdg) =>
        new(
            HasAttitude: false, PitchDegrees: 0, BankDegrees: 0,
            HasHeading: true, HeadingMagneticDegrees: hdg,
            HasIas: false, IndicatedAirspeedKnots: 0,
            HasMach: false, Mach: 0,
            HasGroundSpeed: false, GroundSpeedKnots: 0,
            HasAltitude: false, IndicatedAltitudeFeet: 0,
            HasAgl: false, RadioAltitudeFeet: 0,
            HasVerticalSpeed: false, VerticalSpeedFeetPerMinute: 0,
            HasAoa: false, AngleOfAttackDegrees: 0,
            HasGLoad: false, GLoad: 0,
            HasFlightPathMarker: false, FlightPathPitchDegrees: 0,
            HasAutopilot: false, AutopilotEngaged: false,
            HasAutothrottle: false, AutothrottleArmed: false,
            HasWind: false, WindVelocityKnots: 0, WindDirectionDegreesTrue: 0,
            HasQnh: false, QnhMillibars: 0,
            HasOat: false, OatCelsius: 0);
}
