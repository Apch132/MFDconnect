using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.Views.Launcher.Pages;

namespace MFDConnect.UI.Tests;

/// <summary>014.1 — MFD Layout Builder functional shell (zones · chrome bindings · Diagnostics).</summary>
public sealed class MfdLayoutBuilderShell0141Tests
{
    [Fact]
    public void ProductInfo_Is_0_14_1()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_MfdLayoutPage_And_ShellViews()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(MfdLayoutPage));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdLayoutViewModel));

        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        Assert.Equal(MfdLayoutBuilderViewKey.VirtualMfd, vm.CurrentView);
        Assert.Equal(5, vm.BuilderViews.Count);
        Assert.Contains(MfdLayoutBuilderViewKey.Diagnostics, vm.BuilderViews);
        Assert.Contains(MfdLayoutBuilderViewKey.LearnByPress, vm.BuilderViews);
    }

    [Fact]
    public void ShellChrome_Binds_Profile_State_Source_And_Projection()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        var layout = provider.GetRequiredService<IMfdLayoutService>();

        Assert.Equal("MFD Layout", vm.PageTitle);
        Assert.False(string.IsNullOrWhiteSpace(vm.ActiveProfileLabel));
        Assert.Equal(layout.Current.DisplayName, vm.ActiveProfileLabel);
        Assert.False(string.IsNullOrWhiteSpace(vm.LayoutStateLabel));
        Assert.Equal(layout.Diagnostics.ActiveSourceLabel, vm.LayoutSourceLabel);
        Assert.False(string.IsNullOrWhiteSpace(vm.ProjectionStatusLabel));
        Assert.Contains("valid", vm.ValidationLabel, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(vm.DiagnosticsSummary));
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, vm.DropSlots.Count);
        Assert.Equal("Aucune sélection", vm.SelectionLabel);
        Assert.Equal("—", vm.ActivePageLabel);
        Assert.Equal("—", vm.ActiveFunctionLabel);
        Assert.Equal("Idle", vm.CaptureStatusLabel);
    }

    [Fact]
    public void InternalNavigation_Includes_Diagnostics_And_Updates_ViewFlags()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();
        var navigation = provider.GetRequiredService<IMfdLayoutBuilderNavigationService>();

        Assert.Equal(5, vm.BuilderViews.Count);
        Assert.Contains(MfdLayoutBuilderViewKey.Diagnostics, vm.BuilderViews);
        Assert.True(vm.IsVirtualMfdView);

        vm.NavigateBuilderViewCommand.Execute(MfdLayoutBuilderViewKey.Diagnostics);
        Assert.Equal(MfdLayoutBuilderViewKey.Diagnostics, vm.CurrentView);
        Assert.Equal("Diagnostics", vm.CurrentViewLabel);
        Assert.True(vm.IsDiagnosticsView);
        Assert.False(vm.IsVirtualMfdView);

        navigation.Navigate(MfdLayoutBuilderViewKey.FunctionDistribution);
        Assert.Equal("Répartition des options", vm.CurrentViewLabel);
        Assert.True(vm.IsFunctionDistributionView);
    }

    [Fact]
    public void SidePanelState_Updates_After_Page_And_Function_Selection()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();

        var map = vm.PageChoices.Single(p => p.PageId == "page.map");
        vm.SelectPageCommand.Execute(map);
        Assert.Equal(map.DisplayName, vm.ActivePageLabel);
        Assert.NotEmpty(vm.FunctionChoices);

        var function = vm.FunctionChoices[0];
        vm.SelectFunctionCommand.Execute(function);
        Assert.Equal(function.DisplayName, vm.ActiveFunctionLabel);

        var input = vm.PhysicalInputs[0];
        vm.SelectPhysicalInputCommand.Execute(input);
        Assert.Contains(input.DisplayName, vm.SelectionLabel, StringComparison.Ordinal);
    }

    [Fact]
    public void Shell_UiSources_HaveNoRuntimeOrKeymapAssignmentDependencies()
    {
        var repoRoot = FindRepoRoot();
        var files = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "ViewModels", "Launcher", "MfdLayoutViewModel.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "MfdLayoutPage.xaml.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "LayoutBuilder", "MfdLayoutBuilderNavigationService.cs"),
        };

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("IKeymapAssignmentService", text, StringComparison.Ordinal);
            Assert.DoesNotContain("IKeymapRuntimeService", text, StringComparison.Ordinal);
            Assert.DoesNotContain("IKeymapRuntimeCatalog", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        }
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
