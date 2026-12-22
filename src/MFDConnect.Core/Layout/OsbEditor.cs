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

    public bool Civil { get; private set; }

    public void SelectTheme(bool civil)
    {
        if (IsBusy || Civil == civil) return;
        Civil = civil;
        _path.Clear();
        _path.Add(new(civil ? MfdOsbRoutes.CivilId(MfdPageKey.Home) : _builder.RootPageId,null,civil ? "PFD" : "HOME"));
        Changed?.Invoke();
    }

    private MfdPageKey Key => Enum.Parse<MfdPageKey>(Location.Page[MfdOsbRoutes.CivilPrefix.Length..]);

    public void GoTo(int level)
    {
        if (IsBusy || level < 0 || level >= _path.Count) return;
        _path.RemoveRange(level + 1, _path.Count - level - 1);
        Changed?.Invoke();
    }

    private IReadOnlyList<OsbChoice> Options()
    {
        if (!Civil && _path.Count == 1)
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
        var page = Location.Page;
        if (Civil)
        {
            foreach (var c in MfdOsbRoutes.CivilChoices(Key))
                choices.Add(new(c.Function,c.Label,c.Target is { } target ?
                    new(MfdOsbRoutes.CivilId(target),MfdOsbRoutes.Scope(target,null,null),c.Label) : null));
            if (Key == MfdPageKey.Home || !_builder.TryGetPageByRuntimeKey(Key,out var owner)) return choices;
            page = owner.PageId;
        }
        foreach (var f in _pages.GetFunctionsForPage(page, Location.Scope).Where(f => f.IsEnabled))
        {
            if (page == "page.map")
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
        var map = Civil ? Key == MfdPageKey.Map : here.Page == "page.map";
        BuilderRuntimeOsbSurface surface;
        if (Civil) surface = MfdOsbRoutes.CivilSurface(_builder,Key,here.Scope);
        else if (!_builder.TryGetOsbSurface(here.Page, map ? null : here.Scope, out surface))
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
            var slot = preview.Slots.FirstOrDefault(s => s.Edge == button.Edge && s.Index == button.Index &&
                (surface.RuntimePageKey != MfdPageKey.Hud || s.FunctionId == MfdNavigationFunctionIds.HudFlir));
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
        if (Civil && _layout is MfdLayoutService service)
        {
            var metadata = new Dictionary<string,string>(_layout.Current.EffectiveMetadata);
            foreach (var other in Menus().Values)
                if (function != null && !other.Reserved && other.Current?.Function == function)
                    metadata[MfdOsbRoutes.Assignment(here.Page,here.Scope,other.Hid)] = MfdOsbRoutes.EmptyFunction;
            metadata[MfdOsbRoutes.Assignment(here.Page,here.Scope,hid)] = function ?? MfdOsbRoutes.EmptyFunction;
            return WriteAsync(() => service.SaveCivilAsync(metadata),choice?.Destination);
        }
        if (Civil) return Task.FromResult(false);
        return WriteAsync(() => _path.Count == 1
            ? choice is null
                ? _layout.UnassignPhysicalInputAsync(id, MfdLayoutAssignmentKind.Page)
                : _layout.AssignPageToPhysicalInputAsync(choice.Destination!.Page, id)
            : _layout.AssignFunctionToPhysicalInputAsync(here.Page, function ?? MfdOsbRoutes.EmptyFunction, id, here.Scope),
            choice?.Destination);
    }

    public Task<bool> SaveAsync() => WriteAsync(() => _layout.ApplyAsync());
    public Task<bool> ReloadAsync() => WriteAsync(() => Task.FromResult(_layout.Reload()), home: true);
    public Task<bool> RestoreAsync() => Civil
        ? WriteAsync(() => ((MfdLayoutService)_layout).SaveCivilAsync(_layout.Current.EffectiveMetadata
            .Where(x => !x.Key.StartsWith(MfdOsbRoutes.CivilPrefix,StringComparison.Ordinal))
            .ToDictionary(x => x.Key,x => x.Value)),home:true)
        : WriteAsync(() => _layout.ResetToDefaultAsync(), home:true);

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
