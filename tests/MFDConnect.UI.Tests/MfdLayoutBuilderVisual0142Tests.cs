using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Persistence;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>014.2 — Visual MFD Layout Builder (HID fidelity · Pages/Functions DnD · screen sim).</summary>
public sealed class MfdLayoutBuilderVisual0142Tests
{
    [Fact]
    public void ProductInfo_Is_0_14_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_Builder_And_Resolves_ViewModel()
    {
        using var harness = CreateHarness();
        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, harness.ViewModel.WorkMode);
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, harness.ViewModel.DropSlots.Count);
    }

    [Fact]
    public void HidLayout_Maps_36_PeripheralSlots_WithoutInversion()
    {
        Assert.Equal(36, CarrierAceHidLayout.PeripheralHidIndices.Count);

        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Left1),
            CarrierAceHidLayout.ToPhysicalInputId(1).Value);
        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Left9),
            CarrierAceHidLayout.ToPhysicalInputId(9).Value);

        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Bottom1),
            CarrierAceHidLayout.ToPhysicalInputId(12).Value);
        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Bottom9),
            CarrierAceHidLayout.ToPhysicalInputId(20).Value);

        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Right1),
            CarrierAceHidLayout.ToPhysicalInputId(31).Value);
        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Right9),
            CarrierAceHidLayout.ToPhysicalInputId(23).Value);

        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Top1),
            CarrierAceHidLayout.ToPhysicalInputId(42).Value);
        Assert.Equal(
            CarrierAceControlIds.Button(CarrierAceButton.Top9),
            CarrierAceHidLayout.ToPhysicalInputId(34).Value);
    }

    [Fact]
    public void HidLayout_SpecialControls_AreNotInverted()
    {
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Ngt), CarrierAceHidLayout.ToPhysicalInputId(43).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Day), CarrierAceHidLayout.ToPhysicalInputId(44).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.SymUp), CarrierAceHidLayout.ToPhysicalInputId(33).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.SymDown), CarrierAceHidLayout.ToPhysicalInputId(32).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.GainUp), CarrierAceHidLayout.ToPhysicalInputId(10).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.GainDown), CarrierAceHidLayout.ToPhysicalInputId(11).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.ContUp), CarrierAceHidLayout.ToPhysicalInputId(22).Value);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.ContDown), CarrierAceHidLayout.ToPhysicalInputId(21).Value);
        Assert.Equal(CarrierAceControlIds.BrightnessButton, CarrierAceHidLayout.ToPhysicalInputId(48).Value);
        Assert.Equal(CarrierAceControlIds.BrightnessEncoderCcw, CarrierAceHidLayout.ToPhysicalInputId(49).Value);
        Assert.Equal(CarrierAceControlIds.BrightnessEncoderCw, CarrierAceHidLayout.ToPhysicalInputId(50).Value);
        Assert.Equal(CarrierAceControlIds.SideSwitch, CarrierAceHidLayout.ToPhysicalInputId(45).Value);
        Assert.Equal(CarrierAceControlIds.SideSwitch, CarrierAceHidLayout.ToPhysicalInputId(46).Value);
        Assert.Equal(CarrierAceControlIds.SideSwitch, CarrierAceHidLayout.ToPhysicalInputId(47).Value);

        Assert.Equal("Mode nuit", CarrierAceHidLayout.DefaultSpecialLabel(43));
        Assert.Equal("Mode jour", CarrierAceHidLayout.DefaultSpecialLabel(44));
        Assert.Equal("Symb +", CarrierAceHidLayout.DefaultSpecialLabel(33));
        Assert.Equal("Symb -", CarrierAceHidLayout.DefaultSpecialLabel(32));
    }

    [Fact]
    public void DropSlots_Are_Grouped_By_Edge_With_Exact_Hid_Order()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;

        Assert.Equal(9, vm.LeftDropSlots.Count);
        Assert.Equal(9, vm.BottomDropSlots.Count);
        Assert.Equal(9, vm.RightDropSlots.Count);
        Assert.Equal(9, vm.TopDropSlots.Count);

        Assert.Equal(Enumerable.Range(1, 9), vm.LeftDropSlots.Select(s => s.HidIndex));
        Assert.Equal(Enumerable.Range(12, 9), vm.BottomDropSlots.Select(s => s.HidIndex));
        Assert.Equal(Enumerable.Range(0, 9).Select(i => 31 - i), vm.RightDropSlots.Select(s => s.HidIndex));
        Assert.Equal(Enumerable.Range(0, 9).Select(i => 42 - i), vm.TopDropSlots.Select(s => s.HidIndex));
    }

    [Fact]
    public async Task PagesMode_DropPage_Assigns_And_Persists_Via_LayoutService()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;
        var layout = harness.Layout;

        vm.SetWorkModeCommand.Execute(MfdLayoutBuilderWorkMode.Pages);
        var target = CarrierAceHidLayout.ToPhysicalInputId(20);
        await vm.DropPageCommand.ExecuteAsync(new DropPageRequest("page.map", target));

        Assert.True(layout.Current.PageAssignments.Any(a =>
            a.PageId == "page.map" && a.PhysicalInputId.Equals(target)), vm.StatusMessage);
        Assert.Contains(vm.DropSlots, s => s.HidIndex == 20 && s.AssignedPageId == "page.map");
    }

    [Fact]
    public async Task PagesMode_Move_Unassigns_Previous_Slot()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;
        var layout = harness.Layout;

        var first = CarrierAceHidLayout.ToPhysicalInputId(12);
        var second = CarrierAceHidLayout.ToPhysicalInputId(13);
        await vm.DropPageCommand.ExecuteAsync(new DropPageRequest("page.weather", first));
        Assert.True(layout.Current.PageAssignments.Any(a => a.PageId == "page.weather"), vm.StatusMessage);
        await vm.DropPageCommand.ExecuteAsync(new DropPageRequest("page.weather", second));

        Assert.DoesNotContain(layout.Current.PageAssignments, a =>
            a.PageId == "page.weather" && a.PhysicalInputId.Equals(first));
        Assert.Contains(layout.Current.PageAssignments, a =>
            a.PageId == "page.weather" && a.PhysicalInputId.Equals(second));
    }

    [Fact]
    public async Task FunctionsMode_Filters_By_Selected_Page_And_Assigns()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;
        var layout = harness.Layout;

        vm.SetWorkModeCommand.Execute(MfdLayoutBuilderWorkMode.Functions);
        Assert.Empty(vm.FunctionChoices);

        var map = vm.PageChoices.Single(p => p.PageId == "page.map");
        vm.SelectPageCommand.Execute(map);
        Assert.NotEmpty(vm.FunctionChoices);

        var fn = vm.FunctionChoices[0];
        var target = CarrierAceHidLayout.ToPhysicalInputId(15);
        await vm.DropFunctionCommand.ExecuteAsync(
            new DropFunctionRequest(fn.FunctionId, target, "page.map", fn.SubPageId));

        Assert.True(layout.Current.FunctionAssignments.Any(a =>
            a.PageId == "page.map"
            && a.FunctionId == fn.FunctionId
            && a.PhysicalInputId.Equals(target)), vm.StatusMessage);
    }

    [Fact]
    public async Task Unassign_And_ResetActiveView_Clear_Assignments()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;
        var layout = harness.Layout;

        var target = CarrierAceHidLayout.ToPhysicalInputId(18);
        await vm.DropPageCommand.ExecuteAsync(new DropPageRequest("page.checklist", target));
        Assert.True(layout.Current.PageAssignments.Any(a => a.PageId == "page.checklist"), vm.StatusMessage);
        vm.SelectDropSlotCommand.Execute(vm.DropSlots.Single(s => s.HidIndex == 18));
        await vm.UnassignSelectedCommand.ExecuteAsync(null);

        Assert.DoesNotContain(layout.Current.PageAssignments, a => a.PageId == "page.checklist");

        await vm.DropPageCommand.ExecuteAsync(new DropPageRequest("page.weather", CarrierAceHidLayout.ToPhysicalInputId(19)));
        await vm.ResetActiveViewCommand.ExecuteAsync(null);
        Assert.DoesNotContain(layout.Current.PageAssignments, a => a.PageId == "page.weather");
    }

    [Fact]
    public async Task Save_Via_IMfdLayoutService_Clears_Dirty_On_Success()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;

        await vm.DropPageCommand.ExecuteAsync(
            new DropPageRequest("page.engine", CarrierAceHidLayout.ToPhysicalInputId(16)));
        Assert.False(string.IsNullOrWhiteSpace(vm.StatusMessage));
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void ScreenSimulation_Hid48_49_50_Affects_Ui_Only()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;

        Assert.True(vm.IsScreenOn);
        Assert.Equal(1.0, vm.ScreenOpacity);

        vm.ToggleScreenPowerCommand.Execute(null);
        Assert.False(vm.IsScreenOn);
        Assert.Equal(0.0, vm.ScreenOpacity);
        Assert.Equal("OFF", vm.ScreenPowerLabel);

        vm.ToggleScreenPowerCommand.Execute(null);
        vm.BrightnessDownCommand.Execute(null);
        Assert.Equal(90, vm.ScreenBrightnessPercent);
        Assert.Equal(0.9, vm.ScreenOpacity, 3);

        vm.BrightnessUpCommand.Execute(null);
        Assert.Equal(100, vm.ScreenBrightnessPercent);
    }

    [Fact]
    public void SpecialControls_Include_SideSwitch_And_Brightness()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;

        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 45 && s.Group == MfdSpecialControlGroup.SideSwitch);
        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 46);
        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 47);
        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 48 && s.IsScreenPower);
        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 49 && s.IsBrightnessDown);
        Assert.Contains(vm.SpecialControls, s => s.HidIndex == 50 && s.IsBrightnessUp);
    }

    [Fact]
    public void VisualBuilder_Sources_HaveNoForbiddenDependencies()
    {
        var repoRoot = FindRepoRoot();
        var roots = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "Views", "Launcher", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "ViewModels", "Launcher"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "LayoutBuilder"),
        };

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                         .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                             || f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                Assert.DoesNotContain("IKeymapAssignmentService", text, StringComparison.Ordinal);
                Assert.DoesNotContain("IKeymapRuntimeService", text, StringComparison.Ordinal);
                Assert.DoesNotContain("IKeymapRuntimeCatalog", text, StringComparison.Ordinal);
                Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
                Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void VisualBuilder_DoesNotWrite_KeymapDefinition_Directly()
    {
        var repoRoot = FindRepoRoot();
        var vmPath = Path.Combine(repoRoot, "src", "MFDConnect.UI", "ViewModels", "Launcher", "MfdLayoutViewModel.cs");
        var text = File.ReadAllText(vmPath);
        Assert.DoesNotContain("new KeymapDefinition", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IKeymapDefinitionStore", text, StringComparison.Ordinal);
        Assert.Contains("IMfdLayoutService", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Map_preview_tracks_internal_context_without_changing_assignments()
    {
        using var harness = CreateHarness();
        var vm = harness.ViewModel;
        var original = harness.Layout.Current;
        Assert.Equal(16, vm.PageChoices.Count);
        Assert.Contains(vm.PageChoices, p => p.PageId == "page.weather");
        Assert.Contains(vm.PageChoices, p => p.PageId == "page.environment");
        var editor = vm.Editor;
        editor.Open(7);
        Assert.Equal("FOLLOW", editor.Menus()[1].Label);
        editor.Open(7);
        editor.Open(7);
        Assert.Equal("THEME", editor.Menus()[4].Label);
        editor.Open(6);
        Assert.Equal("TILT +", editor.Menus()[1].Label);
        Assert.Equal("N UP", editor.Menus()[3].Label);
        Assert.Equal("BACK", editor.Menus()[7].Label);
        Assert.Same(original, harness.Layout.Current);
    }

    private static Harness CreateHarness()
    {
        var dir = Path.Combine(Path.GetTempPath(), "mfdconnect-layout-0142-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var services = new ServiceCollection();
        services.AddMfdPersistence(
            configurationFilePath: Path.Combine(dir, "launcher-config.json"),
            builderDefinitionFilePath: Path.Combine(dir, "builder-definition.json"),
            keymapDefinitionFilePath: Path.Combine(dir, KeymapDefinitionPaths.FileName),
            mfdLayoutDefinitionFilePath: Path.Combine(dir, MfdLayoutDefinitionPaths.FileName));
        services.AddMfdCore();
        services.AddMfdUi();
        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        return new Harness(provider, dir);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found from test base directory.");
    }

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly string _dir;

        public Harness(ServiceProvider provider, string dir)
        {
            _provider = provider;
            _dir = dir;
            ViewModel = provider.GetRequiredService<MfdLayoutViewModel>();
            Layout = provider.GetRequiredService<IMfdLayoutService>();
        }

        public MfdLayoutViewModel ViewModel { get; }
        public IMfdLayoutService Layout { get; }

        public void Dispose()
        {
            _provider.Dispose();
            try
            {
                if (Directory.Exists(_dir))
                {
                    Directory.Delete(_dir, recursive: true);
                }
            }
            catch
            {
                // best-effort
            }
        }
    }
}
