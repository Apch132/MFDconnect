using System.Xml.Linq;
using MFDConnect.Shared;
using MFDConnect.UI.Controls;
using MFDConnect.UI.Controls.Common;
using MFDConnect.UI.Controls.Diagnostics;
using MFDConnect.UI.Controls.Gauges;
using MFDConnect.UI.Controls.Indicators;
using MFDConnect.UI.Controls.Layout;
using MFDConnect.UI.Controls.Navigation;
using MFDConnect.UI.Controls.Overlays;
using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Controls.Values;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Tests;

public sealed class SharedComponentsFoundationTests
{
    [Fact]
    public void ThemeTokenKeys_RequiredKeys_ArePresentInTokensXaml()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        Assert.True(File.Exists(tokensPath), $"Missing {tokensPath}");

        var document = XDocument.Load(tokensPath);
        var keys = document
            .Descendants()
            .Select(e => (string?)e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml")))
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(ThemeTokenKeys.RequiredTokenKeys, key => Assert.Contains(key, keys));
    }

    [Fact]
    public void DarkTacticalTheme_MergesTokenDictionary()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("DarkTacticalTokens.xaml", text, StringComparison.Ordinal);
        Assert.Contains("MfdHeaderBarStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdPanelCardStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdGroupBoxStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdStatusBadgeStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdValueDisplayStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdProgressTrackStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdGaugeTrackStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdFlagBadgeStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdModePillStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdAnnunciatorStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdNumericEditorStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdStepperControlStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdSelectableListStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdMenuListStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdListItemStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdConfirmationDialogStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdActionPromptStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdNavigationBarStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdBreadcrumbStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdTabStripStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdPageTitleBarStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdSectionHeaderBarStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdModalDimStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdLoadingOverlayStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdBusyIndicatorStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdBlockingMessageStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdDiagnosticBannerStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdDiagnosticCardStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdEmptyStateStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdErrorStateStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdOfflineStateStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherShellRootStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdButtonStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavListStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherPageTitleStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeTokenKeys_StatusBrushes_CoverOkWarningErrorDisabled()
    {
        Assert.Contains(ThemeTokenKeys.OkBrush, ThemeTokenKeys.StatusBrushes);
        Assert.Contains(ThemeTokenKeys.CautionBrush, ThemeTokenKeys.StatusBrushes);
        Assert.Contains(ThemeTokenKeys.WarningBrush, ThemeTokenKeys.StatusBrushes);
        Assert.Contains(ThemeTokenKeys.ErrorBrush, ThemeTokenKeys.StatusBrushes);
        Assert.Contains(ThemeTokenKeys.DisabledBrush, ThemeTokenKeys.StatusBrushes);
    }

    [Fact]
    public void SharedComponentsCatalog_Families_MatchExpectedCounts()
    {
        Assert.Equal(6, SharedComponentsCatalog.LayoutControlTypeNames.Length);
        Assert.Equal(4, SharedComponentsCatalog.ContainerControlTypeNames.Length);
        Assert.Equal(4, SharedComponentsCatalog.StatusControlTypeNames.Length);
        Assert.Equal(4, SharedComponentsCatalog.ValueControlTypeNames.Length);
        Assert.Equal(8, SharedComponentsCatalog.IndicatorControlTypeNames.Length);
        Assert.Equal(4, SharedComponentsCatalog.GaugeControlTypeNames.Length);
        Assert.Equal(7, SharedComponentsCatalog.CommonControlTypeNames.Length);
        Assert.Equal(5, SharedComponentsCatalog.NavigationControlTypeNames.Length);
        Assert.Equal(4, SharedComponentsCatalog.OverlayControlTypeNames.Length);
        Assert.Equal(5, SharedComponentsCatalog.DiagnosticControlTypeNames.Length);
    }

    [Fact]
    public void SharedComponents_XamlFiles_ExistOnDisk()
    {
        var uiRoot = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI");
        Assert.All(
            SharedComponentsCatalog.RelativeXamlPaths,
            relative => Assert.True(
                File.Exists(Path.Combine(uiRoot, relative)),
                $"Missing {relative}"));
    }

    [Fact]
    public void ControlsFolder_DoesNotReferenceForbiddenNamespaces()
    {
        var controlsRoot = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Controls");
        Assert.True(Directory.Exists(controlsRoot));

        var sources = Directory.EnumerateFiles(controlsRoot, "*.cs", SearchOption.AllDirectories);
        foreach (var file in sources)
        {
            var text = File.ReadAllText(file);
            foreach (var forbidden in SharedComponentsCatalog.ForbiddenControlNamespaces)
            {
                Assert.DoesNotContain($"using {forbidden}", text, StringComparison.Ordinal);
                Assert.DoesNotContain($"using {forbidden}.", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void MfdContentFrameView_GeometryHelpers_MatchD1Doctrine()
    {
        Assert.Equal(D1Geometry.VisibleOffsetY, MfdContentFrameView.VisibleOffsetY);
        Assert.Equal(D1Geometry.VisibleHeight, MfdContentFrameView.VisibleSize);
        Assert.Equal(D1Geometry.SafeInsetX, MfdContentFrameView.SafeInsetX);
    }

    [Fact]
    public void SharedComponentTypes_AreLoadableFromUiAssembly()
    {
        var assembly = typeof(PageLayoutView).Assembly;
        var expected = SharedComponentsCatalog.LayoutControlTypeNames
            .Concat(SharedComponentsCatalog.ContainerControlTypeNames)
            .Concat(SharedComponentsCatalog.StatusControlTypeNames)
            .Concat(SharedComponentsCatalog.ValueControlTypeNames)
            .Concat(SharedComponentsCatalog.IndicatorControlTypeNames)
            .Concat(SharedComponentsCatalog.GaugeControlTypeNames)
            .Concat(SharedComponentsCatalog.CommonControlTypeNames)
            .Concat(SharedComponentsCatalog.NavigationControlTypeNames)
            .Concat(SharedComponentsCatalog.OverlayControlTypeNames)
            .Concat(SharedComponentsCatalog.DiagnosticControlTypeNames);

        Assert.All(expected, fullName =>
        {
            var type = assembly.GetType(fullName, throwOnError: false);
            Assert.NotNull(type);
            Assert.True(type!.IsClass);
            Assert.False(type.IsAbstract);
        });
    }

    [Fact]
    public void StatusSemantics_MapsDoctrineLevels_WithoutColorOnly()
    {
        Assert.Equal("NORMAL", StatusSemantics.ToDisplayLabel(StatusLevel.Normal));
        Assert.Equal("CAUTION", StatusSemantics.ToDisplayLabel(StatusLevel.Caution));
        Assert.Equal("WARNING", StatusSemantics.ToDisplayLabel(StatusLevel.Warning));
        Assert.Equal("UNAVAILABLE", StatusSemantics.ToDisplayLabel(StatusLevel.Unavailable));
        Assert.Equal("NOT IMPLEMENTED", StatusSemantics.ToDisplayLabel(StatusLevel.NotImplemented));

        Assert.Equal(ThemeTokenKeys.OkBrush, StatusSemantics.ToBrushKey(StatusLevel.Normal));
        Assert.Equal(ThemeTokenKeys.CautionBrush, StatusSemantics.ToBrushKey(StatusLevel.Caution));
        Assert.Equal(ThemeTokenKeys.WarningBrush, StatusSemantics.ToBrushKey(StatusLevel.Warning));
        Assert.Equal(ThemeTokenKeys.ErrorBrush, StatusSemantics.ToBrushKey(StatusLevel.Failed));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, StatusSemantics.ToBrushKey(StatusLevel.Unavailable));

        Assert.False(string.IsNullOrWhiteSpace(StatusSemantics.ToGlyph(StatusLevel.Warning)));
        Assert.Equal("CONNECTED", StatusSemantics.ToDisplayLabel(ConnectionState.Connected));
        Assert.Equal(StatusLevel.Caution, StatusSemantics.ToStatusLevel(ConnectionState.Degraded));
        Assert.Equal(StatusLevel.Failed, StatusSemantics.ToStatusLevel(SeverityLevel.Critical));
    }

    [Fact]
    public void ValuePresentation_UnavailableAndNormalize_AreHonest()
    {
        Assert.Equal("UNAVAILABLE", ValuePresentation.ResolveDisplay("245", isAvailable: false));
        Assert.Equal("N/A", ValuePresentation.ResolveDisplay("245", isAvailable: false, "N/A"));
        Assert.Equal("245", ValuePresentation.ResolveDisplay("245", isAvailable: true));
        Assert.Equal("245 kt", ValuePresentation.FormatWithUnit("245", "kt", isAvailable: true));
        Assert.Equal("UNAVAILABLE", ValuePresentation.FormatWithUnit("245", "kt", isAvailable: false));
        Assert.Equal("IAS  245 kt", ValuePresentation.FormatLabeled("IAS", "245", "kt", isAvailable: true));

        Assert.Equal(0d, ValuePresentation.Normalize(-1, 0, 100));
        Assert.Equal(0.5d, ValuePresentation.Normalize(50, 0, 100));
        Assert.Equal(1d, ValuePresentation.Normalize(200, 0, 100));
        Assert.Equal(0d, ValuePresentation.Normalize(50, 10, 10));
        Assert.Equal(3, ValuePresentation.ActiveSegmentCount(60, 0, 100, 5));
    }

    [Fact]
    public void TrendSemantics_MapsDirectionGlyphAndLabel()
    {
        Assert.Equal("RISING", TrendSemantics.ToDisplayLabel(TrendDirection.Rising));
        Assert.Equal("FALLING", TrendSemantics.ToDisplayLabel(TrendDirection.Falling));
        Assert.Equal("↑", TrendSemantics.ToGlyph(TrendDirection.Rising));
        Assert.Equal("↓", TrendSemantics.ToGlyph(TrendDirection.Falling));
        Assert.Equal("→", TrendSemantics.ToGlyph(TrendDirection.Flat));
    }

    [Fact]
    public void GaugeSemantics_ZonesTicksAndUnavailable_AreHonest()
    {
        Assert.Equal(GaugeZone.Normal, GaugeSemantics.ResolveZone(40, 70, 90));
        Assert.Equal(GaugeZone.Caution, GaugeSemantics.ResolveZone(75, 70, 90));
        Assert.Equal(GaugeZone.Warning, GaugeSemantics.ResolveZone(95, 70, 90));
        Assert.Equal(GaugeZone.Normal, GaugeSemantics.ResolveZone(50, double.NaN, double.NaN));
        Assert.Equal(ThemeTokenKeys.CautionBrush, GaugeSemantics.ToBrushKey(GaugeZone.Caution));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, GaugeSemantics.ToBrushKey(50, 70, 90, isAvailable: false));
        Assert.Equal("UNAVAILABLE", GaugeSemantics.FormatValue(42, isAvailable: false));
        Assert.Equal("42", GaugeSemantics.FormatValue(42, isAvailable: true));

        var ticks = GaugeSemantics.TickRatios(5);
        Assert.Equal(5, ticks.Count);
        Assert.Equal(0d, ticks[0]);
        Assert.Equal(1d, ticks[^1]);
        Assert.Equal(70d, GaugeSemantics.SweepDegrees(0.5, 140));
        Assert.Equal(0d, GaugeSemantics.SweepDegrees(-1, 140));
    }

    [Fact]
    public void FlagSemantics_MapsStatesModesAndAnnunciator()
    {
        Assert.Equal("ON", FlagSemantics.ToDisplayLabel(FlagState.On));
        Assert.Equal("ARMED", FlagSemantics.ToDisplayLabel(FlagState.Armed));
        Assert.Equal("LATCHED", FlagSemantics.ToDisplayLabel(FlagState.Latched));
        Assert.Equal(ThemeTokenKeys.CautionBrush, FlagSemantics.ToBrushKey(FlagState.Armed));
        Assert.Equal(ThemeTokenKeys.WarningBrush, FlagSemantics.ToBrushKey(FlagState.Latched));
        Assert.True(FlagSemantics.IsActive(FlagState.Armed));
        Assert.False(FlagSemantics.IsActive(FlagState.Off));
        Assert.Equal("NAV", FlagSemantics.ResolveModeText("NAV", isAvailable: true));
        Assert.Equal("UNAVAILABLE", FlagSemantics.ResolveModeText("NAV", isAvailable: false));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, FlagSemantics.ToAnnunciatorBrushKey(SeverityLevel.Warning, isLit: false, isAvailable: true));
        Assert.Equal(ThemeTokenKeys.WarningBrush, FlagSemantics.ToAnnunciatorBrushKey(SeverityLevel.Warning, isLit: true, isAvailable: true));
        Assert.Equal("ON", FlagSemantics.ToDisplayLabel(isActive: true));
        Assert.Equal("OFF", FlagSemantics.ToDisplayLabel(isActive: false));
    }

    [Fact]
    public void NumericEditorSemantics_ClampStepFieldAndCommit_AreHonest()
    {
        Assert.Equal(50d, NumericEditorSemantics.Clamp(50, 0, 100));
        Assert.Equal(0d, NumericEditorSemantics.Clamp(-5, 0, 100));
        Assert.Equal(100d, NumericEditorSemantics.Clamp(200, 0, 100));
        Assert.True(NumericEditorSemantics.CanCommit(42, 0, 100));
        Assert.False(NumericEditorSemantics.CanCommit(150, 0, 100));
        Assert.Equal(60d, NumericEditorSemantics.ApplyStep(50, 10, +1, 0, 100));
        Assert.Equal(40d, NumericEditorSemantics.ApplyStep(50, 10, -1, 0, 100));
        Assert.Equal(10d, NumericEditorSemantics.ResolveStep(useFineStep: false, 10, 1));
        Assert.Equal(1d, NumericEditorSemantics.ResolveStep(useFineStep: true, 10, 1));
        Assert.Equal(1, NumericEditorSemantics.MoveField(0, 3, +1));
        Assert.Equal(2, NumericEditorSemantics.MoveField(0, 3, -1));
        Assert.Equal(60d, NumericEditorSemantics.ApplyDigitStep(50, digitIndex: 1, direction: +1, 0, 999));
        Assert.Equal("UNAVAILABLE", NumericEditorSemantics.FormatValue(42, null, isAvailable: false));
        Assert.Equal("42", NumericEditorSemantics.FormatValue(42, null, isAvailable: true));
        Assert.Equal("FINE", NumericEditorSemantics.ToModeLabel(NumericEditMode.CoarseFine, useFineStep: true));
        Assert.Equal("DIGIT", NumericEditorSemantics.ToModeLabel(NumericEditMode.DigitByDigit, useFineStep: false));
        Assert.Equal(ThemeTokenKeys.CyanBrush, NumericEditorSemantics.ToBrushKey(isAvailable: true, isEditing: true));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, NumericEditorSemantics.ToBrushKey(isAvailable: false, isEditing: true));
    }

    [Fact]
    public void ListSemantics_SelectionPageEmptyAndPosition_ArePredictable()
    {
        Assert.Equal(-1, ListSemantics.ClampIndex(0, 0));
        Assert.Equal(2, ListSemantics.ClampIndex(9, 3));
        Assert.Equal(1, ListSemantics.MoveSelection(0, 3, +1));
        Assert.Equal(0, ListSemantics.MoveSelection(0, 3, -1));
        Assert.Equal(5, ListSemantics.PageSelection(0, 10, pageSize: 5, direction: +1));
        Assert.Equal(0, ListSemantics.PageSelection(2, 10, pageSize: 5, direction: -1));
        Assert.Equal("3 / 10", ListSemantics.FormatPosition(2, 10));
        Assert.Equal("0 / 0", ListSemantics.FormatPosition(-1, 0));
        Assert.Equal("NO ITEMS", ListSemantics.ResolveEmpty(0, null));
        Assert.Equal(string.Empty, ListSemantics.ResolveEmpty(2, "EMPTY"));
        Assert.Equal(ListSemantics.SelectedGlyph, ListSemantics.ToSelectionGlyph(true));
        Assert.Equal(ThemeTokenKeys.CyanBrush, ListSemantics.ToBrushKey(isAvailable: true, isSelected: true, isEnabled: true));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, ListSemantics.ToBrushKey(isAvailable: true, isSelected: true, isEnabled: false));
    }

    [Fact]
    public void ConfirmationSemantics_LabelsOutcomeAndBrushes_ArePhysicalOnly()
    {
        Assert.Equal("VALIDATE", ConfirmationSemantics.ResolveConfirmLabel(isDestructive: false, null));
        Assert.Equal("CONFIRM", ConfirmationSemantics.ResolveConfirmLabel(isDestructive: true, null));
        Assert.Equal("YES", ConfirmationSemantics.ResolveConfirmLabel(isDestructive: true, "YES"));
        Assert.Equal("BACK", ConfirmationSemantics.ResolveCancelLabel(null));
        Assert.Equal(ThemeTokenKeys.WarningBrush, ConfirmationSemantics.ToConfirmBrushKey(isDestructive: true));
        Assert.Equal(ThemeTokenKeys.OkBrush, ConfirmationSemantics.ToConfirmBrushKey(isDestructive: false));
        Assert.Equal("CLEAR — Delete plan?", ConfirmationSemantics.FormatPrompt("CLEAR", "Delete plan?"));
        Assert.Equal(ConfirmationOutcome.Confirmed, ConfirmationSemantics.ApplyConfirm(ConfirmationOutcome.None));
        Assert.Equal(ConfirmationOutcome.Cancelled, ConfirmationSemantics.ApplyCancel(ConfirmationOutcome.None));
    }

    [Fact]
    public void NavigationSemantics_SelectionBreadcrumbAndLabels_ArePredictable()
    {
        Assert.Equal(-1, NavigationSemantics.ClampIndex(0, 0));
        Assert.Equal(1, NavigationSemantics.MoveSelection(0, 3, +1));
        Assert.Equal(0, NavigationSemantics.MoveSelection(0, 3, -1));
        Assert.Equal("HOME › HUD › ENGINE", NavigationSemantics.FormatBreadcrumb((string[])["HOME", "HUD", "ENGINE"], null));
        Assert.Equal("HOME/HUD", NavigationSemantics.FormatBreadcrumb((string[])["HOME", "HUD"], "/"));
        Assert.Equal(string.Empty, NavigationSemantics.FormatBreadcrumb([], null));
        Assert.Equal("UNAVAILABLE", NavigationSemantics.ResolveTitle("HUD", isAvailable: false));
        Assert.Equal("ACTION", NavigationSemantics.ResolveModeCue("action", isAvailable: true));
        Assert.Equal(string.Empty, NavigationSemantics.ResolveModeCue("action", isAvailable: false));
        Assert.Equal(NavigationSemantics.SelectedGlyph, NavigationSemantics.ToSelectionGlyph(true));
        Assert.Equal(ThemeTokenKeys.CyanBrush, NavigationSemantics.ToBrushKey(isAvailable: true, isSelected: true));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, NavigationSemantics.ToBrushKey(isAvailable: false, isSelected: true));
        Assert.Equal("2 / 5", NavigationSemantics.FormatPosition(1, 5));
    }

    [Fact]
    public void OverlaySemantics_DimBusyAndBlocking_AreHonest()
    {
        Assert.Equal(0.65, OverlaySemantics.ClampDimOpacity(0.65));
        Assert.Equal(0d, OverlaySemantics.ClampDimOpacity(-1));
        Assert.Equal(1d, OverlaySemantics.ClampDimOpacity(2));
        Assert.Equal("LOADING…", OverlaySemantics.ResolveLoadingMessage(null));
        Assert.Equal("BUSY", OverlaySemantics.ResolveBusyLabel(null, isBusy: true));
        Assert.Equal(string.Empty, OverlaySemantics.ResolveBusyLabel("WAIT", isBusy: false));
        Assert.Equal("ATTENTION", OverlaySemantics.ResolveBlockingTitle(null));
        Assert.Equal("VALIDATE", OverlaySemantics.ResolveAcknowledgeLabel(null));
        Assert.Equal(ThemeTokenKeys.CyanBrush, OverlaySemantics.ToBusyBrushKey(isBusy: true, isAvailable: true));
        Assert.Equal(ThemeTokenKeys.DisabledBrush, OverlaySemantics.ToBusyBrushKey(isBusy: true, isAvailable: false));
        Assert.Equal(ThemeTokenKeys.WarningBrush, OverlaySemantics.ToBlockingBrushKey(StatusLevel.Warning));
        Assert.Equal(ThemeTokenKeys.ErrorBrush, OverlaySemantics.ToBlockingBrushKey(StatusLevel.Failed));
    }

    [Fact]
    public void DiagnosticSemantics_EmptyErrorOfflineAndBanner_AreHonest()
    {
        Assert.Equal("NO DATA", DiagnosticSemantics.ResolveEmptyTitle(null));
        Assert.Equal("Nothing to display.", DiagnosticSemantics.ResolveEmptyMessage(null));
        Assert.Equal("ERROR", DiagnosticSemantics.ResolveErrorTitle(null));
        Assert.Equal("An error occurred.", DiagnosticSemantics.ResolveErrorMessage(null));
        Assert.Equal("OFFLINE", DiagnosticSemantics.ResolveOfflineTitle(null));
        Assert.Equal("Connection unavailable.", DiagnosticSemantics.ResolveOfflineMessage(null));
        Assert.Equal("CAUTION", DiagnosticSemantics.ResolveBannerText(null, StatusLevel.Caution));
        Assert.Equal("Link lost", DiagnosticSemantics.ResolveBannerText("Link lost", StatusLevel.Caution));
        Assert.Equal("UNAVAILABLE", DiagnosticSemantics.ResolveCardTitle("Health", isAvailable: false));
        Assert.Equal(ThemeTokenKeys.ErrorBrush, DiagnosticSemantics.ToErrorBrushKey());
        Assert.Equal(ThemeTokenKeys.DisabledBrush, DiagnosticSemantics.ToOfflineBrushKey());
        Assert.Equal(ThemeTokenKeys.InkMutedBrush, DiagnosticSemantics.ToEmptyBrushKey());
        Assert.False(string.IsNullOrWhiteSpace(DiagnosticSemantics.EmptyGlyph));
        Assert.False(string.IsNullOrWhiteSpace(DiagnosticSemantics.ErrorGlyph));
        Assert.False(string.IsNullOrWhiteSpace(DiagnosticSemantics.OfflineGlyph));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "README.md"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found from test base directory.");
    }
}
