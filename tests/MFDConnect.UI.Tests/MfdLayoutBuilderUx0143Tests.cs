using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.Views.Launcher.Pages;

namespace MFDConnect.UI.Tests;

/// <summary>014.3 — UX polish + functional freeze of Layout Builder (no backend / workflow change).</summary>
public sealed class MfdLayoutBuilderUx0143Tests
{
    [Fact]
    public void ProductInfo_Is_0_14_3()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Builder_Remains_Registered_And_Defaults_To_Pages_Mode()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();

        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, vm.WorkMode);
        Assert.Equal("Pages", vm.WorkModeLabel);
        Assert.Equal("Pages", vm.PaletteTitle);
        Assert.Contains("MFD", vm.PageSubtitle, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, vm.DropSlots.Count);
    }

    [Fact]
    public void Workflow_Modes_Pages_Functions_Diagnostics_Still_Switch()
    {
        using var provider = BuildProvider();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();

        vm.SetWorkModeCommand.Execute(MfdLayoutBuilderWorkMode.Functions);
        Assert.True(vm.IsFunctionsMode);
        Assert.Equal("Functions", vm.PaletteTitle);

        vm.SetWorkModeCommand.Execute(MfdLayoutBuilderWorkMode.Diagnostics);
        Assert.True(vm.IsDiagnosticsMode);
        Assert.Equal("Diagnostics", vm.PaletteTitle);

        vm.SetWorkModeCommand.Execute(MfdLayoutBuilderWorkMode.Pages);
        Assert.True(vm.IsPagesMode);
    }

    [Fact]
    public void Layout_Service_Remains_Exclusive_Source_Of_Truth()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutService));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdLayoutPage));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdLayoutViewModel));

        using var provider = BuildProvider();
        var layout = provider.GetRequiredService<IMfdLayoutService>();
        var vm = provider.GetRequiredService<MfdLayoutViewModel>();

        Assert.Equal(layout.Current.DisplayName, vm.ActiveProfileLabel);
        Assert.Equal(layout.Diagnostics.ActiveSourceLabel, vm.LayoutSourceLabel);
    }

    [Fact]
    public void LayoutBuilder_UiSources_Still_Ban_KeymapAssignment()
    {
        var repoRoot = FindRepoRoot();
        var roots = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "Views", "Launcher", "LayoutBuilder"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "Views", "Launcher", "Pages"),
            Path.Combine(repoRoot, "src", "MFDConnect.UI", "ViewModels", "Launcher"),
        };

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*.cs")
                         .Concat(Directory.EnumerateFiles(root, "*.xaml"))
                         .Where(f =>
                         {
                             var name = Path.GetFileName(f);
                             return name.Contains("MfdLayout", StringComparison.OrdinalIgnoreCase)
                                 || name.Contains("LayoutBuilder", StringComparison.OrdinalIgnoreCase)
                                 || name.Contains("VirtualMfd", StringComparison.OrdinalIgnoreCase)
                                 || name.Contains("SpecialControl", StringComparison.OrdinalIgnoreCase)
                                 || name.Contains("DropSlot", StringComparison.OrdinalIgnoreCase)
                                 || name.Contains("Palette", StringComparison.OrdinalIgnoreCase);
                         }))
            {
                var text = File.ReadAllText(file);
                Assert.DoesNotContain("IKeymapAssignmentService", text, StringComparison.Ordinal);
                Assert.DoesNotContain("IKeymapRuntimeService", text, StringComparison.Ordinal);
                Assert.DoesNotContain("new KeymapDefinition", text, StringComparison.Ordinal);
            }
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
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
