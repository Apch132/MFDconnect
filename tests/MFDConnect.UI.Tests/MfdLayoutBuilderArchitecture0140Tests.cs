using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>014.0 — MFD Layout Builder architecture (MVVM · UI services · no Runtime deps).</summary>
public sealed class MfdLayoutBuilderArchitecture0140Tests
{
    [Fact]
    public void ProductInfo_Is_0_14_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_LayoutBuilder_UiServices_And_ViewModel()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutBuilderNavigationService));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutBuilderSelectionService));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutBuilderProjectionService));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdLayoutViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutService));
    }

    [Fact]
    public void BuildProvider_Resolves_MfdLayoutViewModel_BoundToLayoutDefinition()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        var layout = provider.GetRequiredService<IMfdLayoutService>();

        Assert.Equal("MFD Layout", vm.PageTitle);
        Assert.Equal(layout.Current.DisplayName, vm.LayoutDisplayName);
        Assert.Equal(layout.Current.PhysicalInputs.Count, vm.PhysicalInputCount);
        Assert.Equal(49, vm.PhysicalInputCount);
        Assert.Equal(MfdLayoutBuilderViewKey.VirtualMfd, vm.CurrentView);
        Assert.Equal(5, vm.BuilderViews.Count);
        Assert.Contains(MfdLayoutBuilderViewKey.Diagnostics, vm.BuilderViews);
        Assert.NotEmpty(vm.PhysicalInputs);
        Assert.NotEmpty(vm.PageChoices);
    }

    [Fact]
    public void Selection_And_InternalNavigation_Update_Projection()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        var navigation = provider.GetRequiredService<IMfdLayoutBuilderNavigationService>();
        var selection = provider.GetRequiredService<IMfdLayoutBuilderSelectionService>();

        navigation.Navigate(MfdLayoutBuilderViewKey.PageDistribution);
        Assert.Equal(MfdLayoutBuilderViewKey.PageDistribution, vm.CurrentView);
        Assert.Equal("Répartition des pages", vm.CurrentViewLabel);

        var firstPage = vm.PageChoices[0];
        vm.SelectPageCommand.Execute(firstPage);
        Assert.Equal(firstPage.PageId, selection.Current.SelectedPageId);
        Assert.Contains(vm.PageChoices, p => p.IsSelected && p.PageId == firstPage.PageId);

        var input = vm.PhysicalInputs[0];
        vm.SelectPhysicalInputCommand.Execute(input);
        Assert.True(selection.Current.SelectedPhysicalInputId!.Value.Equals(input.Id));
        Assert.Equal(MfdLayoutInputVisualState.Selected, vm.SelectedPhysicalInput!.VisualState);
    }

    [Fact]
    public void Projection_MarksAssignedInputs_FromLayoutDefinition_NotKeymap()
    {
        using var provider = BuildProvider();
        var layout = provider.GetRequiredService<IMfdLayoutService>();
        var projection = provider.GetRequiredService<IMfdLayoutBuilderProjectionService>();
        var selection = MfdLayoutBuilderSelectionState.Empty;

        var items = projection.ProjectPhysicalInputs(layout.Current, selection, captureSession: null);
        Assert.Equal(layout.Current.PhysicalInputs.Count, items.Count);

        var assignedIds = layout.Current.PageAssignments
            .Select(a => a.PhysicalInputId)
            .Concat(layout.Current.NavigationSlots.Select(n => n.PhysicalInputId))
            .ToHashSet();

        Assert.Contains(items, i => assignedIds.Contains(i.Id) && i.VisualState == MfdLayoutInputVisualState.Assigned);
        Assert.Contains(items, i => !assignedIds.Contains(i.Id) && i.VisualState == MfdLayoutInputVisualState.Free);
    }

    [Fact]
    public void FunctionChoices_AreFiltered_BySelectedPage_Only()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        var layout = provider.GetRequiredService<IMfdLayoutService>();

        Assert.Empty(vm.FunctionChoices);

        var map = vm.PageChoices.Single(p => p.PageId == "page.map");
        vm.SelectPageCommand.Execute(map);

        var expected = layout.GetFunctionsForPage("page.map");
        Assert.Equal(expected.Count, vm.FunctionChoices.Count);
        Assert.All(vm.FunctionChoices, f => Assert.False(string.IsNullOrWhiteSpace(f.FunctionId)));
    }

    [Fact]
    public void LauncherNav_Includes_MfdLayout_PageKey()
    {
        using var provider = BuildProvider();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        var navigation = provider.GetRequiredService<ILauncherNavigationService>();

        Assert.Contains(launcher.NavItems, n => n.Key == LauncherPageKey.MfdLayout && n.Label == "Key Bindings");
        navigation.Navigate(LauncherPageKey.MfdLayout);
        Assert.Equal(LauncherPageKey.MfdLayout, navigation.CurrentPage);
    }

    [Fact]
    public void LayoutBuilder_UiSources_HaveNoRuntimeOrKeymapAssignmentDependencies()
    {
        var repoRoot = FindRepoRoot();
        var roots = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "ViewModels", "Launcher"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Contracts"),
        };

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*LayoutBuilder*.cs")
                         .Concat(Directory.EnumerateFiles(root, "MfdLayoutViewModel.cs"))
                         .Concat(Directory.EnumerateFiles(root, "IMfdLayoutBuilder*.cs")))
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
    public void UiAssembly_DoesNotReference_HardwareOrSimConnect()
    {
        var refs = typeof(MfdLayoutViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.SimConnect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.Hardware", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("HidSharp", StringComparison.OrdinalIgnoreCase));
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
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
}
