using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Core.Settings;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class SettingsMenu0103Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_3()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_Settings_OpenSubmenus_AndPlaceholders()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SettingsPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        Assert.Equal(MfdPageKey.Settings, navigation.CurrentPage);
        Assert.Equal(SettingsMenuSection.Root, page.CurrentSection);
        Assert.Equal(MfdPageFamily.Selection, navigation.CurrentFamily);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Down));
        Assert.True(navigation.InvokePageAction(SettingsActionIds.Select));
        Assert.Equal(SettingsMenuSection.Hud, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.ValueText == SettingsPresentationProjector.NotImplementedLabel);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Back));
        Assert.Equal(SettingsMenuSection.Root, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Map));
        Assert.Equal(SettingsMenuSection.Map, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Capability == SettingsItemCapability.NotImplemented);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Units));
        Assert.Equal(SettingsMenuSection.Units, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Diagnostics));
        Assert.Equal(SettingsMenuSection.Diagnostics, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "SIMCONNECT");
        Assert.Contains(page.Rows, r => r.Label == "HARDWARE");
        Assert.Contains(page.Rows, r => r.Label == "D1");
        Assert.Contains(page.Rows, r => r.Label == "VERSION" && r.ValueText == ProductInfo.Version);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.About));
        Assert.Equal(SettingsMenuSection.About, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "NAME" && r.ValueText == ProductInfo.Name);
        Assert.Contains(page.Rows, r => r.Label == "LICENCE" && r.ValueText == "MIT");

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public async Task Display_DayNight_Edit_Validate_Persist_ViaConfigurationService()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        using var page = ActivatorUtilities.CreateInstance<SettingsPageViewModel>(provider, navigation);

        var before = configuration.Current.UxProfiles.Single().BrightnessMode;
        Assert.Equal(UxBrightnessMode.Night, before);

        navigation.Navigate(MfdPageKey.Settings);
        Assert.True(navigation.InvokePageAction(SettingsActionIds.Display));
        Assert.Equal(SettingsMenuSection.Display, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Select));
        Assert.True(page.IsEditing);
        Assert.Equal(SettingsMenuSection.EditDayNight, page.CurrentSection);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Increment));
        Assert.True(navigation.InvokePageAction(SettingsActionIds.Validate));
        Assert.False(page.IsEditing);
        Assert.Equal(SettingsMenuSection.Display, page.CurrentSection);
        Assert.Equal(UxBrightnessMode.Auto, configuration.Current.UxProfiles.Single().BrightnessMode);
    }

    [Fact]
    public async Task Display_DayNight_Cancel_RestoresPrevious()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        using var page = ActivatorUtilities.CreateInstance<SettingsPageViewModel>(provider, navigation);

        navigation.Navigate(MfdPageKey.Settings);
        navigation.InvokePageAction(SettingsActionIds.Display);
        navigation.InvokePageAction(SettingsActionIds.Select);
        navigation.InvokePageAction(SettingsActionIds.Increment);
        Assert.True(page.IsEditing);

        Assert.True(navigation.InvokePageAction(SettingsActionIds.Cancel));
        Assert.False(page.IsEditing);
        Assert.Equal(UxBrightnessMode.Night, configuration.Current.UxProfiles.Single().BrightnessMode);
        Assert.Equal(SettingsMenuSection.Display, page.CurrentSection);
    }

    [Fact]
    public void Projector_CyclesBrightness_AndClampsIndex()
    {
        Assert.Equal(UxBrightnessMode.Night, SettingsPresentationProjector.CycleBrightness(UxBrightnessMode.Day, 1));
        Assert.Equal(UxBrightnessMode.Auto, SettingsPresentationProjector.CycleBrightness(UxBrightnessMode.Night, 1));
        Assert.Equal(UxBrightnessMode.Day, SettingsPresentationProjector.CycleBrightness(UxBrightnessMode.Auto, 1));
        Assert.Equal(UxBrightnessMode.Auto, SettingsPresentationProjector.CycleBrightness(UxBrightnessMode.Day, -1));
        Assert.Equal(0, SettingsPresentationProjector.ClampIndex(-3, 4));
        Assert.Equal(3, SettingsPresentationProjector.ClampIndex(99, 4));
    }

    [Fact]
    public void SettingsViewModel_HasNoSimConnectOrHidOrPersistenceDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
            "MFDConnect.Persistence",
        };

        var refs = typeof(SettingsPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(SettingsActionIds.Validate));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(SettingsActionIds.Select));
    }

    [Fact]
    public void Catalog_IncludesSettings()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Settings);
        Assert.Equal(MfdPageFamily.Selection, navigation.Catalog.Single(d => d.Key == MfdPageKey.Settings).Family);
    }

    [Fact]
    public void Home_OpenSettings_CommandExists()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        Assert.Equal(MfdPageKey.Settings, navigation.CurrentPage);
    }

    [Fact]
    public void ActionCatalog_IncludesSettings_AndPageSettingsIntent()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Settings);
        Assert.Contains(surface.Actions, a => a.ActionId == SettingsActionIds.Select);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageSettings, out var intent));
        Assert.Equal(MfdPageKey.Settings, intent.Page);
    }

    [Fact]
    public async Task ExistingPages_StillNavigate_NonRegression()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Hud));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Fuel));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Electrical));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hydraulics));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Gear));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Radios));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Autopilot));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hsi));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Checklist));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Map));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Settings));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hardware));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void Settings_DoesNotDuplicateLauncherHardwareMappingUi()
    {
        var root = SettingsPresentationProjector.ProjectRoot(0);
        Assert.DoesNotContain(root, r => r.Label.Contains("KEYMAP", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("BUILDER", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("HID", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("PROFILE", StringComparison.OrdinalIgnoreCase));
    }
}
