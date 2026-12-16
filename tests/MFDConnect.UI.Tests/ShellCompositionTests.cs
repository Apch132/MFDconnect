using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels;
using MFDConnect.UI.Views;

namespace MFDConnect.UI.Tests;

public sealed class ShellCompositionTests
{
    [Fact]
    public void AddMfdUi_RegistersShellViewModelAndShellView()
    {
        var services = new ServiceCollection();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(ShellViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(ShellView));
    }

    [Fact]
    public void BuildServiceProvider_ResolvesShellViewModel()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        var viewModel = provider.GetRequiredService<ShellViewModel>();
        Assert.NotNull(viewModel);
    }

    [Fact]
    public void ShellViewModel_ExposesDevelopmentPlaceholders()
    {
        var viewModel = new ShellViewModel();

        Assert.Equal(ProductInfo.Name, viewModel.ProductName);
        Assert.Equal(ProductInfo.Version, viewModel.ProductVersion);
        Assert.Equal("DEV", viewModel.ModeLabel);
        Assert.Equal("Development Shell", viewModel.ActivePageLabel);
        Assert.Equal("Non connecté", viewModel.SimConnectStatus);
        Assert.Equal("Non détecté", viewModel.HardwareStatus);
        Assert.Equal("Aucun profil actif", viewModel.ProfileStatus);
        Assert.Equal("MFDConnect", viewModel.ThemeLabel);
        Assert.Contains("placeholders", viewModel.DataProvenanceLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(7, viewModel.ModulePlaceholders.Count);
        Assert.Contains("HUD", viewModel.ModulePlaceholders);
        Assert.Contains("MAP", viewModel.ModulePlaceholders);
        Assert.DoesNotContain("HOME", viewModel.ModulePlaceholders);
    }

    [Fact]
    public void D1Geometry_MatchesDoctrineDefaults()
    {
        Assert.Equal(768, D1Geometry.PhysicalWidth);
        Assert.Equal(1024, D1Geometry.PhysicalHeight);
        Assert.Equal(256, D1Geometry.HiddenHeight);
        Assert.Equal(768, D1Geometry.VisibleWidth);
        Assert.Equal(768, D1Geometry.VisibleHeight);
        Assert.Equal(256, D1Geometry.VisibleOffsetY);
        Assert.Equal(752, D1Geometry.SafeWidth);
        Assert.Equal(8, D1Geometry.SafeInsetX);
    }

    [Fact]
    public void UiProject_HasNoExternalSdkPackageReferences()
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "src", "MFDConnect.UI", "MFDConnect.UI.csproj");
        Assert.True(File.Exists(csproj));

        var document = XDocument.Load(csproj);
        var packageIds = document
            .Descendants()
            .Where(e => e.Name.LocalName == "PackageReference")
            .Select(e => (string?)e.Attribute("Include"))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToArray();

        string[] allowed =
        [
            "CommunityToolkit.Mvvm",
            "Microsoft.Extensions.DependencyInjection.Abstractions",
            "Microsoft.WindowsAppSDK",
        ];

        Assert.All(packageIds, id => Assert.Contains(id, allowed));

        Assert.DoesNotContain(packageIds, id =>
            id.Contains("SimConnect", StringComparison.OrdinalIgnoreCase)
            || id.Contains("WebView2", StringComparison.OrdinalIgnoreCase)
            || id.Contains("MapLibre", StringComparison.OrdinalIgnoreCase)
            || id.Contains("Hid", StringComparison.OrdinalIgnoreCase));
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
