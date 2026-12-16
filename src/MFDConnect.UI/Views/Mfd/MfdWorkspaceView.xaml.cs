using MFDConnect.Core.Navigation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Views.Mfd.Shell;

namespace MFDConnect.UI.Views.Mfd;

/// <summary>
/// Operational MFD workspace: final shell + Frame.
/// Navigation is driven by <see cref="IMfdOsbNavigationBridge"/> (physical OSB), not on-screen buttons.
/// OSB labels consume <see cref="IBuilderRuntimeCatalog"/> projected surfaces (012.3),
/// with page-declared contextual labels overlaid by <see cref="IMfdContextualActionEngine"/> (016.5).
/// </summary>
public sealed partial class MfdWorkspaceView : UserControl
{
    private readonly IMfdNavigationService _navigation;
    private readonly IMfdNavigationEndpointRegistry _registry;
    private readonly IBuilderRuntimeCatalog _builderCatalog;
    private readonly IBuilderNavigationService _builderNavigation;
    private readonly IKeymapRuntimeCatalog _profile;
    private readonly IKeymapRuntimeProfileManager _profiles;
    private string? _instanceId;
    private BuilderRuntimeOsbSurface _surface = BuilderRuntimeOsbSurface.Empty;

    public MfdWorkspaceView(
        IMfdNavigationService navigation,
        IMfdNavigationEndpointRegistry registry,
        IBuilderRuntimeCatalog builderCatalog,
        IBuilderNavigationService builderNavigation,
        IKeymapRuntimeCatalog profile,
        IKeymapRuntimeProfileManager profiles)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _builderCatalog = builderCatalog ?? throw new ArgumentNullException(nameof(builderCatalog));
        _builderNavigation = builderNavigation ?? throw new ArgumentNullException(nameof(builderNavigation));
        _profile = profile;
        _profiles = profiles;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RefreshChrome();
    }

    /// <summary>Permanent shell frame hosting page content, OSB labels, overlays, and alerts.</summary>
    public MfdShellFrameView Shell => ShellFrame;

    /// <summary>Last projected OSB surface applied to chrome (tests / diagnostics).</summary>
    public BuilderRuntimeOsbSurface CurrentOsbSurface => _surface;

    /// <summary>Registers this window's navigation endpoint for OSB dispatch.</summary>
    public void BindInstance(string instanceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        if (_instanceId is not null
            && !string.Equals(_instanceId, instanceId, StringComparison.OrdinalIgnoreCase))
        {
            _registry.Unregister(_instanceId, _navigation);
        }

        _instanceId = instanceId.Trim();
        _registry.Register(_instanceId, _navigation);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _navigation.AttachWorkspace(WorkspaceFrame);
        _navigation.Navigated += OnNavigated;
        if (_navigation is IMfdDisplayControlEndpoint display)
        {
            display.DisplayStateChanged += OnDisplayStateChanged;
            ApplyDisplayState();
        }
        _navigation.ContextualActions.ActiveActionsChanged += OnActiveActionsChanged;
        _builderNavigation.LocationChanged += OnBuilderLocationChanged;
        _profiles.ProfileChanged += OnProfileChanged;
        _profiles.ProfileReloaded += OnProfileChanged;
        _profiles.FallbackActivated += OnProfileChanged;
        RefreshChrome();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _navigation.Navigated -= OnNavigated;
        if (_navigation is IMfdDisplayControlEndpoint display)
            display.DisplayStateChanged -= OnDisplayStateChanged;
        _navigation.ContextualActions.ActiveActionsChanged -= OnActiveActionsChanged;
        _builderNavigation.LocationChanged -= OnBuilderLocationChanged;
        _profiles.ProfileChanged -= OnProfileChanged;
        _profiles.ProfileReloaded -= OnProfileChanged;
        _profiles.FallbackActivated -= OnProfileChanged;
        if (_instanceId is not null)
        {
            _registry.Unregister(_instanceId, _navigation);
        }
    }

    private void OnDisplayStateChanged(object? sender, EventArgs e) => ApplyDisplayState();

    private void ApplyDisplayState()
    {
        if (_navigation is IMfdDisplayControlEndpoint display)
            ShellFrame.ApplyDisplayState(display.DisplayState, _navigation.CurrentPage);
    }

    private void OnNavigated(object? sender, EventArgs e)
    {
        SyncBuilderLocationFromRuntime();
        RefreshChrome();
        ApplyDisplayState();
    }

    private void OnProfileChanged(object? sender, MFDConnect.Shared.Models.Keymap.KeymapProfileLifecycleEventArgs e) =>
        DispatcherQueue.TryEnqueue(() => { if (IsLoaded) RefreshChrome(); });

    private void OnActiveActionsChanged(object? sender, EventArgs e) => RefreshChrome();

    private void OnBuilderLocationChanged(object? sender, EventArgs e) => RefreshChrome();

    private void SyncBuilderLocationFromRuntime()
    {
        if (!_builderCatalog.TryGetPageByRuntimeKey(_navigation.CurrentPage, out var page))
        {
            return;
        }

        var desired = new BuilderNavigationLocation(page.PageId, _builderNavigation.Current.SubPageId);
        if (!string.Equals(_builderNavigation.Current.PageId, page.PageId, StringComparison.Ordinal))
        {
            // Page changed — clear sub-page to avoid an invalid cross-page intermediate surface.
            desired = new BuilderNavigationLocation(page.PageId, SubPageId: null);
        }

        if (!_builderNavigation.Current.EqualsLocation(desired))
        {
            _builderNavigation.SynchronizeLocation(desired);
        }
    }

    private void RefreshChrome()
    {
        // 016.3A / 016.4 — HUD only: no OSB placeholders, full-bleed symbology.
        // Prepared HUD stubs stay in the engine but do not alter chrome (016.5).
        // HOME keeps Builder OSB chrome (page.home labels aligned to physical OSBs).
        // 016.6 — MAP: content under OSB, map full screen, contextual labels kept.
        if (_navigation.CurrentPage is MfdPageKey.Hud)
        {
            _surface = BuilderRuntimeOsbSurface.Empty;
            ShellFrame.ClearOsbSurface();
            ShellFrame.SetMapUnderChrome(false);
            ShellFrame.SetFullBleedContent(true);
            return;
        }

        ShellFrame.SetFullBleedContent(false);
        // 016.7.1 — ENGINE full-bleed scene under OSB labels (same under-chrome pattern as MAP).
        ShellFrame.SetMapUnderChrome(
            _navigation.CurrentPage is MfdPageKey.Map or MfdPageKey.Engine);

        if (_builderCatalog.TryGetOsbSurfaceByRuntimeKey(
                _navigation.CurrentPage,
                _builderNavigation.Current.SubPageId,
                out var surface))
        {
            var menu = OverlayContextualLabels(surface, _navigation.ContextualActions.ActiveActions);
            _surface = MfdOsbRoutes.Project(menu, _builderCatalog,
                id => _profile.Resolve(id, menu.PageId, MfdOsbRoutes.Scope(menu.RuntimePageKey,
                    _navigation.ContextualActions.OsbContextId, menu.SubPageId)));
            ShellFrame.ApplyOsbSurface(_surface);
            return;
        }

        // Migrated pages always project; reserved / unknown keys keep empty OSB labels.
        _surface = BuilderRuntimeOsbSurface.Empty;
        ShellFrame.ClearOsbSurface();
    }

    /// <summary>
    /// Applies page-declared contextual labels onto Builder slots.
    /// HOME/BACK global chrome slots are never rewritten.
    /// </summary>
    public static BuilderRuntimeOsbSurface OverlayContextualLabels(
        BuilderRuntimeOsbSurface surface,
        IReadOnlyList<MfdContextualPageAction> actions) =>
        MfdOsbRoutes.OverlayContextualLabels(surface, actions);
}
