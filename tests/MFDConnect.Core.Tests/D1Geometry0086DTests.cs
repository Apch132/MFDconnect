using MFDConnect.Core.Configuration;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Core.Tests;

/// <summary>008.6D — physical D1 window placement, DPI conversion, calibration persistence.</summary>
public sealed class D1Geometry0086DTests
{
    [Fact]
    public void Placement_D1Bounds_ProducesFullMonitorWindow()
    {
        var bounds = new DisplayRectangle(0, 0, 768, 1024);
        var placement = WindowPlacementProposal.ForDisplay(bounds, allowManualMove: false);

        Assert.Equal(0, placement.WindowX);
        Assert.Equal(0, placement.WindowY);
        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);
        Assert.Equal(0, placement.ViewportX);
        Assert.Equal(256, placement.ViewportY);
        Assert.Equal(768, placement.ViewportWidth);
        Assert.Equal(768, placement.ViewportHeight);
        Assert.False(placement.GeometryMismatch);
    }

    [Fact]
    public void Placement_NegativeOrigin_IsPreserved_NoCentering()
    {
        var bounds = new DisplayRectangle(-1920, 100, 768, 1024);
        var placement = WindowPlacementProposal.ForDisplay(bounds, allowManualMove: true);

        Assert.Equal(-1920, placement.WindowX);
        Assert.Equal(100, placement.WindowY);
        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);

        // Would-be desktop center on a larger virtual desktop — must not be used.
        var centeredX = -1920 + ((1920 - 768) / 2);
        Assert.NotEqual(centeredX, placement.WindowX);
    }

    [Fact]
    public void Placement_DoesNotReuseDevelopmentPreferredSize()
    {
        // Development launcher is 1280×840 — must never leak into MFD placement.
        var bounds = new DisplayRectangle(10, 20, 768, 1024);
        var placement = WindowPlacementProposal.ForDisplay(bounds, allowManualMove: false);

        Assert.NotEqual(1280, placement.WindowWidth);
        Assert.NotEqual(840, placement.WindowHeight);
        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);
    }

    [Theory]
    [InlineData(1.0, 768, 768.0)]
    [InlineData(1.25, 768, 614.4)]
    [InlineData(1.5, 768, 512.0)]
    public void DipConverter_ConvertsPhysicalOnce(double scale, int physical, double expectedDip)
    {
        var dip = D1DipConverter.PhysicalToDip(physical, scale);
        Assert.Equal(expectedDip, dip, 3);
        Assert.Equal(physical, D1DipConverter.DipToPhysical(dip, scale));
    }

    [Fact]
    public void DipConverter_RejectsNonPositiveScale()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => D1DipConverter.PhysicalToDip(10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => D1DipConverter.DipToPhysical(10, -1));
    }

    [Fact]
    public void NominalViewport_MatchesDoctrine()
    {
        var placement = WindowPlacementProposal.ForDisplay(
            new DisplayRectangle(0, 0, 768, 1024),
            allowManualMove: false);

        Assert.Equal(D1Geometry.VisibleOffsetY, placement.ViewportY);
        Assert.Equal(D1Geometry.VisibleWidth, placement.ViewportWidth);
        Assert.Equal(D1Geometry.VisibleHeight, placement.ViewportHeight);
        Assert.Equal(0, placement.ViewportX);
    }

    [Fact]
    public void CustomCalibration_IsAppliedToViewport()
    {
        var custom = new D1CalibrationConfiguration(4, 250, 760, 770, 6, CalibrationState.Custom);
        var placement = WindowPlacementProposal.ForDisplay(
            new DisplayRectangle(0, 0, 768, 1024),
            allowManualMove: false,
            custom);

        Assert.Equal(4, placement.ViewportX);
        Assert.Equal(250, placement.ViewportY);
        Assert.Equal(760, placement.ViewportWidth);
        Assert.Equal(770, placement.ViewportHeight);
        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);
    }

    [Fact]
    public void WithCalibration_DoesNotChangeWindowBounds()
    {
        var basePlacement = WindowPlacementProposal.ForDisplay(
            new DisplayRectangle(-100, 50, 768, 1024),
            allowManualMove: false);
        var updated = basePlacement.WithCalibration(
            new D1CalibrationConfiguration(2, 240, 750, 780, 8, CalibrationState.Custom));

        Assert.Equal(basePlacement.WindowX, updated.WindowX);
        Assert.Equal(basePlacement.WindowY, updated.WindowY);
        Assert.Equal(basePlacement.WindowWidth, updated.WindowWidth);
        Assert.Equal(basePlacement.WindowHeight, updated.WindowHeight);
        Assert.Equal(2, updated.ViewportX);
        Assert.Equal(240, updated.ViewportY);
        Assert.Equal(750, updated.ViewportWidth);
        Assert.Equal(780, updated.ViewportHeight);
    }

    [Fact]
    public void Calibration_PersistsAndReloads_PerInstance()
    {
        var service = new InMemoryLauncherConfigurationService();
        var a = service.Current.Instances.Single().Id;
        var b = service.AddInstance("MFD 2");

        var customA = new D1CalibrationConfiguration(1, 250, 760, 760, 8, CalibrationState.Custom);
        var customB = new D1CalibrationConfiguration(5, 260, 750, 750, 4, CalibrationState.Custom);
        Assert.True(service.SetCalibration(a, customA));
        Assert.True(service.SetCalibration(b, customB));
        service.Save();

        Assert.Equal(1, service.Current.Instances.Single(i => i.Id == a).Calibration.OffsetX);
        Assert.Equal(5, service.Current.Instances.Single(i => i.Id == b).Calibration.OffsetX);
        Assert.Equal(CalibrationState.Custom, service.Current.Instances.Single(i => i.Id == a).Calibration.State);

        Assert.True(service.SetCalibration(a, D1CalibrationConfiguration.Nominal));
        Assert.Equal(CalibrationState.Nominal, service.Current.Instances.Single(i => i.Id == a).Calibration.State);
        Assert.Equal(D1Geometry.VisibleOffsetY, service.Current.Instances.Single(i => i.Id == a).Calibration.OffsetY);
        Assert.Equal(5, service.Current.Instances.Single(i => i.Id == b).Calibration.OffsetX);
    }

    [Fact]
    public void Placement_CoversEntireBounds_NoDesktopGapInProposal()
    {
        var bounds = new DisplayRectangle(0, 0, 768, 1024);
        var placement = WindowPlacementProposal.ForDisplay(bounds, allowManualMove: false);

        Assert.Equal(bounds.X, placement.WindowX);
        Assert.Equal(bounds.Y, placement.WindowY);
        Assert.Equal(bounds.Width, placement.WindowWidth);
        Assert.Equal(bounds.Height, placement.WindowHeight);
    }
}
