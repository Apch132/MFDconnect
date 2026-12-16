using MFDConnect.Core.Keymap;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Layout;

public sealed record EditorLocation(string Page, string? Scope, string Title);
public sealed record OsbChoice(string Function, string Label, EditorLocation? Destination);
public sealed record OsbMenu(int Hid, EditorLocation Location, string Label, OsbChoice? Current,
    IReadOnlyList<OsbChoice> Choices, bool Reserved);

/// <summary>One editor session. No runtime navigation service or live action callbacks.</summary>
public sealed class OsbEditor
{
    private readonly IMfdLayoutService _layout;
    private readonly IBuilderRuntimeCatalog _builder;
    private readonly IMfdLayoutPageCatalog _pages;
    private readonly List<EditorLocation> _path;
    private readonly KeymapResolver _resolver = new();
    private readonly MfdLayoutProjector _projector = new();
    public IReadOnlyList<EditorLocation> Path => _path.AsReadOnly();
    public EditorLocation Location => _path[^1];
    public bool IsBusy { get; private set; }
    public string Status { get; private set; } = "Auto-save on";
    public event Action? Changed;

    public OsbEditor(IMfdLayoutService layout, IBuilderRuntimeCatalog builder, IMfdLayoutPageCatalog pages)
    {
        _layout = layout;
        _builder = builder;
        _pages = pages;
        _path = [new(builder.RootPageId, null, "HOME")];
    }

    public void GoTo(int level)
    {
        if (IsBusy || level < 0 || level >= _path.Count) return;
        _path.RemoveRange(level + 1, _path.Count - level - 1);
        Changed?.Invoke();
    }

    private IReadOnlyList<OsbChoice> Options()
    {
        if (_path.Count == 1)
        {
            return _pages.Catalog.EffectivePages.Where(p => p.IsEnabled && p.IsAssignableAsMainPage
                && p.RuntimePageKey is { } key && _builder.TryGetPageByRuntimeKey(key, out var owner)
                && owner.PageId == p.PageId && owner.IsEnabled
                && _builder.TryGetActionByFunctionId(p.PageFunctionId, out var action)
                && action.IsEnabled && action.IsVisible && action.TargetPageId == p.PageId)
                .OrderBy(p => p.Order)
                .Select(p => new OsbChoice(p.PageFunctionId, p.ShortLabel,
                    new(p.PageId, MfdOsbRoutes.Scope(p.RuntimePageKey, null, null), p.ShortLabel))).ToArray();
        }

        var choices = new List<OsbChoice>();
        foreach (var f in _pages.GetFunctionsForPage(Location.Page, Location.Scope).Where(f => f.IsEnabled))
        {
            if (Location.Page == "page.map")
            {
                var child = MapOsbMenus.Destination(f.FunctionId[4..]);
                choices.Add(new(f.FunctionId, f.DisplayName, child is null ? null :
                    new(Location.Page, child, child == MapActionIds.Contexts.Overlays ? "OVERLAYS" : f.DisplayName)));
            }
            else if (_builder.TryGetActionByFunctionId(f.FunctionId, out var action)
                && action.IsEnabled && action.IsVisible && action.PageActionId is not null)
                choices.Add(new(f.FunctionId, action.Label, null));
        }
        return choices;
    }

    public IReadOnlyDictionary<int, OsbMenu> Menus()
    {
        var layout = _layout.Current;
        var here = Location;
        var map = here.Page == "page.map";
        if (!_builder.TryGetOsbSurface(here.Page, map ? null : here.Scope, out var surface))
            throw new InvalidOperationException($"Missing Builder page {here.Page}");
        if (map)
            surface = MfdOsbRoutes.OverlayContextualLabels(surface, MapOsbMenus.Create(here.Scope!, 0));

        var definition = _projector.Project(layout);
        var preview = MfdOsbRoutes.Project(surface, _builder,
            id => _resolver.Resolve(definition, id, here.Page, here.Scope));
        var choices = Options();
        var menus = new Dictionary<int, OsbMenu>();
        foreach (var button in MfdBezelGeometry.Buttons)
        {
            var id = CarrierAceHidLayout.ToPhysicalInputId(button.Hid);
            var slot = surface.RuntimePageKey == MfdPageKey.Hud ? null : preview.Slots.FirstOrDefault(s => s.Edge == button.Edge && s.Index == button.Index);
            var reserved = layout.NavigationSlots.Any(n => n.IsEnabled && n.PhysicalInputId.Equals(id))
                || slot?.PageActionId == MapActionIds.ContextBack;
            var function = map && slot?.PageActionId is { } logical ? "mfd." + logical : slot?.FunctionId;
            var current = choices.FirstOrDefault(c => c.Function == function);
            menus[button.Hid] = new(button.Hid, here, slot?.ActionLabel ?? slot?.Title ?? "",
                current, reserved ? [] : choices, reserved);
        }
        return menus;
    }

    public void Open(int hid)
    {
        if (!IsBusy && Menus().GetValueOrDefault(hid)?.Current?.Destination is { } destination)
        {
            _path.Add(destination);
            Changed?.Invoke();
        }
    }

    public Task<bool> AssignAsync(int hid, string? function)
    {
        if (IsBusy || !Menus().TryGetValue(hid, out var menu) || menu.Reserved)
            return Task.FromResult(false);
        var choice = menu.Choices.FirstOrDefault(c => c.Function == function);
        if (function is null ? menu.Label.Length == 0 : choice is null)
            return Task.FromResult(false);
        var id = CarrierAceHidLayout.ToPhysicalInputId(hid);
        var here = Location;
        return WriteAsync(() => _path.Count == 1
            ? choice is null
                ? _layout.UnassignPhysicalInputAsync(id, MfdLayoutAssignmentKind.Page)
                : _layout.AssignPageToPhysicalInputAsync(choice.Destination!.Page, id)
            : _layout.AssignFunctionToPhysicalInputAsync(here.Page, function ?? MfdOsbRoutes.EmptyFunction, id, here.Scope),
            choice?.Destination);
    }

    public Task<bool> SaveAsync() => WriteAsync(() => _layout.ApplyAsync());
    public Task<bool> ReloadAsync() => WriteAsync(() => Task.FromResult(_layout.Reload()), home: true);
    public Task<bool> RestoreAsync() => WriteAsync(() => _layout.ResetToDefaultAsync(), home: true);

    private async Task<bool> WriteAsync(Func<Task<MfdLayoutResult>> operation,
        EditorLocation? destination = null, bool home = false)
    {
        if (IsBusy) return false;
        IsBusy = true;
        Status = "Saving…";
        try
        {
            Changed?.Invoke();
            var result = await operation();
            if (!result.Succeeded || result.ProjectionStatus == MfdLayoutProjectionStatus.Failed)
            {
                Status = "Change rejected · " + result.Message;
                return false;
            }
            if (home) _path.RemoveRange(1, _path.Count - 1);
            if (destination is not null) _path.Add(destination);
            Status = "Profile synchronized";
            return true;
        }
        catch (Exception ex)
        {
            Status = "Synchronization failed · " + ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
            Changed?.Invoke();
        }
    }
}
