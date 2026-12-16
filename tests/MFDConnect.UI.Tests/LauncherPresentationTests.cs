using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared.Models;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

public sealed class LauncherPresentationTests
{
    [Fact]
    public void Settings_navigation_shares_preferences_and_equipment_models()
    {
        using var services = new ServiceCollection().AddMfdCore().AddMfdUi().BuildServiceProvider();
        var shell = services.GetRequiredService<LauncherViewModel>();
        var displays = services.GetRequiredService<DisplaysPageViewModel>();
        var hardware = services.GetRequiredService<HardwarePageViewModel>();
        var preferences = services.GetRequiredService<LauncherPreferences>();
        Assert.Same(preferences, services.GetRequiredService<LauncherPreferences>());
        Assert.Equal(7, shell.NavItems.Select(x => x.Key).Distinct().Count());
        Assert.Equal("Key Bindings", shell.NavItems.Single(x => x.Key == LauncherPageKey.MfdLayout).Label);
        shell.SelectedNavItem = shell.NavItems.Single(x => x.Key == LauncherPageKey.Settings);
        Assert.Equal(LauncherPageKey.Settings, shell.SelectedPage);
        Assert.Same(displays, services.GetRequiredService<DisplaysPageViewModel>());
        Assert.Same(hardware, services.GetRequiredService<HardwarePageViewModel>());
    }
}
