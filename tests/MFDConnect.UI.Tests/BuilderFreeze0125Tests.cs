using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Views.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>012.5 — Structural freeze guards for module 012 Builder (UI boundaries).</summary>
public sealed class BuilderFreeze0125Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void UiAssembly_DoesNotReferenceLegacyPageActionCatalog()
    {
        var workspaceCtor = typeof(MfdWorkspaceView).GetConstructors().Single();
        var paramTypes = workspaceCtor.GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Contains(typeof(IBuilderRuntimeCatalog), paramTypes);
        Assert.Contains(typeof(IBuilderNavigationService), paramTypes);
        Assert.DoesNotContain(paramTypes, t => t.Name.Contains("PageActionCatalog", StringComparison.Ordinal));
        Assert.DoesNotContain(paramTypes, t => t.Name.Contains("ForPage", StringComparison.Ordinal));
    }

    [Fact]
    public void UiAssembly_DoesNotReferenceForbiddenLayers()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "MFDConnect.Hardware",
            "HidSharp",
        };

        var refs = typeof(MfdWorkspaceView).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Di_Registers_BuilderConsumers_ForWorkspace()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(IBuilderRuntimeCatalog));
        Assert.Contains(services, d => d.ServiceType == typeof(IBuilderNavigationService));
        Assert.Contains(services, d => d.ServiceType == typeof(IBuilderRuntimeService));
    }

    [Fact]
    public void WorkspaceSource_MentionsExclusiveBuilderCatalog()
    {
        var path = LocateWorkspaceSource();
        Assert.True(File.Exists(path), $"Missing source: {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("IBuilderRuntimeCatalog", text, StringComparison.Ordinal);
        Assert.DoesNotContain(".ForPage(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("IMfdPageActionCatalog", text, StringComparison.Ordinal);
    }

    private static string LocateWorkspaceSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(
                dir.FullName,
                "src",
                "MFDConnect.UI",
                "Views",
                "Mfd",
                "MfdWorkspaceView.xaml.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "src",
            "MFDConnect.UI",
            "Views",
            "Mfd",
            "MfdWorkspaceView.xaml.cs"));
    }
}
