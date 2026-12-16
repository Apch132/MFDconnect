using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Core.Tests;

public sealed class DisplayClassificationAndResolverTests
{
    private readonly D1DisplayClassifier _classifier = new();
    private readonly DisplayTargetResolver _resolver = new();

    [Fact]
    public void FakeProvider_EnumeratesPrimaryAndProbableD1()
    {
        var provider = new FakeDisplayProvider();
        var displays = provider.GetDisplays();

        Assert.Equal(2, displays.Count);
        Assert.Equal(1, provider.MfdCandidateCount);
        Assert.Contains(displays, d => d.IsPrimary && d.WindowsDisplayNumber == 1);
        Assert.Contains(displays, d => d.WindowsDisplayNumber == 2 && d.Classification == D1Classification.Probable);
    }

    [Fact]
    public void Classifier_Portrait768x1024_IsProbableNotConfirmed()
    {
        var display = FakeDisplayProvider.Create(
            "d1", "D1", @"\\.\DISPLAY3", 3, -768, 0,
            D1Geometry.PhysicalWidth, D1Geometry.PhysicalHeight,
            isPrimary: false,
            D1Classification.Generic,
            reason: string.Empty,
            isMfdCandidate: false);

        var result = _classifier.Classify(display);

        Assert.Equal(D1Classification.Probable, result.Classification);
        Assert.True(result.IsMfdCandidate);
        Assert.DoesNotContain("absolute", result.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(result.Signals, s => s.Contains("768x1024", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual(D1Classification.Confirmed, result.Classification);
    }

    [Fact]
    public void Classifier_ResolutionAlone_IsNotAbsoluteCertainty()
    {
        var display = FakeDisplayProvider.Create(
            "only-res", "Panel", @"\\.\DISPLAY4", 4, 0, -1024,
            D1Geometry.PhysicalWidth, D1Geometry.PhysicalHeight,
            isPrimary: false,
            D1Classification.Generic,
            reason: string.Empty,
            isMfdCandidate: false);

        var result = _classifier.Classify(display with { Orientation = "Landscape" });

        // Height >= width still yields Portrait label in Create; force landscape-like name only.
        Assert.Equal(D1Classification.Probable, result.Classification);
        Assert.Contains("probable", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classifier_GenericDesktop_IsGeneric()
    {
        var display = FakeDisplayProvider.Create(
            "desk", "Desktop", @"\\.\DISPLAY1", 1, 0, 0, 1920, 1080,
            isPrimary: true,
            D1Classification.Generic,
            reason: string.Empty,
            isMfdCandidate: false);

        var result = _classifier.Classify(display);

        Assert.Equal(D1Classification.Generic, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void Resolver_PersistedIdentity_Wins()
    {
        var displays = FakeDisplayProvider.BuildDefault();
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Saved D1",
            AssociationMode.Automatic,
            "display-d1-sim",
            99,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            D1CalibrationConfiguration.Nominal);

        var resolved = _resolver.Resolve(target, displays, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(DisplayResolutionMethod.PersistedIdentity, resolved.Method);
        Assert.Equal("display-d1-sim", resolved.ObservedDisplay!.Id);
        Assert.Equal(D1Geometry.PhysicalWidth, resolved.Placement!.WindowWidth);
        Assert.Equal(D1Geometry.PhysicalHeight, resolved.Placement.WindowHeight);
        Assert.Equal(D1Geometry.VisibleOffsetY, resolved.Placement.ViewportY);
    }

    [Fact]
    public void Resolver_ManualAssociation_IsPriority()
    {
        var displays = FakeDisplayProvider.BuildDefault();
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Manual primary",
            AssociationMode.Manual,
            "display-primary",
            1,
            1920,
            1080,
            D1CalibrationConfiguration.Nominal);

        var resolved = _resolver.Resolve(target, displays, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(DisplayResolutionMethod.ManualAssociation, resolved.Method);
        Assert.True(resolved.Placement!.AllowManualMove);
        Assert.True(resolved.Placement.GeometryMismatch);
        Assert.Equal(0, resolved.Placement.WindowX);
        Assert.Equal(0, resolved.Placement.WindowY);
    }

    [Fact]
    public void Resolver_UniqueProbable_AutoAssociates()
    {
        var displays = FakeDisplayProvider.BuildDefault();
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Auto",
            AssociationMode.Automatic,
            null,
            null,
            null,
            null,
            null);

        var resolved = _resolver.Resolve(target, displays, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(DisplayResolutionMethod.UniqueProbableD1, resolved.Method);
        Assert.Equal("display-d1-sim", resolved.ObservedDisplay!.Id);
    }

    [Fact]
    public void Resolver_AmbiguousProbable_DoesNotChooseArbitrarily()
    {
        var displays = new[]
        {
            FakeDisplayProvider.Create("a", "D1 A", @"\\.\DISPLAY2", 2, 1920, 0, 768, 1024, false, D1Classification.Probable, "p", true),
            FakeDisplayProvider.Create("b", "D1 B", @"\\.\DISPLAY3", 3, 2688, 0, 768, 1024, false, D1Classification.Probable, "p", true),
        };
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Auto",
            AssociationMode.Automatic,
            null,
            null,
            null,
            null,
            null);

        var resolved = _resolver.Resolve(target, displays, [target]);

        Assert.False(resolved.IsResolved);
        Assert.Contains(resolved.Warnings, w => w.Contains("Multiple probable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolver_AbsentIdentity_Warns()
    {
        var displays = FakeDisplayProvider.BuildDefault();
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Gone",
            AssociationMode.Manual,
            "missing-id",
            42,
            768,
            1024,
            D1CalibrationConfiguration.Nominal);

        var resolved = _resolver.Resolve(target, displays, [target]);

        Assert.False(resolved.IsResolved);
        Assert.Contains(resolved.Warnings, w => w.Contains("absent", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolver_NegativeCoordinates_Preserved()
    {
        var display = FakeDisplayProvider.Create(
            "left", "Left", @"\\.\DISPLAY2", 2, -1920, -200, 768, 1024,
            false, D1Classification.Probable, "p", true, dpiScale: 1.25);
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Left",
            AssociationMode.Manual,
            "left",
            2,
            768,
            1024,
            D1CalibrationConfiguration.Nominal);

        var resolved = _resolver.Resolve(target, [display], [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(-1920, resolved.Placement!.WindowX);
        Assert.Equal(-200, resolved.Placement.WindowY);
        Assert.Equal(1.25, resolved.DpiScaleX);
        Assert.False(resolved.Placement.GeometryMismatch);
    }

    [Fact]
    public void Resolver_DoubleAssociation_AddsWarning()
    {
        var displays = FakeDisplayProvider.BuildDefault();
        var a = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "A", AssociationMode.Manual, "display-d1-sim", 2, 768, 1024, null);
        var b = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "B", AssociationMode.Manual, "display-d1-sim", 2, 768, 1024, null);
        var cfg = new LauncherConfiguration(
            ConfigurationId.CreateNew(),
            1,
            "cfg",
            UxProfileId.CreateNew(),
            [],
            [],
            [a, b],
            [],
            []);

        var results = _resolver.ResolveAll(cfg, displays);

        Assert.All(results.Where(r => r.IsResolved), r =>
            Assert.Contains(r.Warnings, w => w.Contains("same display", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Placement_NeverCenters_UsesBoundsOrigin()
    {
        var display = FakeDisplayProvider.Create(
            "wide", "Wide", @"\\.\DISPLAY5", 5, 100, 200, 1920, 1080,
            false, D1Classification.Generic, "g", false);
        var placement = WindowPlacementProposal.ForDisplay(display.Bounds, allowManualMove: true);

        Assert.Equal(100, placement.WindowX);
        Assert.Equal(200, placement.WindowY);
        Assert.Equal(1920, placement.WindowWidth);
        Assert.Equal(1080, placement.WindowHeight);
        Assert.True(placement.GeometryMismatch);
        Assert.NotEqual(100 + (1920 - 768) / 2, placement.WindowX);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Placement_UsesMonitorBounds_AcrossDpi(double dpi)
    {
        var display = FakeDisplayProvider.Create(
            "dpi", "DPI", @"\\.\DISPLAY6", 6, 0, 0, 768, 1024,
            false, D1Classification.Probable, "p", true, dpiScale: dpi);
        var placement = WindowPlacementProposal.ForDisplay(display.Bounds, allowManualMove: false);

        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);
        Assert.Equal(256, placement.ViewportY);
        Assert.Equal(768, placement.ViewportHeight);
        Assert.False(placement.GeometryMismatch);
    }
}
