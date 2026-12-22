using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Navigation;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class OsbEditorTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    private ServiceProvider Start()
    {
        string FilePath(string name) => Path.Combine(_dir.FullName, name + ".json");
        var services = new ServiceCollection();
        services.AddMfdPersistence(configurationFilePath: FilePath("config"),
            builderDefinitionFilePath: FilePath("builder"), keymapDefinitionFilePath: FilePath("keymap"),
            mfdLayoutDefinitionFilePath: FilePath("layout"));
        services.AddMfdCore();
        services.AddTransient<OsbEditor>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Civil_assignments_survive_restart_and_military_restore()
    {
        using (var app = Start())
        {
            var editor = app.GetRequiredService<OsbEditor>();
            editor.SelectTheme(true);
            Assert.True(editor.Menus()[42].Reserved && editor.Menus()[34].Reserved);
            Assert.True(await editor.AssignAsync(19, "civil.map"), editor.Status);
            editor.GoTo(0);
            Assert.Empty(editor.Menus()[1].Label);
            editor.SelectTheme(false);
            Assert.True(await editor.RestoreAsync(), editor.Status);
        }
        using var restart = Start();
        var e = restart.GetRequiredService<OsbEditor>();
        e.SelectTheme(true);
        Assert.Equal("MAP", e.Menus()[19].Label);
        Assert.True(await e.AssignAsync(19, null));
        Assert.True(await e.ReloadAsync());
        Assert.Empty(e.Menus()[19].Label);
        Assert.True(await e.RestoreAsync());
        Assert.Equal("MAP", e.Menus()[1].Label);
        e.SelectTheme(false);
        Assert.Equal("MAP", e.Menus()[7].Label);
    }

    public void Dispose() => _dir.Delete(true);

    [Fact]
    public async Task Failed_write_keeps_previous_context_and_flag()
    {
        using var app = Start();
        var e = app.GetRequiredService<OsbEditor>();
        var label = e.Menus()[20].Label;
        Directory.CreateDirectory(Path.Combine(_dir.FullName, "layout.json"));
        Assert.False(await e.AssignAsync(20, MfdNavigationFunctionIds.PageMap));
        Assert.False(e.IsBusy);
        Assert.Single(e.Path);
        Assert.Equal(label, e.Menus()[20].Label);
        Assert.NotEqual("Profile synchronized", e.Status);
    }

    [Fact]
    public async Task Local_functions_are_assignable_only_in_their_owner_and_restore_cleanly()
    {
        using var app = Start();
        var e = app.GetRequiredService<OsbEditor>();
        Assert.True(await e.AssignAsync(20, MfdNavigationFunctionIds.PageFuel), e.Status);
        Assert.False(await e.AssignAsync(20, MfdNavigationFunctionIds.ApModes));
        Assert.True(await e.AssignAsync(20, MfdNavigationFunctionIds.FuelTanks), e.Status);
        Assert.Equal("FUEL", e.Location.Title);
        Assert.Single(e.Menus().Values, m => m.Current?.Function == MfdNavigationFunctionIds.FuelTanks);
        Assert.True(await e.RestoreAsync(), e.Status);
        Assert.Single(e.Path);
        Assert.Empty(e.Menus()[20].Label);
    }

    [Fact]
    public async Task Legacy_page_binding_survives_a_contextual_move_and_restart()
    {
        var id = CarrierAceHidLayout.ToPhysicalInputId(20);
        using (var app = Start())
        {
            var service = app.GetRequiredService<IMfdLayoutService>();
            Assert.True((await service.AssignFunctionToPhysicalInputAsync("page.map", MfdNavigationFunctionIds.MapFollow, id)).Succeeded);
        }
        using var next = Start();
        var e = next.GetRequiredService<OsbEditor>();
        e.Open(7);
        Assert.Equal("FOLLOW", e.Menus()[20].Label);
        Assert.True(await e.AssignAsync(19, MfdNavigationFunctionIds.MapFollow), e.Status);
        Assert.Single(e.Menus().Values, m => m.Label == "FOLLOW");
        Assert.Equal("FOLLOW", e.Menus()[19].Label);
        e.Open(7);
        Assert.Equal("FOLLOW", e.Menus()[20].Label);
        Assert.True(await e.AssignAsync(20, null), e.Status);
        Assert.Empty(e.Menus()[20].Label);
        e.GoTo(1);
        Assert.Equal("FOLLOW", e.Menus()[19].Label);
    }

    [Fact]
    public void All_offered_destinations_open_real_surfaces_and_local_actions()
    {
        using var app = Start();
        var e = app.GetRequiredService<OsbEditor>();
        var home = e.Menus();
        var options = home.Values.First(m => !m.Reserved).Choices;
        Assert.Equal(16, options.Count);
        foreach (var choice in options)
        {
            var key = Assert.Single(home.Values, m => m.Current == choice);
            e.Open(key.Hid);
            Assert.Equal(choice.Destination, e.Location);
            var menu = e.Menus();
            Assert.Equal(36, menu.Count);
            if (choice.Label is not ("HUD" or "ENG"))
                Assert.True(menu.Values.Any(m => m.Choices.Count > 0), choice.Label);
            e.GoTo(0);
        }
    }

    [Fact]
    public async Task NorthUp_is_available_on_main_and_view_and_can_be_moved()
    {
        using var app = Start();
        var e = app.GetRequiredService<OsbEditor>();
        e.Open(7);
        var function = "mfd." + MapActionIds.ToggleNorthUp;
        var defaultSlot = Assert.Single(e.Menus().Values, m => m.Label == "N UP");
        Assert.Contains(defaultSlot.Choices, c => c.Function == function);
        var target = e.Menus().Values.First(m => !m.Reserved && m.Label == "");
        Assert.True(await e.AssignAsync(target.Hid, function), e.Status);
        Assert.Single(e.Menus().Values, m => m.Label == "N UP");
        Assert.Equal("N UP", e.Menus()[target.Hid].Label);
        Assert.Contains(MapOsbMenus.Choices(MapActionIds.Contexts.View), a => a.ActionId == MapActionIds.ToggleNorthUp);
    }

    [Fact]
    public async Task Nested_assignments_persist_and_drive_the_runtime_keymap()
    {
        int hid;
        using (var app = Start())
        {
            var e = app.GetRequiredService<OsbEditor>();
            var home = e.Menus();
            Assert.Equal(36, home.Count);
            hid = home.Values.First(m => !m.Reserved && m.Label == "").Hid;
            Assert.True(await e.AssignAsync(hid, MfdNavigationFunctionIds.PageMap), e.Status);
            Assert.Equal("MAP", e.Location.Title);
            Assert.True(await e.AssignAsync(20, "mfd." + MapActionIds.ZoomIn), e.Status);
            Assert.Equal("ZOOM +", e.Menus()[20].Label);
            Assert.Single(e.Menus().Values, m => m.Label == "ZOOM +");
            Assert.True(await e.AssignAsync(hid, "mfd." + MapActionIds.OpenOverlays), e.Status);
            Assert.Equal("OVERLAYS", e.Location.Title);
            Assert.False(await e.AssignAsync(hid, "mfd." + MapActionIds.ZoomIn));
            Assert.True(await e.AssignAsync(hid, "mfd.map.overlays.next"), e.Status);
            Assert.Equal("MORE", e.Location.Title);
            Assert.True(await e.AssignAsync(hid, "mfd." + MapActionIds.OpenTheme), e.Status);
            Assert.Equal(5, e.Path.Count);
            e.GoTo(0);
            Assert.Single(e.Menus().Values, m => m.Label == "MAP");
            e.Open(hid);
            Assert.Equal("ZOOM +", e.Menus()[20].Label);
            Assert.True(await e.SaveAsync(), e.Status);
        }
        using var restarted = Start();
        var editor = restarted.GetRequiredService<OsbEditor>();
        Assert.True(await editor.ReloadAsync(), editor.Status);
        var runtime = restarted.GetRequiredService<IKeymapRuntimeCatalog>();
        foreach (var label in new[] { "MAP", "OVRLYS", "MORE", "THEME" })
        {
            var menu = editor.Menus()[hid];
            Assert.Equal(label, menu.Label);
            Assert.Equal(menu.Current!.Function, runtime.Resolve(CarrierAceHidLayout.ToPhysicalInputId(hid),
                editor.Location.Page, editor.Location.Scope).FunctionId);
            editor.Open(hid);
        }
        Assert.Equal(5, editor.Path.Count);
        Assert.True(editor.Menus()[7].Reserved);
        Assert.False(await editor.AssignAsync(7, null));
        editor.GoTo(3);
        Assert.True(editor.Menus()[7].Reserved);
        Assert.False(await editor.AssignAsync(7, MapActionIds.MfdReload));
    }

    [Fact]
    public async Task Clearing_defaults_and_replacing_assignments_never_changes_reserved_slots()
    {
        using var app = Start();
        var e = app.GetRequiredService<OsbEditor>();
        foreach (var reserved in e.Menus().Values.Where(m => m.Reserved))
            Assert.False(await e.AssignAsync(reserved.Hid, MfdNavigationFunctionIds.PageMap));
        Assert.True(await e.AssignAsync(20, MfdNavigationFunctionIds.PageMap), e.Status);
        foreach (var id in new[] { 1, 2 })
            Assert.True(await e.AssignAsync(id, null), e.Status);
        Assert.True(await e.ReloadAsync(), e.Status);
        e.Open(20);
        Assert.Equal("", e.Menus()[1].Label);
        Assert.Equal("", e.Menus()[2].Label);
        Assert.True(await e.AssignAsync(1, "mfd." + MapActionIds.ZoomOut), e.Status);
        Assert.True(await e.AssignAsync(1, "mfd." + MapActionIds.ZoomIn), e.Status);
        Assert.Equal("ZOOM +", e.Menus()[1].Label);
        e.GoTo(0);
        Assert.True(await e.AssignAsync(20, null), e.Status);
        Assert.Equal("", e.Menus()[20].Label);
    }
}
