using MFDConnect.Core.Layout;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.UI.ViewModels.Launcher;

/// <summary>
/// Launcher MFD Layout Builder root ViewModel (014.2 visual builder).
/// Projects <see cref="IMfdLayoutService"/> / <see cref="MfdLayoutDefinition"/> —
/// Direct editing uses an isolated navigation path.
/// </summary>
public partial class MfdLayoutViewModel : ObservableObject
{

    private readonly IMfdLayoutService _layout;
    private readonly IMfdLayoutPageCatalog _pageCatalog;
    private readonly IMfdLayoutBuilderNavigationService _builderNavigation;
    private readonly IMfdLayoutBuilderSelectionService _selection;
    private readonly IMfdLayoutBuilderProjectionService _projection;

    public OsbEditor Editor { get; }

    public MfdLayoutViewModel(
        IBuilderRuntimeCatalog builder,
        IMfdLayoutService layout,
        IMfdLayoutPageCatalog pageCatalog,
        IMfdLayoutBuilderNavigationService builderNavigation,
        IMfdLayoutBuilderSelectionService selection,
        IMfdLayoutBuilderProjectionService projection)
    {
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _pageCatalog = pageCatalog ?? throw new ArgumentNullException(nameof(pageCatalog));
        _builderNavigation = builderNavigation ?? throw new ArgumentNullException(nameof(builderNavigation));
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _projection = projection ?? throw new ArgumentNullException(nameof(projection));

        Editor = new OsbEditor(layout, builder, pageCatalog);
        var ui = SynchronizationContext.Current;
        _layout.DiagnosticsChanged += (_, _) =>
        {
            if (ui is null || ui == SynchronizationContext.Current) RefreshProjection();
            else ui.Post(_ => RefreshProjection(), null);
        };
        _builderNavigation.ViewChanged += (_, _) => SyncWorkModeFromNavigation();
        _selection.SelectionChanged += (_, _) => RefreshProjection();

        SpecialControls = _projection.ProjectSpecialControls();
        CurrentView = _builderNavigation.CurrentView;
        RefreshProjection();
    }

    public string PageTitle { get; } = "MFD Layout";

    public string PageSubtitle { get; } =
        "How your MFD is configured";

    public IReadOnlyList<MfdLayoutBuilderViewKey> BuilderViews => _builderNavigation.Views;

    public IReadOnlyList<MfdSpecialControlItem> SpecialControls { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentViewLabel))]
    [NotifyPropertyChangedFor(nameof(IsVirtualMfdView))]
    [NotifyPropertyChangedFor(nameof(IsPageDistributionView))]
    [NotifyPropertyChangedFor(nameof(IsFunctionDistributionView))]
    [NotifyPropertyChangedFor(nameof(IsDiagnosticsView))]
    [NotifyPropertyChangedFor(nameof(IsLearnByPressView))]
    public partial MfdLayoutBuilderViewKey CurrentView { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WorkModeLabel))]
    [NotifyPropertyChangedFor(nameof(IsPagesMode))]
    [NotifyPropertyChangedFor(nameof(IsFunctionsMode))]
    [NotifyPropertyChangedFor(nameof(IsDiagnosticsMode))]
    [NotifyPropertyChangedFor(nameof(PaletteTitle))]
    public partial MfdLayoutBuilderWorkMode WorkMode { get; set; } = MfdLayoutBuilderWorkMode.Pages;

    public string CurrentViewLabel => FormatViewLabel(CurrentView);

    public string WorkModeLabel => WorkMode switch
    {
        MfdLayoutBuilderWorkMode.Pages => "Pages",
        MfdLayoutBuilderWorkMode.Functions => "Fonctions",
        MfdLayoutBuilderWorkMode.Diagnostics => "Diagnostics",
        _ => WorkMode.ToString(),
    };

    public bool IsPagesMode => WorkMode == MfdLayoutBuilderWorkMode.Pages;

    public bool IsFunctionsMode => WorkMode == MfdLayoutBuilderWorkMode.Functions;

    public bool IsDiagnosticsMode => WorkMode == MfdLayoutBuilderWorkMode.Diagnostics;

    public string PaletteTitle => WorkMode switch
    {
        MfdLayoutBuilderWorkMode.Pages => "Pages",
        MfdLayoutBuilderWorkMode.Functions => "Functions",
        _ => "Diagnostics",
    };

    public bool IsVirtualMfdView => CurrentView == MfdLayoutBuilderViewKey.VirtualMfd
        || WorkMode is MfdLayoutBuilderWorkMode.Pages or MfdLayoutBuilderWorkMode.Functions;

    public bool IsPageDistributionView => CurrentView == MfdLayoutBuilderViewKey.PageDistribution;

    public bool IsFunctionDistributionView => CurrentView == MfdLayoutBuilderViewKey.FunctionDistribution;

    public bool IsDiagnosticsView => CurrentView == MfdLayoutBuilderViewKey.Diagnostics
        || WorkMode == MfdLayoutBuilderWorkMode.Diagnostics;

    public bool IsLearnByPressView => CurrentView == MfdLayoutBuilderViewKey.LearnByPress;

    [ObservableProperty]
    public partial string LayoutDisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveProfileLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LayoutStateLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LayoutSourceLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProjectionStatusLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ValidationLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionLabel { get; set; } = "Aucune sélection";

    [ObservableProperty]
    public partial string ActivePageLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string ActiveFunctionLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string DiagnosticsSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PageSearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ScreenPowerLabel { get; set; } = "ON";

    [ObservableProperty]
    public partial string BrightnessLabel { get; set; } = "100%";

    [ObservableProperty]
    public partial double ScreenOpacity { get; set; } = 1.0;

    [ObservableProperty]
    public partial bool IsScreenOn { get; set; } = true;

    [ObservableProperty]
    public partial int ScreenBrightnessPercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool IsDirty { get; set; }

    [ObservableProperty]
    public partial int PhysicalInputCount { get; set; }

    [ObservableProperty]
    public partial int PageAssignmentCount { get; set; }

    [ObservableProperty]
    public partial int FunctionAssignmentCount { get; set; }

    [ObservableProperty]
    public partial int ActivePageFunctionCount { get; set; }

    [ObservableProperty]
    public partial int ConflictCount { get; set; }

    [ObservableProperty]
    public partial int ErrorCount { get; set; }

    [ObservableProperty]
    public partial int WarningCount { get; set; }

    [ObservableProperty]
    public partial bool IsCaptureActive { get; set; }

    [ObservableProperty]
    public partial string CaptureStatusLabel { get; set; } = "Idle";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<MfdLayoutPhysicalInputItem> PhysicalInputs { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdDropSlotItem> DropSlots { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdDropSlotItem> LeftDropSlots { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdDropSlotItem> BottomDropSlots { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdDropSlotItem> RightDropSlots { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdDropSlotItem> TopDropSlots { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdLayoutPageChoiceItem> PageChoices { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdLayoutPageChoiceItem> FilteredPageChoices { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdLayoutFunctionChoiceItem> FunctionChoices { get; set; } = [];

    [ObservableProperty]
    public partial MfdLayoutPhysicalInputItem? SelectedPhysicalInput { get; set; }

    [ObservableProperty]
    public partial MfdLayoutPageChoiceItem? SelectedPageChoice { get; set; }

    [ObservableProperty]
    public partial MfdLayoutFunctionChoiceItem? SelectedFunctionChoice { get; set; }

    [ObservableProperty]
    public partial MfdSpecialControlItem? SelectedSpecialControl { get; set; }

    partial void OnPageSearchTextChanged(string value) => ApplyPageFilter();

    [RelayCommand]
    private void SetWorkMode(MfdLayoutBuilderWorkMode mode)
    {
        WorkMode = mode;
        var view = mode switch
        {
            MfdLayoutBuilderWorkMode.Pages => MfdLayoutBuilderViewKey.VirtualMfd,
            MfdLayoutBuilderWorkMode.Functions => MfdLayoutBuilderViewKey.VirtualMfd,
            MfdLayoutBuilderWorkMode.Diagnostics => MfdLayoutBuilderViewKey.Diagnostics,
            _ => MfdLayoutBuilderViewKey.VirtualMfd,
        };
        _builderNavigation.Navigate(view);
        RefreshProjection();
    }

    [RelayCommand]
    private void NavigateBuilderView(MfdLayoutBuilderViewKey view)
    {
        _builderNavigation.Navigate(view);
        WorkMode = view switch
        {
            MfdLayoutBuilderViewKey.Diagnostics => MfdLayoutBuilderWorkMode.Diagnostics,
            MfdLayoutBuilderViewKey.FunctionDistribution => MfdLayoutBuilderWorkMode.Functions,
            MfdLayoutBuilderViewKey.PageDistribution => MfdLayoutBuilderWorkMode.Pages,
            _ => WorkMode == MfdLayoutBuilderWorkMode.Diagnostics
                ? MfdLayoutBuilderWorkMode.Pages
                : WorkMode,
        };
        RefreshProjection();
    }

    [RelayCommand]
    private void SelectPhysicalInput(MfdLayoutPhysicalInputItem? item)
    {
        _selection.SelectPhysicalInput(item?.Id);
        if (item is not null && _layout.IsSessionActive)
        {
            var result = _layout.CapturePhysicalInput(item.Id);
            StatusMessage = result.Message ?? StatusMessage;
        }

        RefreshProjection();
    }

    [RelayCommand]
    private void SelectDropSlot(MfdDropSlotItem? slot)
    {
        if (slot is null)
        {
            return;
        }

        _selection.SelectPhysicalInput(slot.PhysicalInputId);
        if (slot.AssignedPageId is not null && WorkMode == MfdLayoutBuilderWorkMode.Functions)
        {
            _selection.SelectPage(slot.AssignedPageId);
        }

        RefreshProjection();
    }

    [RelayCommand]
    private void SelectPage(MfdLayoutPageChoiceItem? page)
    {
        _selection.SelectPage(page?.PageId);
        _selection.SetPendingAssignmentKind(MfdLayoutAssignmentKind.Page);
        RefreshProjection();
    }

    [RelayCommand]
    private void SelectFunction(MfdLayoutFunctionChoiceItem? function)
    {
        _selection.SelectFunction(function?.FunctionId, function?.SubPageId);
        _selection.SetPendingAssignmentKind(MfdLayoutAssignmentKind.Function);
        RefreshProjection();
    }

    [RelayCommand]
    private void SelectSpecialControl(MfdSpecialControlItem? item)
    {
        SelectedSpecialControl = item;
        if (item is null)
        {
            return;
        }

        if (item.IsScreenPower)
        {
            ToggleScreenPower();
            return;
        }

        if (item.IsBrightnessDown)
        {
            AdjustBrightness(-10);
            return;
        }

        if (item.IsBrightnessUp)
        {
            AdjustBrightness(10);
        }
    }

    [RelayCommand]
    private async Task DropPageAsync(DropPageRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.PageId))
        {
            return;
        }

        var pageId = request.PageId;
        var target = request.PhysicalInputId;

        var result = await _layout.AssignPageToPhysicalInputAsync(pageId, target).ConfigureAwait(true);
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = !result.Succeeded;
        if (result.Succeeded)
        {
            _selection.SelectPage(pageId);
            _selection.SelectPhysicalInput(target);
        }

        RefreshProjection();
    }

    [RelayCommand]
    private async Task DropFunctionAsync(DropFunctionRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.FunctionId))
        {
            return;
        }

        var pageId = request.PageId ?? _selection.Current.SelectedPageId;
        if (string.IsNullOrWhiteSpace(pageId))
        {
            StatusMessage = "Sélectionnez une page avant d'affecter une fonction.";
            return;
        }

        var result = await _layout.AssignFunctionToPhysicalInputAsync(
            pageId,
            request.FunctionId,
            request.PhysicalInputId,
            request.SubPageId).ConfigureAwait(true);
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = !result.Succeeded;
        RefreshProjection();
    }

    [RelayCommand]
    private async Task UnassignSelectedAsync()
    {
        var id = _selection.Current.SelectedPhysicalInputId;
        if (id is null)
        {
            StatusMessage = "Aucune entrée sélectionnée.";
            return;
        }

        var kind = WorkMode == MfdLayoutBuilderWorkMode.Functions
            ? MfdLayoutAssignmentKind.Function
            : MfdLayoutAssignmentKind.Page;
        var pageId = WorkMode == MfdLayoutBuilderWorkMode.Functions
            ? _selection.Current.SelectedPageId
            : null;

        var result = await _layout.UnassignPhysicalInputAsync(id.Value, kind, pageId).ConfigureAwait(true);
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = !result.Succeeded;
        RefreshProjection();
    }

    [RelayCommand]
    private async Task ResetActiveViewAsync()
    {
        if (WorkMode == MfdLayoutBuilderWorkMode.Functions
            && _selection.Current.SelectedPageId is { } pageId)
        {
            var targets = _layout.Current.FunctionAssignments
                .Where(f => string.Equals(f.PageId, pageId, StringComparison.OrdinalIgnoreCase))
                .Select(f => f.PhysicalInputId)
                .Distinct()
                .ToArray();
            foreach (var id in targets)
            {
                await _layout.UnassignPhysicalInputAsync(id, MfdLayoutAssignmentKind.Function, pageId)
                    .ConfigureAwait(true);
            }

            StatusMessage = $"Fonctions de {pageId} réinitialisées.";
        }
        else
        {
            var targets = _layout.Current.PageAssignments
                .Select(p => p.PhysicalInputId)
                .Distinct()
                .ToArray();
            foreach (var id in targets)
            {
                await _layout.UnassignPhysicalInputAsync(id, MfdLayoutAssignmentKind.Page).ConfigureAwait(true);
            }

            StatusMessage = "Affectations de pages réinitialisées.";
        }

        IsDirty = true;
        RefreshProjection();
    }

    [RelayCommand]
    private void BeginLearnByPress()
    {
        var selection = _selection.Current;
        if (!selection.HasPageSelection)
        {
            StatusMessage = "Select a page (or page + function) before learn-by-press.";
            return;
        }

        var targetKind = selection.HasFunctionSelection
            ? MfdLayoutCaptureTargetKind.Function
            : MfdLayoutCaptureTargetKind.Page;

        var result = _layout.BeginLocationCapture(
            targetKind,
            selection.SelectedPageId,
            selection.SelectedFunctionId,
            selection.SelectedSubPageId,
            replaceExistingSession: true);

        _builderNavigation.Navigate(MfdLayoutBuilderViewKey.LearnByPress);
        StatusMessage = result.Message ?? "Waiting for physical location.";
        RefreshProjection();
    }

    [RelayCommand]
    private async Task ConfirmCaptureAsync()
    {
        var result = await _layout.ConfirmCaptureAsync().ConfigureAwait(true);
        StatusMessage = result.Message ?? StatusMessage;
        RefreshProjection();
    }

    [RelayCommand]
    private void CancelCapture()
    {
        var result = _layout.CancelCapture();
        StatusMessage = result.Message ?? "Capture cancelled.";
        RefreshProjection();
    }

    [RelayCommand]
    private async Task AssignSelectedAsync()
    {
        var selection = _selection.Current;
        if (selection.SelectedPhysicalInputId is null || !selection.HasPageSelection)
        {
            StatusMessage = "Select a physical input and a page first.";
            return;
        }

        MfdLayoutResult result;
        if (selection.HasFunctionSelection)
        {
            result = await _layout.AssignFunctionToPhysicalInputAsync(
                selection.SelectedPageId!,
                selection.SelectedFunctionId!,
                selection.SelectedPhysicalInputId.Value,
                selection.SelectedSubPageId).ConfigureAwait(true);
        }
        else
        {
            result = await _layout.AssignPageToPhysicalInputAsync(
                selection.SelectedPageId!,
                selection.SelectedPhysicalInputId.Value).ConfigureAwait(true);
        }

        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = !result.Succeeded;
        RefreshProjection();
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        var result = await _layout.ApplyAsync().ConfigureAwait(true);
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = !result.Succeeded;
        RefreshProjection();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var result = await _layout.ApplyAsync().ConfigureAwait(true);
        StatusMessage = result.Succeeded
            ? (result.Message ?? "Layout enregistré.")
            : (result.Message ?? "Échec de l'enregistrement.");
        IsDirty = !result.Succeeded;
        RefreshProjection();
    }

    [RelayCommand]
    private void Reload()
    {
        var result = _layout.Reload();
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = false;
        RefreshProjection();
    }

    [RelayCommand]
    private async Task ResetToDefaultAsync()
    {
        var result = await _layout.ResetToDefaultAsync().ConfigureAwait(true);
        _selection.Clear();
        StatusMessage = result.Message ?? StatusMessage;
        IsDirty = false;
        IsScreenOn = true;
        ScreenBrightnessPercent = 100;
        UpdateScreenVisuals();
        RefreshProjection();
    }

    [RelayCommand]
    private void Refresh() => RefreshProjection();

    [RelayCommand]
    private void ToggleScreenPower()
    {
        IsScreenOn = !IsScreenOn;
        UpdateScreenVisuals();
        StatusMessage = IsScreenOn ? "Écran simulé ON (HID 48)." : "Écran simulé OFF (HID 48).";
    }

    [RelayCommand]
    private void BrightnessDown() => AdjustBrightness(-10);

    [RelayCommand]
    private void BrightnessUp() => AdjustBrightness(10);

    private void AdjustBrightness(int delta)
    {
        if (!IsScreenOn)
        {
            StatusMessage = "Allumez l'écran (HID 48) avant d'ajuster la luminosité.";
            return;
        }

        ScreenBrightnessPercent = Math.Clamp(ScreenBrightnessPercent + delta, 10, 100);
        UpdateScreenVisuals();
        StatusMessage = $"Luminosité simulée {ScreenBrightnessPercent}%.";
    }

    private void UpdateScreenVisuals()
    {
        ScreenPowerLabel = IsScreenOn ? "ON" : "OFF";
        BrightnessLabel = $"{ScreenBrightnessPercent}%";
        ScreenOpacity = IsScreenOn ? ScreenBrightnessPercent / 100.0 : 0.0;
    }

    private void SyncWorkModeFromNavigation()
    {
        CurrentView = _builderNavigation.CurrentView;
        if (CurrentView == MfdLayoutBuilderViewKey.Diagnostics)
        {
            WorkMode = MfdLayoutBuilderWorkMode.Diagnostics;
        }

        RefreshProjection();
    }

    private void RefreshProjection()
    {
        var definition = _layout.Current;
        var diagnostics = _layout.Diagnostics;
        var selection = _selection.Current;
        var capture = _layout.ActiveSession;

        LayoutDisplayName = definition.DisplayName;
        ActiveProfileLabel = string.IsNullOrWhiteSpace(definition.DisplayName)
            ? definition.Id.Value
            : definition.DisplayName;
        LayoutStateLabel = FormatLayoutState(diagnostics);
        LayoutSourceLabel = ProductChromeLabels.FormatLayoutSource(diagnostics.ActiveSourceLabel);
        ProjectionStatusLabel = ProductChromeLabels.FormatProjectionStatus(diagnostics.ProjectionStatus.ToString());
        ValidationLabel =
            diagnostics.ErrorCount == 0 && diagnostics.WarningCount == 0
                ? "Layout valid"
                : diagnostics.ErrorCount > 0
                    ? $"Layout invalid · {diagnostics.ErrorCount} error(s)"
                    : $"Layout valid · {diagnostics.WarningCount} warning(s)";
        DiagnosticsSummary = diagnostics.Summary;
        ErrorCount = diagnostics.ErrorCount;
        WarningCount = diagnostics.WarningCount;

        PhysicalInputCount = definition.PhysicalInputs.Count;
        PageAssignmentCount = definition.PageAssignments.Count;
        FunctionAssignmentCount = definition.FunctionAssignments.Count;
        IsCaptureActive = _layout.IsSessionActive;
        CaptureStatusLabel = capture is null
            ? "Idle"
            : $"{capture.Phase} · {capture.TargetKind}";

        PhysicalInputs = _projection.ProjectPhysicalInputs(definition, selection, capture);
        ConflictCount = PhysicalInputs.Count(i => i.IsConflict);

        DropSlots = _projection.ProjectDropSlots(definition, selection, capture, WorkMode);
        LeftDropSlots = DropSlots.Where(s => s.Kind == PhysicalInputKind.OsbLeft).OrderBy(s => s.BezelIndex).ToArray();
        BottomDropSlots = DropSlots.Where(s => s.Kind == PhysicalInputKind.OsbBottom).OrderBy(s => s.BezelIndex).ToArray();
        RightDropSlots = DropSlots.Where(s => s.Kind == PhysicalInputKind.OsbRight).OrderBy(s => s.BezelIndex).ToArray();
        TopDropSlots = DropSlots.Where(s => s.Kind == PhysicalInputKind.OsbTop).OrderBy(s => s.BezelIndex).ToArray();

        PageChoices = _projection.ProjectPageChoices(_pageCatalog.Catalog, definition, selection);
        ApplyPageFilter();

        var allowed = selection.HasPageSelection
            ? _layout.GetFunctionsForPage(selection.SelectedPageId!, selection.SelectedSubPageId)
            : Array.Empty<MfdLayoutFunctionCatalogEntry>();
        FunctionChoices = _projection.ProjectFunctionChoices(allowed, definition, selection);
        ActivePageFunctionCount = selection.HasPageSelection
            ? definition.FunctionAssignments.Count(f =>
                string.Equals(f.PageId, selection.SelectedPageId, StringComparison.OrdinalIgnoreCase))
            : 0;

        SelectedPhysicalInput = selection.SelectedPhysicalInputId is { } id
            ? PhysicalInputs.FirstOrDefault(i => i.Id.Equals(id))
            : null;
        SelectedPageChoice = selection.HasPageSelection
            ? PageChoices.FirstOrDefault(p =>
                string.Equals(p.PageId, selection.SelectedPageId, StringComparison.OrdinalIgnoreCase))
            : null;
        SelectedFunctionChoice = selection.HasFunctionSelection
            ? FunctionChoices.FirstOrDefault(f =>
                string.Equals(f.FunctionId, selection.SelectedFunctionId, StringComparison.OrdinalIgnoreCase))
            : null;

        SelectionLabel = SelectedPhysicalInput is null
            ? "Aucune sélection"
            : $"{SelectedPhysicalInput.DisplayName} · HID {CarrierAceHidLayout.TryGetHidIndex(SelectedPhysicalInput.Id)?.ToString() ?? "—"} · {SelectedPhysicalInput.VisualState}";
        ActivePageLabel = SelectedPageChoice?.DisplayName ?? "—";
        ActiveFunctionLabel = SelectedFunctionChoice?.DisplayName ?? "—";

        CurrentView = _builderNavigation.CurrentView;
        UpdateScreenVisuals();
    }

    private void ApplyPageFilter()
    {
        if (string.IsNullOrWhiteSpace(PageSearchText))
        {
            FilteredPageChoices = PageChoices;
            return;
        }

        var q = PageSearchText.Trim();
        FilteredPageChoices = PageChoices
            .Where(p => p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || p.PageId.Contains(q, StringComparison.OrdinalIgnoreCase)
                || p.ShortLabel.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private static string FormatViewLabel(MfdLayoutBuilderViewKey view) => view switch
    {
        MfdLayoutBuilderViewKey.VirtualMfd => "Vue MFD",
        MfdLayoutBuilderViewKey.PageDistribution => "Répartition des pages",
        MfdLayoutBuilderViewKey.FunctionDistribution => "Répartition des options",
        MfdLayoutBuilderViewKey.Diagnostics => "Diagnostics",
        MfdLayoutBuilderViewKey.LearnByPress => "Learn-by-press",
        _ => view.ToString(),
    };

    private static string FormatLayoutState(MfdLayoutDiagnostics diagnostics) =>
        diagnostics.ValidationStatus switch
        {
            MfdLayoutValidationStatus.Valid => "Layout valid",
            MfdLayoutValidationStatus.ValidWithWarnings =>
                $"Layout valid · {diagnostics.WarningCount} warning(s)",
            MfdLayoutValidationStatus.Invalid => $"Layout invalid · {diagnostics.ErrorCount} error(s)",
            _ => diagnostics.ValidationStatus.ToString(),
        };
}

/// <summary>DnD payload for dropping a page onto a physical OSB slot.</summary>
public sealed record DropPageRequest(string PageId, PhysicalInputId PhysicalInputId);

/// <summary>DnD payload for dropping a function onto a physical OSB slot.</summary>
public sealed record DropFunctionRequest(
    string FunctionId,
    PhysicalInputId PhysicalInputId,
    string? PageId = null,
    string? SubPageId = null);
